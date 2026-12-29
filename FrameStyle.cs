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
        var monitor=Screen.FromPoint(PointToScreen(area.Location)).Bounds;
        monitor.Offset(-screen.X,-screen.Y);
        int x=Math.Max(monitor.Left,Math.Min(area.Left,monitor.Right-412));
        int y=area.Top-42;
        if(y<monitor.Top)y=area.Top+9;
        if(longEdit){y=9;x=Math.Max(0,Math.Min(Width-412,area.X));}
        frameBar=new Rectangle(x,y,412,32);
        if(frameBar.IntersectsWith(bar)||frameBar.IntersectsWith(palette)){
            y=Math.Min(bar.Top,palette.IsEmpty?bar.Top:palette.Top)-41;
            if(y<monitor.Top)y=area.Top+9;
            frameBar.Y=y;
        }
        cornerRail=new Rectangle(x+158,y+14,120,4);
        shadowButton=new Rectangle(x+320,y,92,32);
        if(g==null)return;
        PanelBox(g,frameBar);
        Label(g,area.Width+" × "+area.Height,new Rectangle(x+2,y,110,32),ink,14);
        Label(g,"圆角",new Rectangle(x+109,y,38,32),ink,14);
        Box(g,cornerRail,Color.FromArgb(230,232,235),4);
        int pos=cornerRail.Left+(int)Math.Round((double)Radius*cornerRail.Width/FrameStyle.Limit(area));
        if(pos>cornerRail.Left)Box(g,new Rectangle(cornerRail.Left,y+14,pos-cornerRail.Left,4),blue,4);
        g.FillEllipse(Brushes.Gainsboro,pos-10,y+7,21,21);
        g.FillEllipse(Brushes.White,pos-10,y+6,20,20);
        g.DrawEllipse(Pens.Gainsboro,pos-10,y+6,20,20);
        Label(g,Radius.ToString(),new Rectangle(x+288,y,34,32),ink,14);
        Label(g,"阴影",new Rectangle(x+324,y,39,32),ink,14);
        Box(g,new Rectangle(x+367,y+6,35,20),shadow?blue:Color.FromArgb(207,212,222),20);
        g.FillEllipse(Brushes.White,x+(shadow?384:369),y+8,16,16);
    }
    void ChangeRadius(int x){
        double fraction=Math.Max(0,Math.Min(1,(x-cornerRail.Left)/(double)cornerRail.Width));
        corner=(int)Math.Round(FrameStyle.Limit(area)*fraction);
        Invalidate();
    }
    bool FrameClick(Point p){
        FramePanel(null);
        if(!frameBar.Contains(p))return false;
        if(Rectangle.Inflate(cornerRail,11,13).Contains(p)){
            slidingCorner=true;Capture=true;ChangeRadius(p.X);
        }else{
            Capture=false;
            if(shadowButton.Contains(p)){shadow=!shadow;Invalidate();}
        }
        return true;
    }
}
