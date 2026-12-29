using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Editor {
    int zoom=QuickShot.CaptureZoom;
    Point pointer;
    bool ShowLens {get{return zoom>0&&!longEdit&&!picking&&(area.IsEmpty||DrawingCrop||resize>=0);}}

    static Rectangle LensBounds(Point p,Rectangle monitor,int w=224,int h=198){
        const int gap=24;
        int x=p.X+gap,y=p.Y+gap;
        if(x+w>monitor.Right)x=p.X-gap-w;
        if(y+h>monitor.Bottom)y=p.Y-gap-h;
        return new Rectangle(Math.Max(monitor.Left,x),Math.Max(monitor.Top,y),w,h);
    }
    Rectangle LensAt(Point p){
        return FloatingAt(p,224,198).Pixels(new Rectangle(0,0,224,198));
    }
    void InvalidateLens(Point p){
        var map=FloatingAt(p,224,198);
        Invalidate(map.Pixels(new Rectangle(-12,-12,248,222)));
    }
    void FollowPointer(Point p){
        if(pointer==p)return;
        if(ShowLens&&!dragging){InvalidateLens(pointer);InvalidateLens(p);}
        pointer=p;
    }
    // Both capture and the standalone color picker sample the frozen source.
    void PixelGrid(Graphics g,Point p,Rectangle grid,int step){
        var state=g.Save();
        g.SetClip(grid,CombineMode.Intersect);
        g.SmoothingMode=SmoothingMode.None;
        g.InterpolationMode=InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        g.FillRectangle(Brushes.Gainsboro,grid);
        int cx=grid.X+grid.Width/2,cy=grid.Y+grid.Height/2;
        int x=cx-step/2,y=cy-step/2;
        var pixels=new Rectangle(p.X-grid.Width/(2*step)-1,p.Y-grid.Height/(2*step)-1,
            2*(grid.Width/(2*step))+3,2*(grid.Height/(2*step))+3);
        pixels.Intersect(new Rectangle(Point.Empty,source.Size));
        g.DrawImage(source,new Rectangle(x+(pixels.X-p.X)*step,y+(pixels.Y-p.Y)*step,
            pixels.Width*step,pixels.Height*step),pixels,GraphicsUnit.Pixel);
        g.PixelOffsetMode=PixelOffsetMode.Default;
        using(var pen=new Pen(Color.FromArgb(48,30,44,68))){
            for(int i=x-(x-grid.X)/step*step;i<grid.Right;i+=step)g.DrawLine(pen,i,grid.Y,i,grid.Bottom);
            for(int i=y-(y-grid.Y)/step*step;i<grid.Bottom;i+=step)g.DrawLine(pen,grid.X,i,grid.Right,i);
        }
        if(!picking){
            using(var pen=new Pen(Color.FromArgb(190,blue))){
                g.DrawLine(pen,grid.Left,cy,x-2,cy);g.DrawLine(pen,x+step+2,cy,grid.Right,cy);
                g.DrawLine(pen,cx,grid.Top,cx,y-2);g.DrawLine(pen,cx,y+step+2,cx,grid.Bottom);
            }
        }
        g.DrawRectangle(Pens.Black,x-2,y-2,step+4,step+4);
        g.DrawRectangle(Pens.White,x-1,y-1,step+2,step+2);
        g.DrawRectangle(Pens.Black,x,y,step,step);
        g.Restore(state);
    }
    void PaintLens(Graphics g){
        if(!ShowLens||!new Rectangle(Point.Empty,source.Size).Contains(pointer))return;
        var map=FloatingAt(pointer,224,198);
        var state=map.Begin(g);
        var r=new Rectangle(0,0,224,198);
        int x=r.X,y=r.Y;
        PanelBox(g,r);
        g.Restore(state);
        PixelGrid(g,pointer,map.Pixels(new Rectangle(12,12,200,96)),zoom);
        state=map.Begin(g);
        var color=source.GetPixel(pointer.X,pointer.Y);
        Box(g,new Rectangle(x+12,y+118,32,32),Color.LightGray,8);
        Box(g,new Rectangle(x+13,y+119,30,30),color,7);
        Label(g,ColorCode(color,false),new Rectangle(x+48,y+114,78,22),ink,15);
        Label(g,ColorCode(color,true),new Rectangle(x+46,y+134,128,18),Color.SlateGray,12);
        Box(g,new Rectangle(x+171,y+118,41,24),Color.AliceBlue,9);
        Label(g,zoom+"×",new Rectangle(x+171,y+118,41,24),blue,14);
        Label(g,"X "+(pointer.X+screen.X)+"     Y "+(pointer.Y+screen.Y),new Rectangle(x,y+153,r.Width,21),ink,13);
        Label(g,"方向键微调    ± 倍率    M 隐藏",new Rectangle(x,y+174,r.Width,19),Color.SlateGray,12);
        g.Restore(state);
    }
    bool PrecisionKey(Keys key){
        if(longEdit||input!=null||waterInput!=null||pendingSelection)return false;
        bool aiming=area.IsEmpty||DrawingCrop||resize>=0;
        if(aiming){
            if(key==Keys.M){zoom=zoom==0?Math.Max(8,QuickShot.CaptureZoom):0;Invalidate();return true;}
            if(key==Keys.Add||key==Keys.Oemplus||key==(Keys.Shift|Keys.Oemplus)){
                zoom=Math.Min(16,Math.Max(8,zoom+4));Invalidate();return true;
            }
            if(key==Keys.Subtract||key==Keys.OemMinus){
                if(zoom>0)zoom=Math.Max(8,zoom-4);Invalidate();return true;
            }
        }
        var code=key&Keys.KeyCode;
        if(code<Keys.Left||code>Keys.Down||(key&Keys.Modifiers&~Keys.Shift)!=0)return false;
        int dx=code==Keys.Left?-1:code==Keys.Right?1:0;
        int dy=code==Keys.Up?-1:code==Keys.Down?1:0;
        if(aiming){
            var p=PointToClient(Cursor.Position);
            p.Offset(dx,dy);
            if(ClientRectangle.Contains(p))Cursor.Position=PointToScreen(p);
            return true;
        }
        if(Capture||dragging||tool!=-1)return false;
        var next=area;
        if((key&Keys.Shift)!=0){next.Width+=dx;next.Height+=dy;}
        else next.Offset(dx,dy);
        if(next.Width>=3&&next.Height>=3&&ClientRectangle.Contains(next)){
            area=next;Invalidate();
        }
        return true;
    }
}
