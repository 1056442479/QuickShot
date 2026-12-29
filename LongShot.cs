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
    // Viewport Y is relative to the beginning of the assembled document.
    public int ViewY {get;private set;}
    public int ViewHeight {get;private set;}
    static int Offset(int[] a,int[] b,int h){
        long same=0;
        for(int i=0;i<a.Length;i++)same+=Math.Abs(a[i]-b[i]);
        if(same<a.Length*.08)return 0;
        int best=0;double score=(double)same/a.Length,second=double.MaxValue;
        int range=h*4/5;
        for(int delta=-range;delta<=range;delta++){
            if(delta==0)continue;
            int length=h-Math.Abs(delta)-4, stride=Math.Max(1,length/100);
            int startA=Math.Max(0,delta)+2,startB=Math.Max(0,-delta)+2;
            int n=((length+stride-1)/stride)*columns;
            int diff=0;
            for(int y=0;y<length;y+=stride){
                int i=(startA+y)*columns,k=(startB+y)*columns;
                for(int j=0;j<columns;j++)diff+=Math.Abs(a[i+j]-b[k+j]);
                if(diff>7*n)break;
            }
            double err=(double)diff/n;
            if(err<score){second=score;score=err;best=delta;}else second=Math.Min(second,err);
        }
        if(best==0&&score<1.5)return 0;
        return score>6||second-score<.06?int.MinValue:best;
    }
    public int Add(Bitmap b){
        if(last!=null&&(b.Width!=width||b.Height!=ViewHeight))return -1;
        var rows=Read(b);
        int delta=last==null?0:Offset(last,rows,b.Height);
        if(delta==int.MinValue)return -1;
        if(last!=null&&delta==0)return 0;
        int next=ViewY+delta;
        int before=Math.Max(0,-next),after=Math.Max(0,next+b.Height-height);
        int extra=before+after;
        if(height+extra>30000||(long)b.Width*(height+extra)>45000000)return -2;
        if(before>0)pieces.Insert(0,b.Clone(new Rectangle(0,0,b.Width,before),PixelFormat.Format32bppRgb));
        if(after>0)pieces.Add(b.Clone(new Rectangle(0,b.Height-after,b.Width,after),PixelFormat.Format32bppRgb));
        last=rows;ViewY=next+before;ViewHeight=b.Height;height+=extra;width=b.Width;
        return extra;
    }
    public void Preview(Graphics g,Rectangle frame){
        if(height==0)return;
        double scale=Math.Min((double)frame.Width/width,(double)frame.Height/height);
        int y=0,w=Math.Max(1,(int)(width*scale));
        foreach(Bitmap b in pieces){
            int top=(int)(y*scale);y+=b.Height;
            g.DrawImage(b,new Rectangle(frame.Left,frame.Top+top,w,Math.Max(1,(int)(y*scale)-top)));
        }
        using(var p=new Pen(Color.DeepSkyBlue,2))
            g.DrawRectangle(p,frame.Left,frame.Top+(int)(ViewY*scale),w,Math.Max(1,(int)(ViewHeight*scale)));
    }
    public Bitmap Finish(){
        Bitmap b=new Bitmap(width,height,PixelFormat.Format32bppRgb);
        using(var g=Graphics.FromImage(b)){int y=0;foreach(var part in pieces){g.DrawImageUnscaled(part,0,y);y+=part.Height;}}
        return b;
    }
    public void Dispose(){foreach(var b in pieces)b.Dispose();pieces.Clear();}
}

partial class LongShot:Form {
    [DllImport("user32.dll")]static extern void mouse_event(uint flags,uint x,uint y,int delta,UIntPtr info);
    [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint flags,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
    readonly Timer timer=new Timer{Interval=110};
    Stitcher join=new Stitcher();
    readonly Rectangle region;
    Rectangle hole,preview,controls,info;
    readonly Mark watermark;
    readonly int cornerRadius;
    readonly bool addShadow;
    readonly Point center;
    int firstWheel,auto,unchanged;
    IntPtr target;
    DateTime nextStep;
    Bitmap background;
    bool editMode,ready;
    string message="在选区内上下滚动";
    readonly Color blue=Color.FromArgb(10,145,255);
    Button up,down;
    protected override bool ShowWithoutActivation {get{return true;}}
    public LongShot(Rectangle r,Mark stamp=null,int radius=0,bool shadow=false,Rectangle? fixture=null){
        region=r;center=new Point(r.X+r.Width/2,r.Y+r.Height/2);
        watermark=stamp;cornerRadius=radius;addShadow=shadow;
        FormBorderStyle=FormBorderStyle.None;TopMost=true;StartPosition=FormStartPosition.Manual;
        ShowInTaskbar=false;DoubleBuffered=true;KeyPreview=true;AutoScaleMode=AutoScaleMode.None;
        BackColor=Color.FromArgb(46,51,60);Text="QuickShot · 长截图";
        Font=new Font("Microsoft YaHei UI",14,GraphicsUnit.Pixel);
        Bounds=fixture??SystemInformation.VirtualScreen;
        hole=r;hole.Offset(-Left,-Top);
        var cut=new Region(ClientRectangle);cut.Exclude(hole);Region=cut;
        var m=fixture??Screen.FromPoint(center).Bounds;m.Offset(-Left,-Top);
        int left=hole.Left-m.Left,right=m.Right-hole.Right;
        bool useLeft=left>=232||left>=right;
        int available=useLeft?left:right;
        int w=Math.Min(340,available-24);
        int x=useLeft?hole.Left-12-w:hole.Right+12;
        if(w>=90)preview=new Rectangle(x,m.Top+16,w,m.Height-32);
        const int barWidth=338;
        int bx=Math.Max(m.Left,Math.Min(m.Right-barWidth,hole.Right-barWidth));
        if(hole.Bottom+49<=m.Bottom)controls=new Rectangle(bx,hole.Bottom+7,barWidth,40);
        else if(hole.Top-49>=m.Top)controls=new Rectangle(bx,hole.Top-47,barWidth,40);
        else if(available>=barWidth+24){
            controls=new Rectangle(x,m.Bottom-56,barWidth,40);preview.Height-=54;
        }
        if(!controls.IsEmpty&&controls.IntersectsWith(preview)){
            if(controls.Top>m.Top+m.Height/2)preview.Height=controls.Top-preview.Top-10;
            else{int bottom=preview.Bottom;preview.Y=controls.Bottom+10;preview.Height=bottom-preview.Top;}
        }
        if(preview.Width>=180&&preview.Height>100){
            info=new Rectangle(preview.Left,preview.Bottom-36,preview.Width,36);preview.Height-=42;
        }else if(!controls.IsEmpty){
            var candidate=new Rectangle(controls.Left-270,controls.Top,264,40);
            if(m.Contains(candidate)&&!candidate.IntersectsWith(preview))info=candidate;
        }
        if(!controls.IsEmpty){
            up=Add("↑",0,35,()=>Auto(120));
            down=Add("↓",35,35,()=>Auto(-120));
            Add("重截",70,52,Restart);
            Add("编辑",122,53,()=>Finish(2));
            Add("保存",175,52,()=>Finish(1));
            Add("×",227,41,()=>Close());
            Add("✓ 完成",268,70,()=>Finish(0)).ForeColor=blue;
        }
        timer.Tick+=(s,e)=>TickFrame();
        Shown+=(s,e)=>{
            RegisterHotKey(Handle,401,0x4000,27);
            timer.Start();
        };
    }
    public bool CanShow {get{return !controls.IsEmpty&&!controls.IntersectsWith(hole);}}
    public void Seed(Bitmap screen,int wheel){
        background=(Bitmap)screen.Clone();
        using(var g=Graphics.FromImage(background))
        using(var shade=new SolidBrush(Color.FromArgb(153,0,0,0)))g.FillRectangle(shade,ClientRectangle);
        using(var b=screen.Clone(hole,PixelFormat.Format32bppRgb))join.Add(b);
        firstWheel=wheel;
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
        if(m.Msg==0x312&&m.WParam.ToInt32()==401){Close();return;}
        base.WndProc(ref m);
    }
    Button Add(string text,int dx,int w,Action click){
        var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=Color.White,ForeColor=Color.FromArgb(32,44,62),Cursor=Cursors.Hand,
            Bounds=new Rectangle(controls.Left+dx,controls.Top,w,controls.Height),TabStop=false};
        b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Color.AliceBlue;
        b.Click+=(s,e)=>click();Controls.Add(b);return b;
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        if(background!=null)g.DrawImageUnscaled(background,0,0);
        using(var p=new Pen(blue,2))g.DrawRectangle(p,Rectangle.Inflate(hole,1,1));
        if(join.height>0&&!preview.IsEmpty){
            double scale=Math.Min(preview.Width/(double)join.width,preview.Height/(double)join.height);
            int w=Math.Max(1,(int)(scale*join.width)),h=Math.Max(1,(int)(scale*join.height));
            int x=preview.Left<hole.Left?preview.Right-w:preview.Left;
            int y=Math.Max(preview.Top,Math.Min(hole.Bottom-h,preview.Bottom-h));
            var box=new Rectangle(x,y,w,h);
            g.FillRectangle(Brushes.White,box);
            join.Preview(g,box);
        }
        if(!info.IsEmpty){
            g.FillRectangle(Brushes.White,info);
            TextRenderer.DrawText(g,join.width+" × "+join.height+"   "+message,Font,info,Color.FromArgb(25,48,80),
                TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        }
    }
    void Pause(){auto=0;if(up!=null){up.BackColor=down.BackColor=Color.White;}}
    void Auto(int delta){
        bool stop=auto==delta;Pause();if(stop)return;
        Cursor.Position=center;target=WindowFromPoint(center);
        auto=delta;unchanged=0;nextStep=DateTime.MinValue;
        (auto>0?up:down).BackColor=Color.LightBlue;
    }
    void Restart(){
        Pause();join.Dispose();join=new Stitcher();ready=false;firstWheel=0;
        timer.Start();TickFrame();
    }
    void RefreshPreview(){
        if(!preview.IsEmpty)Invalidate(Rectangle.Inflate(preview,3,3));
        if(!info.IsEmpty)Invalidate(info);
    }
    void TickFrame(){
        try{
            if(!ready){
                ready=true;
                if(firstWheel!=0&&region.Contains(Cursor.Position)&&ModifierKeys==Keys.None){
                    mouse_event(0x800,0,0,firstWheel,UIntPtr.Zero);firstWheel=0;return;
                }
            }
            int oldY=join.ViewY,n;
            using(var b=QuickShot.Grab(region))n=join.Add(b);
            string old=message;
            if(n<0){
                Pause();message=n==-2?"已达上限，请保存":"未对齐，请稍微回滚";
            }else{
                message=auto==0?"在选区内上下滚动":"移动鼠标暂停";
                if(auto!=0){
                    if(Cursor.Position!=center||WindowFromPoint(center)!=target||ModifierKeys!=Keys.None)Pause();
                    else if(DateTime.UtcNow>=nextStep){
                        if(n==0&&oldY==join.ViewY)unchanged++;else unchanged=0;
                        if(unchanged>=5){Pause();message="画面未变化，已暂停";}
                        else{mouse_event(0x800,0,0,auto,UIntPtr.Zero);nextStep=DateTime.UtcNow.AddMilliseconds(380);}
                    }
                    else if(n>0||oldY!=join.ViewY)unchanged=0;
                }
            }
            if(n>0||oldY!=join.ViewY||message!=old)RefreshPreview();
        }catch(Exception ex){Pause();timer.Stop();QuickShot.Error(ex);}
    }
    void Finish(int mode){
        timer.Stop();Pause();
        if(ready)TickFrame();
        if(join.count==0){timer.Start();return;}
        var b=join.Finish();
        if(mode==2){
            var editor=Editor.LongImage(b,Screen.FromPoint(center).Bounds,watermark,cornerRadius,addShadow);
            editMode=true;Close();editor.Show();return;
        }
        UnregisterHotKey(Handle,401);
        bool ok;
        using(b){
            if(watermark!=null)using(var g=Graphics.FromImage(b))Editor.Stamp(g,new Rectangle(Point.Empty,b.Size),watermark.text,watermark.color);
            if(addShadow||cornerRadius>0){
                using(var styled=FrameStyle.Render(b,cornerRadius,addShadow))ok=QuickShot.Export(styled,mode==1);
            }else ok=QuickShot.Export(b,mode==1);
        }
        if(ok)Close();else{RegisterHotKey(Handle,401,0x4000,27);timer.Start();}
    }
    protected override void OnFormClosed(FormClosedEventArgs e){
        UnregisterHotKey(Handle,401);timer.Dispose();join.Dispose();
        if(background!=null)background.Dispose();
        QuickShot.busy=editMode;base.OnFormClosed(e);
    }
}
