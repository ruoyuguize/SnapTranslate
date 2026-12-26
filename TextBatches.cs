using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

// Pack consecutive lines, preserving their order for the original OCR boxes.
static class TextBatches {
    const int MaxChars=1600, MaxQueryChars=6400, Parallelism=3;
    internal delegate Task<string> Request(string text,TranslationRoute route,CancellationToken token);

    // Very long individual rows must still map back to a single output row.
    static IEnumerable<string> Pieces(string line,bool query){
        int start=0;
        while(start<line.Length){
            int length=Math.Min(MaxChars,line.Length-start);
            if(start+length<line.Length&&Char.IsHighSurrogate(line[start+length-1]))length--;
            if(query && Uri.EscapeDataString(line.Substring(start,length)).Length>MaxQueryChars)
                length=Math.Min(length,MaxQueryChars/9);
            if(start+length<line.Length){
                int cut=length;
                while(cut>length/2 && " \t.,;!?，。！？；".IndexOf(line[start+cut-1])<0)cut--;
                if(cut>length/2)length=cut;
                if(Char.IsHighSurrogate(line[start+length-1]))length--;
            }
            string part=line.Substring(start,length).Trim();
            if(part.Length>0)yield return part;
            start+=length;
        }
    }

    static async Task<string[]> Fetch(string[] lines,TranslationRoute route,Request request,
        SemaphoreSlim slots,CancellationTokenSource attempt){
        var token=attempt.Token;
        await slots.WaitAsync(token).ConfigureAwait(false);
        string reply;
        try{
            token.ThrowIfCancellationRequested();
            reply=await request(String.Join("\n",lines),route,token).ConfigureAwait(false);
            if(lines.Length==1&&String.IsNullOrWhiteSpace(reply))throw new InvalidDataException();
        }catch{
            // Stop queued and in-flight requests to this provider before handing
            // the slot to another batch. The caller can still try a new provider.
            attempt.Cancel();
            throw;
        }finally{slots.Release();}
        token.ThrowIfCancellationRequested();
        // OCR does not emit empty rows. Providers sometimes separate paragraphs
        // with blank lines, which should not trigger a tree of retry requests.
        string[] parts=(reply??"").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)
            .Where(x=>!String.IsNullOrWhiteSpace(x)).Select(x=>x.Trim()).ToArray();
        if(parts.Length==lines.Length)return parts;
        if(lines.Length==1){
            return new[]{String.Join(" ",parts).Trim()};
        }
        // A provider joined or broke lines. Retry only this group. Release
        // the slot before waiting for children to avoid nested throttling.
        int split=lines.Length/2;
        var first=Fetch(lines.Take(split).ToArray(),new TranslationRoute("",route.Source,route.Target),request,slots,attempt);
        var second=Fetch(lines.Skip(split).ToArray(),new TranslationRoute("",route.Source,route.Target),request,slots,attempt);
        var halves=await Task.WhenAll(first,second).ConfigureAwait(false);
        return halves[0].Concat(halves[1]).ToArray();
    }

    public static async Task<string[]> Run(string[] lines,TranslationRoute route,bool query,Request request,CancellationToken token){
        var batches=new List<string[]>();
        var owners=new List<int>();
        var batch=new List<string>();
        int size=0,encoded=0;
        for(int i=0;i<lines.Length;i++){
            token.ThrowIfCancellationRequested();
            foreach(string part in Pieces(lines[i],query)){
                int n=query?Uri.EscapeDataString(part).Length:0;
                if(batch.Count>0&&(size+part.Length>MaxChars || (query&&encoded+n>MaxQueryChars))){
                    batches.Add(batch.ToArray());batch.Clear();size=encoded=0;
                }
                batch.Add(part);owners.Add(i);
                size+=part.Length+1;encoded+=n+3;
            }
        }
        if(batch.Count>0)batches.Add(batch.ToArray());
        if(batches.Count==0)throw new InvalidDataException();
        using(var attempt=CancellationTokenSource.CreateLinkedTokenSource(token))
        using(var slots=new SemaphoreSlim(Parallelism)){
            var tasks=new List<Task<string[]>>();
            foreach(string[] group in batches){
                var copy=tasks.Count==0?route:new TranslationRoute("",route.Source,route.Target);
                bool detect=tasks.Count==0&&route.Source=="auto";
                var task=Fetch(group,copy,request,slots,attempt);
                tasks.Add(task);
                // Only the first batch can change the language direction.
                if(detect)await task.ConfigureAwait(false);
            }
            var replies=await Task.WhenAll(tasks).ConfigureAwait(false);
            string joiner=route.Target=="zh"||route.Target=="ja"?"":" ";
            var output=new string[lines.Length];
            int k=0;
            foreach(string[] reply in replies)foreach(string part in reply){
                int row=owners[k++];
                output[row]=output[row]==null?part:output[row]+joiner+part;
            }
            if(output.Any(String.IsNullOrWhiteSpace))throw new InvalidDataException();
            return output;
        }
    }
}
