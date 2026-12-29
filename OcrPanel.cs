using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

sealed class OcrPanel:Form {
    static readonly Color blue=Color.FromArgb(21,122,255),ink=Color.FromArgb(31,40,54);
    TextBox box=new TextBox{Multiline=true,AcceptsReturn=true,MaxLength=0};
    Label status=new Label();
    Button keep,merge,save,part,all,stop;
    int characters;
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr wParam,IntPtr lParam);
    Bitmap image;
    CancellationTokenSource cancel=new CancellationTokenSource();
    string lines="",joined="";
    bool merged,updating;
    Point drag;
    float scale;
    int D(int n){return (int)Math.Round(n*scale);}
    Font Face(int size,bool bold=false){return new Font("Microsoft YaHei UI",D(size),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    protected override CreateParams CreateParams{get{var c=base.CreateParams;c.ClassStyle|=0x20000;return c;}}
    Button Btn(string label,int x,int y,int w,int h,EventHandler click){
        var b=new Button{Text=label,Bounds=new Rectangle(D(x),D(y),D(w),D(h)),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(243,246,251),ForeColor=ink,Cursor=Cursors.Hand,TabStop=false};
        b.FlatAppearance.BorderSize=0;b.Click+=click;Controls.Add(b);
        using(var r=Mark.Round(b.ClientRectangle,D(12)))b.Region=new Region(r);
        return b;
    }
    public static Rectangle Position(Rectangle area,Rectangle screen,int width,int height){
        int x=area.Right+12;
        if(x+width>screen.Right)x=area.Left-width-12;
        if(x<screen.Left)x=screen.Right-width-10;
        return new Rectangle(Math.Max(screen.Left,Math.Min(screen.Right-width,x)),Math.Max(screen.Top,Math.Min(area.Top,screen.Bottom-height)),width,height);
    }
    public OcrPanel(Bitmap source,Rectangle area,float dpi){
        image=source;var screen=Screen.FromRectangle(area).WorkingArea;
        scale=Math.Max(.7f,Math.Min(Math.Min(screen.Width/420f,screen.Height/410f),Math.Max(1,dpi/96f)));
        int h=Math.Max(396,Math.Min((int)(screen.Height/scale)-10,Math.Max(448,Math.Min(700,(int)(area.Height/scale)))));
        FormBorderStyle=FormBorderStyle.None;Text="QuickShot · 提取文字";ShowInTaskbar=false;TopMost=true;
        AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
        Bounds=Position(area,screen,D(400),D(h));BackColor=Color.White;ForeColor=ink;DoubleBuffered=true;Font=Face(14);KeyPreview=true;
        using(var r=Mark.Round(ClientRectangle,D(24)))Region=new Region(r);
        Btn("×",350,10,34,32,(s,e)=>Close()).Font=Face(20);
        keep=Btn("保留换行",18,56,90,32,(s,e)=>Switch(false));
        merge=Btn("合并换行",112,56,90,32,(s,e)=>Switch(true));
        save=Btn("导出 TXT",288,56,94,32,(s,e)=>SaveText());
        stop=Btn("停止识别",288,56,94,32,(s,e)=>{
            cancel.Cancel();FinishStream(box.Text);
            status.Text=box.TextLength==0?"已停止识别":"已停止，保留已识别内容，可编辑或复制";
        });
        save.Visible=false;
        box.Bounds=new Rectangle(D(21),D(112),D(358),D(h-221));
        box.BorderStyle=BorderStyle.None;box.Font=Face(16);box.ForeColor=ink;box.BackColor=Color.White;
        box.HideSelection=false;box.ScrollBars=ScrollBars.Vertical;box.WordWrap=true;
        box.KeyDown+=(s,e)=>{if(e.Control&&e.KeyCode==Keys.A){box.SelectAll();e.SuppressKeyPress=true;}};
        box.TextChanged+=(s,e)=>{if(!updating){if(merged)joined=box.Text;else{lines=box.Text;joined=Paddle.Merge(lines);}Count();}};
        box.MouseUp+=(s,e)=>RefreshSelection();
        box.KeyUp+=(s,e)=>RefreshSelection();
        box.MouseMove+=(s,e)=>{if(e.Button==MouseButtons.Left)RefreshSelection();};
        Controls.Add(box);
        status.Bounds=new Rectangle(D(20),D(h-100),D(360),D(28));status.ForeColor=Color.SlateGray;status.Font=Face(13);Controls.Add(status);
        part=Btn("复制选中",18,h-58,132,40,(s,e)=>CopyText(box.SelectedText));
        all=Btn("复制已识别",160,h-58,222,40,(s,e)=>CopyText(box.Text));
        all.BackColor=blue;all.ForeColor=Color.White;all.FlatAppearance.MouseOverBackColor=Color.RoyalBlue;
        part.Enabled=all.Enabled=save.Enabled=keep.Enabled=merge.Enabled=false;
        status.Text="正在本机识别…";box.ReadOnly=true;
        MouseDown+=(s,e)=>drag=e.Location;
        MouseMove+=(s,e)=>{if(e.Button==MouseButtons.Left&&drag.Y<D(50)){Left+=e.X-drag.X;Top+=e.Y-drag.Y;}};
        KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;Close();}else if(e.Control&&e.KeyCode==Keys.S){e.SuppressKeyPress=true;if(save.Enabled)SaveText();}};
        Shown+=(s,e)=>{if(image!=null){box.Focus();Recognize();}};
        FormClosed+=(s,e)=>cancel.Cancel();
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var pen=new Pen(blue,D(2))){
            for(int i=0;i<4;i++){
                int x=D(i%2==0?20:40),y=D(i<2?16:36);
                g.DrawLine(pen,x,y,x+D(i%2==0?6:-6),y);g.DrawLine(pen,x,y,x,y+D(i<2?6:-6));
            }
        }
        using(var f=Face(14,true))using(var brush=new SolidBrush(blue))g.DrawString("A",f,brush,D(23),D(16));
        using(var f=Face(17,true))g.DrawString("提取文字",f,Brushes.Black,D(49),D(13));
        using(var f=Face(12))g.DrawString("本地识别",f,Brushes.SlateGray,D(137),D(19));
        using(var p=new Pen(Color.FromArgb(232,236,242)))g.DrawLine(p,D(18),D(99),Width-D(18),D(99));
    }
    async void Recognize(){
        var b=image;image=null;var token=cancel.Token;
        IProgress<string> progress=new Progress<string>(chunk=>{
            if(!token.IsCancellationRequested&&!IsDisposed&&box.ReadOnly)AppendChunk(chunk);
        });
        try{
            string text=await Task.Run(()=>{using(b)return Paddle.Extract(b,token,progress.Report);});
            if(!token.IsCancellationRequested&&!IsDisposed)FinishStream(text);
        }catch(Exception ex){
            if(token.IsCancellationRequested||IsDisposed)return;
            if(box.TextLength>0){
                FinishStream(box.Text);status.Text="识别中断，已保留部分结果";status.AccessibleDescription=ex.Message;
            }else{
                stop.Visible=false;box.Text="识别失败\r\n"+ex.Message;status.Text="请检查运行环境";all.Enabled=save.Enabled=false;
            }
        }
    }
    void AppendChunk(string chunk){
        int start=box.SelectionStart,length=box.SelectionLength;
        bool follow=length==0&&start==box.TextLength&&!box.Capture&&
            (start==0||box.GetPositionFromCharIndex(start-1).Y<box.ClientSize.Height);
        int top=SendMessage(box.Handle,0xCE,IntPtr.Zero,IntPtr.Zero).ToInt32(); // EM_GETFIRSTVISIBLELINE
        updating=true;
        try{
            box.AppendText(chunk);
            if(follow)box.ScrollToCaret();
            else{
                box.Select(start,length);
                int delta=top-SendMessage(box.Handle,0xCE,IntPtr.Zero,IntPtr.Zero).ToInt32();
                if(delta!=0)SendMessage(box.Handle,0xB6,IntPtr.Zero,new IntPtr(delta)); // EM_LINESCROLL
            }
        }finally{updating=false;}
        characters+=chunk.Replace("\r","").Replace("\n","").Length;
        RefreshSelection();all.Enabled=true;
        status.Text="已识别 "+characters+" 字，正在继续…  ·  可选中复制";
    }
    void FinishStream(string text){
        stop.Visible=false;save.Visible=true;all.Text="复制全部";
        lines=text;joined=Paddle.Merge(lines);box.ReadOnly=false;keep.Enabled=merge.Enabled=true;
        if(box.Text!=WindowsLines(text))Switch(false);
        else{
            keep.BackColor=Color.White;keep.ForeColor=blue;
            Count();
        }
        if(lines.Length==0)status.Text="未识别到文字，请重新框选清晰的文字区域";
    }
    void Switch(bool join){
        merged=join;updating=true;box.Text=WindowsLines(join?joined:lines);updating=false;
        keep.BackColor=join?Color.White:Color.AliceBlue;merge.BackColor=join?Color.AliceBlue:Color.White;
        keep.ForeColor=join?ink:blue;merge.ForeColor=join?blue:ink;
        box.Select(0,0);box.Focus();RefreshSelection();Count();
    }
    void RefreshSelection(){if(part!=null)part.Enabled=box.SelectionLength>0;}
    void Count(){
        RefreshSelection();all.Enabled=save.Enabled=box.TextLength>0;
        status.Text=box.Text.Replace("\r","").Replace("\n","").Length+" 字   ·   可直接编辑，拖选后复制";
    }
    static string WindowsLines(string s){return s.Replace("\r\n","\n").Replace("\n","\r\n");}
    public void SelfTest(string text){
        AppendChunk("截图");
        if(box.Text!="截图"||!all.Enabled||!box.ReadOnly)throw new Exception("partial result");
        box.Select(0,2);AppendChunk("\r\n第二行");
        if(!part.Enabled||box.SelectedText!="截图")throw new Exception("stream selection");
        stop.PerformClick();
        if(box.ReadOnly||!save.Enabled||box.Text!="截图\r\n第二行")throw new Exception("stop and keep");
        FinishStream(text);
        box.Select(0,2);RefreshSelection();
        if(!part.Enabled||box.SelectedText!="截图")throw new Exception("selection");
        Switch(true);
        if(box.Text.Contains("\n"))throw new Exception("merge");
        Switch(false);
        if(WindowsLines(box.Text)!=text)throw new Exception("restore");
        box.AppendText(" 123");
        if(!joined.EndsWith("123"))throw new Exception("edit");
        FinishStream(text);
        var path=Path.GetTempFileName();
        try{WriteText(path);if(File.ReadAllText(path)!=text)throw new Exception("txt");}
        finally{File.Delete(path);}
    }
    void WriteText(string path){File.WriteAllText(path,WindowsLines(box.Text),new UTF8Encoding(true));}
    public string CurrentText {get{return box.ReadOnly?"":box.Text;}}
    void CopyText(string s){
        try{if(s.Length>0){Clipboard.SetText(WindowsLines(s));status.Text="已复制到剪贴板";}}
        catch(Exception ex){QuickShot.Error(ex);}
    }
    void SaveText(){
        using(var d=new SaveFileDialog{Filter="UTF-8 文本|*.txt",FileName="QuickShot_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".txt"}){
            if(d.ShowDialog(this)!=DialogResult.OK)return;
            try{WriteText(d.FileName);status.Text="已导出 TXT";}
            catch(Exception ex){QuickShot.Error(ex);}
        }
    }
    protected override void Dispose(bool disposing){if(disposing&&image!=null){image.Dispose();image=null;}base.Dispose(disposing);}
}

partial class Editor {
    bool ocrFirst;
    void ExtractText(){
        if(area.Width<3||area.Height<3)return;
        selected=null;activeMask=null;tool=-1;Invalidate();
        var bounds=RectangleToScreen(area);
        float dpi=96*UiMap.ScaleAt(Screen.FromRectangle(bounds).Bounds.Location);
        using(var dialog=new OcrPanel(Result(),bounds,dpi)){
            dialog.ShowDialog(this);
        }
        Focus();Invalidate();
    }
}
