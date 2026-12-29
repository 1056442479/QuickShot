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
                Cursor.Position=PointToScreen(p);MoveSample(PointToClient(Cursor.Position));
            }
        }
        return true;
    }
    void MoveSample(Point point){
        if(sample==point)return;
        var box=new Rectangle(-12,-12,258,256);
        Invalidate(FloatingAt(sample,234,232).Pixels(box));
        sample=point;
        Invalidate(FloatingAt(point,234,232).Pixels(box));
    }
    void PaintPicker(Graphics g){
        var p=sample;
        if(!new Rectangle(Point.Empty,source.Size).Contains(p))return;
        var map=FloatingAt(p,234,232);
        var state=map.Begin(g);
        int x=0,y=0;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        PanelBox(g,new Rectangle(x,y,234,232));
        var c=source.GetPixel(p.X,p.Y);
        int gx=x+13,gy=y+12;
        g.Restore(state);
        PixelGrid(g,p,map.Pixels(new Rectangle(gx,gy,204,108)),12);
        state=map.Begin(g);
        Box(g,new Rectangle(x+13,y+133,44,44),Color.Gainsboro,12);
        Box(g,new Rectangle(x+14,y+134,42,42),c,11);
        using(var font=new Font("Consolas",17,FontStyle.Bold,GraphicsUnit.Pixel))
            g.DrawString(ColorCode(c,false),font,Brushes.MidnightBlue,x+65,y+130);
        using(var font=new Font("Segoe UI",14,GraphicsUnit.Pixel))
            g.DrawString(ColorCode(c,true),font,Brushes.DarkSlateGray,x+66,y+153);
        g.DrawLine(Pens.Gainsboro,x+12,y+185,x+222,y+185);
        Label(g,"单击 / C 复制 HEX    R 复制 RGB",new Rectangle(x,y+188,234,21),ink,13);
        Label(g,"方向键微调    Esc 退出",new Rectangle(x,y+208,234,19),Color.SlateGray,12);
        g.Restore(state);
    }
}
