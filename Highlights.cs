using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Mark {
    public bool IsHighlight {get{return tool==Editor.HighlightTool;}}
}

partial class Editor {
    internal const int HighlightTool=19;
    const int HighlightShade=20;
    bool highlightCircle=true,shadeSliding;
    int liveShade;
    int Shade {
        get {
            if(shadeSliding)return liveShade;
            for(int i=marks.Count-1;i>=0;i--)
                if(marks[i].tool==HighlightShade)return marks[i].width;
            return 37;
        }
    }
    // All highlights share one shade. Overlapping openings stay bright.
    void PaintHighlights(Graphics g){
        using(var holes=new GraphicsPath(FillMode.Winding)){
            foreach(var m in marks)AddOpening(holes,m);
            AddOpening(holes,draft);
            if(holes.PointCount==0)return;
            var state=g.Save();
            g.SetClip(holes,CombineMode.Exclude);
            using(var brush=new SolidBrush(Color.FromArgb((Shade*255+50)/100,Color.Black)))
                g.FillRectangle(brush,area);
            g.Restore(state);
        }
    }
    static void AddOpening(GraphicsPath path,Mark m){
        if(m==null||!m.IsHighlight||m.deleted||m.Bounds.Width<1||m.Bounds.Height<1)return;
        if(m.solid)path.AddEllipse(m.Bounds);else path.AddRectangle(m.Bounds);
    }
    void HighlightPanel(Graphics g,int center,int y,bool above,Rectangle monitor){
        int x=Math.Max(monitor.Left,Math.Min(center-181,monitor.Right-362));
        int top=above?y-65:y+62;
        palette=new Rectangle(x,top,362,55);
        buttons[90]=new Rectangle(x+18,top+11,34,33);
        buttons[91]=new Rectangle(x+58,top+11,34,33);
        buttons[92]=new Rectangle(x+172,top+10,140,35);
        if(g==null)return;
        PanelBox(g,palette);
        for(int i=0;i<2;i++){
            var r=buttons[90+i];
            if(highlightCircle==(i==1)||hover==90+i)Box(g,r,Color.FromArgb(233,235,238),9);
            using(var pen=new Pen(ink,1.5f)){
                if(i==0)g.DrawRectangle(pen,r.X+10,r.Y+9,14,14);
                else g.DrawEllipse(pen,r.X+9,r.Y+8,16,16);
            }
        }
        g.DrawLine(Pens.Gainsboro,x+107,top+16,x+107,top+39);
        Label(g,"透明度",new Rectangle(x+111,top,60,55),ink,15);
        int value=Shade,cx=x+182+(int)Math.Round(value*1.2);
        Box(g,new Rectangle(x+182,top+25,120,5),Color.FromArgb(231,233,236),5);
        g.FillEllipse(Brushes.Gainsboro,cx-10,top+19,21,21);
        g.FillEllipse(Brushes.White,cx-10,top+17,20,20);
        g.DrawEllipse(Pens.Gainsboro,cx-10,top+17,20,20);
        Label(g,value.ToString(),new Rectangle(x+312,top,42,55),ink,14);
    }
    void SlideShade(int x){
        liveShade=Math.Max(0,Math.Min(100,(int)Math.Round((x-buttons[92].Left-10)/1.2)));
        Invalidate();
    }
    void HighlightClick(int id,int x){
        if(id==92){shadeSliding=true;Capture=true;SlideShade(x);return;}
        Capture=false;highlightCircle=id==91;
        if(ShapeSelected&&selected.IsHighlight&&selected.solid!=highlightCircle){
            var old=selected.Snapshot();selected.solid=highlightCircle;Commit(old);
        }
        Invalidate();
    }
}
