using System;
using System.Drawing;
using System.Windows.Forms;

partial class Editor {
    const int NumberTool=8;
    int numberSize=24;
    Color numberColor=swatches[0];
    int PanelSize {
        get{return tool==NumberTool?numberSize:textSize;}
        set{if(tool==NumberTool)numberSize=value;else textSize=value;}
    }
    Color PanelColor {
        get{return tool==NumberTool?numberColor:textColor;}
        set{if(tool==NumberTool)numberColor=value;else textColor=value;}
    }
    Mark NumberAt(Point p){
        if(tool!=NumberTool||!area.Contains(p))return null;
        for(int i=marks.Count-1;i>=0;i--){
            Mark m=marks[i];
            if(m.deleted||m.tool!=NumberTool)continue;
            int dx=p.X-m.a.X,dy=p.Y-m.a.Y;
            if(dx*dx+dy*dy<=m.Radius*m.Radius)return m;
        }
        return null;
    }
    void PositionNumber(Point p){
        int r=selected.Radius;
        selected.a=new Point(area.Width<2*r?area.Left+area.Width/2:Math.Max(area.Left+r,Math.Min(area.Right-r,p.X)),
                             area.Height<2*r?area.Top+area.Height/2:Math.Max(area.Top+r,Math.Min(area.Bottom-r,p.Y)));
    }
    void RenumberAfter(Mark change){
        if((change.shapeTarget??change).tool!=NumberTool)return;
        int n=0;
        foreach(var m in marks)
            if(m.tool==NumberTool&&!m.deleted)m.text=(++n).ToString();
    }
    void BeginNumber(Point p){
        selected=NumberAt(p);
        if(selected==null){
            selected=new Mark{tool=NumberTool,width=1,color=numberColor,fontSize=numberSize};
            PositionNumber(p);
            Commit(selected);
        }else{
            numberColor=selected.color;numberSize=selected.fontSize;
        }
        anchor=p;prior=new Rectangle(selected.a,Size.Empty);
        moving=dragging=true;Capture=true;Invalidate();
    }
}
partial class Mark {
    public int Radius{get{return (int)Math.Ceiling(fontSize*.79);}}
    public Rectangle Circle{get{return new Rectangle(a.X-Radius,a.Y-Radius,2*Radius,2*Radius);}}
    void DrawNumber(Graphics g){
        var circle=Circle;
        using(var fill=new SolidBrush(color))g.FillEllipse(fill,circle);
        if(color==Color.White)g.DrawEllipse(Pens.Silver,circle);
        float size=fontSize*Math.Min(1f,2.15f/text.Length);
        using(var f=new Font("Segoe UI",size,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var fmt=new StringFormat(StringFormat.GenericTypographic){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
            g.DrawString(text,f,color==Color.White?Brushes.Black:Brushes.White,a,fmt);
    }
}
