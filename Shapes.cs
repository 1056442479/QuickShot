using System;
using System.Drawing;
using System.Windows.Forms;

partial class Mark {
    public bool IsShape {get{return IsHighlight||tool==0||tool==1||Segment;}}
    public bool deleted;
    public Mark shapeTarget;

    // Swap the saved geometry/style with the live object on undo and redo.
    public Mark Snapshot(){
        return new Mark{tool=10,shapeTarget=this,a=a,b=b,width=width,color=color,deleted=deleted,solid=solid};
    }
    public bool IsChanged(){
        var m=shapeTarget;
        return m.a!=a||m.b!=b||m.width!=width||m.color!=color||m.deleted!=deleted||m.solid!=solid;
    }
    public void SwapShape(){
        if(shapeTarget==null)return;
        var m=shapeTarget;
        var old=m.Snapshot();
        m.a=a;m.b=b;m.width=width;m.color=color;m.deleted=deleted;m.solid=solid;
        a=old.a;b=old.b;width=old.width;color=old.color;deleted=old.deleted;solid=old.solid;
    }
}
partial class Editor {
    Mark beforeShape;
    int shapeGrip;
    bool ShapeSelected {get{return selected!=null&&selected.IsShape&&!selected.deleted;}}
    Point[] Grips(Mark m){return m.Segment?new[]{m.a,m.b}:Handles(m.Bounds);}
    void DrawShapeSelection(Graphics g){
        foreach(var p in Grips(selected)){
            g.FillEllipse(Brushes.White,p.X-5,p.Y-5,10,10);
            g.DrawEllipse(Pens.DodgerBlue,p.X-5,p.Y-5,10,10);
        }
    }
    static bool OnArrow(Mark m,Point p){
        if(m.tool==2&&m.solid)using(var path=m.ArrowPath())if(path.IsVisible(p))return true;
        double dx=m.b.X-m.a.X,dy=m.b.Y-m.a.Y;
        double len=dx*dx+dy*dy;
        if(len==0)return false;
        double t=Math.Max(0,Math.Min(1,((p.X-m.a.X)*dx+(p.Y-m.a.Y)*dy)/len));
        double x=p.X-m.a.X-t*dx,y=p.Y-m.a.Y-t*dy;
        double tol=Math.Max(6,m.width+2);
        if(m.tool==2&&!m.solid&&(1-t)*Math.Sqrt(len)<6*m.width)tol=Math.Max(tol,2*m.width);
        return x*x+y*y<=tol*tol;
    }
    int ShapeHit(Point p,out Mark target){
        target=null;
        if((tool!=-1&&!ShapeTool&&tool!=HighlightTool)||!area.Contains(p))return -1;
        if(ShapeSelected){
            int h=0;
            foreach(var q in Grips(selected)){
                if(Math.Abs(q.X-p.X)<=6&&Math.Abs(q.Y-p.Y)<=6){target=selected;return h;}
                h++;
            }
        }
        Mark inside=null;
        for(int i=marks.Count-1;i>=0;i--){
            var m=marks[i];
            if(!m.IsShape||m.deleted)continue;
            if(tool!=-1&&m.IsHighlight!=(tool==HighlightTool))continue;
            if(m.Segment){
                if(!OnArrow(m,p))continue;
                target=m;
                if(Math.Abs(m.a.X-p.X)<=6&&Math.Abs(m.a.Y-p.Y)<=6)return 0;
                if(Math.Abs(m.b.X-p.X)<=6&&Math.Abs(m.b.Y-p.Y)<=6)return 1;
                return 8;
            }
            int pad=5+m.width/2;
            if(!Rectangle.Inflate(m.Bounds,pad,pad).Contains(p))continue;
            if(m.tool==1||m.IsHighlight&&m.solid){
                var box=m.Bounds;
                if(box.Width<1||box.Height<1)continue;
                double x=2.0*(p.X-box.X)/box.Width-1,y=2.0*(p.Y-box.Y)/box.Height-1;
                double d=Math.Sqrt(x*x+y*y);
                if(Math.Abs(d-1)<=2.0*pad/Math.Min(box.Width,box.Height)){target=m;return 8;}
                if(d>=1)continue;
            }else if(!Rectangle.Inflate(m.Bounds,-pad,-pad).Contains(p)){target=m;return 8;}
            if(inside==null&&(m==selected||!ShapeTool||tool==m.tool))inside=m;
        }
        target=inside;return inside==null?-1:8;
    }
    Cursor ShapeCursor(Point p){
        Mark m;int h=ShapeHit(p,out m);
        if(h<0)return null;
        if(h==8)return Cursors.SizeAll;
        if(m.Segment)return Cursors.Cross;
        return new[]{Cursors.SizeNWSE,Cursors.SizeNS,Cursors.SizeNESW,Cursors.SizeWE,Cursors.SizeWE,Cursors.SizeNESW,Cursors.SizeNS,Cursors.SizeNWSE}[h];
    }
    bool BeginShape(Point p){
        Mark m;shapeGrip=ShapeHit(p,out m);
        if(shapeGrip<0)return false;
        selected=m;tool=m.tool;
        if(m.IsHighlight)highlightCircle=m.solid;
        else{
            if(tool==2)arrowFill=m.solid;else if(tool!=11)shapeFill=m.solid;
            weight=m.width;hue=Math.Max(0,Array.IndexOf(colors,m.color));
        }
        var next=shapeGrip==8?Cursors.SizeAll:m.Segment?Cursors.Cross:resizeCursors[shapeGrip];
        if(Cursor!=next)Cursor=next;
        beforeShape=m.Snapshot();anchor=p;Capture=true;Invalidate();return true;
    }
    void AdjustShape(Point p){
        var s=beforeShape;
        int dx=p.X-anchor.X,dy=p.Y-anchor.Y;
        var r=s.Bounds;
        if(shapeGrip==8){
            dx=Math.Max(area.Left-r.Left,Math.Min(area.Right-1-r.Right,dx));
            dy=Math.Max(area.Top-r.Top,Math.Min(area.Bottom-1-r.Bottom,dy));
            selected.a=new Point(s.a.X+dx,s.a.Y+dy);
            selected.b=new Point(s.b.X+dx,s.b.Y+dy);
        }else if(selected.Segment){
            Point q=shapeGrip==0?s.a:s.b;
            q.Offset(dx,dy);q=ShapePoint(q);
            if(shapeGrip==0&&q!=s.b)selected.a=q;
            if(shapeGrip==1&&q!=s.a)selected.b=q;
        }else{
            int h=shapeGrip,l=r.Left,t=r.Top,u=r.Right,v=r.Bottom;
            if(h==0||h==3||h==5)l=Math.Max(area.Left,Math.Min(u-1,l+dx));
            if(h==2||h==4||h==7)u=Math.Min(area.Right-1,Math.Max(l+1,u+dx));
            if(h<=2)t=Math.Max(area.Top,Math.Min(v-1,t+dy));
            if(h>=5)v=Math.Min(area.Bottom-1,Math.Max(t+1,v+dy));
            selected.a=new Point(l,t);selected.b=new Point(u,v);
        }
        Invalidate();
    }
    Point ShapePoint(Point p){
        return new Point(Math.Max(area.Left,Math.Min(area.Right-1,p.X)),Math.Max(area.Top,Math.Min(area.Bottom-1,p.Y)));
    }
    void FinishShape(){
        var change=beforeShape;beforeShape=null;
        if(change!=null&&change.IsChanged())Commit(change);
    }
}
