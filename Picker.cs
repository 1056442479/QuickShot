using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Editor {
    bool picking;
    Point sample;
    public static Editor Picker(Bitmap desktop,Rectangle bounds,Point cursor){
        var editor=new Editor(desktop,bounds,false);
        editor.picking=true;
        editor.sample=new Point(cursor.X-bounds.X,cursor.Y-bounds.Y);
        editor.Text="QuickShot  ·  屏幕取色";
        return editor;
    }
    static string ColorCode(Color c,bool rgb){
        return rgb?string.Format("rgb({0}, {1}, {2})",c.R,c.G,c.B):string.Format("#{0:X2}{1:X2}{2:X2}",c.R,c.G,c.B);
    }
    void Pick(Point p,bool rgb){
        if(!new Rectangle(Point.Empty,source.Size).Contains(p))return;
        string code=ColorCode(source.GetPixel(p.X,p.Y),rgb);
        try{Clipboard.SetText(code);}
        catch(Exception ex){QuickShot.Error(ex);return;}
        Close();QuickShot.ColorCopied(code);
    }
    bool PickerKey(Keys key){
        if(key==Keys.Escape){Close();return true;}
        if(key==Keys.Enter||key==Keys.C||key==(Keys.Control|Keys.C)||key==Keys.R){
            Pick(sample,key==Keys.R);return true;
        }
        if(key==Keys.Left||key==Keys.Right||key==Keys.Up||key==Keys.Down){
            var p=sample;
            p.Offset(key==Keys.Left?-1:key==Keys.Right?1:0,key==Keys.Up?-1:key==Keys.Down?1:0);
            if(new Rectangle(Point.Empty,source.Size).Contains(p)){
                Cursor.Position=PointToScreen(p);sample=PointToClient(Cursor.Position);Invalidate();
            }
        }
        return true;
    }
    void PaintPicker(Graphics g){
        var p=sample;
        if(!new Rectangle(Point.Empty,source.Size).Contains(p))return;
        var monitor=Screen.FromPoint(PointToScreen(p)).Bounds;
        monitor.Offset(-screen.X,-screen.Y);
        int x=p.X+22,y=p.Y+22;
        if(x+238>monitor.Right)x=p.X-258;
        if(y+236>monitor.Bottom)y=p.Y-256;
        x=Math.Max(monitor.Left,x);y=Math.Max(monitor.Top,y);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        PanelBox(g,new Rectangle(x,y,234,232));
        var c=source.GetPixel(p.X,p.Y);
        int gx=x+13,gy=y+12;
        g.SmoothingMode=SmoothingMode.None;
        using(var grid=new Pen(Color.FromArgb(38,40,50,70)))
        for(int j=-4;j<=4;j++)for(int i=-8;i<=8;i++){
            var q=new Point(p.X+i,p.Y+j);
            var r=new Rectangle(gx+(i+8)*12,gy+(j+4)*12,12,12);
            Color pixel=new Rectangle(Point.Empty,source.Size).Contains(q)?source.GetPixel(q.X,q.Y):Color.Gainsboro;
            using(var brush=new SolidBrush(pixel))g.FillRectangle(brush,r);
            g.DrawRectangle(grid,r);
        }
        g.DrawRectangle(Pens.Black,gx+94,gy+46,16,16);
        g.DrawRectangle(Pens.White,gx+95,gy+47,14,14);
        g.DrawRectangle(Pens.Black,gx+96,gy+48,12,12);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        Box(g,new Rectangle(x+13,y+133,44,44),Color.Gainsboro,12);
        Box(g,new Rectangle(x+14,y+134,42,42),c,11);
        using(var font=new Font("Consolas",17,FontStyle.Bold,GraphicsUnit.Pixel))
            g.DrawString(ColorCode(c,false),font,Brushes.MidnightBlue,x+65,y+130);
        using(var font=new Font("Segoe UI",14,GraphicsUnit.Pixel))
            g.DrawString(ColorCode(c,true),font,Brushes.DarkSlateGray,x+66,y+153);
        g.DrawLine(Pens.Gainsboro,x+12,y+185,x+222,y+185);
        Label(g,"单击 / C 复制 HEX    R 复制 RGB",new Rectangle(x,y+188,234,21),ink,13);
        Label(g,"方向键微调    Esc 退出",new Rectangle(x,y+208,234,19),Color.SlateGray,12);
    }
}
