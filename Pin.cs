using System;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;
using System.Runtime.InteropServices;

class Pin:Form {
    static List<Pin> pins=new List<Pin>();
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int value);
    Bitmap image;
    double scale;
    Point grab;
    void Pass(bool enable){
        int style=GetWindowLong(Handle,-20);
        SetWindowLong(Handle,-20,enable?style|0x80020:style&~0x20);
    }
    public static void Restore(){foreach(Pin p in pins)p.Pass(false);}
    public Pin(Bitmap b,Point pos){
        image=b;BackColor=Color.White;pins.Add(this);
        Text="QuickShot 贴图";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
        StartPosition=FormStartPosition.Manual;DoubleBuffered=true;
        var screen=Screen.FromPoint(pos).WorkingArea;
        scale=Math.Min(1,Math.Min((double)screen.Width/b.Width,(double)screen.Height/b.Height));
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
        FormClosed+=(s,e)=>{pins.Remove(this);image.Dispose();menu.Dispose();};
    }
    void ResizeImage(){Size=new Size(Math.Max(1,(int)(image.Width*scale)),Math.Max(1,(int)(image.Height*scale)));Invalidate();}
    protected override void OnPaint(PaintEventArgs e){e.Graphics.DrawImage(image,ClientRectangle);if(!Image.IsAlphaPixelFormat(image.PixelFormat))e.Graphics.DrawRectangle(Pens.DodgerBlue,0,0,Width-1,Height-1);}
}
