using System;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;
using System.Runtime.InteropServices;

class Pin:Form {
    static List<Pin> pins=new List<Pin>();
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int value);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point position);
    bool passing;
    internal void UpdateCloseButton(Point position){
        if(!Visible||IsDisposed)return;
        // Treat the image and its child button as one hover surface.
        IntPtr target=WindowFromPoint(position);
        closePin.Visible=!passing&&Bounds.Contains(position)&&
            (target==Handle||(closePin.IsHandleCreated&&target==closePin.Handle));
    }
    sealed class CloseButton:Button {
        bool hover;
        public CloseButton(){
            AccessibleName="关闭这张贴图";Cursor=Cursors.Hand;TabStop=false;
            FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
            BackColor=Color.Transparent;DoubleBuffered=true;Visible=false;
        }
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float d=Width-2,c=(Width-1)/2f,r=d*.22f;
            if(d<=0)return;
            using(var fill=new SolidBrush(Color.FromArgb(hover?150:102,0,0,0)))
            using(var pen=new Pen(Color.White,Math.Max(1,d*.05f))){
                g.FillEllipse(fill,.5f,.5f,d,d);

                pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
                g.DrawLine(pen,c-r,c-r,c+r,c+r);g.DrawLine(pen,c-r,c+r,c+r,c-r);
            }
        }
    }
    readonly CloseButton closePin=new CloseButton();
    Bitmap image;
    double scale;
    Point grab;
    void Pass(bool enable){
        passing=enable;
        int style=GetWindowLong(Handle,-20);
        SetWindowLong(Handle,-20,enable?style|0x80020:style&~0x20);
        UpdateCloseButton(Cursor.Position);
    }
    public static void Restore(){foreach(Pin p in pins)p.Pass(false);}
    public Pin(Bitmap b,Point pos){
        image=b;BackColor=Color.White;pins.Add(this);
        Text="QuickShot 贴图";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
        StartPosition=FormStartPosition.Manual;DoubleBuffered=true;
        var screen=Screen.FromPoint(pos).WorkingArea;
        scale=Math.Min(1,Math.Min((double)screen.Width/b.Width,(double)screen.Height/b.Height));
        Controls.Add(closePin);
        EventHandler refresh=(s,e)=>UpdateCloseButton(Cursor.Position);
        Shown+=refresh;
        MouseEnter+=refresh;MouseLeave+=refresh;MouseCaptureChanged+=refresh;
        closePin.MouseEnter+=refresh;closePin.MouseLeave+=refresh;
        closePin.Click+=(s,e)=>Close();
        LocationChanged+=(s,e)=>LayoutClose();
        ResizeImage();
        Location=new Point(Math.Max(screen.Left,Math.Min(pos.X,screen.Right-Width)),Math.Max(screen.Top,Math.Min(pos.Y,screen.Bottom-Height)));
        var menu=new ContextMenuStrip();
        menu.Items.Add("复制图片",null,(s,e)=>FrameStyle.Copy(b));
        menu.Items.Add("另存为",null,(s,e)=>QuickShot.Export(b,true));
        var opacity=new ToolStripMenuItem("透明度");menu.Items.Add(opacity);
        foreach(int n in new[]{100,85,70,50,30})opacity.DropDownItems.Add(n+"%",null,(s,e)=>Opacity=n/100.0);
        menu.Items.Add("原始大小",null,(s,e)=>{scale=1;ResizeImage();});
        menu.Items.Add("鼠标穿透（托盘菜单恢复）",null,(s,e)=>Pass(true));
        menu.Items.Add("关闭贴图",null,(s,e)=>Close());ContextMenuStrip=menu;
        MouseDown+=(s,e)=>grab=e.Location;
        MouseMove+=(s,e)=>{if(e.Button==MouseButtons.Left)Location=new Point(Left+e.X-grab.X,Top+e.Y-grab.Y);};
        MouseWheel+=(s,e)=>{double old=scale;scale=Math.Max(.01,Math.Min(6,scale*(e.Delta>0?1.1:1/1.1)));ResizeImage();Left+=(int)(e.X*(1-scale/old));Top+=(int)(e.Y*(1-scale/old));};
        DoubleClick+=(s,e)=>Close();
        KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Close();if(e.Control&&e.KeyCode==Keys.C)FrameStyle.Copy(b);};
        Disposed+=(s,e)=>{pins.Remove(this);image.Dispose();menu.Dispose();};
    }
    protected override void OnResize(EventArgs e){
        base.OnResize(e);
        LayoutClose();
    }
    void LayoutClose(){
        if(closePin==null)return;
        float dpi=UiMap.ScaleAt(Screen.FromRectangle(Bounds).Bounds.Location);
        int edge=Math.Min(ClientSize.Width,ClientSize.Height);
        int margin=Math.Min((int)Math.Round(13*dpi),edge/8);
        int size=Math.Max(1,Math.Min((int)Math.Round(27*dpi),Math.Min(edge-2*margin,Math.Max(12,ClientSize.Width/3))));
        closePin.SetBounds(ClientSize.Width-margin-size,margin,size,size);
        closePin.Invalidate();
    }
    void ResizeImage(){Size=new Size(Math.Max(1,(int)(image.Width*scale)),Math.Max(1,(int)(image.Height*scale)));Invalidate();}
    protected override void OnPaint(PaintEventArgs e){e.Graphics.DrawImage(image,ClientRectangle);if(!Image.IsAlphaPixelFormat(image.PixelFormat))e.Graphics.DrawRectangle(Pens.DodgerBlue,0,0,Width-1,Height-1);}
}
