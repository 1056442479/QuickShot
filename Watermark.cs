using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Editor {
    const int WaterTool=7;
    TextBox waterInput;
    Color waterColor=swatches[0];
    bool waterPalette;
    Mark Watermark {get{return marks.FindLast(m=>m.tool==WaterTool);}}

    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr SendMessage(IntPtr handle,int msg,IntPtr w,string text);

    void OpenWater(){
        selected=null;tool=WaterTool;
        var saved=Watermark;
        if(saved!=null)waterColor=saved.color;
        waterInput=new TextBox{BorderStyle=BorderStyle.None,BackColor=Color.FromArgb(245,246,248),
            Font=new Font("Microsoft YaHei UI",14,GraphicsUnit.Pixel),MaxLength=16,
            Text=saved==null?"":saved.text,Width=198};
        waterInput.TextChanged+=(s,e)=>Invalidate();
        Toolbar(null);
        Controls.Add(waterInput);
        SendMessage(waterInput.Handle,0x1501,new IntPtr(1),"最多输入16个水印文字");
        waterInput.Focus();waterInput.SelectAll();Invalidate();
    }
    void CloseWater(bool cancel){
        if(waterInput==null)return;
        var old=Watermark;
        var text=waterInput.Text.Trim();
        var font=waterInput.Font;
        waterInput.Dispose();waterInput=null;font.Dispose();
        waterPalette=false;tool=-1;
        if(!cancel&&(old==null?text.Length>0:old.text!=text||old.color!=waterColor))
            Commit(new Mark{tool=WaterTool,text=text,color=waterColor});
        if(cancel&&old!=null)waterColor=old.color;
        Focus();Invalidate();
    }
    void WaterPanel(Graphics g,int cx,int y,bool above,Rectangle monitor){
        int x=Math.Max(monitor.Left,Math.Min(cx-155,monitor.Right-310));
        int top=above?y-64:y+62;
        var panel=new Rectangle(x,top,310,54);
        var tray=new Rectangle(x,top+(above?-62:64),310,52);
        palette=waterPalette?Rectangle.Union(panel,tray):panel;
        buttons[60]=new Rectangle(x+246,top+10,50,34);
        var field=toolsMap.Pixels(new Rectangle(x+22,top,198,54));
        int size=toolsMap.Px(14);
        if(waterInput.Font.Size!=size){
            var old=waterInput.Font;waterInput.Font=Mark.TextFont(size);old.Dispose();
        }
        waterInput.Width=field.Width;
        waterInput.Location=new Point(field.Left,field.Top+(field.Height-waterInput.Height)/2);
        if(g!=null){
            PanelBox(g,panel);
            Box(g,new Rectangle(x+12,top+8,220,38),waterInput.BackColor,10);
            Box(g,buttons[60],Color.FromArgb(235,236,239),10);
            Box(g,new Rectangle(x+252,top+17,20,20),waterColor,4);
            using(var pen=new Pen(ink,1.5f))g.DrawLines(pen,new[]{new Point(x+278,top+25),new Point(x+282,top+29),new Point(x+286,top+25)});
            if(waterPalette)PanelBox(g,tray);
        }
        if(!waterPalette)return;
        for(int i=0;i<swatches.Length;i++){
            var r=new Rectangle(x+14+40*i,tray.Y+10,32,32);
            buttons[61+i]=r;
            if(g==null)continue;
            if(waterColor==swatches[i]||hover==61+i)Box(g,r,Color.FromArgb(230,233,238),9);
            var tile=Rectangle.Inflate(r,-6,-6);
            Box(g,tile,swatches[i],4);
            if(swatches[i]==Color.White)g.DrawRectangle(Pens.Silver,tile);
        }
    }
    public static void Stamp(Graphics g,Rectangle rect,string text,Color color){
        if(string.IsNullOrWhiteSpace(text))return;
        var state=g.Save();
        g.SetClip(rect,CombineMode.Intersect);
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using(var brush=new SolidBrush(Color.FromArgb(100,color)))
        using(var font=new Font("Microsoft YaHei UI",26,GraphicsUnit.Pixel))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
            SizeF size=g.MeasureString(text,font);
            float diagonal=(size.Width+size.Height)*.70711f;
            float scale=Math.Min(1,Math.Min(rect.Width,rect.Height)*.92f/diagonal);
            int dx=Math.Max(260,(int)(diagonal*scale)+64);
            int dy=Math.Max(135,dx/2);
            int rows=rect.Height/(2*dy)+1,cols=rect.Width/(2*dx)+2;
            for(int row=-rows;row<=rows;row++)for(int col=-cols;col<=cols;col++){
                float x=rect.Left+rect.Width/2f+col*dx+(row%2==0?0:dx/2);
                float y=rect.Top+rect.Height/2f+row*dy;
                if(x<rect.Left-diagonal/2||x>rect.Right+diagonal/2||y<rect.Top-diagonal/2||y>rect.Bottom+diagonal/2)continue;
                var tile=g.Save();
                g.TranslateTransform(x,y);g.RotateTransform(-45);g.ScaleTransform(scale,scale);
                g.DrawString(text,font,brush,PointF.Empty,fmt);
                g.Restore(tile);
            }
        }
        g.Restore(state);
    }
}
