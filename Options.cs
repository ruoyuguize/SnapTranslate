using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

partial class App {
 const string StartupPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
 const string StartupName="SnapTranslate_7168";
 static readonly string Command="\""+Application.ExecutablePath+"\"";
 #if TEST
 static readonly string HotFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"testshortcut.txt");
 #else
 static readonly string HotFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"shortcut.txt");
 #endif
 int binding=1;
 Keys current;
 const Keys DefaultKey=Keys.Control|Keys.Alt|Keys.Z;
 Form config;

 static bool Valid(Keys value){
    var k=value&Keys.KeyCode;
    return (value&Keys.Modifiers)!=0 && (value&~(Keys.Control|Keys.Alt|Keys.Shift|Keys.KeyCode))==0 &&
        ((k>=Keys.A&&k<=Keys.Z)||(k>=Keys.D0&&k<=Keys.D9)||(k>=Keys.F1&&k<=Keys.F24)||k==Keys.Space);
 }
 static string Caption(Keys value){
    var k=value&Keys.KeyCode;
    return ((value&Keys.Control)!=0?"Ctrl + ":"")+((value&Keys.Alt)!=0?"Alt + ":"")+
        ((value&Keys.Shift)!=0?"Shift + ":"")+(k>=Keys.D0&&k<=Keys.D9?((int)k-48).ToString():k.ToString());
 }
 string ApplyKey(Keys value,bool save){
    if(!Valid(value))return "请按 Ctrl、Alt 或 Shift 加字母、数字、空格或功能键。";
    bool changed=!registered||value!=current;
    int next=binding==1?2:1;
    uint mods=(uint)(((value&Keys.Control)!=0?2:0)|((value&Keys.Shift)!=0?4:0)|((value&Keys.Alt)!=0?1:0));
    if(changed&&!RegisterHotKey(Handle,next,0x4000|mods,(uint)(value&Keys.KeyCode)))
        return "组合键已被占用或系统保留，请换一个。";
    if(save){
        try{File.WriteAllText(HotFile,((int)value).ToString());}
        catch(Exception){if(changed)UnregisterHotKey(Handle,next);return "无法保存，请检查程序目录的写入权限。";}
    }
    if(changed){
        if(registered)UnregisterHotKey(Handle,binding);
        binding=next;current=value;registered=true;
    }
    shortcut=Caption(value);
    UpdateLabel();
    return null;
 }
 void UpdateLabel(){
    tray.Text="截图翻译  ·  "+shortcut;
    snapItem.Text="截图翻译    "+shortcut;
 }
 void Bind(){
    Keys wanted=DefaultKey;
    try{
        int n;
        if(File.Exists(HotFile)&&int.TryParse(File.ReadAllText(HotFile),out n)&&Valid((Keys)n))wanted=(Keys)n;
    }catch(Exception){}
    shortcut="双击托盘图标";UpdateLabel();
    foreach(Keys key in new[]{wanted,DefaultKey,Keys.Control|Keys.Alt|Keys.X,Keys.Control|Keys.Alt|Keys.T,Keys.Control|Keys.Alt|Keys.Q})
        if(ApplyKey(key,false)==null)break;
    if(current!=wanted)
        tray.ShowBalloonTip(4000,"首选快捷键已被占用","使用 "+shortcut+" 框选翻译。右键托盘图标可修改快捷键。",ToolTipIcon.Warning);
 }
 void Options(ContextMenuStrip menu){
    menu.Items.Add("修改截图快捷键…",null,(s,e)=>BeginInvoke(new Action(Configure)));
    var startup=new ToolStripMenuItem("开机自启");
    menu.Items.Add(startup);
    menu.Opening+=(s,e)=>{
        try{
            using(var k=Registry.CurrentUser.OpenSubKey(StartupPath))
                startup.Checked=k!=null&&String.Equals(k.GetValue(StartupName) as string,Command,StringComparison.OrdinalIgnoreCase);
            startup.Text="开机自启";startup.Enabled=true;
        }catch(Exception){startup.Enabled=false;startup.Text="开机自启（无法读取）";}
    };
    startup.Click+=(s,e)=>{
        try{
            using(var k=Registry.CurrentUser.CreateSubKey(StartupPath)){
                if(startup.Checked)k.DeleteValue(StartupName,false);
                else k.SetValue(StartupName,Command,RegistryValueKind.String);
                bool enabled=(k.GetValue(StartupName) as string)==Command;
                if(enabled==startup.Checked)throw new IOException();
                startup.Checked=enabled;
            }
        }catch(Exception){MessageBox.Show("无法修改当前用户的启动项，请检查 Windows 权限。","截图翻译");}
    };
 }
 void Configure(){
    if(config!=null){config.Activate();return;}
    using(var f=new Form()){
        config=f;
        try{
            f.Text="截图翻译 · 修改快捷键";f.StartPosition=FormStartPosition.CenterScreen;
            f.FormBorderStyle=FormBorderStyle.FixedDialog;f.MaximizeBox=f.MinimizeBox=false;
            f.Font=new Font("Microsoft YaHei UI",10);f.BackColor=Color.White;
            f.AutoScaleMode=AutoScaleMode.None;
            float factor;using(var g=f.CreateGraphics())factor=g.DpiX/96f;
            f.ClientSize=new Size(420,242);
            var title=new Label{Text="按下新的截图组合键",AutoSize=true,Location=new Point(22,19)};
            var input=new TextBox{ReadOnly=true,TextAlign=HorizontalAlignment.Center,Font=new Font("Segoe UI",16),BackColor=Color.White};
            input.SetBounds(24,54,372,42);
            var hint=new Label{Text="支持 Ctrl、Alt、Shift 搭配字母、数字、空格或 F 键。",ForeColor=Color.DimGray};
            hint.SetBounds(22,109,380,62);
            var reset=new Button{Text="恢复默认"};reset.SetBounds(24,184,106,36);
            var cancel=new Button{Text="取消",DialogResult=DialogResult.Cancel};cancel.SetBounds(206,184,88,36);
            var ok=new Button{Text="保存",BackColor=Color.FromArgb(226,64,56),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};ok.SetBounds(304,184,92,36);
            f.Controls.AddRange(new Control[]{title,input,hint,reset,cancel,ok});
            f.CancelButton=cancel;f.AcceptButton=ok;f.KeyPreview=true;
            Keys pending=registered?current:DefaultKey;
            Action<Keys> choose=k=>{
                pending=k;input.Text=Caption(k);hint.ForeColor=Color.DimGray;
                hint.Text="点击保存后生效，原快捷键将被释放。";ok.Enabled=true;
            };
            input.Text=Caption(pending);
            f.KeyDown+=(s,e)=>{
                if(e.KeyCode==Keys.Escape||e.KeyCode==Keys.Enter||e.KeyCode==Keys.Tab)return;
                e.SuppressKeyPress=true;
                if(e.KeyCode==Keys.Menu||e.KeyCode==Keys.ShiftKey||e.KeyCode==Keys.ControlKey)return;
                if(Valid(e.KeyData))choose(e.KeyData);
                else{hint.Text="请同时按住 Ctrl、Alt 或 Shift，再按字母、数字、空格或 F 键。";ok.Enabled=false;}
            };
            reset.Click+=(s,e)=>choose(DefaultKey);
            ok.Click+=(s,e)=>{
                string error=ApplyKey(pending,true);
                if(error==null)f.Close();
                else{hint.Text=error;hint.ForeColor=Color.Firebrick;}
            };
            f.Scale(new SizeF(factor,factor));f.ShowDialog();
        }finally{config=null;}
    }
 }
}
