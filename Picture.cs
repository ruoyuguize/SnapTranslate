using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// This bitmap is independent of the overlay window and all of its controls.
static class TranslatedImage {
    // Prefer the target language's glyph variants, including for Han-only Japanese.
    // Font availability depends on the Windows language packs installed.
    static FontFamily SelectFamily(string target){
        string[] candidates;
        switch(target){
            case "ja": candidates=new[]{"Yu Gothic UI","Meiryo UI","MS UI Gothic","Microsoft YaHei UI"};break;
            case "ko": candidates=new[]{"Malgun Gothic","Gulim"};break;
            case "th": candidates=new[]{"Leelawadee UI","Tahoma"};break;
            case "zh": case null: candidates=new[]{"Microsoft YaHei UI","Microsoft YaHei","SimSun"};break;
            default: candidates=new[]{"Segoe UI","Arial"};break;
        }
        foreach(string name in candidates){
            try{
                var family=new FontFamily(name);
                if(family.IsStyleAvailable(FontStyle.Regular))return family;
                family.Dispose();
            }catch(ArgumentException){ /* Font not installed. */ }
        }
        return FontFamily.GenericSansSerif;
    }

    static void DrawLine(Graphics g,Brush ink,Rectangle r,string text,FontFamily family,StringFormat format){
        using(var path=new GraphicsPath()){
            path.AddString(text,family,(int)FontStyle.Regular,40f,PointF.Empty,format);
            var b=path.GetBounds();
            if(b.Width<=0||b.Height<=0)throw new InvalidDataException();
            // Fit glyph bounds, including accents and Thai marks. Long translations
            // can be slightly condensed without clipping or occupying another row.
            float sy=Math.Min(r.Height*.90f/b.Height,r.Height*1.6f/40f);
            float sx=Math.Min(r.Width/b.Width,sy);
            sy=Math.Min(sy,sx*1.18f);
            float x=r.Left-b.Left*sx, y=r.Top+(r.Height-b.Height*sy)*.5f-b.Top*sy;
            using(var matrix=new Matrix(sx,0,0,sy,x,y))path.Transform(matrix);
            g.SetClip(r);
            g.FillPath(ink,path);
            g.ResetClip();
        }
    }
    public static Bitmap Render(Bitmap screen,Rectangle selection,IList<Rectangle> areas,string[] text,string target=null){
        if(areas.Count==0 || areas.Count!=text.Length)throw new InvalidDataException();
        var image=new Bitmap(selection.Width,selection.Height,PixelFormat.Format24bppRgb);
        try{
            using(var g=Graphics.FromImage(image))
            using(var family=SelectFamily(target))
            using(var format=StringFormat.GenericTypographic){
                // Keep GDI+ font linking enabled for mixed scripts in one line.
                format.FormatFlags=(format.FormatFlags|StringFormatFlags.NoWrap)&~StringFormatFlags.NoFontFallback;
                var canvas=new Rectangle(Point.Empty,image.Size);
                g.DrawImage(screen,canvas,selection,GraphicsUnit.Pixel);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                var bounds=new Rectangle[areas.Count];
                var colors=new Color[areas.Count];
                // Clear all source lines before drawing any ink. Adjacent OCR boxes
                // sometimes overlap by a pixel or two.
                for(int i=0;i<areas.Count;i++){
                    var r=Rectangle.Intersect(areas[i],canvas);
                    if(r.Width<2 || r.Height<2 || String.IsNullOrWhiteSpace(text[i]))
                        throw new InvalidDataException();
                    bounds[i]=r;
                    r.Inflate(2,1);
                    r.Intersect(canvas);
                    Color bg=BackgroundAt(screen,selection,r);
                    colors[i]=(bg.R*299+bg.G*587+bg.B*114>145000)?Color.FromArgb(25,27,32):Color.White;
                    using(var brush=new SolidBrush(bg))g.FillRectangle(brush,r);
                }
                for(int i=0;i<areas.Count;i++){
                    using(var ink=new SolidBrush(colors[i]))
                        DrawLine(g,ink,bounds[i],text[i].Trim().Normalize(),family,format);
                }
            }
            return image;
        }catch{image.Dispose();throw;}
    }
    static Color BackgroundAt(Bitmap screen,Rectangle box,Rectangle r){
        var samples=new List<Color>();
        for(int x=r.Left;x<r.Right;x+=Math.Max(1,r.Width/16)){
            samples.Add(screen.GetPixel(box.X+x,box.Y+r.Top));
            samples.Add(screen.GetPixel(box.X+x,box.Y+r.Bottom-1));
        }
        samples.Sort((a,b)=>a.GetBrightness().CompareTo(b.GetBrightness()));
        var c=samples[samples.Count/2];return Color.FromArgb(c.R,c.G,c.B);
    }
    public static byte[] Png(Bitmap image){
        using(var output=new MemoryStream()){
            image.Save(output,ImageFormat.Png);
            return output.ToArray();
        }
    }
    public static DataObject ClipboardData(Bitmap image,MemoryStream png){
        var data=new DataObject();
        data.SetImage(image);
        data.SetData("PNG",false,png);
        return data;
    }
}

partial class Overlay {
    Chip copyPicture,showPicture;
    PictureBox preview;
    bool showPreview;
    Bitmap layer;
    Rectangle renderedBox;
    Point textPosition;

    bool CanExport {get{return !dragging && done && layer!=null && renderedBox==box;}}


    void ClearLayer(){
        if(preview!=null && !preview.IsDisposed)preview.Image=null;
        if(layer!=null)layer.Dispose();
        layer=null;
        showPreview=false;
        UpdatePictureControls();
        Invalidate();
    }
    void UpdatePictureControls(){
        if(inline==null||inline.IsDisposed)return;
        bool ready=layer!=null;
        inline.Enabled=showPicture.Enabled=copyPicture.Enabled=ready;
        inline.Selected=Engine.Inline;
        preview.Image=showPreview?layer:null;
        showPicture.Text=showPreview?"收起":"预览";
        showPicture.Selected=showPreview;
    }

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")]
    static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")]
    static extern bool IsChild(IntPtr parent,IntPtr child);
    void PresentPicture(){
        if(Engine.Inline&&CanExport&&ContainsFocus){
            // Raise once when ready, without taking focus from other apps.
            SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x13);
            // Some floating controls stay above even topmost forms. Keep a
            // second, unobstructed view available without capturing the screen.
            if(Opacity>0 && !showPreview){
                IntPtr top=WindowFromPoint(PointToScreen(textPosition));
                if(top!=IntPtr.Zero && top!=Handle && !IsChild(Handle,top)){
                    showPreview=true;
                    UpdatePictureControls();
                    status.Text="选区可能被其他窗口遮挡，已展开译图预览。";
                    LayoutCard();
                }
            }
        }
        Invalidate();
        Update();
    }
    async void CopyPicture(){
        if(!CanExport)return;
        try{
            using(var png=new MemoryStream()){
                layer.Save(png,ImageFormat.Png);
                png.Position=0;
                var data=TranslatedImage.ClipboardData(layer,png);
                Clipboard.SetDataObject(data,true,5,80);
            }
            copyPicture.Text="已复制";
        }catch(Exception){copyPicture.Text="复制失败";}
        await System.Threading.Tasks.Task.Delay(1100);
        if(!copyPicture.IsDisposed)copyPicture.Text="复制图片";
    }
}
