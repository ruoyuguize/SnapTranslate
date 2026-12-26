using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

static class Languages {
    public static readonly Dictionary<string,string> All=new Dictionary<string,string>{
        {"zh","中文"},{"en","英语"},{"ja","日语"},{"ko","韩语"},{"ru","俄语"},
        {"fr","法语"},{"de","德语"},{"es","西班牙语"},{"pt","葡萄牙语"},{"it","意大利语"},
        {"vi","越南语"},{"th","泰语"},{"id","印尼语"},{"nl","荷兰语"},{"pl","波兰语"},{"tr","土耳其语"}
    };
    public static string Name(string code){
        return code!=null&&All.ContainsKey(code)?All[code]:"自动";
    }
    public static string Normalize(string raw){
        if(String.IsNullOrWhiteSpace(raw))return "auto";
        var tag=raw.Trim().ToLowerInvariant().Split('-','_')[0];
        if(tag=="in")tag="id";
        return All.ContainsKey(tag)?tag:"auto";
    }
    public static string Script(string text){
        if(Regex.IsMatch(text,@"[\u3041-\u3096\u30a1-\u30fa]"))return "ja";
        if(Regex.IsMatch(text,@"[\uac00-\ud7af\u1100-\u11ff]"))return "ko";
        if(Regex.IsMatch(text,@"[\u0e01-\u0e5b]"))return "th";
        if(Regex.IsMatch(text,@"[\u0400-\u04ff]"))return "ru";
        if(Engine.Chinese(text))return "zh";
        return "auto";
    }
    static readonly Regex englishWords=new Regex(
        @"\b(the|and|or|from|of|your|to|which|when|with|for|this|you|are|will|is|that|can|in|have|on|before|it|please|how|what|there|would|we|was|not|as|about|has|they|were|should|some|their)\b",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // Avoid treating Japanese with only a few kanji as simplified Chinese,
    // or another Latin alphabet as English on the strength of a single word.
    public static string WindowsHint(string text){
        int han=Regex.Matches(text,@"[\u3400-\u9fff]").Count;
        int latin=Regex.Matches(text,"[a-zA-Z]").Count;
        if(han>=24&&han>latin&&Script(text)=="zh"&&
           Regex.Matches(text,@"[这们说请为个时会过还应开关对实让发与没将从进边长给问经现并样动认设读试两变选资点间学]").Count>=4)return "zh";
        if(latin>=55&&latin>han*8&&!Regex.IsMatch(text,@"[\u00c0-\u024f\u1e00-\u1eff]")&&
           englishWords.Matches(text).Count>=5)return "en";
        return null;
    }
    public static string PageHint(string sample){
        int latin=Regex.Matches(sample,"[a-zA-Z]").Count;
        int han=Regex.Matches(sample,@"[\u3400-\u9fff]").Count;
        int kana=Regex.Matches(sample,@"[\u3041-\u3096\u30a1-\u30fa]").Count;
        int hangul=Regex.Matches(sample,@"[\uac00-\ud7af]").Count;
        int thai=Regex.Matches(sample,@"[\u0e01-\u0e5b]").Count;
        int russian=Regex.Matches(sample,@"[\u0400-\u04ff]").Count;
        if(kana>=3&&kana+han>latin)return "ja";
        if(hangul>=6&&hangul>latin+han)return "ko";
        if(thai>=8&&thai>latin+han)return "th";
        if(russian>=8&&russian>latin+han)return "ru";
        if(han>=8&&kana==0&&han*2>latin)return "zh";
        if(latin<22||latin<2*(han+thai+kana+hangul+russian))return null;
        string refined=Refine(sample);
        if(refined=="vi"||refined=="Latin")return refined;
        if(englishWords.Matches(sample).Count>=2)return "en";
        return "Latin";
    }
    // Restrict a second OCR pass to the dominant script when similar glyphs
    // (e.g. Latin / Cyrillic) confused the multilingual recognizer.
    public static string Refine(string s){
        var script=Script(s);
        if(script=="zh")return "zh";
        if(script=="ko"||script=="ja")return null;
        if(Regex.IsMatch(s,@"[\u1ea0-\u1ef9ƠơƯư]|\b(không|chào|tôi|chúng|nhưng|trong|của|đang|đây|ngày|người)\b",RegexOptions.IgnoreCase))return "vi";
        int ru=Regex.Matches(s,@"[\u0400-\u04ff]").Count;
        int th=Regex.Matches(s,@"[\u0e01-\u0e5b]").Count;
        int latin=Regex.Matches(s,@"[a-zA-Z\u00c0-\u024f\u1e00-\u1eff]").Count;
        if(ru+th>0){
            if(latin>ru+th||Regex.IsMatch(s,@"^\W*[a-zA-Z]*[\u00c0-\u024f\u1e00-\u1eff]"))return "Latin";
            if(ru*th>0)return ru>th?"ru":"th";
        }else if(Regex.IsMatch(s,@"[\u00c0-\u024f\u1e00-\u1eff]"))return "Latin";
        else if(LooksEnglish(s))return "en";
        return null;
    }
    // Small Latin-script profiles are only needed when an online detector
    // isn't available. Prefer an explicit language for ambiguous short text.
    static readonly Lazy<Dictionary<string,Dictionary<string,int>>> profiles=
        new Lazy<Dictionary<string,Dictionary<string,int>>>(LoadProfiles);
    static Dictionary<string,Dictionary<string,int>> LoadProfiles(){
        var result=new Dictionary<string,Dictionary<string,int>>();
        try{
            foreach(string line in File.ReadLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"ocr\latin.tsv"))){
                var parts=line.Split('\t');
                if(parts.Length!=2)continue;
                var trigrams=new Dictionary<string,int>();
                var grams=parts[1].Split('|');
                for(int i=0;i<grams.Length;i++)trigrams[grams[i]]=400-i;
                result[parts[0]]=trigrams;
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return result;
    }
    public static bool LooksEnglish(string s){
        if(Regex.IsMatch(s,@"[^\u0000-\u007f\p{P}\p{S}\s]"))return false;
        string text=" "+Regex.Replace(s.ToLowerInvariant(),"[^a-z]+"," ").Trim()+" ";
        if(Regex.IsMatch(text,@"\b(the|and|are|this|that|with|from|your|you|have|can|please|hello|world|good|welcome|thanks|thank|how|what|when|where|why|open|close|save|control|computer|file|window|click|cancel|copy|paste|download|exit|settings|error|retry|name|new|home|next|english|translate|translation|text|test|start|screen|screenshot|image|time|help|yes|ok)\b"))return true;
        int english=0,other=0;
        foreach(var profile in profiles.Value){
            int score=0,weight;
            for(int i=0;i+2<Math.Min(text.Length,400);i++)
                if(profile.Value.TryGetValue(text.Substring(i,3),out weight))score+=weight;
            if(profile.Key=="en")english=score;else other=Math.Max(other,score);
        }
        return english>=400&&english>other;
    }
    public static void AddItems(ToolStripItemCollection items,bool source,Action after){
        Add(items,source,"auto",source?"自动识别":"智能互译（外语 → 中文，中文 → 英语）",after);
        items.Add(new ToolStripSeparator());
        foreach(var p in All)Add(items,source,p.Key,p.Value,after);
    }
    static void Add(ToolStripItemCollection items,bool source,string code,string label,Action after){
        var item=new ToolStripMenuItem(label){Tag=code,Checked=(source?Engine.Source:Engine.Target)==code};
        item.Click+=(s,e)=>{
            if(source)Engine.Source=code;else Engine.Target=code;
            Engine.Save();
            if(after!=null)after();
        };
        items.Add(item);
    }
    public static ToolStripMenuItem TrayMenu(bool source){
        var parent=new ToolStripMenuItem(source?"原文语言":"译文语言");
        AddItems(parent.DropDownItems,source,null);
        parent.DropDownOpening+=(s,e)=>{
            foreach(ToolStripItem item in parent.DropDownItems)
                if(item is ToolStripMenuItem)((ToolStripMenuItem)item).Checked=(string)item.Tag==(source?Engine.Source:Engine.Target);
        };
        return parent;
    }
}

sealed class TranslationRoute {
    public string Source,Target;
    public readonly bool AutoTarget;
    public TranslationRoute(string text,string source,string target){
        Source=source=="auto"?Languages.Script(text):source;
        AutoTarget=target=="auto";
        Target=AutoTarget?(Source=="zh"?"en":"zh"):target;
    }
    public void Detect(string tag){
        if(Source!="auto")return;
        Source=Languages.Normalize(tag);
        if(AutoTarget)Target=Source=="zh"?"en":"zh";
    }
    public bool OfflineAllowed(string s){
        if(Source=="auto"&&Languages.LooksEnglish(s))Source="en";
        return (Source=="zh"&&Target=="en")||(Source=="en"&&Target=="zh");
    }
}
sealed class OnlineRequiredException:Exception {}
