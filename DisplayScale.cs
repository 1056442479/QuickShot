using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// All images, marks and input events stay in physical pixels. Only UI panels
// use 96-DPI units, mapped relative to their own monitor (including negative origins).
struct UiMap {
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point point,uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor,int kind,out uint x,out uint y);
    internal static float TestScale;
    public static float ScaleAt(Point point){
        if(TestScale>0)return TestScale;
        uint x,y;
        return GetDpiForMonitor(MonitorFromPoint(point,2),0,out x,out y)==0&&x>0?x/96f:1f;
    }
    public readonly float Scale;
    public readonly Rectangle Logical;
    readonly Point origin;
    public UiMap(Rectangle bounds,float scale){
        Scale=Math.Max(.01f,scale);
        origin=bounds.Location;
        Logical=new Rectangle(0,0,(int)Math.Floor(bounds.Width/Scale+.0001),(int)Math.Floor(bounds.Height/Scale+.0001));
    }
    public static UiMap EditorMap(Rectangle monitor,float dpi){
        return new UiMap(monitor,Math.Min(dpi,Math.Min(monitor.Width/770f,monitor.Height/410f)));
    }
    public int Px(int value){return (int)Math.Round(value*Scale);}
    public int X(int x){return (int)Math.Round((x-origin.X)/Scale);}
    public int Y(int y){return (int)Math.Round((y-origin.Y)/Scale);}
    public Rectangle Pixels(Rectangle box){
        if(box.IsEmpty)return Rectangle.Empty;
        return Rectangle.FromLTRB(origin.X+Px(box.Left),origin.Y+Px(box.Top),origin.X+Px(box.Right),origin.Y+Px(box.Bottom));
    }
    public GraphicsState Begin(Graphics g){
        if(g==null)return null;
        var state=g.Save();
        g.TranslateTransform(origin.X,origin.Y);
        g.ScaleTransform(Scale,Scale);
        return state;
    }
}

partial class Editor {
    UiMap toolsMap;
    float frameScale=1;
    readonly System.Collections.Generic.Dictionary<string,float> scales=new System.Collections.Generic.Dictionary<string,float>();
    UiMap MapAt(Point local){
        var point=new Point(local.X+screen.X,local.Y+screen.Y);
        var display=Screen.FromPoint(point);
        float dpi;
        if(!scales.TryGetValue(display.DeviceName,out dpi)){
            dpi=UiMap.ScaleAt(point);scales.Add(display.DeviceName,dpi);
        }
        var bounds=display.Bounds;
        bounds.Offset(-screen.X,-screen.Y);
        return UiMap.EditorMap(bounds,dpi);
    }
    bool NearGrip(Point q,Point p){
        int distance=Math.Max(Math.Abs(q.X-p.X),Math.Abs(q.Y-p.Y));
        return distance<=24&&distance<=MapAt(q).Px(6);
    }
    void DrawGrip(Graphics g,Point p,bool round){
        int radius=MapAt(p).Px(round?5:4);
        var r=new Rectangle(p.X-radius,p.Y-radius,2*radius,2*radius);
        if(round){g.FillEllipse(Brushes.White,r);g.DrawEllipse(Pens.DodgerBlue,r);}
        else{g.FillRectangle(Brushes.White,r);g.DrawRectangle(Pens.DodgerBlue,r);}
    }
    UiMap FloatingAt(Point point,int width,int height){
        var display=MapAt(point);
        var pos=LensBounds(new Point(display.X(point.X),display.Y(point.Y)),display.Logical,width,height);
        return new UiMap(display.Pixels(pos),display.Scale);
    }
    UiMap ViewMap(){
        return UiMap.EditorMap(ClientRectangle,MapAt(Point.Empty).Scale);
    }
    int SliderX(int id,int x,int inset,int steps){
        var r=buttons[id];
        int margin=toolsMap.Px(inset);
        return (int)Math.Round((x-r.Left-margin)*(double)steps/Math.Max(1,r.Width-2*margin));
    }
}
