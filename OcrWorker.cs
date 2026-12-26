using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Imaging;
using System.Text;

// A short-lived OCR process keeps recognition models out of the tray application's heap.
static class OcrWorker {
    const string Library="tesseract50.dll";
    const CallingConvention C=CallingConvention.Cdecl;
    [DllImport(Library,CallingConvention=C)] static extern IntPtr TessBaseAPICreate();
    [DllImport(Library,CallingConvention=C)] static extern int TessBaseAPIInit3(IntPtr api,string path,string languages);
    [DllImport(Library,CallingConvention=C)] static extern void TessBaseAPISetPageSegMode(IntPtr api,int mode);
    [DllImport(Library,CallingConvention=C)] static extern void TessBaseAPISetImage(IntPtr api,IntPtr pixels,int width,int height,int channels,int stride);
    [DllImport(Library,CallingConvention=C)] static extern void TessBaseAPISetSourceResolution(IntPtr api,int dpi);
    [DllImport(Library,CallingConvention=C)] static extern IntPtr TessBaseAPIGetTsvText(IntPtr api,int page);
    [DllImport(Library,CallingConvention=C)] static extern void TessDeleteText(IntPtr text);
    [DllImport(Library,CallingConvention=C)] static extern void TessBaseAPIDelete(IntPtr api);
    [DllImport("msvcrt.dll",CallingConvention=C)] static extern UIntPtr strlen(IntPtr text);

    static int Main(string[] args){
        if(args.Length!=1||!System.Text.RegularExpressions.Regex.IsMatch(args[0],@"^(Latin|jpn|kor|rus|tha|vie|chi_sim)(\+(Latin|jpn|kor|rus|tha|vie|chi_sim))*$"))return 2;
        try{
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            var api=TessBaseAPICreate();
            if(api==IntPtr.Zero)return 3;
            try{
                if(TessBaseAPIInit3(api,"data",args[0])!=0)return 4;
                using(var input=new BinaryReader(Console.OpenStandardInput())){
                    int w=input.ReadInt32(),h=input.ReadInt32();
                    if(w<1||h<1||w>4000||h>4000)return 5;
                    var pixels=input.ReadBytes(w*h);
                    if(pixels.Length!=w*h)return 6;
                    var handle=GCHandle.Alloc(pixels,GCHandleType.Pinned);
                    try{
                        TessBaseAPISetPageSegMode(api,6);
                        TessBaseAPISetImage(api,handle.AddrOfPinnedObject(),w,h,1,w);
                        TessBaseAPISetSourceResolution(api,200);
                        var result=TessBaseAPIGetTsvText(api,0);
                        if(result==IntPtr.Zero)return 7;
                        try{
                            var bytes=new byte[checked((int)strlen(result).ToUInt64())];
                            Marshal.Copy(result,bytes,0,bytes.Length);
                            using(var output=Console.OpenStandardOutput())output.Write(bytes,0,bytes.Length);
                        }finally{TessDeleteText(result);}
                    }finally{handle.Free();}
                }
            }finally{TessBaseAPIDelete(api);}
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e.Message);return 8;}
    }
}
