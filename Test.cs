using System.Windows.Forms;
using System;
using System.Drawing;
using System.Threading;
using System.IO;
class Test {
 [System.Runtime.InteropServices.DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
 public static void Run(){
    Engine.Source=Engine.Target="auto";
    if(Environment.GetEnvironmentVariable("SNAP_LANG")=="1"){
        using(var overlay=new Overlay()){
            overlay.Opacity=0;overlay.Show();
            var check=overlay.CheckLanguages();
            while(!check.IsCompleted){Application.DoEvents();Thread.Sleep(10);}
            if(check.IsFaulted){File.AppendAllText("test.log",check.Exception.ToString());Environment.ExitCode=1;}
        }
        return;
    }
    if(Environment.GetEnvironmentVariable("SNAP_BENCH")=="1"){
        try{
            var watch=System.Diagnostics.Stopwatch.StartNew();
            using(var page=new Bitmap(1920,1080))
            using(var g=Graphics.FromImage(page))
            using(var font=new Font("Arial",24)){
                g.Clear(Color.White);
                for(int i=0;i<15;i++)g.DrawString("Please close the window before you leave.",font,Brushes.Black,50,i*65+20);
                var result=Engine.Read(page,"en-US").GetAwaiter().GetResult();
                var proc=System.Diagnostics.Process.GetCurrentProcess();
                File.AppendAllText("bench.log",String.Format("OCR {0} lines, {1} ms, {2:F1} MiB peak\n",result.Split('\n').Length,watch.ElapsedMilliseconds,proc.PeakWorkingSet64/1048576.0));
            }
        }catch(Exception ex){File.AppendAllText("bench.log",ex.ToString());Environment.ExitCode=1;}
        return;
    }
    string fixture=Environment.GetEnvironmentVariable("SNAP_FIXTURE");
    if(!String.IsNullOrEmpty(fixture)){
      using(var overlay=new Overlay()){
        overlay.Opacity=0;overlay.Show();
        var check=overlay.CheckFixture(fixture);
        while(!check.IsCompleted){Application.DoEvents();Thread.Sleep(10);}
        if(check.IsFaulted){File.AppendAllText("fixture.log",check.Exception.ToString());Environment.ExitCode=1;}
      }
      return;
    }
    using(var app=new App())app.CheckOptions();
    using(var overlay=new Overlay()){
      overlay.Opacity=0;overlay.Show();var h=overlay.Handle;
      foreach(uint key in new uint[]{90,88,84,81}){
        bool ok=RegisterHotKey(h,(int)key,0x4003,key);
        int err=System.Runtime.InteropServices.Marshal.GetLastWin32Error();
        File.AppendAllText("test.log","Hotkey: "+(char)key+" "+ok+" "+err+"\n");
        if(ok)break;
      }
      var task=overlay.Check();
      while(!task.IsCompleted){System.Windows.Forms.Application.DoEvents();Thread.Sleep(10);}
      if(task.IsFaulted)File.AppendAllText("test.log",task.Exception.ToString());
    }
 }
}
partial class Overlay {
 void ChooseLanguage(bool source,string code){
    using(var menu=new ContextMenuStrip()){
        Languages.AddItems(menu.Items,source,Run);
        foreach(ToolStripItem item in menu.Items){
            if((string)item.Tag==code){item.PerformClick();return;}
        }
        throw new Exception("Missing language option");
    }
 }
 public async System.Threading.Tasks.Task CheckLanguages(){
    Engine.Choice=0;Engine.Inline=true;
    using(var g=Graphics.FromImage(screen))
    using(var font=new Font("Yu Gothic UI",28,GraphicsUnit.Pixel)){
        g.Clear(Color.White);
        g.DrawString("明日は良い天気です。",font,Brushes.Black,145,115);
    }
    Drag(110,95,610,182);
    await Finished();
    if(route.Source!="ja"||route.Target!="zh"||!Engine.Chinese(translated))throw new Exception("Auto JA -> ZH");
    if(!swapButton.Enabled||sourceButton.Text!="日语"||targetButton.Text!="中文")throw new Exception("Language labels");
    toggle.PerformClick();
    using(var image=new Bitmap(card.Width,card.Height)){
        card.DrawToBitmap(image,card.ClientRectangle);
        image.Save("languages.png",System.Drawing.Imaging.ImageFormat.Png);
    }
    var cachedLines=recognizedLines;
    ChooseLanguage(false,"en");
    await Finished();
    if(cachedLines==null||cachedLines!=recognizedLines)throw new Exception("Target change repeated OCR");
    if(route.Target!="en"||Engine.Chinese(translated)||route.Source!="ja")throw new Exception("Target language switch");
    Engine.Choice=2;
    ChooseLanguage(true,"ja");
    for(int i=0;i<150&&!retry.Enabled;i++)await System.Threading.Tasks.Task.Delay(100);
    if(cachedLines==recognizedLines)throw new Exception("Source change reused stale OCR");
    if(!retry.Enabled||!copySrc.Enabled||copyDst.Enabled||CanExport||!status.Text.Contains("离线仅支持"))throw new Exception("Offline UI");
    swapButton.PerformClick();
    if(Engine.Source!="en"||Engine.Target!="ja")throw new Exception("Language swap");
    ChooseLanguage(true,"auto");
    ChooseLanguage(false,"auto");
    for(int i=0;i<150&&!retry.Enabled;i++)await System.Threading.Tasks.Task.Delay(100);
    if(!retry.Enabled||route.Source!="ja"||route.Target!="zh"||CanExport)throw new Exception("Restore automatic");
    File.AppendAllText("test.log","PASS language UI, retranslation, offline copying, swap, restore automatic\n");
 }
 static void SamePixels(Bitmap expected, Bitmap actual, Point offset, int inset){
    if(offset==Point.Empty&&actual.Size!=expected.Size)throw new Exception("incorrect crop");
    for(int y=inset;y<expected.Height-inset;y++)for(int x=inset;x<expected.Width-inset;x++)
      if(expected.GetPixel(x,y).ToArgb()!=actual.GetPixel(x+offset.X,y+offset.Y).ToArgb())
        throw new Exception("pixel mismatch "+x+","+y);
 }
 void CheckExport(string path){
    if(!CanExport || layer.Size!=box.Size || !copyPicture.Enabled)throw new Exception("not ready");
    File.WriteAllBytes(path,TranslatedImage.Png(layer));
    using(var saved=new Bitmap(path))
    using(var png=new MemoryStream(TranslatedImage.Png(layer)))
    using(var copy=(Bitmap)layer.Clone()){
       var data=TranslatedImage.ClipboardData(copy,png);
       SamePixels(saved,(Bitmap)data.GetImage(),Point.Empty,0);
       using(var decoded=new Bitmap((Stream)data.GetData("PNG",false)))SamePixels(saved,decoded,Point.Empty,0);
       SamePixels(saved,layer,Point.Empty,0);
    }
 }
 public async System.Threading.Tasks.Task CheckFixture(string path){
    Engine.Inline=true;Engine.Choice=2;
    using(var image=new Bitmap(path))
    using(var g=Graphics.FromImage(screen)){
        // A fixture can have a different DPI from the display. Keep its
        // original pixel coordinates, just like a real screen capture.
        var pixels=new Rectangle(Point.Empty,image.Size);
        g.DrawImage(image,pixels,pixels,GraphicsUnit.Pixel);
    }
    Drag(290,19,667,98);
    if(CanExport||copyPicture.Enabled)throw new Exception("premature export");
    await Finished();
    File.AppendAllText("fixture.log",box+" / "+original+" => "+translated+"\n");
    CheckExport("fixture-layer.png");
    if(!Engine.Chinese(translated))throw new Exception("expected Chinese");
    using(var frame=new Bitmap(900,320)){
        frame.SetResolution(scale*96,scale*96);
        using(var g=Graphics.FromImage(frame))OnPaint(new PaintEventArgs(g,new Rectangle(Point.Empty,frame.Size)));
        SamePixels(layer,frame,box.Location,6);
    }
    if(card.Width!=U(PanelWidth)||card.Height!=U(96))throw new Exception("toolbar size");
    using(var img=new Bitmap(card.Width,card.Height)){
        card.DrawToBitmap(img,card.ClientRectangle);
        img.Save("toolbar.png",System.Drawing.Imaging.ImageFormat.Png);
    }
    toggle.PerformClick();
    if(!src.Visible||!dst.Visible)throw new Exception("comparison");
    toggle.PerformClick();
    showPicture.PerformClick();
    if(!preview.Visible||preview.Image!=layer)throw new Exception("preview");
    using(var img=new Bitmap(card.Width,card.Height)){
        card.DrawToBitmap(img,card.ClientRectangle);
        img.Save("preview.png",System.Drawing.Imaging.ImageFormat.Png);
    }
    inline.PerformClick();
    if(Engine.Inline||!CanExport)throw new Exception("export while viewing original");
    using(var saved=new Bitmap("fixture-layer.png"))SamePixels(saved,layer,Point.Empty,0);
    File.AppendAllText("fixture.log","PNG / clipboard Bitmap & PNG / preview / display pixels match.\n");
    Drag(651,58,654,60);
    if(CanExport||copyPicture.Enabled)throw new Exception("stale export");
    // Move the selection again before the previous OCR job completes.
    Drag(650,55,645,54);
    await Finished();
    if(renderedBox!=new Rectangle(288,20,377,79)||!CanExport)throw new Exception("stale crop");
    inline.PerformClick();
    if(!Engine.Inline||!CanExport)throw new Exception("overlay toggle");
    File.AppendAllText("fixture.log","Re-selection, disabled controls, toggling OK.\n");
    using(var page=new Bitmap(360,80)){
        using(var g=Graphics.FromImage(page)){
            g.Clear(Color.White);
            g.FillRectangle(Brushes.Black,0,40,360,40);
            g.FillRectangle(Brushes.Red,0,0,4,80);
        }
        var lines=new[]{new Rectangle(10,4,200,12),new Rectangle(10,48,200,12)};
        using(var rendered=TranslatedImage.Render(page,new Rectangle(5,0,350,80),lines,
                new[]{"这是一行小字","A longer line with smaller text"})){
            int[] changed=new int[2];
            for(int y=0;y<80;y++)for(int x=0;x<350;x++){
                if(rendered.GetPixel(x,y).ToArgb()==page.GetPixel(x+5,y).ToArgb())continue;
                if(!lines[y/40].Contains(x,y))throw new Exception("outside line");
                changed[y/40]++;
            }
            if(changed[0]==0||changed[1]==0)throw new Exception("missing short line");
        }
    }
    File.AppendAllText("fixture.log","Two 12px lines with different backgrounds OK.\n");
 }
 void Drag(int x,int y,int u,int v){
    OnMouseDown(new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Left,1,x,y,0));
    OnMouseUp(new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Left,1,u,v,0));
 }
 async System.Threading.Tasks.Task Finished(){
    for(int i=0;i<300&&!retry.Enabled;i++)await System.Threading.Tasks.Task.Delay(100);
    File.AppendAllText("test.log",original+" / "+translated+" / "+status.Text+" / "+box+"\n");
    if(layer==null)throw new Exception("missing overlay");
 }
 public async System.Threading.Tasks.Task Check(){
    Engine.Inline=true;Engine.Choice=2;
    Drag(100,100,480,185);await Finished();
    layer.Save("sample.png");
    Drag(310,140,300,135);await Finished();
    if(box.X!=90||box.Y!=95)throw new Exception("move");
    Drag(470,180,510,200);await Finished();
    if(box.Right!=510||box.Bottom!=200)throw new Exception("resize");
    if(dst.Visible||src.Visible)throw new Exception("overlay not compact");
    compare=true;LayoutCard();
    if(!dst.Visible||!src.Visible)throw new Exception("comparison failed");
    File.AppendAllText("test.log","compact and comparison OK\n");
    using(var img=new Bitmap(card.Width,card.Height)){card.DrawToBitmap(img,card.ClientRectangle);img.Save("preview.png");}
    if(Environment.GetEnvironmentVariable("SNAP_LOCAL_TEST")=="1")return;
    foreach(int i in new[]{2,1,0,-1,-2}){
       Engine.Choice=Math.Max(i,0);
       Engine.FailCount=Math.Max(-i,0);
       var x=await Engine.Translate("欢迎使用截图翻译\r\n关闭窗口",new TranslationRoute("中文","zh","en"),CancellationToken.None,n=>File.AppendAllText("test.log"," -> "+Engine.Names[n]));
       File.AppendAllText("test.log"," : "+String.Join(" / ",x)+"\n");
    }
 }
}


partial class App {
 public void CheckOptions(){
    Keys key=Keys.Control|Keys.Shift|Keys.Alt|Keys.F9;
    if(ApplyKey(key,true)!=null||current!=key||File.ReadAllText(HotFile)!=((int)key).ToString())throw new Exception("save");
    if(!RegisterHotKey(Handle,99,0x4007,(uint)Keys.F10))throw new Exception("test collision");
    if(ApplyKey(Keys.Control|Keys.Shift|Keys.Alt|Keys.F10,true)==null||current!=key)throw new Exception("collision");
    UnregisterHotKey(Handle,99);
    var timer=new System.Windows.Forms.Timer{Interval=350};
    timer.Tick+=(s,e)=>{
        timer.Stop();
        using(var img=new Bitmap(config.Width,config.Height)){
            config.DrawToBitmap(img,new Rectangle(Point.Empty,img.Size));img.Save("settings.png");
        }
        config.Close();
    };
    timer.Start();Configure();timer.Dispose();
    File.AppendAllText("test.log","save, collision, settings OK "+shortcut+"\n");
 }
}
