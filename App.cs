using System;
using System.Drawing;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

[assembly: System.Reflection.AssemblyTitle("截图翻译")]
[assembly: System.Reflection.AssemblyProduct("SnapTranslate")]
[assembly: System.Reflection.AssemblyVersion("1.2.1.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.1.0")]

partial class App : Form {
 [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

 NotifyIcon tray;
 Overlay active;
 bool registered;
 string shortcut;
 ToolStripItem snapItem;
 [STAThread] static void Main(string[] args){

    SetProcessDpiAwarenessContext(new IntPtr(-4));
    Application.EnableVisualStyles();
    #if TEST
    Test.Run();
    #else
    bool first;
    using(var mutex=new Mutex(true,"Local\\SnapTranslate_7168",out first)){
      if(!first){MessageBox.Show("截图翻译已在托盘运行。如需切换版本，请先在托盘退出旧版，再启动新版。","截图翻译");return;}
      using(var app=new App())Application.Run();
    }
    #endif
 }
 public App(){
    Text="SnapTranslate.7168|"+Application.ExecutablePath;
    var menu=new ContextMenuStrip();
    snapItem=menu.Items.Add("截图翻译",null,(s,e)=>BeginInvoke(new Action(Snap)));
    Options(menu);
    menu.Items.Add(Languages.TrayMenu(true));
    menu.Items.Add(Languages.TrayMenu(false));
    var engines=new ToolStripMenuItem("翻译引擎");
    menu.Items.Add(engines);
    for(int i=0;i<Engine.MenuNames.Length;i++){
        int index=i;
        engines.DropDownItems.Add(Engine.MenuNames[i],null,(s,e)=>{Engine.Choice=index;Engine.Save();});
    }
    engines.DropDownOpening+=(s,e)=>{for(int i=0;i<Engine.MenuNames.Length;i++)((ToolStripMenuItem)engines.DropDownItems[i]).Checked=i==Engine.Choice;};
    menu.Items.Add("使用说明与隐私",null,(s,e)=>MessageBox.Show("按 "+shortcut+" 或双击托盘图标，框选后松手自动翻译。按 Esc 或右键关闭。\n\n默认将外语译成中文，中文译成英语。点击左侧语言可指定原文，点击右侧可固定译文语言。在托盘菜单也可调整。\n\n截图仅在内存中处理。文字在本地识别，在线翻译会把原文发送给所选服务，Google 失败时会尝试火山翻译。"+(Engine.HasOffline?"仅离线模式支持中英互译，不发送原文。":"轻量版翻译需要联网。")+"请勿框选敏感内容。","截图翻译"));
    menu.Items.Add("退出",null,(s,e)=>Application.ExitThread());
    tray=new NotifyIcon{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath),Text="截图翻译  ·  Ctrl + Alt + Z",ContextMenuStrip=menu,Visible=true};
    tray.DoubleClick+=(s,e)=>Snap();
    Bind();
 }
 protected override void Dispose(bool disposing){
    if(disposing && tray!=null){if(registered)UnregisterHotKey(Handle,binding);tray.Visible=false;tray.Dispose();tray=null;}
    base.Dispose(disposing);
 }
 protected override void WndProc(ref Message m){
    if(m.Msg==0x10){if(active!=null)active.Close();Application.ExitThread();return;}
    if(m.Msg==0x312){if(config==null&&m.WParam.ToInt32()==binding)Snap();return;}base.WndProc(ref m);
 }
 async void Snap(){
    if(busy||config!=null)return;
    busy=true;
    try{
      if(active!=null)active.Close();
      await Task.Delay(160);
      active=new Overlay();
      active.FormClosed+=(s,e)=>active=null;
      active.Show();SetForegroundWindow(active.Handle);active.Activate();
    }catch(Exception ex){MessageBox.Show("无法截屏，请重试。\n"+ex.Message,"截图翻译");}
    finally{busy=false;}
 }
 bool busy;
}

partial class Overlay:Form {
 const int PanelWidth=512;
 static readonly Color dark=Color.FromArgb(32,35,42), light=Color.FromArgb(49,53,63), red=Color.FromArgb(235,72,63);
 readonly ToolTip hints=new ToolTip{InitialDelay=350,ReshowDelay=100,ShowAlways=true};
 Label dimensions=new Label();
 Bitmap screen;
 Rectangle box,work;
 Point start;
 bool dragging,done,compare;
 TranslationRoute route;
 string original="",translated="";
 Panel card=new Panel();
 TextBox src=new TextBox(),dst=new TextBox();
 Chip sourceButton,targetButton,swapButton,toggle,copySrc,copyDst,retry;
 Label status=new Label();
 CancellationTokenSource job;
 float scale;
 int U(int n){return (int)Math.Round(n*scale);}
 public Overlay(){
    AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;
    StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;TopMost=true;KeyPreview=true;
    DoubleBuffered=true;Cursor=Cursors.Cross;
    Bounds=SystemInformation.VirtualScreen;
    // Screen blits do not guarantee meaningful alpha values.
    screen=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
    #if TEST
    using(var g=Graphics.FromImage(screen)){
       g.Clear(Color.White);g.DrawString("Hello world",new Font("Arial",26),Brushes.Black,110,110);
    }
    #else
    using(var g=Graphics.FromImage(screen))g.CopyFromScreen(Location,Point.Empty,Size);
    #endif
    using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=g.DpiX/96f;
    FormClosed+=(s,e)=>{if(job!=null)job.Cancel();ClearLayer();screen.Dispose();hints.Dispose();BufferedGraphicsManager.Current.Invalidate();};
 }
 protected override void OnShown(EventArgs e){base.OnShown(e);Bounds=SystemInformation.VirtualScreen;}
 protected override bool ProcessCmdKey(ref Message m,Keys key){
    if(key==Keys.Escape){Close();return true;}

    if(CanExport && key==(Keys.Control|Keys.Shift|Keys.C)){CopyPicture();return true;}
    return base.ProcessCmdKey(ref m,key);
 }
 protected override void OnMouseDown(MouseEventArgs e){
    if(e.Button==MouseButtons.Right){Close();return;}
    if(e.Button!=MouseButtons.Left)return;
    if(done){
        edges=Hit(e.Location);if(edges<0)return;
        before=box;start=e.Location;dragging=true;Capture=true;return;
    }
    dragging=true;Capture=true;start=e.Location;box=Rectangle.Empty;Invalidate();
 }
 protected override void OnMouseMove(MouseEventArgs e){
    if(!dragging){if(done)Cursor=Pointer(Hit(e.Location));return;}
    if(done){Adjust(e.Location);return;}
    box=Rectangle.Intersect(ClientRectangle,Rectangle.FromLTRB(Math.Min(start.X,e.X),Math.Min(start.Y,e.Y),Math.Max(start.X,e.X),Math.Max(start.Y,e.Y)));
    Invalidate();
 }
 protected override void OnMouseUp(MouseEventArgs e){
    if(!dragging)return;
    OnMouseMove(e);dragging=false;Capture=false;
    if(done&&box==before){card.Show();Invalidate();return;}
    if(box.Width<5||box.Height<5){box=Rectangle.Empty;Invalidate();return;}
    done=true;Cursor=Cursors.Default;
    work=Screen.FromRectangle(RectangleToScreen(box)).WorkingArea;work.Offset(-Left,-Top);
    scale=Math.Min(scale,(work.Width-16)/(float)PanelWidth);
    if(card.Parent==null)BuildCard();
    card.Show();Run();Invalidate();
 }
 protected override void OnPaint(PaintEventArgs e){
    var g=e.Graphics;g.DrawImageUnscaled(screen,0,0);
    using(var shade=new SolidBrush(Color.FromArgb(116,7,12,21)))g.FillRectangle(shade,ClientRectangle);
    if(box.Width>0&&box.Height>0){
      if(Engine.Inline && CanExport)g.DrawImageUnscaled(layer,box.Location);
      else g.DrawImage(screen,box,box,GraphicsUnit.Pixel);
      using(var p=new Pen(red,Math.Max(1,U(1)))){
        g.DrawRectangle(p,box);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        foreach(int x in new[]{box.Left,box.Right})foreach(int y in new[]{box.Top,box.Bottom}){
          g.FillEllipse(Brushes.White,x-4,y-4,8,8);g.DrawEllipse(p,x-4,y-4,8,8);
        }
      }
    }
    if(!dragging&&!done){
      var a=Screen.FromPoint(Cursor.Position).WorkingArea;a.Offset(-Left,-Top);
      var r=new Rectangle(a.Left+(a.Width-U(360))/2,a.Top+U(32),U(360),U(42));
      using(var b=new SolidBrush(dark))g.FillRectangle(b,r);
      using(var f=new Font("Microsoft YaHei UI",U(14),GraphicsUnit.Pixel))
      TextRenderer.DrawText(g,"拖动框选翻译    ·    Esc 取消    ·    " + Engine.SelectedName,f,r,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    }
 }
 Chip Add(string text,int x,int y,int w,Color bg,EventHandler click,Symbol icon=Symbol.None,string hint=null){
    var button=new Chip(text,bg,click,icon);
    button.SetBounds(U(x),U(y),U(w),U(32));card.Controls.Add(button);
    if(hint!=null)hints.SetToolTip(button,hint);
    return button;
 }
 void BuildCard(){
    card.Visible=false;card.BackColor=dark;card.Font=new Font("Microsoft YaHei UI",U(14),GraphicsUnit.Pixel);
    Controls.Add(card);
    sourceButton=Add("自动识别",5,6,89,dark,(s,e)=>LanguageMenu(true),Symbol.Dropdown,"原文语言");
    swapButton=Add("交换",94,6,28,dark,(s,e)=>SwapLanguages(),Symbol.Swap,"交换原文和译文语言");
    targetButton=Add("智能互译",122,6,89,dark,(s,e)=>LanguageMenu(false),Symbol.Dropdown,"译文语言");
    dimensions.Font=new Font("Segoe UI",U(13),GraphicsUnit.Pixel);
    dimensions.ForeColor=Color.FromArgb(162,172,190);dimensions.TextAlign=ContentAlignment.MiddleRight;
    dimensions.SetBounds(U(310),U(6),U(102),U(32));card.Controls.Add(dimensions);
    retry=Add("重试",416,6,34,dark,(s,e)=>{recognizedLines=null;Run();},Symbol.Refresh,"重新识别并翻译");
    Add("关闭",468,6,34,dark,(s,e)=>Close(),Symbol.Close,"关闭  Esc");
    card.Paint+=(s,e)=>{
        using(var pen=new Pen(Color.FromArgb(56,60,70))){
          e.Graphics.DrawLine(pen,U(14),U(44),U(498),U(44));
          e.Graphics.DrawLine(pen,U(214),U(14),U(214),U(30));
          e.Graphics.DrawLine(pen,U(458),U(14),U(458),U(30));
        }
    };
    toggle=Add("对照",104,54,54,dark,(s,e)=>{compare=!compare;LayoutCard();},Symbol.None,"原文与译文对照");
    copySrc=Add("复制原文",226,54,80,light,async(s,e)=>await Copy(copySrc,original));
    copyDst=Add("复制译文",312,54,80,light,async(s,e)=>await Copy(copyDst,translated));
    foreach(var t in new[]{src,dst}){
      t.Multiline=true;t.ReadOnly=true;t.BorderStyle=BorderStyle.None;t.BackColor=dark;
      t.ForeColor=t==src?Color.LightGray:Color.White;t.Font=new Font("Microsoft YaHei UI",U(16),GraphicsUnit.Pixel);
      t.ScrollBars=ScrollBars.Vertical;card.Controls.Add(t);
    }
    status.Font=new Font("Microsoft YaHei UI",U(13),GraphicsUnit.Pixel);status.ForeColor=Color.FromArgb(182,192,210);status.AutoEllipsis=true;card.Controls.Add(status);
    ExtraControls();
    foreach(Control c in card.Controls)if(c is Button || c is TextBox)c.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Right)Close();};
    card.Visible=true;
 }
 async Task Copy(Chip b,string s){
    if(s.Length==0)return;
    string old=b.Text;b.Enabled=false;
    try{Clipboard.SetText(s);b.Text="已复制";}catch{b.Text="复制失败";}
    await Task.Delay(1000);if(!b.IsDisposed){b.Text=old;b.Enabled=true;}
 }
 void LayoutCard(){
    bool showSrc=original.Length>0&&(compare||translated.Length==0);
    bool showDst=translated.Length>0&&(compare||!Engine.Inline||layer==null);
    src.Visible=showSrc;dst.Visible=showDst;toggle.Selected=compare;
    int y=U(96);
    int available=Math.Max(U(80),work.Height-U(175));
    preview.Visible=showPreview&&layer!=null;
    if(showPreview&&layer!=null){
      int limit=Math.Min(U(235),available/((showSrc||showDst)?3:1));
      int ph=Math.Max(1,Math.Min(limit,(int)Math.Ceiling(layer.Height*(double)U(PanelWidth-32)/layer.Width)));
      preview.SetBounds(U(16),y,U(PanelWidth-32),ph);
      available-=ph+U(10);
      y+=ph+U(10);
    }
    foreach(var t in new[]{src,dst}){
      if(t==src?!showSrc:!showDst)continue;
      int height=TextRenderer.MeasureText(t.Text,t.Font,new Size(U(PanelWidth-62),10000),TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl|TextFormatFlags.NoPrefix).Height+U(14);
      int needed=height;
      height=Math.Max(U(36),Math.Min(height,Math.Min(U(220),available/2)));
      t.ScrollBars=height<needed?ScrollBars.Vertical:ScrollBars.None;
      t.SetBounds(U(19),y,U(PanelWidth-38),height);y+=height+U(7);
    }
    status.Visible=status.Text.Length>0;
    status.SetBounds(U(18),y,U(PanelWidth-36),U(24));
    card.Size=new Size(U(PanelWidth),y+(status.Text.Length>0?U(29):0));
    int diameter=U(20),w=card.Width,h=card.Height;
    using(var p=new GraphicsPath()){
      p.AddArc(0,0,diameter,diameter,180,90);p.AddArc(w-diameter,0,diameter,diameter,270,90);
      p.AddArc(w-diameter,h-diameter,diameter,diameter,0,90);p.AddArc(0,h-diameter,diameter,diameter,90,90);p.CloseFigure();
      var old=card.Region;card.Region=new Region(p);if(old!=null)old.Dispose();
    }
    if(placed){card.Location=new Point(Clamp(card.Left,0,Width-card.Width),Clamp(card.Top,0,Height-card.Height));return;}
    int x=box.Left+(box.Width-card.Width)/2, top=box.Bottom+U(10);
    if(top+card.Height>work.Bottom-U(6))top=box.Top-card.Height-U(10);
    card.Location=new Point(Math.Max(work.Left+4,Math.Min(work.Right-card.Width-4,x)),Math.Max(work.Top+4,Math.Min(work.Bottom-card.Height-4,top)));
 }
 // This form owns a single frozen screenshot. Keep the last successful
 // recognition only until the crop, source language or screenshot changes.
 Rectangle recognizedBox;
 string recognizedSource;
 List<Rectangle> recognizedLines;
 async void Run(){
    if(job!=null)job.Cancel();
    var request=new CancellationTokenSource();
    job=request;var token=request.Token;
    ClearLayer();
    var selection=box;
    dimensions.Text=box.Width+" × "+box.Height.ToString();
    string source=Engine.Source;
    bool reuse=recognizedLines!=null&&recognizedBox==selection&&recognizedSource==source;
    var coords=reuse?recognizedLines:new List<Rectangle>();
    string recognized=reuse?original:null;
    recognizedLines=null;
    original=translated=src.Text=dst.Text="";
    route=null;
    LanguageLabels();
    copySrc.Enabled=copyDst.Enabled=retry.Enabled=false;
    status.Text="正在本机识别文字…";LayoutCard();
    try{
      string s=recognized??await Engine.Read(screen,source,coords,selection,token);
      if(token.IsCancellationRequested)return;
      original=src.Text=s;
      route=new TranslationRoute(s,source,Engine.Target);
      LanguageLabels();
      if(original.Length==0){status.Text="未识别到文字，请调整选区或切换语言。";return;}
      recognizedBox=selection;recognizedSource=source;recognizedLines=coords;
      copySrc.Enabled=true;
      if(route.Source==route.Target){
          status.Text="原文与目标语言相同，请选择其他目标语言。";return;
      }
      if(Engine.NeedChoice){
          status.Text="此前设为仅离线。当前未安装模型，请选择在线引擎或安装完整版。";
          return;
      }
      status.Text="正在翻译…";LayoutCard();
      int used=Engine.Choice;
      var result=await Engine.Translate(original,route,token,i=>{
        used=i;status.Text=(i==Engine.Choice?"正在使用 ":"已自动切换到 ")+(i==2?"本地 OPUS-MT":Engine.Names[i])+"…";
      });
      if(token.IsCancellationRequested)return;
      LanguageLabels();
      if(route.Source==route.Target){
          status.Text="原文与目标语言相同，请选择其他目标语言。";return;
      }
      translated=dst.Text=String.Join("\r\n",result);copyDst.Enabled=true;
      if(Engine.Unchanged(original,result)){
        status.Text="引擎返回了原文，请切换语言或引擎后重试。";return;
      }
      // Use the exact frozen crop that was recognized, even during a resize.
      layer=TranslatedImage.Render(screen,selection,coords,result,route.Target);
      renderedBox=selection;
      textPosition=new Point(selection.X+coords[0].Left+coords[0].Width/2,
                             selection.Y+coords[0].Top+coords[0].Height/2);
      UpdatePictureControls();
      status.Text=used==Engine.Choice?"":"已自动切换到 "+(used==2?"本地 OPUS-MT":Engine.Names[used]);
      PresentPicture();
    }catch(OnlineRequiredException){
      if(!token.IsCancellationRequested)status.Text=route.Source=="auto"?
        "离线仅支持中英互译。如果原文是英文，请将左侧语言设为英语。":
        "离线仅支持中英互译。请联网并选择在线引擎，仍可复制原文。";
    }catch(DllNotFoundException){
      if(!token.IsCancellationRequested)status.Text="请安装 Microsoft Visual C++ 2015–2022 x64 运行库后重试。";
    }catch(Exception){
      if(!token.IsCancellationRequested)status.Text=translated.Length>0?"未能生成覆盖图片，请重试或调整选区。译文仍可复制。":
        original.Length==0?"识别失败，请检查 ocr 文件夹是否完整，或换一种原文语言重试。":Engine.HasOffline?"翻译失败，请检查离线组件或重试。原文仍可复制。":"无法翻译，请检查网络或安装完整版。原文仍可复制。";
    }finally{
      if(job==request)job=null;
      request.Dispose();
      if(!token.IsCancellationRequested){retry.Enabled=true;LanguageLabels();LayoutCard();}
    }
 }
}
