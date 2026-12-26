using System;
using System.Collections.Generic;
using System.Threading;
using System.Drawing;
using System.IO;
using System.Text;

class LanguageTests {
    static void Main(string[] args){
        if(Array.IndexOf(args,"--targets")>=0){
            Engine.Choice=1;
            foreach(string target in Languages.All.Keys){
                if(target=="zh")continue;
                const string example="欢迎使用截图翻译";
                var pair=new TranslationRoute(example,"auto",target);
                int used=-1;
                try{
                    string[] result=Engine.Translate(example,pair,CancellationToken.None,i=>used=i).GetAwaiter().GetResult();
                    Console.WriteLine("zh -> "+target+" "+result[0]);
                    if(pair.Target!=target||used!=1||Engine.Unchanged(example,result))Environment.ExitCode=1;
                }catch(Exception e){Console.WriteLine(target+" "+e.Message);Environment.ExitCode=1;}
            }
            return;
        }
        bool network=args.Length>0&&args[0]=="--online";
        string[][] samples={
            new[]{"ja","明日は良い天気です。","Yu Gothic UI"},
            new[]{"ko","안녕하세요 만나서 반갑습니다","Malgun Gothic"},
            new[]{"ru","Привет, как дела?","Arial"},
            new[]{"fr","Bonjour, comment allez-vous ?","Arial"},
            new[]{"de","Guten Morgen, wie geht es Ihnen?","Arial"},
            new[]{"es","Buenos días, ¿cómo estás?","Arial"},
            new[]{"zh","欢迎使用截图翻译","Microsoft YaHei UI"},
            new[]{"en","Please close the window before you leave.","Arial"},
            new[]{"pt","Olá, como você está?","Arial"},
            new[]{"it","Buongiorno, come stai?","Arial"},
            new[]{"th","สวัสดีชาวโลก","Tahoma"},
            new[]{"vi","Xin chào, bạn có khỏe không?","Arial"},
            new[]{"nl","Goedemorgen, hoe gaat het?","Arial"},
            new[]{"pl","Dzień dobry, jak się masz?","Arial"},
            new[]{"tr","Merhaba, nasılsınız?","Arial"},
            new[]{"id","Selamat pagi, apa kabar?","Arial"}
        };
        var failures=0;
        Engine.Choice=network?(Array.IndexOf(args,"--default")>=0?0:1):2;
        foreach(var sample in samples){
            if(network&&args.Length>1&&Array.IndexOf(args,sample[0])<0)continue;
            try{
                using(var canvas=new Bitmap(760,74))
                using(var g=Graphics.FromImage(canvas))
                using(var font=new Font(sample[2],24,GraphicsUnit.Pixel)){
                    g.Clear(Color.White);g.DrawString(sample[1],font,Brushes.Black,12,17);
                    var areas=new List<Rectangle>();
                    var read=Engine.Read(canvas,Array.IndexOf(args,"--fixed")>=0?sample[0]:"auto",areas).GetAwaiter().GetResult();
                    var pair=new TranslationRoute(read,Array.IndexOf(args,"--fixed")>=0?sample[0]:"auto","auto");
                    if(!network&&sample[0]!="en"&&sample[0]!="zh"&&pair.OfflineAllowed(read)){
                        Console.WriteLine("Unexpected offline route "+sample[0]);failures++;
                    }
                    string output="";
                    int engine=-1;
                    if(network||sample[0]=="en"||sample[0]=="zh"){
                        var result=Engine.Translate(read,pair,CancellationToken.None,i=>engine=i).GetAwaiter().GetResult();
                        output=String.Join(" ",result);
                        if(Engine.Unchanged(read,result)||pair.Source!=sample[0]||(network&&engine>1))failures++;
                        using(var image=TranslatedImage.Render(canvas,new Rectangle(Point.Empty,canvas.Size),areas,result,pair.Target)){
                            if(sample[0]=="ja")image.Save("packaging/japanese.png",System.Drawing.Imaging.ImageFormat.Png);
                        }
                    }
                    if(read.Length==0||areas.Count!=1||pair.Target!=(sample[0]=="zh"?"en":"zh"))failures++;
                    Console.WriteLine(sample[0]+" "+read+" ["+pair.Source+"->"+pair.Target+" via "+engine+"] "+output);
                }
            }catch(Exception ex){Console.WriteLine(sample[0]+" "+ex);failures++;}
        }
        foreach(string c in Languages.All.Keys){
            if(c=="zh"||c=="en")continue;
            var pair=new TranslationRoute("Text",c,"zh");
            if(pair.OfflineAllowed("Text"))throw new Exception("Foreign text allowed offline");
            if(new TranslationRoute("Hello","auto",c).OfflineAllowed("Hello"))throw new Exception("Foreign target allowed offline");
        }
        Engine.Choice=2;
        const string japanese="こんにちは";
        try{
            Engine.Translate(japanese,new TranslationRoute(japanese,"auto","auto"),CancellationToken.None,
                i=>{throw new Exception("Unexpected translation request");}).GetAwaiter().GetResult();
            failures++;
        }catch(OnlineRequiredException){}
        Console.WriteLine("Failures: "+failures);
        Environment.ExitCode=failures==0?0:1;
    }
}
