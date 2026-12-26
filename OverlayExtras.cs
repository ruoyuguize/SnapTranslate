using System;
using System.Drawing;

using System.Windows.Forms;

partial class Overlay {
 Rectangle before;
 int edges;
 bool movingCard,placed;
 Point grab,origin;
 Chip provider,inline;
 int Hit(Point p){
    int d=U(7);
    if(!Rectangle.Inflate(box,d,d).Contains(p))return -1;
    return (Math.Abs(p.X-box.Left)<=d?1:Math.Abs(p.X-box.Right)<=d?2:0)|
           (Math.Abs(p.Y-box.Top)<=d?4:Math.Abs(p.Y-box.Bottom)<=d?8:0);
 }
 Cursor Pointer(int hit){
    switch(hit){
      case 0:return Cursors.SizeAll;
      case 1:case 2:return Cursors.SizeWE;
      case 4:case 8:return Cursors.SizeNS;
      case 5:case 10:return Cursors.SizeNWSE;
      case 6:case 9:return Cursors.SizeNESW;
      default:return Cursors.Default;
    }
 }
 static int Clamp(int n,int lo,int hi){return Math.Max(lo,Math.Min(n,hi));}
 void Adjust(Point p){
    int dx=p.X-start.X,dy=p.Y-start.Y;
    if(edges==0){
        box.Location=new Point(Clamp(before.X+dx,0,Width-before.Width),Clamp(before.Y+dy,0,Height-before.Height));
    }else{
        box=Rectangle.FromLTRB((edges&1)>0?Clamp(p.X,0,before.Right-5):before.Left,
              (edges&4)>0?Clamp(p.Y,0,before.Bottom-5):before.Top,
              (edges&2)>0?Clamp(p.X,before.Left+5,Width):before.Right,
              (edges&8)>0?Clamp(p.Y,before.Top+5,Height):before.Bottom);
    }
    if(before!=box)card.Hide();
    Invalidate();
 }
 void Draggable(Control c){
    c.Cursor=Cursors.SizeAll;
    c.MouseDown+=(s,e)=>{
       if(e.Button==MouseButtons.Right){Close();return;}
       if(e.Button!=MouseButtons.Left)return;
       grab=Cursor.Position;origin=card.Location;movingCard=true;c.Capture=true;
    };
    c.MouseMove+=(s,e)=>{
       if(!movingCard)return;
       Point p=Cursor.Position;
       placed=true;
       card.Location=new Point(Clamp(origin.X+p.X-grab.X,0,Width-card.Width),Clamp(origin.Y+p.Y-grab.Y,0,Height-card.Height));
    };
    c.MouseUp+=(s,e)=>{movingCard=false;c.Capture=false;};
    c.MouseCaptureChanged+=(s,e)=>movingCard=false;
 }
 void LanguageMenu(bool source){
    var anchor=source?sourceButton:targetButton;
    var menu=new ContextMenuStrip();
    Languages.AddItems(menu.Items,source,Run);
    menu.Closed+=(s,e)=>{if(!IsDisposed)BeginInvoke(new Action(menu.Dispose));};
    menu.Show(anchor,0,anchor.Height);
 }
 void LanguageLabels(){
    var left=route==null?Engine.Source:route.Source;
    var right=route==null?Engine.Target:route.Target;
    sourceButton.Text=left=="auto"?"自动识别":Languages.Name(left);
    targetButton.Text=right=="auto"?"智能互译":Languages.Name(right);
    swapButton.Enabled=left!="auto"&&right!="auto"&&left!=right;
    hints.SetToolTip(sourceButton,Engine.Source=="auto"?"自动识别原文，点击可指定语言":"原文语言");
    hints.SetToolTip(targetButton,Engine.Target=="auto"?"智能互译，外语译中文，中文译英语":"译文语言");
 }
 void SwapLanguages(){
    if(route==null||!swapButton.Enabled)return;
    Engine.Source=route.Target;
    Engine.Target=route.Source;
    Engine.Save();Run();
 }
 void ExtraControls(){
    Draggable(card);Draggable(status);Draggable(dimensions);
    provider=Add(Engine.SelectedName,218,6,92,dark,(s,e)=>{
        var menu=new ContextMenuStrip();
        for(int i=0;i<Engine.MenuNames.Length;i++){
            int index=i;
            var item=menu.Items.Add(Engine.MenuNames[i],null,(a,b)=>{
                Engine.Choice=index;Engine.Save();provider.Text=Engine.Names[index];Run();
            });
            ((ToolStripMenuItem)item).Checked=i==Engine.Choice;
        }
        menu.Closed+=(a,b)=>BeginInvoke(new Action(menu.Dispose));
        menu.Show(provider,0,provider.Height);
    },Symbol.Dropdown,"切换翻译引擎");
    inline=Add("覆盖",10,54,90,dark,(s,e)=>{
        Engine.Inline=!Engine.Inline;Engine.Save();
        UpdatePictureControls();LayoutCard();PresentPicture();
    },Symbol.Switch,"在选区内覆盖译文");
    showPicture=Add("预览",162,54,54,dark,(s,e)=>{
        showPreview=!showPreview;
        UpdatePictureControls();LayoutCard();
    });
    copyPicture=Add("复制图片",398,54,104,red,(s,e)=>CopyPicture(),Symbol.Picture,"复制翻译后的图片  Ctrl + Shift + C");
    preview=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.FromArgb(26,28,33),Visible=false};
    card.Controls.Add(preview);
    Draggable(preview);
    UpdatePictureControls();
 }
}
