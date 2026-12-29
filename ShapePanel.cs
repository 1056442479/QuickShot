using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Mark {
    public bool solid;
    public bool Segment {get{return tool==2||tool==11;}}
    public GraphicsPath ArrowPath(){
        var path=new GraphicsPath();
        float dx=b.X-a.X,dy=b.Y-a.Y;
        float length=(float)Math.Sqrt(dx*dx+dy*dy);
        if(length<1)return path;
        float head=Math.Min(width*10f,length*.33f);
        float neck=length-head,wing=head*.58f;
        path.AddPolygon(new[]{new PointF(0,0),new PointF(neck,-wing*.5f),
            new PointF(neck,-wing),new PointF(length,0),new PointF(neck,wing),new PointF(neck,wing*.5f)});
        using(var matrix=new Matrix(dx/length,dy/length,-dy/length,dx/length,a.X,a.Y))path.Transform(matrix);
        return path;
    }
}
partial class Editor {
    bool shapeFill,arrowFill=true,styleSliding;
    Mark styleBefore;
    bool ShapeTool {get{return tool==0||tool==1||tool==2||tool==11;}}
    bool Filled {get{return tool==2?arrowFill:shapeFill;}}
    void ShapePanel(Graphics g,int x,int y,bool above){
        int top=above?y-65:y+62;
        var panel=new Rectangle(x,top,570,55);
        var tray=new Rectangle(x+260,top+(above?-62:64),310,52);
        palette=showColors?Rectangle.Union(panel,tray):panel;
        buttons[75]=new Rectangle(x+311,top+10,140,35);
        buttons[76]=new Rectangle(x+500,top+10,52,34);
        if(g!=null){
            PanelBox(g,panel);
            foreach(int offset in new[]{147,251,484})g.DrawLine(Pens.Gainsboro,x+offset,top+16,x+offset,top+39);
            Label(g,"粗细",new Rectangle(x+258,top,49,55),ink,15);
            Box(g,new Rectangle(x+321,top+25,120,5),Color.FromArgb(231,233,236),5);
            int cx=x+321+(int)Math.Round((weight-1)*120.0/23);
            g.FillEllipse(Brushes.Gainsboro,cx-10,top+19,21,21);
            g.FillEllipse(Brushes.White,cx-10,top+17,20,20);
            g.DrawEllipse(Pens.Gainsboro,cx-10,top+17,20,20);
            Label(g,weight.ToString(),new Rectangle(x+448,top,32,55),ink,14);
            Box(g,buttons[76],Color.FromArgb(237,238,241),9);
            Box(g,new Rectangle(x+506,top+17,20,20),colors[hue],5);
            using(var pen=new Pen(ink,1.6f))g.DrawLines(pen,new[]{new Point(x+532,top+25),new Point(x+536,top+29),new Point(x+540,top+25)});
            if(showColors)PanelBox(g,tray);
        }
        for(int i=0;i<5;i++){
            var r=new Rectangle(x+(i<3?17+42*i:165+42*(i-3)),top+11,34,33);
            if(tool==11&&i>=3)continue;
            buttons[70+i]=r;
            if(g==null)continue;
            bool active=i==0&&tool==0||i==1&&tool==1||i==2&&tool==11||i>=3&&Filled==(i==4);
            if(active||hover==70+i)Box(g,r,Color.FromArgb(233,235,238),9);
            int a=r.Left+10,b=r.Top+9;
            using(var p=new Pen(ink,1.6f)){
                if(i==0)g.DrawRectangle(p,a,b,14,14);
                if(i==1)g.DrawEllipse(p,a-1,b-1,16,16);
                if(i==2)g.DrawLine(p,a,b+14,a+14,b);
                if(i==3)g.FillEllipse(Brushes.Black,a+5,b+5,4,4);
                if(i==4)Box(g,new Rectangle(a,b,15,15),ink,3);
            }
        }
        if(!showColors)return;
        for(int i=0;i<7;i++){
            var r=new Rectangle(tray.X+14+i*40,tray.Y+10,32,32);
            buttons[80+i]=r;
            if(g==null)continue;
            if(i==hue||hover==80+i)Box(g,r,Color.FromArgb(232,234,238),9);
            var tile=Rectangle.Inflate(r,-6,-6);
            Box(g,tile,colors[i],5);
            if(colors[i]==Color.White)g.DrawRectangle(Pens.Silver,tile);
        }
    }
    void ShapeStyleClick(int id,int x){
        if(id==75){
            styleBefore=ShapeSelected?selected.Snapshot():null;
            styleSliding=true;Capture=true;SlideWidth(x);return;
        }
        Capture=false;
        if(id==76)showColors=!showColors;
        else{
            showColors=false;
            if(id<=72){
                int next=new[]{0,1,11}[id-70];
                if(next!=tool)selected=null;
                tool=next;
            }else if(id>=80)Action(20+id-80);
            else{
                bool fill=id==74;
                if(tool==2)arrowFill=fill;else shapeFill=fill;
                if(ShapeSelected&&selected.solid!=fill){Commit(selected.Snapshot());selected.solid=fill;}
            }
        }
        Invalidate();
    }
    void SlideWidth(int x){
        int n=Math.Max(1,Math.Min(24,1+SliderX(75,x,10,23)));
        if(weight==n)return;
        weight=n;if(ShapeSelected)selected.width=n;Invalidate();
    }
    void EndWidth(){
        styleSliding=false;
        if(styleBefore!=null&&styleBefore.IsChanged())Commit(styleBefore);
        styleBefore=null;
    }
    static readonly Cursor[] resizeCursors={Cursors.SizeNWSE,Cursors.SizeNS,Cursors.SizeNESW,Cursors.SizeWE,Cursors.SizeWE,Cursors.SizeNESW,Cursors.SizeNS,Cursors.SizeNWSE};
    Cursor PointerAt(Point p,int hit){
        if(hit==GripHit)return Cursors.SizeAll;
        if(frameBar.Contains(p)||hit>=0)return Cursors.Hand;
        if(hit==-2)return Cursors.Default;
        if(NumberAt(p)!=null||TextAt(p)>=0)return Cursors.SizeAll;
        var shape=ShapeCursor(p);
        if(shape!=null)return shape;
        Mark mask;int grip=MaskHit(p,out mask);
        if(grip>=0)return grip==8?Cursors.SizeAll:resizeCursors[grip];
        int edge=HandleAt(p);
        if(edge>=0)return resizeCursors[edge];
        return area.Contains(p)&&tool==-1?Cursors.SizeAll:Cursors.Cross;
    }
}
