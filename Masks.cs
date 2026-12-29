using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

partial class Mark {
    public bool blur;
    public bool IsMask {get{return tool==5||tool==6;}}
    public Mark removed;
    public void DrawMask(Graphics g,Bitmap source,Point origin=default(Point)){
        var r=Bounds;
        int d=Math.Max(2,width);
        using(var shape=new GraphicsPath()){
            if(tool==6){
                if(points.Count==0)return;
                float brushSize=Math.Max(18,d*3);
                if(points.Count==1||points.TrueForAll(q=>q==points[0]))
                    shape.AddEllipse(a.X-brushSize/2,a.Y-brushSize/2,brushSize,brushSize);
                else{
                    shape.AddLines(points.ToArray());
                    using(var pen=new Pen(Color.Black,brushSize){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
                        shape.Widen(pen);
                }
                r=Rectangle.Ceiling(shape.GetBounds());
                r.Inflate(1,1);
            }
            r.Intersect(new Rectangle(origin,source.Size));
            if(r.Width<1||r.Height<1)return;
            int step=blur?d*2:d;
            int w=Math.Max(1,(r.Width+step-1)/step),h=Math.Max(1,(r.Height+step-1)/step);
            using(var reduced=new Bitmap(w,h,PixelFormat.Format32bppRgb))
            using(var wrap=new ImageAttributes()){
                wrap.SetWrapMode(WrapMode.TileFlipXY);
                using(var down=Graphics.FromImage(reduced)){
                    down.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    down.PixelOffsetMode=PixelOffsetMode.Half;
                    down.DrawImage(source,new Rectangle(0,0,w,h),r.X-origin.X,r.Y-origin.Y,r.Width,r.Height,GraphicsUnit.Pixel,wrap);
                }
                var state=g.Save();
                if(tool==6)g.SetClip(shape,CombineMode.Intersect);
                g.InterpolationMode=blur?InterpolationMode.HighQualityBilinear:InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.DrawImage(reduced,r,0,0,w,h,GraphicsUnit.Pixel,wrap);
                g.Restore(state);
            }
        }
    }
}

partial class Editor {
    const int ClearMasks=9;
    Mark activeMask;
    bool soft,maskSlide,adjustMask;
    int strength=5,maskHandle;
    bool MaskMode {get{return tool==5||tool==6;}}
    int MaskStart {get{return 1+marks.FindLastIndex(m=>m.tool==ClearMasks&&m.removed==null);}}
    bool Removed(Mark m){return marks.Exists(entry=>entry.tool==ClearMasks&&entry.removed==m);}
    void MaskPanel(Graphics g,int x,int y){
        palette=new Rectangle(x,y,720,50);
        buttons[36]=new Rectangle(x+620,y+8,92,34);
        if(g!=null){
            PanelBox(g,palette);
            Box(g,buttons[36],hover==36?Color.RoyalBlue:blue,11);
            Label(g,"智能打码",buttons[36],Color.White,14);
            foreach(int offset in new[]{180,350,526})g.DrawLine(Pens.Gainsboro,x+offset,y+13,x+offset,y+37);
        }
        int[] ids={32,33,31,30,35};
        int[] offsets={8,98,189,269,536};
        string[] titles={"马赛克","模糊","涂抹","框选","清除"};
        for(int i=0;i<ids.Length;i++){
            int id=ids[i];var r=new Rectangle(x+offsets[i],y+8,i==0?86:75,34);
            buttons[id]=r;if(g==null)continue;
            bool on=id==32&&!soft||id==33&&soft||id==30&&tool==5||id==31&&tool==6;
            Color c=on?blue:ink;
            if(on||hover==id)Box(g,r,Color.AliceBlue,11);
            if(i==4){
                using(var path=Mark.Round(r,10))g.DrawPath(Pens.LightGray,path);
                Label(g,titles[i],r,c,14);continue;
            }
            if(i==0||i==2)IconDraw(g,i==0?5:3,new Rectangle(r.X-3,r.Y-2,42,38),c);
            else using(var pen=new Pen(c,1.5f)){
                int a=r.X+8,b=r.Y+9;
                if(i==1){
                    using(var path=new GraphicsPath()){
                        path.AddBezier(a+8,b-1,a-12,b+22,a+28,b+22,a+8,b-1);
                        g.DrawPath(pen,path);
                    }
                }else{
                    g.DrawRectangle(pen,a,b,15,15);
                    foreach(int dx in new[]{0,15})foreach(int dy in new[]{0,15}){
                        g.FillEllipse(Brushes.White,a+dx-2,b+dy-2,4,4);
                        g.DrawEllipse(pen,a+dx-2,b+dy-2,4,4);
                    }
                }
            }
            Label(g,titles[i],new Rectangle(r.X+29,r.Y,r.Width-32,r.Height),c,14);
        }
        buttons[34]=new Rectangle(x+389,y+9,108,32);
        if(g==null)return;
        Label(g,soft?"强度":"像素",new Rectangle(x+353,y,40,50),ink,14);
        Box(g,new Rectangle(x+398,y+23,90,5),Color.FromArgb(230,233,238),5);
        int pos=x+398+(int)Math.Round((strength-2)*90.0/28);
        g.FillEllipse(Brushes.White,pos-9,y+16,18,18);
        g.DrawEllipse(Pens.LightGray,pos-9,y+16,18,18);
        Label(g,strength.ToString(),new Rectangle(x+495,y,30,50),ink,14);
    }
    void MaskStyle(){
        if(activeMask!=null){
            activeMask.blur=soft;activeMask.width=strength;redo.Clear();
        }
        Invalidate();
    }
    void SlideMask(int x){
        int n=Math.Max(2,Math.Min(30,2+(int)Math.Round((x-buttons[34].Left-9)*28.0/90)));
        if(strength!=n){strength=n;MaskStyle();}
    }
    void MaskAction(int id){
        if(id==30||id==31){tool=id-25;activeMask=null;}
        if(id==32||id==33){soft=id==33;MaskStyle();}
        if(id==35){
            for(int i=MaskStart;i<marks.Count;i++)if((marks[i].IsMask||marks[i].tool==PrivacyTool)&&!Removed(marks[i])){
                Commit(new Mark{tool=ClearMasks});break;
            }
            activeMask=null;
        }
        Invalidate();
    }
    void DrawMaskBox(Graphics g){
        Mark m=draft!=null?draft:activeMask;
        if(tool!=5||m==null||m.tool!=5||m.Bounds.Width<1||m.Bounds.Height<1)return;
        using(var p=new Pen(Color.DodgerBlue,2))g.DrawRectangle(p,m.Bounds);
        foreach(var q in Handles(m.Bounds)){
            g.FillEllipse(Brushes.White,q.X-5,q.Y-5,10,10);
            g.DrawEllipse(Pens.DodgerBlue,q.X-5,q.Y-5,10,10);
        }
    }
    int MaskHit(Point p,out Mark m){
        m=null;
        if(tool!=5)return -1;
        if(activeMask!=null&&activeMask.tool==5){
            int i=0;foreach(var q in Handles(activeMask.Bounds)){
                if(Math.Abs(q.X-p.X)<=6&&Math.Abs(q.Y-p.Y)<=6){m=activeMask;return i;}
                i++;
            }
        }
        if(area.Contains(p))for(int j=marks.Count-1,start=MaskStart;j>=start;j--){
            var candidate=marks[j];
            if(candidate.tool==5&&candidate.Bounds.Contains(p)&&!Removed(candidate)){m=candidate;return 8;}
        }
        return -1;
    }
    bool BeginMask(Point p){
        Mark found;
        maskHandle=MaskHit(p,out found);
        activeMask=found;
        if(maskHandle<0)return false;
        anchor=p;prior=activeMask.Bounds;soft=activeMask.blur;strength=activeMask.width;
        adjustMask=true;Capture=true;Invalidate();return true;
    }
    Point InArea(Point p){
        return new Point(Math.Max(area.Left,Math.Min(area.Right,p.X)),Math.Max(area.Top,Math.Min(area.Bottom,p.Y)));
    }
    void AdjustMask(Point pt){
        var p=InArea(pt);
        int l=prior.Left,t=prior.Top,r=prior.Right,b=prior.Bottom,h=maskHandle;
        if(h==8){
            l=Math.Max(area.Left,Math.Min(area.Right-prior.Width,l+pt.X-anchor.X));
            t=Math.Max(area.Top,Math.Min(area.Bottom-prior.Height,t+pt.Y-anchor.Y));
            r=l+prior.Width;b=t+prior.Height;
        }else{
            if(h==0||h==3||h==5)l=Math.Min(r-1,p.X);
            if(h==2||h==4||h==7)r=Math.Max(l+1,p.X);
            if(h<=2)t=Math.Min(b-1,p.Y);
            if(h>=5)b=Math.Max(t+1,p.Y);
        }
        activeMask.a=new Point(l,t);activeMask.b=new Point(r,b);Invalidate();
    }
}
