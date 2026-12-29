using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Runtime.InteropServices;

class Stitcher:IDisposable {
    const int columns=96;
    List<Bitmap> pieces=new List<Bitmap>();
    int[] last,firstView,endView,rejected;
    int seamBias,previousStep;
    public bool TrackSides;
    Bitmap initial;
    int[] baseline;
    int fixedLeft,fixedRight;
    void ObserveSides(Bitmap frame,int[] rows){
        if(!TrackSides)return;
        if(initial==null){
            initial=(Bitmap)frame.Clone();baseline=rows;
            fixedLeft=fixedRight=frame.Width*2/5;
            return;
        }
        // Shrink the stationary margins as soon as scrolling text enters them.
        for(int x=0;x<columns;x++){
            int changes=0;
            for(int i=x;i<rows.Length;i+=columns)
                if(Math.Abs(rows[i]-baseline[i])>20)changes++;
            if(changes<Math.Max(5,frame.Height/100))continue;
            fixedLeft=Math.Min(fixedLeft,Math.Max(0,(x-1)*width/(columns+1)));
            fixedRight=Math.Min(fixedRight,Math.Max(0,(columns-x-2)*width/(columns+1)));
        }
    }
    void PaintSides(Graphics g,Rectangle frame){
        if(initial==null||height<=ViewHeight)return;
        var saved=g.Save();
        g.TranslateTransform(frame.X,frame.Y);
        g.ScaleTransform(frame.Width/(float)width,frame.Height/(float)height);
        if(frame.Width==width)g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
        PaintSide(g,0,fixedLeft);
        PaintSide(g,width-fixedRight,fixedRight);
        g.Restore(saved);
    }
    void PaintSide(Graphics g,int x,int w){
        if(w<64)return;
        // Preserve navigation once and pin the footer to the bottom. Extend
        // a quiet horizontal strip between them, not the menu labels.
        int split=ViewHeight*9/10,best=int.MaxValue;
        for(int y=ViewHeight*94/100;y>ViewHeight*3/4;y-=2){
            int cost=0;
            for(int j=0;j<columns;j++){
                int px=(j+1)*width/(columns+1);
                if(px<x||px>=x+w)continue;
                int i=y*columns+j;
                cost+=Math.Abs(baseline[i]-baseline[i-columns])+Math.Abs(baseline[i]-baseline[i+columns]);
                if(j>0)cost+=Math.Abs(baseline[i]-baseline[i-1]);
            }
            if(cost<best){best=cost;split=y;}
        }
        if(best>200)return;
        int gap=height-ViewHeight;
        var head=new Rectangle(x,0,w,split);
        g.DrawImage(initial,head,head,GraphicsUnit.Pixel);
        using(var row=initial.Clone(new Rectangle(x,split,w,1),PixelFormat.Format32bppRgb))
        using(var brush=new TextureBrush(row)){
            brush.TranslateTransform(x,0);
            g.FillRectangle(brush,x,split,w,gap);
        }
        g.DrawImage(initial,new Rectangle(x,split+gap,w,ViewHeight-split),
            new Rectangle(x,split,w,ViewHeight-split),GraphicsUnit.Pixel);
    }
    // Repeated wheel increments often move the page by exactly the same
    // number of pixels. Require a dense exact overlap before skipping search.
    bool RepeatedStep(int[] rows,int h){
        int distance=Math.Abs(previousStep);
        if(distance==0||distance>h*3/5)return false;
        int margin=h/12,detail=0;
        for(int y=margin;y<h-distance-margin;y++){
            int a=(y+Math.Max(0,previousStep))*columns;
            int b=(y+Math.Max(0,-previousStep))*columns;
            for(int x=0;x<columns;x++){
                if(last[a+x]!=rows[b+x])return false;
                if(x>0&&Math.Abs(rows[b+x]-rows[b+x-1])>32)detail++;
            }
        }
        return detail>180;
    }
    double matchScore;
    bool ambiguousText;
    public int height,width;
    public int count{get{return pieces.Count;}}
    int[] scratch,line;
    static bool SameRows(int[] a,int[] b){
        if(a==null||a.Length!=b.Length)return false;
        for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;
        return true;
    }
    int[] Read(Bitmap b){
        if(scratch==null||scratch.Length!=columns*b.Height)scratch=new int[columns*b.Height];
        if(line==null||line.Length!=b.Width)line=new int[b.Width];
        var data=scratch;
        var bits=b.LockBits(new Rectangle(Point.Empty,b.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try{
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
    // Vote with moving vertical edge profiles. Static chrome cannot vote
    // and a fixed-size pool keeps the matching cost bounded on large frames.
    int EdgeShift(int[] a,int[] b,int h){
        int range=h*4/5;
        int[] votes=new int[range*2+1],lo=new int[votes.Length],hi=new int[votes.Length];
        var buckets=new List<int>[32];
        int total=0;
        for(int x=0;x<columns;x++){
            Array.Clear(buckets,0,buckets.Length);
            for(int i=columns+x;i<a.Length-columns;i+=columns){
                if(Math.Abs(a[i]-b[i])<16||Math.Abs(a[i]-a[i-columns])<32)continue;
                int key=a[i]/16+(a[i]>a[i-columns]?16:0);
                if(buckets[key]==null)buckets[key]=new List<int>();
                buckets[key].Add(i);
            }
            for(int i=columns+x;i<b.Length-columns;i+=columns){
                if(Math.Abs(a[i]-b[i])<16||Math.Abs(b[i]-b[i-columns])<32)continue;
                int key=b[i]/16+(b[i]>b[i-columns]?16:0);
                var pool=buckets[key];
                if(pool==null||pool.Count>80)continue;
                total++;
                foreach(int k in pool){
                    int d=(k-i)/columns;
                    if(Math.Abs(d)>range||Math.Abs(a[k]-b[i])>6||
                       Math.Abs(a[k-columns]-b[i-columns])>8||Math.Abs(a[k+columns]-b[i+columns])>8)continue;
                    int slot=d+range,y=i/columns;
                    if(votes[slot]++==0)lo[slot]=hi[slot]=y;
                    lo[slot]=Math.Min(lo[slot],y);hi[slot]=Math.Max(hi[slot],y);
                }
            }
        }
        int best=0,second=0;
        for(int k=1;k<votes.Length;k++){
            if(votes[k]>votes[best]){second=votes[best];best=k;}
            else second=Math.Max(second,votes[k]);
        }
        if(votes[best]<Math.Max(20,total/9)||votes[best]<second*2+8||
           hi[best]-lo[best]<Math.Min(55,h/6))return int.MinValue;
        return best-range;
    }
    // Reject a repeated paragraph when the surrounding moving text disagrees.
    static bool ConsistentShift(int[] a,int[] b,int d,int top,int bottom,int left,int right){
        int guard=Math.Min(90,(bottom-top-Math.Abs(d))/5);
        if(guard<1)return false;
        int agree=0,conflict=0;
        for(int y=top+guard+Math.Max(0,-d);y<bottom-guard-Math.Max(0,d);y++){
            for(int x=left;x<right;x++){
                int i=y*columns+x,k=i+d*columns;
                if(Math.Abs(a[i]-b[i])<16)continue;
                if(Math.Abs(a[k]-b[i])<12)agree++;else conflict++;
            }
        }
        return agree>conflict*5;
    }
    int Offset(int[] a,int[] b,int h){
        matchScore=0;
        long same=0;
        for(int i=0;i<a.Length;i++)same+=Math.Abs(a[i]-b[i]);
        if(same<a.Length*.08)return 0;
        // Measure movement at the same screen coordinates before aligning.
        // Fixed navigation, the composer and sidebars do not scroll with text.
        int[] activity=new int[columns];
        int top=h,bottom=0,moving=0;
        for(int y=0;y<h;y++){
            int changed=0;
            for(int x=0;x<columns;x++){
                int i=y*columns+x;
                if(Math.Abs(a[i]-b[i])>10){activity[x]++;changed++;}
            }
            if(changed>=2){top=Math.Min(top,y);bottom=y+1;moving++;}
        }
        // A hover button or caret can change while the page stays put.
        // Do not let that tiny region choose an offset for the whole frame.
        if(moving<4)return 0;
        int activeColumns=0;
        foreach(int n in activity)if(n>0)activeColumns++;
        if(bottom-top<=h/5&&activeColumns<=columns/5&&moving<=h/7)
            return 0;
        int left=0,right=columns;
        int threshold=Math.Max(3,moving/50);
        while(left<right&&activity[left]<threshold)left++;
        while(right>left&&activity[right-1]<threshold)right--;
        if(right-left<5)return int.MinValue;
        // Keep some context around sparse paragraphs and blank lines.
        top=Math.Max(0,top-12);bottom=Math.Min(h,bottom+12);
        if(bottom-top<h/3){top=0;bottom=h;}
        int span=bottom-top;
        seamBias=(top-(h-bottom))/2;
        // Compare the interior shared by both frames. Ignore stationary fades
        // at the viewport edges and normalize by detail so blank margins
        // cannot outscore aligned text.
        int[] edgesA=new int[h],edgesB=new int[h];
        for(int i=columns;i<a.Length;i++){
            if(i%columns<left||i%columns>=right)continue;
            edgesA[i/columns]+=Math.Min(96,Math.Abs(a[i]-a[i-columns]));
            edgesB[i/columns]+=Math.Min(96,Math.Abs(b[i]-b[i-columns]));
        }
        int best=0,range=span*4/5;
        double score=double.MaxValue,second=double.MaxValue;
        for(int delta=-range;delta<=range;delta++){
            int overlap=span-Math.Abs(delta);
            int guard=Math.Min(Math.Min(110,span/7),overlap/3);
            int length=overlap-2*guard;
            int startA=top+Math.Max(0,delta)+guard,startB=top+Math.Max(0,-delta)+guard;
            int stride=Math.Max(1,length/90);
            int detail=0,diff=0;
            for(int y=0;y<length;y+=stride)detail+=edgesA[startA+y]+edgesB[startB+y];
            if(detail<500)continue;
            // Prefer larger overlaps when several lines repeat. Stop once
            // this candidate cannot affect either of the top two scores.
            double penalty=.16*Math.Abs(delta)/h;
            double limit=(Math.Min(.42,second)-penalty)*detail;
            for(int y=0;y<length&&diff<=limit;y+=stride){
                int i=(startA+y)*columns,k=(startB+y)*columns;
                for(int j=left;j<right;j++)diff+=Math.Min(96,Math.Abs(a[i+j]-b[k+j]));
            }
            if(diff>limit)continue;
            double err=(double)diff/detail+penalty;
            if(err<score){second=score;score=err;best=delta;}else second=Math.Min(second,err);
        }
        bool uncertain=score>.40||second-score<.012;
        if(uncertain||score-.16*Math.Abs(best)/h>.035){
            int shift=EdgeShift(a,b,h);
            if(shift!=int.MinValue&&ConsistentShift(a,b,shift,top,bottom,left,right)){
                matchScore=.16*Math.Abs(shift)/h+.04;
                return shift;
            }
            ambiguousText=false;
            int forward=TextOffset(a,b,top,bottom,left,right);
            if(forward!=int.MinValue)return forward;
            // Occlusion in the older frame can hide most of its landmarks.
            int reverse=TextOffset(b,a,top,bottom,left,right);
            if(reverse!=int.MinValue)return -reverse;
            if(uncertain||ambiguousText)return int.MinValue;
        }
        matchScore=score;
        return best;
    }
    // Sparse tables have long horizontal rules and large empty cells.
    // Match high-contrast horizontal changes (glyphs), counting support
    // per row so one rule or one animated control cannot decide the shift.
    int TextOffset(int[] a,int[] b,int top,int bottom,int left,int right){
        int span=bottom-top,range=span*4/5;
        int[] starts=new int[bottom+1];
        var points=new List<int>();
        for(int y=top;y<bottom;y++){
            starts[y]=points.Count;
            for(int x=left;x+1<right;x++){
                int i=y*columns+x;
                if(Math.Abs(a[i]-a[i+1])>=36)points.Add(i);
            }
        }
        starts[bottom]=points.Count;
        // Dense photographs already have enough evidence in the first pass.
        if(points.Count>span*16)return int.MinValue;
        int best=0;
        double first=0,second=0;
        for(int d=-range;d<=range;d++){
            int guard=Math.Min(48,(span-Math.Abs(d))/10);
            int lo=top+guard+Math.Max(0,d),hi=bottom-guard+Math.Min(0,d);
            int total=starts[hi]-starts[lo];
            if(total<28)continue;
            int hits=0,rows=0,firstRow=-1,lastRow=-1;
            int missesAllowed=(int)(total*.45);
            for(int k=starts[lo];k<starts[hi];k++){
                if(k-starts[lo]-hits>missesAllowed)break;
                int i=points[k],j=i-d*columns;
                if(Math.Abs(a[i]-b[j])>16||Math.Abs(a[i+1]-b[j+1])>16)continue;
                hits++;
                int y=i/columns;
                if(y!=lastRow){rows++;lastRow=y;if(firstRow<0)firstRow=y;}
            }
            if(rows<10||lastRow-firstRow<Math.Min(45,(hi-lo)/3))continue;
            double quality=(double)hits/(total+12);
            if(quality>first){second=first;first=quality;best=d;}
            else second=Math.Max(second,quality);
        }
        if(first>=.58&&first-second<.12)ambiguousText=true;
        if(first<.68||first-second<.12)return int.MinValue;
        matchScore=(1-first)*.5+.16*Math.Abs(best)/span;
        return best;
    }
    // Replace the old viewport edge up to the midpoint of the overlap.
    // Each seam then uses interior pixels from both views, without blending.
    void Extend(Bitmap frame,int extra,bool top){
        int overlap=frame.Height-extra;
        int trim=Math.Max(0,Math.Min(overlap,overlap/2+(top?seamBias:-seamBias)));
        int length=extra+trim;
        var part=frame.Clone(new Rectangle(0,top?0:frame.Height-length,frame.Width,length),PixelFormat.Format32bppRgb);
        while(trim>0){
            int index=top?0:pieces.Count-1;
            var old=pieces[index];
            int keep=old.Height-trim;
            if(keep>0)
                pieces[index]=old.Clone(new Rectangle(0,top?trim:0,width,keep),PixelFormat.Format32bppRgb);
            else pieces.RemoveAt(index);
            trim-=old.Height;
            old.Dispose();
        }
        pieces.Insert(top?0:pieces.Count,part);
    }
    public int Add(Bitmap b){
        if(last!=null&&(b.Width!=width||b.Height!=ViewHeight))return -1;
        var rows=Read(b);
        if(SameRows(rejected,rows))return -1;
        int origin=ViewY;
        if(SameRows(last,rows))return 0;
        bool repeated=last!=null&&RepeatedStep(rows,b.Height);
        int delta=last==null?0:repeated?previousStep:Offset(last,rows,b.Height);
        // After a fast reversal compare both document ends as well. A small
        // matching fragment of a repeated paragraph can be a false positive.
        if(last!=null&&!repeated&&(delta==int.MinValue||matchScore>.045)){
            double best=delta==int.MinValue?double.MaxValue:matchScore;
            int bias=seamBias;
            foreach(var anchor in new[]{firstView,endView}){
                if(anchor==last)continue;
                int step=Offset(anchor,rows,b.Height);
                if(step==int.MinValue||matchScore+.012>=best)continue;
                best=matchScore;bias=seamBias;
                origin=anchor==firstView?0:height-ViewHeight;
                delta=step;
            }
            seamBias=bias;
        }
        if(delta==int.MinValue){scratch=rejected;rejected=rows;return -1;}
        rejected=null;
        if(last!=null&&delta==0&&origin==ViewY)return 0;
        int next=origin+delta;
        int before=Math.Max(0,-next),after=Math.Max(0,next+b.Height-height);
        int extra=before+after;
        if(height+extra>30000||(long)b.Width*(height+extra)>45000000)return -2;
        ObserveSides(b,rows);
        previousStep=next-ViewY;
        if(before>0)Extend(b,before,true);
        if(after>0)Extend(b,after,false);
        if(last==null||before>0)firstView=rows;
        if(last==null||after>0)endView=rows;
        // Never overwrite an anchor or the baseline used to detect fixed sidebars.
        scratch=last!=firstView&&last!=endView&&last!=baseline?last:null;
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
        PaintSides(g,new Rectangle(frame.Location,new Size(w,Math.Max(1,(int)(height*scale)))));
        using(var p=new Pen(Color.DeepSkyBlue,2))
            g.DrawRectangle(p,frame.Left,frame.Top+(int)(ViewY*scale),w,Math.Max(1,(int)(ViewHeight*scale)));
    }
    public Bitmap Finish(){
        Bitmap b=new Bitmap(width,height,PixelFormat.Format32bppRgb);
        using(var g=Graphics.FromImage(b)){int y=0;foreach(var part in pieces){g.DrawImageUnscaled(part,0,y);y+=part.Height;}PaintSides(g,new Rectangle(Point.Empty,b.Size));}
        return b;
    }
    public void Dispose(){if(initial!=null)initial.Dispose();foreach(var b in pieces)b.Dispose();pieces.Clear();}
}

partial class LongShot:Form {
    [DllImport("user32.dll")]static extern void mouse_event(uint flags,uint x,uint y,int delta,UIntPtr info);
    [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint flags,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);
    [DllImport("user32.dll")]static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
    // Only pace vertical wheel input over the current capture. Leave keyboard,
    // clicks, modified gestures and wheels outside the selection untouched.
    delegate IntPtr WheelProc(int code,IntPtr message,IntPtr data);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id,WheelProc proc,IntPtr module,uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr msg,IntPtr data);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
    [StructLayout(LayoutKind.Sequential)]
    struct WheelData {public Point location; public int data,flags,time; public UIntPtr extra;}
    static readonly UIntPtr ownWheel=new UIntPtr(0x5153574c);
    Control wheelPump;
    int pendingWheel,lastWheel,wheelLimit=120,stillFrames;
    bool waitingForFrame,previewDirty;
    DateTime lastPreview;
    DateTime sentAt;
    IntPtr wheelTarget;
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
    void BeginWheel(){
        if(wheelPump!=null)return;
        // The low-level callback must not wait for GDI capture or repaint.
        // Run it on a small message pump and marshal only wheel deltas.
        IntPtr page=GetForegroundWindow();
        var started=new System.Threading.ManualResetEventSlim();
        var thread=new System.Threading.Thread(()=>{
            using(var pump=new Control()){
                var handle=pump.Handle;
                WheelProc proc=(code,message,data)=>{
                    if(code>=0&&message==new IntPtr(0x20a)&&GetForegroundWindow()==page){
                        var ev=(WheelData)Marshal.PtrToStructure(data,typeof(WheelData));
                        if(ev.extra!=ownWheel&&region.Contains(ev.location)&&
                           GetAsyncKeyState(16)>=0&&GetAsyncKeyState(17)>=0&&GetAsyncKeyState(18)>=0){
                            try{
                                BeginInvoke((Action)(()=>{
                                    if(wheelPump!=pump||!timer.Enabled)return;
                                    var dest=WindowFromPoint(ev.location);
                                    if(dest!=IntPtr.Zero&&GetAncestor(dest,2)==page)
                                        QueueWheel(dest,ev.data>>16);
                                }));
                                return new IntPtr(1);
                            }catch(InvalidOperationException){}
                        }
                    }
                    return CallNextHookEx(IntPtr.Zero,code,message,data);
                };
                var hook=SetWindowsHookEx(14,proc,GetModuleHandle(null),0);
                if(hook!=IntPtr.Zero)wheelPump=pump;
                started.Set();
                if(hook==IntPtr.Zero)return;
                try{Application.Run();}
                finally{UnhookWindowsHookEx(hook);GC.KeepAlive(proc);}
            }
        });
        thread.IsBackground=true;
        thread.Start();started.Wait();
    }
    void EndWheel(){
        var pump=wheelPump;wheelPump=null;
        if(pump!=null)pump.BeginInvoke((Action)Application.ExitThread);
        pendingWheel=0;waitingForFrame=false;
    }
    void QueueWheel(IntPtr dest,int delta){
        if(wheelTarget!=dest||Math.Sign(delta)!=Math.Sign(pendingWheel))pendingWheel=0;
        wheelTarget=dest;
        pendingWheel=Math.Max(-3600,Math.Min(3600,pendingWheel+delta));
    }
    void AdvanceWheel(){
        if(pendingWheel==0||waitingForFrame||(DateTime.UtcNow-sentAt).TotalMilliseconds<155)return;
        var pos=Cursor.Position;
        if(!region.Contains(pos)||ModifierKeys!=Keys.None||WindowFromPoint(pos)!=wheelTarget||
           GetAncestor(wheelTarget,2)!=GetForegroundWindow()){
            pendingWheel=0;return;
        }
        if(auto!=0)Pause();
        int limit=wheelLimit;
        int step=Math.Sign(pendingWheel)*Math.Min(limit,Math.Abs(pendingWheel));
        pendingWheel-=step;lastWheel=step;waitingForFrame=true;stillFrames=0;sentAt=DateTime.UtcNow;
        mouse_event(0x800,0,0,step,ownWheel);
    }
    readonly bool fullScreen;
    readonly Rectangle sourceArea;
    readonly Timer timer=new Timer{Interval=65};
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
    FloatingPreview floating;
    DateTime failedAt;
    Rectangle floatingBounds;
    sealed class FloatingPreview:Form {
        [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h,uint value);
        [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr h,out uint value);
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        bool excluded;
        Stitcher image;
        readonly Rectangle available;
        public FloatingPreview(Rectangle bounds){
            available=bounds;
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
            StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
            DoubleBuffered=true;Opacity=.99;BackColor=Color.FromArgb(46,51,60);
        }
        protected override bool ShowWithoutActivation{get{return true;}}
        protected override CreateParams CreateParams{
            get{var p=base.CreateParams;p.ExStyle|=0x08080020;return p;} // no activation, layered, click through
        }
        protected override void OnHandleCreated(EventArgs e){
            base.OnHandleCreated(e);
            uint affinity;
            excluded=SetWindowDisplayAffinity(Handle,0x11)&&GetWindowDisplayAffinity(Handle,out affinity)&&affinity==0x11;
        }
        public void UpdateImage(Stitcher value){
            image=value;
            double scale=Math.Min((available.Width-8.0)/image.width,(available.Height-8.0)/image.height);
            Bounds=new Rectangle(available.Location,new Size(8+(int)Math.Ceiling(scale*image.width),8+(int)Math.Ceiling(scale*image.height)));
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e){
            image.Preview(e.Graphics,Rectangle.Inflate(ClientRectangle,-4,-4));
        }
        public Bitmap CaptureArea(Rectangle area){
            if(excluded||!Visible)return QuickShot.Grab(area);
            Hide();
            try{DwmFlush();return QuickShot.Grab(area);}
            finally{
                Show();
                var owner=Owner as LongShot;
                if(owner!=null&&GetForegroundWindow()==Handle)owner.RestorePage();
            }
        }
    }
    string message="在选区内上下滚动";
    readonly Color blue=Color.FromArgb(10,145,255);
    Button up,down;
    float uiScale;
    int D(int value){return (int)Math.Round(value*uiScale);}
    protected override bool ShowWithoutActivation {get{return true;}}
    public LongShot(Rectangle r,Mark stamp=null,int radius=0,bool shadow=false,Rectangle? fixture=null){
        var monitor=fixture??Screen.FromPoint(new Point(r.X+r.Width/2,r.Y+r.Height/2)).Bounds;
        uiScale=Math.Min(UiMap.ScaleAt(monitor.Location),Math.Min(monitor.Width/362f,monitor.Height/200f));
        int barWidth=D(338),reserve=D(50),required=D(49);
        if(monitor.Contains(r)&&r.Bottom+required>monitor.Bottom&&r.Top-required<monitor.Top&&
           Math.Max(r.Left-monitor.Left,monitor.Right-r.Right)<barWidth+D(24)&&monitor.Bottom-reserve-r.Top>=100){
            r.Height=monitor.Bottom-reserve-r.Top;
            message="已为工具栏预留底部空间";
        }
        fullScreen=r.Left==monitor.Left&&r.Right==monitor.Right&&r.Top==monitor.Top&&r.Bottom==monitor.Bottom-reserve;
        join.TrackSides=fullScreen;
        region=r;center=new Point(r.X+r.Width/2,r.Y+r.Height/2);
        watermark=stamp;cornerRadius=radius;addShadow=shadow;
        FormBorderStyle=FormBorderStyle.None;TopMost=true;StartPosition=FormStartPosition.Manual;
        ShowInTaskbar=false;DoubleBuffered=true;KeyPreview=true;AutoScaleMode=AutoScaleMode.None;
        BackColor=Color.FromArgb(46,51,60);Text="QuickShot · 长截图";
        Font=new Font("Microsoft YaHei UI",D(14),GraphicsUnit.Pixel);
        Bounds=fixture??SystemInformation.VirtualScreen;
        hole=r;hole.Offset(-Left,-Top);
        sourceArea=hole;
        var cut=new Region(ClientRectangle);cut.Exclude(hole);Region=cut;
        var m=monitor;m.Offset(-Left,-Top);
        int left=hole.Left-m.Left,right=m.Right-hole.Right;
        bool sideBar=hole.Bottom+required>m.Bottom&&hole.Top-required<m.Top;
        bool useLeft=left>=right||!sideBar&&left>=D(232);
        int available=useLeft?left:right;
        int w=Math.Min(D(340),available-D(24));
        int x=useLeft?hole.Left-D(12)-w:hole.Right+D(12);
        if(w>=D(90))preview=new Rectangle(x,m.Top+16,w,m.Height-32);
        if(preview.IsEmpty&&r.Width>=320&&r.Height>=160)
            floatingBounds=new Rectangle(r.Left+14,r.Top+14,Math.Min(D(280),r.Width/4),r.Height-28);
        int bx=Math.Max(m.Left,Math.Min(m.Right-barWidth,hole.Right-barWidth));
        if(hole.Bottom+required<=m.Bottom)controls=new Rectangle(bx,hole.Bottom+D(7),barWidth,D(40));
        else if(hole.Top-required>=m.Top)controls=new Rectangle(bx,hole.Top-D(47),barWidth,D(40));
        else if(available>=barWidth+D(24)){
            controls=new Rectangle(x,m.Bottom-D(56),barWidth,D(40));preview.Height-=D(54);
        }
        if(!controls.IsEmpty&&controls.IntersectsWith(preview)){
            if(controls.Top>m.Top+m.Height/2)preview.Height=controls.Top-preview.Top-10;
            else{int bottom=preview.Bottom;preview.Y=controls.Bottom+10;preview.Height=bottom-preview.Top;}
        }
        if(preview.Width>=D(180)&&preview.Height>D(100)){
            info=new Rectangle(preview.Left,preview.Bottom-D(36),preview.Width,D(36));preview.Height-=D(42);
        }else if(!controls.IsEmpty){
            var candidate=new Rectangle(controls.Left-D(270),controls.Top,D(264),D(40));
            if(m.Contains(candidate)&&!candidate.IntersectsWith(preview))info=candidate;
        }
        // A full-monitor window can intercept wheel routing even with a
        // transparent client region. Keep only the strip below the capture.
        if(fullScreen){
            int dy=hole.Bottom,dx=hole.Left;
            Region=null;
            Bounds=new Rectangle(r.Left,r.Bottom,r.Width,monitor.Bottom-r.Bottom);
            controls.Offset(-dx,-dy);
            if(!info.IsEmpty)info.Offset(-dx,-dy);
            hole.Offset(-dx,-dy);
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
        timer.Tick+=(s,e)=>{
            TickFrame();
            // Schedule from completion, even when sampling exceeded the interval.
            if(timer.Enabled){timer.Stop();timer.Start();}
        };
        Shown+=(s,e)=>{
            RegisterHotKey(Handle,401,0x4000,27);
            if(fullScreen&&(firstWheel==0||!region.Contains(Cursor.Position)))Cursor.Position=center;
            RefreshPreview();RestorePage();BeginWheel();timer.Start();
        };
    }
    public bool CanShow {get{return !controls.IsEmpty&&!controls.IntersectsWith(hole);}}
    public void Seed(Bitmap screen,int wheel){
        background=fullScreen?screen.Clone(new Rectangle(sourceArea.Left,sourceArea.Bottom,Width,Height),PixelFormat.Format32bppRgb):(Bitmap)screen.Clone();
        using(var g=Graphics.FromImage(background))
        using(var shade=new SolidBrush(Color.FromArgb(153,0,0,0)))g.FillRectangle(shade,ClientRectangle);
        using(var b=screen.Clone(sourceArea,PixelFormat.Format32bppRgb))join.Add(b);
        firstWheel=wheel;
    }
    protected override CreateParams CreateParams{
        get{var p=base.CreateParams;if(fullScreen)p.ExStyle|=0x08000000;return p;}
    }
    void RestorePage(){
        IntPtr root=GetAncestor(WindowFromPoint(center),2);
        if(root!=IntPtr.Zero&&root!=Handle&&GetForegroundWindow()!=root)SetForegroundWindow(root);
    }
    protected override void WndProc(ref Message m){
        if(fullScreen&&m.Msg==0x20A&&ModifierKeys==Keys.None){
            // A wheel over the status strip has no underlying page there.
            var dest=WindowFromPoint(center);
            if(dest!=IntPtr.Zero&&GetAncestor(dest,2)!=Handle){
                PostMessage(dest,m.Msg,m.WParam,new IntPtr((center.Y<<16)|(center.X&65535)));
                m.Result=IntPtr.Zero;return;
            }
        }
        if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
        if(m.Msg==0x312&&m.WParam.ToInt32()==401){Close();return;}
        base.WndProc(ref m);
    }
    Button Add(string text,int dx,int w,Action click){
        var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=Color.White,ForeColor=Color.FromArgb(32,44,62),Cursor=Cursors.Hand,
            Bounds=new Rectangle(controls.Left+D(dx),controls.Top,D(dx+w)-D(dx),controls.Height),TabStop=false};
        b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Color.AliceBlue;
        b.Click+=(s,e)=>click();Controls.Add(b);return b;
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        if(background!=null)g.DrawImage(background,e.ClipRectangle,e.ClipRectangle,GraphicsUnit.Pixel);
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
        pendingWheel=0;waitingForFrame=false;Pause();failedAt=DateTime.MinValue;join.Dispose();join=new Stitcher{TrackSides=fullScreen};ready=false;firstWheel=0;
        timer.Start();TickFrame();
    }
    void RefreshPreview(){
        if(!floatingBounds.IsEmpty&&join.height>0&&Visible){
            if(floating==null)floating=new FloatingPreview(floatingBounds);
            floating.UpdateImage(join);
            if(!floating.Visible){
                floating.Show(this);
                // WinForms can activate an owned preview despite WS_EX_NOACTIVATE.
                if(GetForegroundWindow()==floating.Handle)RestorePage();
            }
        }
        if(!preview.IsEmpty)Invalidate(Rectangle.Inflate(preview,3,3));
        if(!info.IsEmpty)Invalidate(info);
    }
    void TickFrame(){
        try{
            if(!ready){
                ready=true;
                if(firstWheel!=0&&region.Contains(Cursor.Position)&&ModifierKeys==Keys.None){
                    int initial=firstWheel;firstWheel=0;
                    if(pendingWheel==0||Math.Sign(pendingWheel)==Math.Sign(initial))
                        QueueWheel(WindowFromPoint(Cursor.Position),initial);
                    AdvanceWheel();return;
                }
            }
            int oldY=join.ViewY,oldHeight=join.height,n;
            using(var b=floating==null?QuickShot.Grab(region):floating.CaptureArea(region))n=join.Add(b);
            string old=message;
            if(n==-1){
                if(failedAt==DateTime.MinValue){
                    failedAt=DateTime.UtcNow;
                }
                waitingForFrame=false;
                if((DateTime.UtcNow-failedAt).TotalMilliseconds>1000){
                    if(auto!=0)Pause();
                    if(!message.Contains("缺少"))pendingWheel=0;
                    else{waitingForFrame=false;wheelLimit=120;AdvanceWheel();}
                    message="缺少重叠，请稍回滚";
                }
            }else if(n==-2){
                pendingWheel=0;Pause();message="已达上限，请保存";
            }else{
                failedAt=DateTime.MinValue;
                if(waitingForFrame&&Math.Abs(lastWheel)>=120&&(n>0||oldY!=join.ViewY)&&oldHeight>0){
                    int moved=Math.Max(n,Math.Abs(oldY-join.ViewY));
                    int steps=(int)(.55*region.Height*Math.Abs(lastWheel)/(120.0*moved));
                    wheelLimit=120*Math.Max(1,Math.Min(2,steps));
                }
                if(n>0||oldY!=join.ViewY||(++stillFrames>=3&&(DateTime.UtcNow-sentAt).TotalMilliseconds>230))
                    waitingForFrame=false;
                AdvanceWheel();
                message=auto==0?"在选区内上下滚动":"移动鼠标暂停";
                if(auto!=0){
                    if(Cursor.Position!=center||WindowFromPoint(center)!=target||ModifierKeys!=Keys.None)Pause();
                    else if(DateTime.UtcNow>=nextStep){
                        if(n==0&&oldY==join.ViewY)unchanged++;else unchanged=0;
                        if(unchanged>=5){Pause();message="画面未变化，已暂停";}
                        else{mouse_event(0x800,0,0,auto,ownWheel);nextStep=DateTime.UtcNow.AddMilliseconds(380);}
                    }
                    else if(n>0||oldY!=join.ViewY)unchanged=0;
                }
            }
            timer.Interval=pendingWheel!=0||waitingForFrame?32:65;
            if(n>0||oldY!=join.ViewY||message!=old)previewDirty=true;
            if(previewDirty&&(pendingWheel==0||(DateTime.UtcNow-lastPreview).TotalMilliseconds>=450)){
                RefreshPreview();lastPreview=DateTime.UtcNow;previewDirty=false;
            }
        }catch(Exception ex){Pause();timer.Stop();EndWheel();QuickShot.Error(ex);}
    }
    void Finish(int mode){
        timer.Stop();EndWheel();Pause();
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
        if(ok)Close();else{RegisterHotKey(Handle,401,0x4000,27);BeginWheel();timer.Start();}
    }
    protected override void OnFormClosed(FormClosedEventArgs e){
        EndWheel();
        if(floating!=null)floating.Dispose();
        UnregisterHotKey(Handle,401);timer.Dispose();join.Dispose();
        if(background!=null)background.Dispose();
        QuickShot.busy=editMode;base.OnFormClosed(e);
    }
}
