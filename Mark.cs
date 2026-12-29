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
                case 0:if(r.Width*r.Height>0)using(var path=Round(r,10))g.DrawPath(p,path);break;
                case 1:if(r.Width*r.Height>0)g.DrawEllipse(p,r);break;
                case 2:using(var cap=new AdjustableArrowCap(4,6,true)){p.CustomEndCap=cap;g.DrawLine(p,a,b);}break;
                case 3:if(points.Count>1)g.DrawLines(p,points.ToArray());break;
                case 4:using(var f=Font())g.DrawString(text,f,brush,a);break;
                case 5:
                case 6:
                    int d=width*3;
                    var old=g.SmoothingMode;g.SmoothingMode=SmoothingMode.None;
                    var cells=new HashSet<Point>();
                    if(tool==5){
                        r.Intersect(new Rectangle(Point.Empty,source.Size));
                        for(int x=r.Left;x<r.Right;x+=d)for(int y=r.Top;y<r.Bottom;y+=d){
                            brush.Color=source.GetPixel(x,y);g.FillRectangle(brush,x,y,Math.Min(d,r.Right-x),Math.Min(d,r.Bottom-y));
                        }
                    }else{
                        foreach(var point in points)for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++){
                            Point q=new Point((point.X/d+i)*d,(point.Y/d+j)*d);
                            if(q.X>=0&&q.Y>=0&&q.X<source.Width&&q.Y<source.Height&&cells.Add(q)){
                                brush.Color=source.GetPixel(q.X,q.Y);g.FillRectangle(brush,q.X,q.Y,d,d);
                            }
                        }
                    }
                    g.SmoothingMode=old;break;
            }
        }
    }
}
