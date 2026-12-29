using System;
using System.Drawing;
using System.Windows.Forms;

partial class Editor {
    bool longEdit;
    int wheelStart;
    public static Editor LongImage(Bitmap image,Rectangle monitor,Mark stamp,int radius,bool shade){
        var f=new Editor(image,monitor,false);
        f.longEdit=true;f.corner=radius;f.shadow=shade;
        f.area=new Rectangle(Math.Max(0,(monitor.Width-image.Width)/2),f.ViewMap().Px(52),image.Width,image.Height);
        if(stamp!=null)f.Commit(stamp);
        return f;
    }
    // Keep the full resolution image; only the viewport and annotation coordinates move.
    void Pan(int amount,bool horizontal=false){
        var map=ViewMap();
        if(horizontal&&area.Width<=Width||!horizontal&&imported&&area.Height<=Height-map.Px(248))return;
        if(input!=null)EndText(false);
        int top=Math.Min(map.Px(52),Math.Max(Height-map.Px(196)-area.Height,area.Y+amount));
        int dx=horizontal?Math.Min(0,Math.Max(Width-area.Width,area.X+amount))-area.X:0;
        int dy=horizontal?0:top-area.Y;
        if(dx==0&&dy==0)return;
        area.Offset(dx,dy);
        foreach(var m in System.Linq.Enumerable.Concat(marks,redo)){
            m.a.Offset(dx,dy);m.b.Offset(dx,dy);
            for(int j=0;j<m.points.Count;j++){
                var pt=m.points[j];pt.Offset(dx,dy);m.points[j]=pt;
            }
        }
        Invalidate();
    }
    protected override void OnMouseWheel(MouseEventArgs e){
        base.OnMouseWheel(e);
        if(e.Delta==0||Capture||picking||ModifierKeys!=Keys.None&&!(imported&&ModifierKeys==Keys.Shift)||input!=null||waterInput!=null)return;
        if(longEdit){Pan(e.Delta,ModifierKeys==Keys.Shift);return;}
        if(!area.Contains(e.Location)||frameBar.Contains(e.Location)||Hit(e.Location)!=-1)return;
        wheelStart=e.Delta;Action(9);wheelStart=0;
    }
}
