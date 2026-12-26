using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

enum Symbol { None, Swap, Refresh, Close, Dropdown, Switch, Picture }

sealed class Chip:Button {
    readonly Symbol icon;
    bool hover,pressed,selected;
    public bool Selected {
        get{return selected;}
        set{if(selected!=value){selected=value;Invalidate();}}
    }
    public Chip(string text,Color background,EventHandler click,Symbol symbol){
        icon=symbol;Text=text;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
        BackColor=background;Cursor=Cursors.Hand;Click+=click;TabStop=false;
        UseVisualStyleBackColor=false;DoubleBuffered=true;
    }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=pressed=false;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);pressed=e.Button==MouseButtons.Left;Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}

    static void Round(Graphics g,Color c,float x,float y,float w,float h,float r){
        float d=r*2;
        using(var p=new GraphicsPath())
        using(var brush=new SolidBrush(c)){
            p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
            p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);
            p.CloseFigure();g.FillPath(brush,p);
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        g.Clear(Parent.BackColor);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        float scale=Height/32f,w=Width/scale;
        Color fg=Enabled?Color.FromArgb(235,238,244):Color.FromArgb(125,132,147);
        Color bg=BackColor;
        if(icon==Symbol.Picture){
            if(Enabled)fg=Color.White;else bg=Color.FromArgb(69,54,60);
        }
        if(selected && icon!=Symbol.Switch){
            bg=Color.FromArgb(77,48,52);fg=Color.FromArgb(255,161,151);
        }
        if(Enabled&&hover)bg=pressed?ControlPaint.Dark(bg,.1f):ControlPaint.Light(bg,.13f);
        var state=g.Save();
        g.ScaleTransform(scale,scale);
        Round(g,bg,0,0,w,32,7);
        float center=w/2;
        using(var pen=new Pen(fg,1.5f)){
            pen.LineJoin=LineJoin.Round;pen.StartCap=pen.EndCap=LineCap.Round;
            switch(icon){
                case Symbol.Switch:
                    Round(g,selected&&Enabled?Color.FromArgb(241,82,73):Color.FromArgb(83,90,104),w-40,7,32,18,9);
                    g.FillEllipse(Enabled?Brushes.White:Brushes.LightGray,w-(selected?24:38),9,14,14);
                    center=(w-40)/2;
                    break;
                case Symbol.Dropdown:
                    g.DrawLines(pen,new[]{new PointF(w-23,14),new PointF(w-19,18),new PointF(w-15,14)});
                    center=(w-18)/2;
                    break;
                case Symbol.Picture:
                    Round(g,fg,12,9,16,14,2);
                    Round(g,bg,13.4f,10.4f,13.2f,11.2f,1);
                    g.DrawLines(pen,new[]{new PointF(14,20),new PointF(18,16),new PointF(21,19),new PointF(23,17),new PointF(26,20)});
                    using(var dot=new SolidBrush(fg))g.FillEllipse(dot,21,12,2.6f,2.6f);
                    center=(w+24)/2;
                    break;
                case Symbol.Refresh:
                    g.DrawArc(pen,w/2-7,9,14,14,-8,302);
                    g.DrawLines(pen,new[]{new PointF(w/2+6,7.5f),new PointF(w/2+6,12.5f),new PointF(w/2+1,12.5f)});
                    break;
                case Symbol.Close:
                    g.DrawLine(pen,w/2-5,11,w/2+5,21);g.DrawLine(pen,w/2+5,11,w/2-5,21);
                    break;
                case Symbol.Swap:
                    pen.Color=Enabled?Color.FromArgb(163,173,193):Color.FromArgb(98,106,122);pen.Width=1.3f;
                    g.DrawLines(pen,new[]{new PointF(center-7,13),new PointF(center+7,13),new PointF(center+4,10)});
                    g.DrawLines(pen,new[]{new PointF(center+7,19),new PointF(center-7,19),new PointF(center-4,22)});
                    break;
            }
        }
        g.Restore(state);
        if(icon==Symbol.Refresh||icon==Symbol.Close||icon==Symbol.Swap)return;
        var flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(g,Text,Font,new Rectangle((int)Math.Round(center*scale-Width/2f),0,Width,Height),fg,flags);
    }
}
