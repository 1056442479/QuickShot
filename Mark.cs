using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
partial class Mark {
    public int tool,width,fontSize=18;
    public Color color;
    public Point a,b;
    public string text;
    public List<Point> points=new List<Point>();
    public Rectangle Bounds{get{return Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y));}}
    public static GraphicsPath Round(Rectangle r,int d){
        var p=new GraphicsPath();d=Math.Min(d,Math.Min(r.Width,r.Height));
        if(d<2){p.AddRectangle(r);return p;}
        p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
    }
    public static Font TextFont(int size){return new Font("Microsoft YaHei UI",size,FontStyle.Regular,GraphicsUnit.Pixel);}
    public Font Font(){return TextFont(fontSize);}
    public void Draw(Graphics g,Bitmap source){
        if(tool==8){DrawNumber(g);return;}
        var r=Bounds;
        using(var p=new Pen(color,width))using(var brush=new SolidBrush(color)){
            p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
            switch(tool){
                case 0:if(r.Width*r.Height>0){if(solid)g.FillRectangle(brush,r);else{p.LineJoin=LineJoin.Miter;g.DrawRectangle(p,r);}}break;
                case 1:if(r.Width*r.Height>0){if(solid)g.FillEllipse(brush,r);else g.DrawEllipse(p,r);}break;
                case 11:g.DrawLine(p,a,b);break;
                case 2:if(solid){if(a!=b)using(var path=ArrowPath())g.FillPath(brush,path);break;}
                    using(var cap=new AdjustableArrowCap(4,6,true)){p.CustomEndCap=cap;g.DrawLine(p,a,b);}break;
                case 3:if(points.Count>1)g.DrawLines(p,points.ToArray());break;
                case 4:using(var f=Font())g.DrawString(text,f,brush,a);break;
                case 5:case 6:DrawMask(g,source);break;
            }
        }
    }
}
