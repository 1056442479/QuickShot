using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Automation;

// Take the Z-order snapshot before showing the screenshot overlay.
sealed class WindowTargets {
    delegate bool Visit(IntPtr h,IntPtr data);
    [DllImport("user32.dll")]static extern bool EnumWindows(Visit visit,IntPtr data);
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out Rect rect);
    [DllImport("user32.dll")]static extern bool ScreenToClient(IntPtr h,ref Point p);
    [DllImport("user32.dll")]static extern IntPtr ChildWindowFromPointEx(IntPtr h,Point p,uint flags);
    [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr h,int id,out Rect r,int size);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]static extern int Cloaked(IntPtr h,int id,out int value,int size);
    [StructLayout(LayoutKind.Sequential)]
    struct Rect {
        public int left,top,right,bottom;
        public Rectangle Bounds {get{return Rectangle.FromLTRB(left,top,right,bottom);}}
    }
    struct Entry {public IntPtr handle;public Rectangle bounds;}
    readonly List<Entry> windows=new List<Entry>();
    readonly Rectangle desktop;
    public WindowTargets(Rectangle bounds){
        desktop=bounds;
        var shell=GetShellWindow();
        EnumWindows((h,unused)=>{
            int hidden;
            if(h==shell||!IsWindowVisible(h)||IsIconic(h)||(GetWindowLong(h,-20)&0x20)!=0||
               (Cloaked(h,14,out hidden,4)==0&&hidden!=0))return true;
            Rect r;
            if(DwmGetWindowAttribute(h,9,out r,16)!=0&&!GetWindowRect(h,out r))return true;
            var box=Rectangle.Intersect(desktop,r.Bounds);
            if(box.Width>=4&&box.Height>=4)windows.Add(new Entry{handle=h,bounds=box});
            return true;
        },IntPtr.Zero);
    }
    public List<Rectangle> At(Point p,out IntPtr root){
        var found=new List<Rectangle>();
        root=IntPtr.Zero;
        foreach(var win in windows){
            if(!win.bounds.Contains(p))continue;
            root=win.handle;
            var parent=root;
            var box=win.bounds;
            found.Add(box);
            for(int depth=0;depth<16;depth++){
                var local=p;
                if(!ScreenToClient(parent,ref local))break;
                var child=ChildWindowFromPointEx(parent,local,5);
                Rect r;
                if(child==IntPtr.Zero||child==parent||!GetWindowRect(child,out r))break;
                box=Rectangle.Intersect(box,r.Bounds);
                if(!box.Contains(p)||box.Width<8||box.Height<8)break;
                if(!found.Contains(box))found.Insert(0,box);
                parent=child;
            }
            break;
        }
        if(found.Count==0)found.Add(Rectangle.Intersect(Screen.FromPoint(p).Bounds,desktop));
        return found;
    }
    // Read only geometry and control type, with a bounded search off the UI thread.
    public static List<Rectangle> ControlsAt(IntPtr root,Rectangle window,Point p){
        var result=new List<Rectangle>();
        try{
            var node=AutomationElement.FromHandle(root);
            var tree=TreeWalker.RawViewWalker;
            var clock=System.Diagnostics.Stopwatch.StartNew();
            int budget=160;
            for(int depth=0;depth<16&&node!=null&&budget>0;depth++){
                AutomationElement next=null;
                for(var child=tree.GetFirstChild(node);child!=null;child=tree.GetNextSibling(child)){
                    if(--budget<1||clock.ElapsedMilliseconds>700)return result;
                    var r=child.Current.BoundingRectangle;
                    if(r.IsEmpty||!r.Contains(p.X,p.Y))continue;
                    var box=Rectangle.Intersect(window,Rectangle.FromLTRB((int)Math.Floor(r.Left),(int)Math.Floor(r.Top),
                        (int)Math.Ceiling(r.Right),(int)Math.Ceiling(r.Bottom)));
                    var type=child.Current.ControlType;
                    if(box.Width>=12&&box.Height>=10&&type!=ControlType.Text&&type!=ControlType.ToolTip&&
                       box.Contains(p)&&!result.Contains(box))result.Add(box);
                    next=child;window=box;break;
                }
                node=next;
            }
        }catch(Exception){/* Closed or unsupported provider. Keep native bounds. */}
        return result;
    }
}

partial class Editor {
    // Geometry belongs to the frozen screenshot. Keep it only while the
    // same native window and child bounds are under the pointer.
    sealed class ControlCache {
        IntPtr root;
        Rectangle native;
        readonly List<Rectangle> known=new List<Rectangle>();
        public void Update(IntPtr window,List<Rectangle> hits,Point point,IEnumerable<Rectangle> controls){
            if(window!=root||native!=hits[0]){
                root=window;native=hits[0];known.Clear();
            }
            if(controls!=null)foreach(var box in controls){
                if(!box.Contains(point)||known.Contains(box))continue;
                if(known.Count==128)known.RemoveAt(0);
                known.Add(box);
            }
            foreach(var box in known)
                if(box.Contains(point)&&!hits.Contains(box))hits.Add(box);
            hits.Sort((a,b)=>((long)a.Width*a.Height).CompareTo((long)b.Width*b.Height));
        }
    }
    readonly ControlCache controlCache=new ControlCache();
    List<Rectangle> nativeHits;
    WindowTargets targets;
    List<Rectangle> candidates=new List<Rectangle>();
    Point probe,probeOrigin;
    int level,revision;
    IntPtr targetRoot;
    Timer probeTimer;
    bool probing,manual;
    Rectangle pressedTarget;
    Rectangle Candidate {
        get{if(dragging&&!pressedTarget.IsEmpty)return pressedTarget;
            return targets!=null&&!manual&&!dragging&&area.IsEmpty&&level<candidates.Count?
            candidates[level]:Rectangle.Empty;}
    }
    public void EnableRecognition(){
        targets=new WindowTargets(screen);
        probeTimer=new Timer{Interval=125};
        probeTimer.Tick+=(s,e)=>ProbeControls();
        Shown+=(s,e)=>TrackTarget(PointToClient(Cursor.Position));
        Disposed+=(s,e)=>probeTimer.Dispose();
    }
    void TrackTarget(Point p){
        if(targets==null||!area.IsEmpty||dragging)return;
        if(candidates.Count>0&&p==probe)return;
        if(candidates.Count>0&&candidates[0].Contains(p)&&
           (level>0||Math.Abs(p.X-probeOrigin.X)<=3&&Math.Abs(p.Y-probeOrigin.Y)<=3)){
            probe=p;return;
        }
        var previous=Candidate;
        var oldPoint=probe;
        revision++;probeOrigin=probe=p;level=0;
        nativeHits=targets.At(PointToScreen(p),out targetRoot).ConvertAll(ToLocal);
        candidates=new List<Rectangle>(nativeHits);
        controlCache.Update(targetRoot,candidates,p,null);
        probeTimer.Stop();
        if(targetRoot!=IntPtr.Zero&&!manual)probeTimer.Start();
        if(previous!=Candidate||(!previous.IsEmpty&&
            Screen.FromPoint(PointToScreen(oldPoint)).Bounds!=Screen.FromPoint(PointToScreen(p)).Bounds))Invalidate();
    }
    Rectangle ToLocal(Rectangle rect){rect.Offset(-screen.Left,-screen.Top);return rect;}
    void ProbeControls(){
        if(probing)return;
        probeTimer.Stop();
        if(Candidate.IsEmpty||targetRoot==IntPtr.Zero||level!=0)return;
        var point=PointToScreen(probe);
        var window=nativeHits[nativeHits.Count-1];window.Offset(screen.Location);
        var root=targetRoot;
        int id=revision;
        probing=true;
        System.Threading.Tasks.Task.Run(()=>WindowTargets.ControlsAt(root,window,point)).ContinueWith(task=>{
            probing=false;
            if(IsDisposed||!IsHandleCreated||task.IsFaulted||revision!=id||Candidate.IsEmpty||Capture)return;
            var previous=Candidate;
            candidates=new List<Rectangle>(nativeHits);
            controlCache.Update(root,candidates,probe,task.Result.ConvertAll(ToLocal));
            if(previous!=Candidate)Invalidate();
        },System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
    }
    bool CycleTarget(bool reverse){
        if(dragging||!area.IsEmpty||candidates.Count==0)return false;
        revision++;probeTimer.Stop();
        level=(level+(reverse?candidates.Count-1:1))%candidates.Count;Invalidate();return true;
    }
    void PreviewTarget(Graphics g,Rectangle box){
        using(var pen=new Pen(blue,2))g.DrawRectangle(pen,box.X+1,box.Y+1,box.Width-2,box.Height-2);
        var display=Screen.FromPoint(PointToScreen(probe)).Bounds;
        display.Offset(-screen.X,-screen.Y);
        int w=Math.Min(400,display.Width);
        int x=Math.Max(display.Left,Math.Min(box.X,display.Right-w));
        int y=box.Top-36>=display.Top?box.Top-36:box.Bottom+36<=display.Bottom?box.Bottom+6:display.Top+8;
        var badge=new Rectangle(x,y,w,30);
        Box(g,badge,ink,10);
        string mode=ocrFirst?"提取":scrollFirst?"滚动":"选中";
        Label(g,box.Width+" × "+box.Height+"    单击"+mode+"  ·  拖动框选  ·  Tab 切换  ·  Shift 自由",badge,Color.White,13);
    }
}
