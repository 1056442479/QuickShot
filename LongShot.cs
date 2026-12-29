using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Runtime.InteropServices;

class Stitcher:IDisposable {
    const int columns=48;
    List<Bitmap> pieces=new List<Bitmap>();
    int[] last;
    public int height,width;
    public int count{get{return pieces.Count;}}
    static int[] Read(Bitmap b){
        int[] data=new int[columns*b.Height];
        var bits=b.LockBits(new Rectangle(Point.Empty,b.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try{
            int[] line=new int[b.Width];
            for(int y=0;y<b.Height;y++){
                Marshal.Copy(IntPtr.Add(bits.Scan0,y*bits.Stride),line,0,line.Length);
                for(int x=0;x<columns;x++){
                    int pixel=line[(x+1)*b.Width/(columns+1)];
                    data[y*columns+x]=((pixel>>16&255)+2*(pixel>>8&255)+(pixel&255))/4;
                }
            }
        }finally{b.UnlockBits(bits);}
        return data;
    }
    // Compare rows from the old viewport with the top of the new one.
    static int Offset(int[] a,int[] b,int h){
        int best=-1;double score=double.MaxValue,second=double.MaxValue;
        for(int dy=0;dy<=h*4/5;dy++){
            long diff=0;int n=0;
            int stride=Math.Max(1,(h-dy)/96);
            for(int y=2;y<h-dy-2;y+=stride){
                int i=y*columns,k=(y+dy)*columns;
                for(int j=0;j<columns;j++)diff+=Math.Abs(a[k+j]-b[i+j]);
                n+=columns;
            }
            double err=(double)diff/n;
            if(dy==0&&err<0.08)return 0;
            if(err<score){second=score;score=err;best=dy;}else second=Math.Min(second,err);
        }
        return score>6||second-score<.06?-1:best;
    }
    public int Add(Bitmap b){
        var rows=Read(b);
        int dy=last==null?b.Height:Offset(last,rows,b.Height);
        if(dy<=0)return dy;
        if(height+dy>30000||(long)b.Width*(height+dy)>45000000)return -2;
        pieces.Add(b.Clone(new Rectangle(0,b.Height-dy,b.Width,dy),PixelFormat.Format32bppRgb));
        last=rows;height+=dy;width=b.Width;return dy;
    }
    public void Preview(Graphics g,Rectangle frame){
        if(height==0)return;
        double scale=Math.Min((double)frame.Width/width,(double)frame.Height/height);
        int y=0;
        foreach(Bitmap b in pieces){
            int top=(int)(y*scale);y+=b.Height;
            g.DrawImage(b,new Rectangle(frame.Left,frame.Top+top,Math.Max(1,(int)(width*scale)),Math.Max(1,(int)(y*scale)-top)));
        }
    }
    public Bitmap Finish(){
        Bitmap b=new Bitmap(width,height,PixelFormat.Format32bppRgb);
        using(var g=Graphics.FromImage(b)){int y=0;foreach(var part in pieces){g.DrawImageUnscaled(part,0,y);y+=part.Height;}}
        return b;
    }
    public void Dispose(){foreach(var b in pieces)b.Dispose();pieces.Clear();}
}
class LongShot:Form {
    [DllImport("user32.dll")]static extern void mouse_event(uint flags,uint x,uint y,int delta,UIntPtr info);
    [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point p);
    Rectangle region;
    Timer timer=new Timer{Interval=550};
    Stitcher join=new Stitcher();
    Label status=new Label{AutoSize=false,Text="准备采集…",TextAlign=ContentAlignment.MiddleLeft};
    Button auto,done,save;
    bool running;
    int still;
    Point center;
    IntPtr target;
    readonly Mark watermark;
    readonly int cornerRadius;
    readonly bool addShadow;
    public LongShot(Rectangle r,Mark stamp=null,int radius=0,bool shadow=false){
        cornerRadius=radius;addShadow=shadow;
        watermark=stamp;
        region=r;center=new Point(r.X+r.Width/2,r.Y+r.Height/2);
        var m=Screen.FromPoint(center).Bounds;
        FormBorderStyle=FormBorderStyle.None;TopMost=true;StartPosition=FormStartPosition.Manual;
        BackColor=Color.White;DoubleBuffered=true;KeyPreview=true;Text="QuickShot · 滚动截图";
        Font=new Font("Microsoft YaHei UI",9);
        bool right=m.Right-r.Right>=202,left=r.Left-m.Left>=202;
        bool side=left||right;
        if(side)Bounds=new Rectangle(right?r.Right+6:r.Left-196,Math.Max(m.Top,Math.Min(r.Top,m.Bottom-488)),190,480);
        else Bounds=new Rectangle(m.Left+(m.Width-624)/2,r.Top-m.Top>=93?r.Top-90:r.Bottom+6,624,82);
        if(!m.Contains(Bounds)||Bounds.IntersectsWith(r)){
            Shown+=(s,e)=>{MessageBox.Show(this,"请在选区上方或下方留出 95 像素，或在左侧或右侧留出 205 像素放置控制条。");Close();};return;
        }
        status.Bounds=side?new Rectangle(10,235,172,65):new Rectangle(10,1,604,35);
        Controls.Add(status);
        if(side)Paint+=(s,e)=>{e.Graphics.DrawString("长图预览",Font,Brushes.DarkSlateGray,10,9);join.Preview(e.Graphics,new Rectangle(12,36,166,195));};
        auto=Add("自动滚动",0,side,(s,e)=>{
            if(running){Pause();return;}
            if(join.count==0)return;
            Cursor.Position=center;target=WindowFromPoint(center);still=0;running=true;auto.Text="暂停自动滚动";
        });
        Add("重新采集",1,side,(s,e)=>{Pause();join.Dispose();join=new Stitcher();timer.Start();UpdateStatus("请慢慢向下滚动");});
        save=Add("保存",2,side,(s,e)=>Finish(true));
        done=Add("完成",3,side,(s,e)=>Finish(false));
        Add("取消",4,side,(s,e)=>Close());
        auto.Enabled=done.Enabled=save.Enabled=false;
        Shown+=(s,e)=>timer.Start();
        timer.Tick+=(s,e)=>TickFrame();
        KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Close();};
    }
    Button Add(string text,int i,bool side,EventHandler click){
        var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=i==3?Color.RoyalBlue:Color.AliceBlue,ForeColor=i==3?Color.White:Color.MidnightBlue};
        b.FlatAppearance.BorderSize=0;
        b.Bounds=side?new Rectangle(10,301+35*i,170,31):new Rectangle(9+i*122,38,116,35);
        b.Click+=click;Controls.Add(b);return b;
    }
    void Pause(){running=false;auto.Text="自动滚动";}
    void UpdateStatus(string s){
        status.Text=join.width+" × "+join.height+" px  ·  "+join.count+" 段"+(Width<300?"\n":"      ")+s;
        done.Enabled=save.Enabled=auto.Enabled=join.count>0;Invalidate();
    }
    void TickFrame(){
        try{
            if(Bounds.IntersectsWith(region)){Pause();timer.Stop();UpdateStatus("控制条遮挡选区，请重选");return;}
            int n;
            using(var b=QuickShot.Grab(region))n=join.Add(b);
            if(n<0){
                Pause();UpdateStatus(n==-2?"已达长度限制，请保存":"无法对齐，请稍微向上回滚");return;
            }
            if(running){
                if(Cursor.Position!=center||WindowFromPoint(center)!=target||Control.ModifierKeys!=Keys.None){Pause();UpdateStatus("已暂停，可手动滚动");return;}
                if(n==0&&++still>=4){Pause();UpdateStatus("画面未变化，已暂停");return;}
                if(n>0)still=0;
                mouse_event(0x800,0,0,-120,UIntPtr.Zero);
            }
            UpdateStatus(running?"移动鼠标即可暂停":"可手动向下滚动或点自动滚动");
        }catch(Exception ex){timer.Stop();Pause();QuickShot.Error(ex);}
    }
    void Finish(bool file){
        timer.Stop();Pause();
        if(join.count==0){timer.Start();return;}
        using(var b=join.Finish()){
            if(watermark!=null)using(var g=Graphics.FromImage(b))Editor.Stamp(g,new Rectangle(Point.Empty,b.Size),watermark.text,watermark.color);
            bool ok;
            if(addShadow||cornerRadius>0){
                using(var styled=FrameStyle.Render(b,cornerRadius,addShadow))ok=QuickShot.Export(styled,file);
            }else ok=QuickShot.Export(b,file);
            if(ok)Close();else timer.Start();
        }
    }
    protected override void OnFormClosed(FormClosedEventArgs e){
        timer.Dispose();join.Dispose();QuickShot.busy=false;base.OnFormClosed(e);
    }
}
