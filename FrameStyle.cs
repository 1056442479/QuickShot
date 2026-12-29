using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.IO;

static class FrameStyle {
    public const int Padding=24;
    public static int Limit(Rectangle r){return Math.Min(100,Math.Min(r.Width,r.Height)/2);}
    public static void Shadow(Graphics g,Rectangle r,int radius){
        var state=g.Save();
        using(var path=Mark.Round(r,2*radius))g.SetClip(path,CombineMode.Exclude);
        r.Offset(0,5);
        for(int i=18;i>=0;i--){
            int alpha=(int)Math.Round(9*Math.Exp(-i*i/105.0));
            if(alpha==0)continue;
            using(var brush=new SolidBrush(Color.FromArgb(alpha,5,12,25)))
            using(var path=Mark.Round(Rectangle.Inflate(r,i,i),2*(radius+i)))g.FillPath(brush,path);
        }
        g.Restore(state);
    }
    public static Bitmap Render(Bitmap image,int radius,bool shadow){
        int pad=shadow?Padding:0;
        var rect=new Rectangle(pad,pad,image.Width,image.Height);
        radius=Math.Min(radius,Limit(rect));
        var output=new Bitmap(image.Width+pad*2,image.Height+pad*2,PixelFormat.Format32bppArgb);
        using(var g=Graphics.FromImage(output)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            if(shadow)Shadow(g,rect,radius);
            if(radius==0)g.DrawImageUnscaled(image,pad,pad);
            else using(var fill=new TextureBrush(image,WrapMode.Clamp))
            using(var path=Mark.Round(rect,radius*2)){
                fill.TranslateTransform(pad,pad);
                g.FillPath(fill,path);
            }
        }
        return output;
    }
    public static Bitmap White(Bitmap image){
        var output=new Bitmap(image.Width,image.Height,PixelFormat.Format32bppRgb);
        using(var g=Graphics.FromImage(output)){g.Clear(Color.White);g.DrawImageUnscaled(image,0,0);}
        return output;
    }
    public static void Copy(Bitmap image){
        if(!Image.IsAlphaPixelFormat(image.PixelFormat)){Clipboard.SetImage(image);return;}
        using(var flat=White(image))
        using(var png=new MemoryStream()){
            image.Save(png,ImageFormat.Png);png.Position=0;
            var data=new DataObject();
            data.SetData("PNG",false,png);
            data.SetData(DataFormats.Bitmap,true,flat);
            Clipboard.SetDataObject(data,true,5,80);
        }
    }
}

partial class Editor {
    int corner;
    bool shadow,slidingCorner;
    Rectangle frameBar,cornerRail,shadowButton;
    int Radius {get{return Math.Min(corner,FrameStyle.Limit(area));}}
    void FramePanel(Graphics g){
        frameBar=Rectangle.Empty;
        if(area.Width<3||area.Height<3||DrawingCrop)return;
        LayoutFrame(g,longEdit?ViewMap():MapAt(area.Location));
    }
    void LayoutFrame(Graphics g,UiMap map){
        frameScale=map.Scale;
        var monitor=map.Logical;
        int x=Math.Max(0,Math.Min(map.X(area.Left),monitor.Width-412));
        int top=map.Y(area.Top);
        int y=longEdit?9:top>=42?top-42:top+9;
        y=Math.Max(0,Math.Min(y,monitor.Height-32));
        var panel=new Rectangle(x,y,412,32);
        var actual=map.Pixels(panel);
        if(actual.IntersectsWith(bar)||actual.IntersectsWith(palette)){
            int above=map.Y(Math.Min(bar.Top,palette.IsEmpty?bar.Top:palette.Top))-41;
            y=above>=0?above:Math.Min(monitor.Height-32,map.Y(Math.Max(bar.Bottom,palette.Bottom))+9);
            panel.Y=y;
        }
        frameBar=map.Pixels(panel);
        var rail=new Rectangle(x+158,y+14,120,4);
        cornerRail=map.Pixels(rail);
        shadowButton=map.Pixels(new Rectangle(x+320,y,92,32));
        if(g==null)return;
        var state=map.Begin(g);
        PanelBox(g,panel);
        Label(g,area.Width+" × "+area.Height,new Rectangle(x+2,y,110,32),ink,14);
        Label(g,"圆角",new Rectangle(x+109,y,38,32),ink,14);
        Box(g,rail,Color.FromArgb(230,232,235),4);
        int pos=rail.Left+(int)Math.Round((double)Radius*rail.Width/FrameStyle.Limit(area));
        if(pos>rail.Left)Box(g,new Rectangle(rail.Left,y+14,pos-rail.Left,4),blue,4);
        g.FillEllipse(Brushes.Gainsboro,pos-10,y+7,21,21);
        g.FillEllipse(Brushes.White,pos-10,y+6,20,20);
        g.DrawEllipse(Pens.Gainsboro,pos-10,y+6,20,20);
        Label(g,Radius.ToString(),new Rectangle(x+288,y,34,32),ink,14);
        Label(g,"阴影",new Rectangle(x+324,y,39,32),ink,14);
        Box(g,new Rectangle(x+367,y+6,35,20),shadow?blue:Color.FromArgb(207,212,222),20);
        g.FillEllipse(Brushes.White,x+(shadow?384:369),y+8,16,16);
        g.Restore(state);
    }
    void ChangeRadius(int x){
        double fraction=Math.Max(0,Math.Min(1,(x-cornerRail.Left)/(double)cornerRail.Width));
        corner=(int)Math.Round(FrameStyle.Limit(area)*fraction);
        Invalidate();
    }
    bool FrameClick(Point p){
        FramePanel(null);
        if(!frameBar.Contains(p))return false;
        if(Rectangle.Inflate(cornerRail,(int)(11*frameScale),(int)(13*frameScale)).Contains(p)){
            slidingCorner=true;Capture=true;ChangeRadius(p.X);
        }else{
            Capture=false;
            if(shadowButton.Contains(p)){shadow=!shadow;Invalidate();}
        }
        return true;
    }
}
