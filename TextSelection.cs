using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Editor {
    Mark selected;
    Point? inputDown;

    Rectangle TextBounds(Mark m){
        using(var g=Graphics.FromImage(source))
        using(var f=m.Font()){
            return new Rectangle(m.a,Size.Ceiling(g.MeasureString(m.text,f)));
        }
    }
    int TextAt(Point p){
        if((tool!=4&&tool!=-1)||!area.Contains(p))return -1;
        for(int i=marks.Count-1;i>=0;i--){
            var m=marks[i];
            if(!m.deleted&&m.tool==4&&m!=writing&&Rectangle.Inflate(TextBounds(m),3,3).Contains(p))return i;
        }
        return -1;
    }
    void SelectTextMark(Mark m){
        selected=m;
        if(m!=null){tool=4;textSize=m.fontSize;textColor=m.color;}
        Invalidate();
    }
    void DrawSelection(Graphics g){
        if(selected==null||input!=null)return;
        if(ShapeSelected){DrawShapeSelection(g);return;}
        if(selected.tool==NumberTool){
            using(var outline=new Pen(blue,1){DashStyle=DashStyle.Dash})g.DrawEllipse(outline,Rectangle.Inflate(selected.Circle,3,3));
            return;
        }
        var box=Rectangle.Inflate(TextBounds(selected),3,2);
        using(var p=new Pen(blue,1){DashStyle=DashStyle.Dash})g.DrawRectangle(p,box);
    }
    void BeginTextMove(int index,Point start){
        SelectTextMark(marks[index]);
        anchor=start;
        edit=index;
        prior=TextBounds(selected);
        moving=dragging=true;
        resize=-1;
        Cursor=Cursors.SizeAll;
        Capture=true;
    }
    void PositionText(Point origin,Size size){
        selected.a=new Point(Math.Max(area.Left,Math.Min(area.Right-size.Width,origin.X)),
                             Math.Max(area.Top,Math.Min(area.Bottom-size.Height,origin.Y)));
    }
    void InputMove(object sender,MouseEventArgs e){
        if(!inputDown.HasValue||e.Button!=MouseButtons.Left||string.IsNullOrWhiteSpace(input.Text))return;
        Point p=PointToClient(input.PointToScreen(e.Location));
        Point start=inputDown.Value;
        if(Math.Abs(p.X-start.X)<SystemInformation.DragSize.Width&&Math.Abs(p.Y-start.Y)<SystemInformation.DragSize.Height)return;
        EndText(false);
        BeginTextMove(marks.IndexOf(selected),start);
        OnMouseMove(new MouseEventArgs(MouseButtons.Left,1,p.X,p.Y,0));
    }
}
