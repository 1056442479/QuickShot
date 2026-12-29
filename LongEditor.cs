using System;
using System.Drawing;
using System.Windows.Forms;

partial class Editor {
    bool longEdit;
    int wheelStart;
    public static Editor LongImage(Bitmap image,Rectangle monitor,Mark stamp,int radius,bool shade){
        var f=new Editor(image,monitor,false);
        f.longEdit=true;f.corner=radius;f.shadow=shade;
        f.area=new Rectangle(Math.Max(0,(monitor.Width-image.Width)/2),52,image.Width,image.Height);
        if(stamp!=null)f.Commit(stamp);
        return f;
    }
    // Keep the full resolution image; only the viewport and annotation coordinates move.
    void Pan(int amount){
        if(input!=null)EndText(false);
        int top=Math.Min(52,Math.Max(Height-196-area.Height,area.Y+amount));
        int dy=top-area.Y;
        if(dy==0)return;
        area.Offset(0,dy);
        foreach(var m in System.Linq.Enumerable.Concat(marks,redo)){
            m.a.Offset(0,dy);m.b.Offset(0,dy);
            for(int j=0;j<m.points.Count;j++){
                var pt=m.points[j];pt.Offset(0,dy);m.points[j]=pt;
            }
        }
        Invalidate();
    }
    protected override void OnMouseWheel(MouseEventArgs e){
        base.OnMouseWheel(e);
        if(e.Delta==0||Capture||ModifierKeys!=Keys.None||input!=null||waterInput!=null)return;
        if(longEdit){Pan(e.Delta);return;}
        if(!area.Contains(e.Location)||frameBar.Contains(e.Location)||Hit(e.Location)!=-1)return;
        wheelStart=e.Delta;Action(9);wheelStart=0;
    }
}
