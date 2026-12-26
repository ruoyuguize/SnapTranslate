using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

static class LocalOcr {
    static readonly string worker=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"ocr\ReadScreen.exe");
    public static bool Available {get{return File.Exists(worker);}}
    static string Model(string code){
        switch(code){
            case "auto":return "Latin+jpn+kor+rus+chi_sim+tha";
            case "ja":return "jpn+Latin";
            case "ko":return "kor+Latin";
            case "zh":return "chi_sim+Latin";
            case "ru":return "rus+Latin";
            case "th":return "tha+Latin";
            case "vi":return "vie";
            default:return "Latin";
        }
    }
    // Snapshot a scaled grayscale crop on the UI thread before any awaits.
    // The recognition process only receives pixels through its private pipe.
    public static async Task<string> Read(Bitmap screen,Rectangle box,string code,List<Rectangle> areas,CancellationToken token,bool sample=false){
        double zoom=Math.Min(sample?1.8:2.4,Math.Min(3200d/Math.Max(box.Width,box.Height),Math.Sqrt(2800000d/box.Width/box.Height)));
        int w=Math.Max(1,(int)Math.Round(box.Width*zoom)),h=Math.Max(1,(int)Math.Round(box.Height*zoom));
        const int pad=10;
        int pw=w+pad*2,ph=h+pad*2;
        byte[] gray=new byte[pw*ph];
        using(var bmp=new Bitmap(w,h,PixelFormat.Format24bppRgb)){
            using(var g=Graphics.FromImage(bmp)){
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.DrawImage(screen,new Rectangle(0,0,w,h),box,GraphicsUnit.Pixel);
            }
            var bits=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,bmp.PixelFormat);
            try{
                byte[] row=new byte[bits.Stride];
                int dark=0;
                for(int y=0;y<h;y++){
                    Marshal.Copy(IntPtr.Add(bits.Scan0,y*bits.Stride),row,0,row.Length);
                    for(int x=0,k=(y+pad)*pw+pad;x<w;x++,k++){
                        int p=x*3;
                        gray[k]=(byte)((row[p]*29+row[p+1]*150+row[p+2]*77)>>8);
                        if(gray[k]<110)dark++;
                    }
                }
                bool invert=dark>w*h*.65;
                for(int y=0;y<ph;y++)for(int x=0,i=y*pw;x<pw;x++,i++){
                    if(x<pad||x>=w+pad||y<pad||y>=h+pad)gray[i]=255;
                    else if(invert)gray[i]=(byte)(255-gray[i]);
                }
            }finally{bmp.UnlockBits(bits);}
        }
        string tsv;
        using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token)){
            timeout.CancelAfter(sample?1800:12000);
            tsv=await Task.Run(()=>Recognize(gray,pw,ph,Model(code),timeout.Token),timeout.Token);
        }
        token.ThrowIfCancellationRequested();
        var lines=new List<string>();
        var groups=tsv.Split('\n').Select(row=>row.TrimEnd('\r').Split('\t'))
            .Where(a=>a.Length==12&&a[0]=="5"&&!String.IsNullOrWhiteSpace(a[11]))
            .GroupBy(a=>String.Join(":",a.Take(5)));
        areas.Clear();
        foreach(var group in groups){
            var text=new StringBuilder();
            Rectangle line=Rectangle.Empty,previous=Rectangle.Empty;
            foreach(var word in group){
                var r=new Rectangle(int.Parse(word[6])-pad,int.Parse(word[7])-pad,int.Parse(word[8]),int.Parse(word[9]));
                string piece=word[11].Trim();
                if(text.Length>0){
                    var adjacent=text[text.Length-1].ToString()+piece[0];
                    bool compact=Regex.IsMatch(adjacent,@"^[\u3040-\u30ff\u3400-\u9fff\u3000-\u303f\uff00-\uffef]{2}$")
                        ||Regex.IsMatch(adjacent,@"^[\u0e00-\u0e7f]{2}$")
                        ||(Regex.IsMatch(adjacent,@"^[\uac00-\ud7af]{2}$")&&r.Left-previous.Right<Math.Max(previous.Height,r.Height)*.32);
                    if(!compact)text.Append(' ');
                }
                text.Append(piece);
                previous=r;line=line.IsEmpty?r:Rectangle.Union(line,r);
            }
            double sx=(double)box.Width/w,sy=(double)box.Height/h;
            var bounds=Rectangle.FromLTRB((int)(line.Left*sx),(int)(line.Top*sy),(int)Math.Ceiling(line.Right*sx),(int)Math.Ceiling(line.Bottom*sy));
            bounds.Intersect(new Rectangle(Point.Empty,box.Size));
            if(bounds.Width<2||bounds.Height<2)continue;
            lines.Add(text.ToString());areas.Add(bounds);
        }
        return String.Join("\r\n",lines);
    }
    static string Recognize(byte[] gray,int w,int h,string language,CancellationToken token){
        token.ThrowIfCancellationRequested();
        var info=new ProcessStartInfo(worker,language){
            WorkingDirectory=Path.GetDirectoryName(worker),UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8
        };
        using(var proc=Process.Start(info))
        using(token.Register(()=>{try{if(!proc.HasExited)proc.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}})){
            proc.BeginErrorReadLine();
            using(var output=new BinaryWriter(proc.StandardInput.BaseStream)){
                output.Write(w);output.Write(h);output.Write(gray);
            }
            string tsv=proc.StandardOutput.ReadToEnd();
            proc.WaitForExit();token.ThrowIfCancellationRequested();
            if(proc.ExitCode!=0)throw new InvalidDataException("OCR "+proc.ExitCode);
            return tsv;
        }
    }
}
