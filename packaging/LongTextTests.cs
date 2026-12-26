using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

class LongTextTests {
    static readonly string[] English={
        "Please close the window before you leave the office.",
        "The weather was warm and sunny on the way to the station.",
        "You can save your document and open it later on another computer.",
        "A quick look at the results will help us decide what to do next.",
        "Our team has finished the first draft of the monthly report.",
        "Remember to check your settings if the screen looks too dark."
    };
    static readonly string[] Chinese={
        "离开办公室之前请关好门窗，并确认已经保存所有文件。",
        "今天阳光很好，我们准备沿着河边步行去附近的车站。",
        "可以先保存这份文档，稍后再到另一台电脑上打开。",
        "快速查看实验结果可以帮助我们决定下一步的工作。",
        "团队已经完成了本月报告的初稿，正在检查最后的数据。",
        "如果屏幕看起来太暗，请先检查显示器的亮度设置。"
    };
    static async System.Threading.Tasks.Task CheckBatches(){
        int active=0,peak=0,calls=0;
        var sync=new object();
        var rows=Enumerable.Range(0,160).Select(i=>i.ToString("D3")+" "+English[i%English.Length]).ToArray();
        var route=new TranslationRoute("","auto","auto");
        var translated=await TextBatches.Run(rows,route,true,async(text,pair,ct)=>{
            lock(sync){
                calls++;
                if(++active>peak)peak=active;
                if(calls>1&&pair.Source!="en")throw new Exception("Direction changed");
            }
            if(Uri.EscapeDataString(text).Length>6400||text.Length>1600)throw new Exception("Query too long");
            pair.Detect("en");
            await System.Threading.Tasks.Task.Delay(text.StartsWith("02")?50:10,ct);
            lock(sync)active--;
            return String.Join("\n",text.Split('\n').Select(s=>"译"+s.Substring(0,3)));
        },CancellationToken.None);
        if(peak<2||peak>3||!translated.SequenceEqual(rows.Select(s=>"译"+s.Substring(0,3))))throw new Exception("Concurrency or ordering");
        Console.WriteLine("PASS {0} ordered rows, {1} requests, peak concurrency {2}",rows.Length,calls,peak);
        var merged=await TextBatches.Run(rows.Take(7).ToArray(),route,false,(s,r,c)=>
            System.Threading.Tasks.Task.FromResult(s.Contains("\n")?"merged":"译"+s),CancellationToken.None);
        if(!merged.SequenceEqual(rows.Take(7).Select(s=>"译"+s)))throw new Exception("Line repair");
        calls=0;
        var spaced=await TextBatches.Run(rows.Take(24).ToArray(),route,false,(s,r,c)=>{
            Interlocked.Increment(ref calls);
            return System.Threading.Tasks.Task.FromResult(s.Replace("\n","\r\n  \r\n"));
        },CancellationToken.None);
        if(calls!=1||!spaced.SequenceEqual(rows.Take(24)))throw new Exception("Extra blank rows triggered retries");
        using(var parent=new CancellationTokenSource()){
            calls=0;
            var blocks=Enumerable.Repeat(new string('a',860),16).ToArray();
            try{
                await TextBatches.Run(blocks,route,false,async(s,r,c)=>{
                    if(Interlocked.Increment(ref calls)==1)throw new System.Net.Http.HttpRequestException("rate limit");
                    await System.Threading.Tasks.Task.Delay(50,c);
                    return s;
                },parent.Token);
                throw new Exception("Provider failure ignored");
            }catch(System.Net.Http.HttpRequestException){
                if(calls!=1||parent.IsCancellationRequested)throw new Exception("Failure affected next provider or continued uploading");
            }
        }
        const string de="Was befindet sich in der Datei? Was ist in diesem Abschnitt zu sehen? Was ist in der nächsten Datei gespeichert? Der Computer steht im Büro.";
        if(Languages.WindowsHint(de)=="en"||Languages.PageHint(de)!="Latin")throw new Exception("German page treated as English");
        Console.WriteLine("PASS blank rows, provider failure, Latin accents");
        var longLine=new string('中',710)+"\U0001F63A"+new string('文',3000);
        var folded=await TextBatches.Run(new[]{longLine},route,true,(s,r,c)=>{
            if(Uri.EscapeDataString(s).Length>6400||Char.IsHighSurrogate(s.Last()))throw new Exception("Invalid long chunk");
            return System.Threading.Tasks.Task.FromResult(s);
        },CancellationToken.None);
        if(folded.Length!=1||folded[0]!=longLine)throw new Exception("Long row split");
        using(var cancel=new CancellationTokenSource()){
            calls=0;
            try{
                await TextBatches.Run(rows,route,false,async(s,r,ct)=>{
                    if(Interlocked.Increment(ref calls)==2)cancel.Cancel();
                    await System.Threading.Tasks.Task.Delay(500,ct);
                    return s;
                },cancel.Token);
                throw new Exception("Cancellation ignored");
            }catch(OperationCanceledException){if(calls>3)throw new Exception("Started work after cancellation");}
        }
        Console.WriteLine("PASS merged rows, long Unicode line, cancellation");
    }
    static void CheckNumbering(){
        Engine.Choice=2;
        const string text="10. Please close the window.\r\n11. Please close the window.\r\n(12) Please close the window.";
        var result=Engine.Translate(text,new TranslationRoute(text,"en","zh"),CancellationToken.None,
            i=>{if(i!=2)throw new Exception("Expected offline engine");}).GetAwaiter().GetResult();
        if(result.Length!=3||!result[0].StartsWith("10. ")||!result[1].StartsWith("11. ")||!result[2].StartsWith("(12) ")||
            result[0].Substring(4)!=result[1].Substring(4)||result[0].Substring(4)!=result[2].Substring(5)||Engine.Unchanged(text,result))
            throw new Exception("Offline numbering");
        Console.WriteLine("PASS offline list numbering and repeated bodies");
    }
    static void ForeignPages(){
        string[][] cases={
            new[]{"ja","明日は良い天気です。新しい図書館で本を読みます。","Yu Gothic UI"},
            new[]{"ko","안녕하세요 만나서 반갑습니다 오늘은 좋은 날입니다","Malgun Gothic"},
            new[]{"ru","Привет, как дела? Сегодня хорошая погода.","Arial"},
            new[]{"th","สวัสดีชาวโลก วันนี้อากาศดีมาก","Tahoma"},
            new[]{"fr","Bonjour, comment allez-vous aujourd’hui ?","Arial"}
        };
        foreach(var row in cases){
            using(var bmp=new Bitmap(620,338))
            using(var g=Graphics.FromImage(bmp))
            using(var f=new Font(row[2],20,GraphicsUnit.Pixel)){
                g.Clear(Color.White);
                for(int i=0;i<10;i++)g.DrawString(row[1],f,Brushes.Black,10,5+i*33);
                var coords=new List<Rectangle>();
                var sw=Stopwatch.StartNew();
                var s=Engine.Read(bmp,"auto",coords).GetAwaiter().GetResult();
                var tag=Languages.Script(s);
                Console.WriteLine("{0} {1} rows {2} ms -> {3}: {4}",row[0],coords.Count,sw.ElapsedMilliseconds,tag,s.Split('\n')[0].Trim());
                if(tag!=(row[0]=="fr"?"auto":row[0])||coords.Count!=10)Environment.ExitCode=1;
            }
        }
    }
    static void Main(string[] args){
        if(Array.IndexOf(args,"--numbering")>=0){CheckNumbering();return;}
        if(Array.IndexOf(args,"--foreign")>=0){ForeignPages();return;}
        if(args.Length==0){CheckBatches().GetAwaiter().GetResult();return;}
        int count=args.Length>1?int.Parse(args[1]):24;
        Engine.Choice=2;
        bool combined=Array.IndexOf(args,"--combined")>=0;
        foreach(string lang in args[0].Split(','))
        foreach(int chosen in combined?new[]{0,1,2}:new[]{2}){
            Engine.Choice=chosen;
            var values=lang=="zh"?Chinese:English;
            string[] text=Enumerable.Range(0,count).Select(i=>(i+10)+". "+values[i%values.Length]).ToArray();
            if(Array.IndexOf(args,"--online")>=0){
                var s=String.Join("\r\n",text);
                foreach(var provider in new[]{0,1}){
                    Engine.Choice=provider;
                    var clock=Stopwatch.StartNew();
                    int used=-1;
                    var r=new TranslationRoute(s,"auto","auto");
                    var result=Engine.Translate(s,r,CancellationToken.None,id=>{
                        used=id;Console.WriteLine("Engine {0} starts at {1} ms",id,clock.ElapsedMilliseconds);
                    }).GetAwaiter().GetResult();
                    Console.WriteLine("{0} request {1} actual {2} {3} ms {4} chars {5}/{6} lines, first: {7}, last: {8}",
                        lang,provider,used,clock.ElapsedMilliseconds,s.Length,result.Length,count,result[0],result[result.Length-1]);
                    if(result.Length!=count||result.Any(String.IsNullOrWhiteSpace)||used!=provider||Engine.Unchanged(s,result))Environment.ExitCode=1;
                }
                continue;
            }
            bool invert=Array.IndexOf(args,"--dark")>=0;
            using(var bmp=new Bitmap(810,count*29+20))
            using(var g=Graphics.FromImage(bmp))
            using(var font=new Font(lang=="zh"?"Microsoft YaHei UI":"Arial",19,GraphicsUnit.Pixel)){
                g.Clear(invert?Color.Black:Color.White);
                for(int i=0;i<count;i++)g.DrawString(text[i],font,invert?Brushes.White:Brushes.Black,10,8+i*29);
                var areas=new List<Rectangle>();
                var sw=Stopwatch.StartNew();
                string code=args.Length>2&&!args[2].StartsWith("--")?args[2]:"auto";
                string input=Engine.Read(bmp,code=="manual"?lang:code,areas).GetAwaiter().GetResult();
                long ocr=sw.ElapsedMilliseconds;
                var route=new TranslationRoute(input,code=="manual"?lang:code,"auto");
                Console.WriteLine("{0} {1} {2}x{3} OCR {4} ms, {5}/{6} lines, {7} chars, first: {8}",lang,code,bmp.Width,bmp.Height,ocr,areas.Count,count,input.Length,input.Split('\n')[0].Trim());
                bool boxes=areas.Select((r,i)=>r.Top>=i*29&&r.Bottom<=(i+1)*29+12).All(ok=>ok);
                if(areas.Count!=count || !boxes || (chosen==2&&(!route.OfflineAllowed(input)||route.Source!=lang))){
                    Environment.ExitCode=1;
                    Console.WriteLine("Unexpected direction/line count. Source={0}",route.Source);
                    continue;
                }
                if(Array.IndexOf(args,"--ocr")>=0)continue;
                var start=sw.ElapsedMilliseconds;
                int used=-1;
                var output=Engine.Translate(input,route,CancellationToken.None,i=>{
                    if(chosen==2&&i!=2)throw new Exception("Unexpected online request");
                    used=i;
                }).GetAwaiter().GetResult();
                if(used!=chosen||route.Source!=lang)Environment.ExitCode=1;
                Console.WriteLine("Chosen: {0}, used: {1}",Engine.Names[chosen],Engine.Names[used]);
                var finished=sw.ElapsedMilliseconds;
                if(output.Length!=count||output.Any(String.IsNullOrWhiteSpace)||Engine.Unchanged(input,output))throw new Exception("Translation missing");
                using(var layer=TranslatedImage.Render(bmp,new Rectangle(Point.Empty,bmp.Size),areas,output,route.Target)){
                    Console.WriteLine("{0} translate {1} ms, render {2} ms, total {3} ms, {4} lines. First: {5} Last: {6}",lang,finished-start,sw.ElapsedMilliseconds-finished,sw.ElapsedMilliseconds,output.Length,output[0],output[output.Length-1]);
                }
            }
        }
    }
}
