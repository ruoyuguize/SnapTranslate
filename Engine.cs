using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using Windows.Globalization;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

static class Engine {
    static readonly Lazy<HttpClient> http = new Lazy<HttpClient>(()=>new HttpClient());
    static readonly Lazy<HttpClient> domestic = new Lazy<HttpClient>(()=>new HttpClient(new HttpClientHandler { UseProxy=false }));
    static readonly SemaphoreSlim ocrSlot=new SemaphoreSlim(1,1);
    public static bool Chinese(string s) {
        return Regex.Matches(s,@"[\u3400-\u9fff]").Count*3 > Regex.Matches(s,"[a-zA-Z]").Count;
    }
    // SoftwareBitmap exposes a writable buffer for the lifetime of its lock.
    // https://learn.microsoft.com/windows/apps/develop/media-authoring-processing/custom-video-effects
    [ComImport,Guid("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMemoryBufferByteAccess { void GetBuffer(out IntPtr data,out uint capacity); }

    static void DrawSelection(Bitmap source,Rectangle region,SoftwareBitmap target){
        using(var locked=target.LockBuffer(BitmapBufferAccessMode.Write))
        using(var reference=locked.CreateReference()){
            var plane=locked.GetPlaneDescription(0);
            IntPtr ptr;uint capacity;
            ((IMemoryBufferByteAccess)reference).GetBuffer(out ptr,out capacity);
            int w=target.PixelWidth,h=target.PixelHeight;
            if(ptr==IntPtr.Zero||plane.StartIndex<0||plane.Stride<w*4||
               plane.StartIndex+(long)plane.Stride*h>capacity)throw new InvalidDataException();
            using(var view=new Bitmap(w,h,plane.Stride,PixelFormat.Format32bppRgb,IntPtr.Add(ptr,plane.StartIndex)))
            using(var g=Graphics.FromImage(view)){
                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(source,new Rectangle(0,0,w,h),region,GraphicsUnit.Pixel);
            }
        }
    }
    public static async Task<string> Read(Bitmap source,string lang,List<Rectangle> areas=null,
        Rectangle? region=null,CancellationToken token=default(CancellationToken)){
        // Rapid resizes must not leave several full-resolution OCR buffers alive.
        await ocrSlot.WaitAsync(token);
        try{
            token.ThrowIfCancellationRequested();
            return await ReadRegion(source,lang,areas,region,token);
        }finally{ocrSlot.Release();}
    }
    // Sample a few lines before paying for six recognizers over an entire page.
    // Skip clipped edge rows when deciding on a script. The full pass, not
    // the sample, supplies both the text and the positions used for overlay.
    static async Task<string> ProbePage(Bitmap source,Rectangle rect,List<Rectangle> areas,CancellationToken token){
        // Windows OCR recognizes both Han and Latin glyphs cheaply. Only
        // trust this shortcut when the text has strong language evidence.
        int w=Math.Min(690,rect.Width),h=Math.Min(220,rect.Height);
        var window=new Rectangle(rect.Left+(rect.Width-w)/6,rect.Top+(rect.Height-h)/2,w,h);
        if(OcrEngine.IsLanguageSupported(new Language("zh-Hans-CN"))){
            var quickAreas=new List<Rectangle>();
            string quick=await ReadRegion(source,"zh",quickAreas,window,token);
            token.ThrowIfCancellationRequested();
            string likely=Languages.WindowsHint(quick);
            if(likely!=null&&OcrEngine.IsLanguageSupported(new Language(likely=="en"?"en-US":"zh-Hans-CN"))){
                if(likely!="zh"||window!=rect)quick=await ReadRegion(source,likely,quickAreas,rect,token);
                token.ThrowIfCancellationRequested();
                if(quickAreas.Count>0 && (likely=="zh"?Chinese(quick):Languages.LooksEnglish(quick))){
                    if(areas!=null){areas.Clear();areas.AddRange(quickAreas);}
                    return quick;
                }
            }
        }
        int width=Math.Min(360,rect.Width),height=Math.Min(86,rect.Height);
        var strip=new Rectangle(rect.Left+(rect.Width-width)/6,rect.Top+(rect.Height-height)/2,width,height);
        var sampleAreas=new List<Rectangle>();
        string raw=await LocalOcr.Read(source,strip,"auto",sampleAreas,token,true);
        token.ThrowIfCancellationRequested();
        var rows=raw.Split(new[]{"\r\n"},StringSplitOptions.RemoveEmptyEntries);
        string sample=String.Join(" ",rows.Where((row,i)=>sampleAreas[i].Top>1&&sampleAreas[i].Bottom<height-1));
        if(sample.Length<12)return "";
        string hint=Languages.PageHint(sample);
        if(hint==null)return "";
        var positions=new List<Rectangle>();
        string text;
        if(hint=="en"||hint=="zh"){
            text=await ReadRegion(source,hint,positions,rect,token);
            if(hint=="zh"?!Chinese(text):!Languages.LooksEnglish(text))return "";
        }else{
            text=await LocalOcr.Read(source,rect,hint,positions,token);
        }
        token.ThrowIfCancellationRequested();
        if(text.Length<sample.Length*.7 || positions.Count==0)return "";
        if(areas!=null){areas.Clear();areas.AddRange(positions);}
        return text;
    }
    static async Task<string> ReadRegion(Bitmap source,string lang,List<Rectangle> areas,
        Rectangle? region,CancellationToken token){
        var rect=region??new Rectangle(Point.Empty,source.Size);
        string code=Languages.Normalize(lang);
        if(LocalOcr.Available && code!="en"&&code!="zh"){
            if(code=="auto"&&rect.Width>=160&&rect.Height>=180&&rect.Width*(long)rect.Height>=75000){
                try{
                    string page=await ProbePage(source,rect,areas,token);
                    if(page.Length>0)return page;
                }catch(Exception){token.ThrowIfCancellationRequested();}
            }
            string result="";
            try{
                result=await LocalOcr.Read(source,rect,code,areas??new List<Rectangle>(),token);
                if(code=="auto"&&result.Length>0){
                    var refine=Languages.Refine(result);
                    if(refine!=null){
                        token.ThrowIfCancellationRequested();
                        var corrected=new List<Rectangle>();
                        string candidate=refine=="zh"||refine=="en"
                            ?await ReadRegion(source,refine,corrected,rect,token)
                            :await LocalOcr.Read(source,rect,refine,corrected,token);
                        if(candidate.Length>0&&(refine!="zh"||Chinese(candidate))&&
                                (refine!="en"||candidate.Length>result.Length*.6&&Languages.LooksEnglish(candidate))){
                            if(areas!=null){areas.Clear();areas.AddRange(corrected);}
                            return candidate;
                        }
                    }
                }
            }catch(Exception){token.ThrowIfCancellationRequested();}
            if(result.Length>0)return result;
        }
        token.ThrowIfCancellationRequested();
        lang=code=="auto"?null:code=="zh"?"zh-Hans-CN":code=="en"?"en-US":code;
        double scale=Math.Min(code=="zh"?1.85:2,Math.Min(3400.0/Math.Max(rect.Width,rect.Height),Math.Sqrt(4800000.0/rect.Width/rect.Height)));
        int w=Math.Max(1,(int)(rect.Width*scale)),h=Math.Max(1,(int)(rect.Height*scale));
        using(var sb=new SoftwareBitmap(BitmapPixelFormat.Bgra8,w,h,BitmapAlphaMode.Ignore)){
            DrawSelection(source,rect,sb);
            var primary=OcrEngine.TryCreateFromLanguage(new Language(lang??"zh-Hans-CN"));
            if(primary==null&&lang==null)
                primary=OcrEngine.TryCreateFromLanguage(new Language("en-US"));
            if(primary==null){
                if(LocalOcr.Available&&(code=="en"||code=="zh"))
                    return await LocalOcr.Read(source,rect,code,areas??new List<Rectangle>(),token);
                throw new InvalidOperationException("缺少 Windows 文字识别组件");
            }
            var s=await Recognize(sb,rect.Size,primary,areas,token);
            token.ThrowIfCancellationRequested();
            if(lang==null&&!Chinese(s)&&!primary.RecognizerLanguage.LanguageTag.StartsWith("en")){
                var secondary=OcrEngine.TryCreateFromLanguage(new Language("en-US"));
                if(secondary==null)return s;
                var english=new List<Rectangle>();
                string en=await Recognize(sb,rect.Size,secondary,english,token);
                if(en.Length>0){
                    if(areas!=null){areas.Clear();areas.AddRange(english);}
                    return en;
                }
            }
            return s;
        }
    }
    static async Task<string> Recognize(SoftwareBitmap sb,Size source,OcrEngine ocr,List<Rectangle> areas,CancellationToken token){
        int w=sb.PixelWidth,h=sb.PixelHeight;
        token.ThrowIfCancellationRequested();
        var op=ocr.RecognizeAsync(sb);
        // Keep the bitmap alive until Windows acknowledges the cancellation.
        bool stopping=false;
        while(op.Status==Windows.Foundation.AsyncStatus.Started){
            if(token.IsCancellationRequested&&!stopping){stopping=true;op.Cancel();}
            await Task.Delay(20);
        }
        token.ThrowIfCancellationRequested();
        var result=op.GetResults();
        var lines=result.Lines.Where(l=>l.Words.Count>0 && !String.IsNullOrWhiteSpace(l.Text)).ToList();
        if(areas!=null){
            areas.Clear();
            double sx=(double)source.Width/w,sy=(double)source.Height/h;
            foreach(var line in lines){
                var words=line.Words.Select(word=>word.BoundingRect);
                areas.Add(Rectangle.FromLTRB((int)(words.Min(r=>r.Left)*sx),(int)(words.Min(r=>r.Top)*sy),
                    (int)Math.Ceiling(words.Max(r=>r.Right)*sx),(int)Math.Ceiling(words.Max(r=>r.Bottom)*sy)));
            }
        }
        string s=String.Join("\r\n",lines.Select(l=>Regex.Replace(l.Text.Trim(),@"[\r\n]+"," ")));
        return Regex.Replace(s,@"(?<=[\u3400-\u9fff，。！？：、“”]) +(?=[\u3400-\u9fff，。！？：、“”])","");
    }

    static readonly string OfflineDir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"offline");
    public static readonly bool HasOffline=new[]{@"python\python.exe","translate.py",
        @"en\translate-en_zh-1_9\model\model.bin",@"zh\translate-zh_en-1_9\model\model.bin"
    }.All(file=>File.Exists(Path.Combine(OfflineDir,file)));
    public static readonly string[] Names={"Google","火山翻译","仅离线"};
    public static readonly string[] MenuNames=HasOffline
        ?new[]{"Google → 火山 → 离线","火山翻译 → 离线","仅离线 · OPUS-MT"}
        :new[]{"Google → 火山","火山翻译"};
    static string PrefFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preferences.txt");
    public static int Choice;
    public static string Source="auto",Target="auto";
    public static bool NeedChoice {get{return Choice==2&&!HasOffline;}}
    public static string SelectedName {get{return NeedChoice?"选择引擎":Names[Choice];}}
    public static bool Inline=true;
    static Engine(){
        System.Net.ServicePointManager.DefaultConnectionLimit=3;
        System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
        try{
            var p=File.ReadAllLines(PrefFile);
            int n=Array.IndexOf(Names,p[0]);
            if(n>=0)Choice=n;
            if(p.Length>1)Inline=p[1]!="off";
            if(p.Length>2)Source=Languages.Normalize(p[2]);
            if(p.Length>3)Target=Languages.Normalize(p[3]);
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(IndexOutOfRangeException){}
    }
    public static void Save(){
        #if !TEST
        try{File.WriteAllLines(PrefFile,new[]{Names[Choice],Inline?"on":"off",Source,Target});}
        catch(IOException){}catch(UnauthorizedAccessException){}
        #endif
    }
    #if TEST
    public static int FailCount;
    #endif
    static string GoogleCode(string code){return code=="zh"?"zh-CN":code;}
    static async Task<string> Online(int id,string s,TranslationRoute route,CancellationToken token){
        var json=new JavaScriptSerializer();
        #if TEST
        if(id<FailCount)throw new HttpRequestException("simulated network failure");
        #endif
        using(var request=new HttpRequestMessage()){
            if(id==0){
                request.RequestUri=new Uri("https://translate.googleapis.com/translate_a/single?client=gtx&dt=t&"+
                    "sl="+GoogleCode(route.Source)+"&tl="+GoogleCode(route.Target)+"&q="+Uri.EscapeDataString(s));
            }else{
                request.Method=HttpMethod.Post;
                request.Headers.ExpectContinue=false;
                request.RequestUri=new Uri("https://translate.volcengine.com/crx/translate/v1/");
                request.Content=new StringContent(json.Serialize(new{source_language=route.Source,target_language=route.Target,text=s}),Encoding.UTF8,"application/json");
                request.Content.Headers.ContentType.CharSet=null;
            }
            using(var response=await (id==0?http:domestic).Value.SendAsync(request,token)){
                response.EnsureSuccessStatusCode();
                string data=Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync());
                if(id==1){
                    var body=json.Deserialize<Dictionary<string,object>>(data);
                    object detected;
                    if(route.Source=="auto"&&body.TryGetValue("detected_language",out detected)){
                        route.Detect(Convert.ToString(detected));
                        if(route.Source!="auto"&&route.Source!=route.Target&&
                            (route.Source!="en"||Unchanged(s,new[]{body["translation"].ToString()})))
                            return await Online(id,s,route,token);
                    }
                    return body["translation"].ToString();
                }
                var root=(object[])json.DeserializeObject(data);
                string target=route.Target;
                if(root.Length>2)route.Detect(root[2] as string);
                if(route.Target!=target)return await Online(id,s,route,token);
                return String.Concat(((object[])root[0]).Cast<object[]>().Select(piece=>piece[0] as string));
            }
        }
    }
    static string[] Local(string[] lines,bool zh,CancellationToken token){
        var json=new JavaScriptSerializer();
        string dir=OfflineDir;
        var info=new ProcessStartInfo(Path.Combine(dir,@"python\python.exe"),"-B translate.py "+(zh?"zh":"en")){
            WorkingDirectory=dir,CreateNoWindow=true,UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
        };
        token.ThrowIfCancellationRequested();
        using(var proc=Process.Start(info))
        using(token.Register(()=>{try{if(!proc.HasExited)proc.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}})){
            var errors=proc.StandardError.ReadToEndAsync();
            var bytes=Encoding.UTF8.GetBytes(json.Serialize(lines));
            proc.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
            proc.StandardInput.Close();
            string answer=proc.StandardOutput.ReadToEnd();
            proc.WaitForExit();
            token.ThrowIfCancellationRequested();
            if(proc.ExitCode!=0){
                if(errors.GetAwaiter().GetResult().Contains("DLL load failed"))throw new DllNotFoundException();
                throw new InvalidDataException();
            }
            var result=json.Deserialize<string[]>(answer);
            if(result==null||result.Length!=lines.Length)throw new InvalidDataException();
            return result;
        }
    }
    public static bool Unchanged(string input,string[] output){
        return String.Equals(Regex.Replace(input,@"\s+",""),Regex.Replace(String.Concat(output),@"\s+",""),StringComparison.OrdinalIgnoreCase);
    }
    public static async Task<string[]> Translate(string s,TranslationRoute route,CancellationToken token,Action<int> report){
        string[] lines=s.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
        int start=Choice;
        if(start!=2&&!NetworkInterface.GetIsNetworkAvailable())start=2;
        for(int i=start;i<2;i++){
            token.ThrowIfCancellationRequested();
            report(i);
            using(var limit=CancellationTokenSource.CreateLinkedTokenSource(token)){
                limit.CancelAfter(6500);
                try{
                    int provider=i;
                    var result=await TextBatches.Run(lines,route,provider==0,
                        (text,pair,ct)=>Online(provider,text,pair,ct),limit.Token);
                    if(!Unchanged(s,result)||route.Source==route.Target)return result;
                    if(i==1&&!route.OfflineAllowed(s))return result;
                    if(i==1&&!HasOffline)return result;
                }catch(Exception){
                    token.ThrowIfCancellationRequested();
                }
            }
        }
        token.ThrowIfCancellationRequested();
        if(HasOffline&&!route.OfflineAllowed(s))throw new OnlineRequiredException();
        if(!HasOffline)throw new InvalidOperationException("未安装离线模型");
        report(2);
        using(var limit=CancellationTokenSource.CreateLinkedTokenSource(token)){
            limit.CancelAfter(60000);
            return await Task.Run(()=>Local(lines,route.Source=="zh",limit.Token),limit.Token);
        }
    }
}
