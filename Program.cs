using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
using W=System.Windows;
using C=System.Windows.Controls;

partial class QuickShot:Form {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mod,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    static string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"QuickShot","settings.txt");
    const string run=@"Software\Microsoft\Windows\CurrentVersion\Run";
    static readonly string[] defaultKeys={"Alt+A","Alt+S","Alt+P","Alt+D","Ctrl+Alt+C","Ctrl+Alt+I"};
    string[] keys=(string[])defaultKeys.Clone();
    string[] actions={"区域截图","滚动截图","固定剪贴板图片","提取文字","屏幕取色","导入图片编辑"};
    static bool jpg,copy=true,quiet=true,smart=true;
    internal static int CaptureZoom=12;
    static readonly int[] zoomValues={0,8,12,16};
    NotifyIcon tray=new NotifyIcon();
    W.Window settings;
    static bool capturing;
    public static bool busy {
        get{return capturing;}
        set{
            if(capturing==value)return;
            capturing=value;
            if(main==null||main.recording||main.IsDisposed)return;
            // Single keys must stay available for editing and OCR text input.
            if(value){
                for(int i=0;i<main.keys.Length;i++){
                    Shortcut key;
                    if(Shortcut.Parse(main.keys[i],out key)&&key.Mods==0)UnregisterHotKey(main.Handle,100+i);
                }
            }else main.ResumeKeys(true);
        }
    }
    static QuickShot main;
    static System.Threading.Mutex mutex;
    [STAThread] static int Main(string[] args){
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length>0 && args[0]=="--test") return Tests.Run(args.Length>1 && args[1]=="--screen");
        if(args.Length>0&&args[0]=="--hotkey-test"){
            try{TestDesktop();return 0;}
            catch(Exception ex){File.WriteAllText("test-error.log",ex.ToString());return 1;}
        }
        if(args.Length>0 && args[0]=="--scroll-test"){
            try{LongShot.TestBurst();LongShot.TestFullScroll();return 0;}
            catch(Exception e){File.WriteAllText("test-error.log",e.ToString());return 1;}
        }
        if(args.Length>0 && args[0]=="--ocr-test")return OcrTests.Run();
        bool first;
        mutex=new System.Threading.Mutex(true,@"Local\QuickShotDesktop_v1",out first);
        if(!first){MessageBox.Show("QuickShot 已在运行，请查看系统托盘。");return 0;}
        Application.ThreadException+=(s,e)=>Error(e.Exception);
        main=new QuickShot();
        try{main.Init(args.Length>0); Application.Run();}
        finally{main.tray.Dispose();main.Dispose();mutex.Dispose();}
        return 0;
    }
    public static void Error(Exception ex){MessageBox.Show(ex.Message,"QuickShot",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    public static Bitmap Grab(Rectangle area){
        Bitmap b=new Bitmap(area.Width,area.Height,PixelFormat.Format32bppRgb);
        try{using(Graphics g=Graphics.FromImage(b))g.CopyFromScreen(area.Location,Point.Empty,b.Size,CopyPixelOperation.SourceCopy);return b;}
        catch{b.Dispose();throw;}
    }
    public static bool Export(Bitmap b,bool save){
        try{
            if(save||!copy){
                using(var d=new System.Windows.Forms.SaveFileDialog{Filter="PNG 图片|*.png|JPEG 图片|*.jpg",FilterIndex=jpg?2:1,FileName="QuickShot_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")}) {
                    if(d.ShowDialog()!=DialogResult.OK)return false;
                    if(d.FilterIndex==1)b.Save(d.FileName,ImageFormat.Png);
                    else using(var flat=FrameStyle.White(b))flat.Save(d.FileName,ImageFormat.Jpeg);
                }
            }else FrameStyle.Copy(b);
            return true;
        }catch(Exception ex){Error(ex);return false;}
    }
    void Init(bool silent){
        tray.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        tray.Text="QuickShot 快截";tray.Visible=true;
        tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Start(0);};
        bool fresh=!File.Exists(file);
        try{
            if(!fresh){
                string[] p=File.ReadAllLines(file);
                int value;
                if(p.Length>10&&int.TryParse(p[10],out value)&&Array.IndexOf(zoomValues,value)>=0)CaptureZoom=value;
                if(p.Length>=5){Array.Copy(p,keys,3);if(p.Length>=7)keys[3]=p[6];if(p.Length>=9){keys[4]=p[7];keys[5]=p[8];}jpg=p[3]=="jpg";copy=p[4]=="yes";smart=p.Length<10||p[9]!="no";quiet=p.Length<6||p[5]=="yes";}
            }else Persist(true);
        }catch(Exception e){Error(e);}
        string fail=Bind();
        if(fail!="")tray.ShowBalloonTip(5000,"快捷键不可用",fail+"请右键托盘图标打开设置。",ToolTipIcon.Warning);
        else if(!silent)tray.ShowBalloonTip(4000,"QuickShot 已启动",keys[0]+" 截图，右键托盘图标可更改快捷键及自启。",ToolTipIcon.Info);
        if(!silent&&(fresh||!quiet))Options();
    }
    void Persist(bool start){
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        using(var k=Registry.CurrentUser.CreateSubKey(run)){
            if(start)k.SetValue("QuickShot","\""+Application.ExecutablePath+"\" --tray");
            else k.DeleteValue("QuickShot",false);
        }
        File.WriteAllLines(file,new[]{keys[0],keys[1],keys[2],jpg?"jpg":"png",copy?"yes":"no",quiet?"yes":"no",keys[3],keys[4],keys[5],smart?"yes":"no",CaptureZoom.ToString()});
    }
    string Bind(){
        var menu=new ContextMenuStrip();
        ReleaseKeys();
        string failed=RegisterKeys(false);
        for(int i=0;i<keys.Length;i++){
            int index=i;
            menu.Items.Add(actions[i]+"     "+keys[i],null,(s,e)=>Start(index));
        }
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("恢复所有贴图交互",null,(s,e)=>Pin.Restore());
        menu.Items.Add("设置",null,(s,e)=>Options());
        menu.Items.Add("退出 QuickShot",null,(s,e)=>{tray.Visible=false;Application.ExitThread();});
        var old=tray.ContextMenuStrip;tray.ContextMenuStrip=menu;if(old!=null)old.Dispose();
        return failed;
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312&&!recording){
            int index=m.WParam.ToInt32()-100;
            if(index>=0&&index<keys.Length)Start(index);
        }
        base.WndProc(ref m);
    }
    public static void ColorCopied(string value){
        if(main!=null)main.tray.ShowBalloonTip(1500,"已复制颜色",value,ToolTipIcon.Info);
    }
    void OpenPicture(string path){
        if(busy)return;
        busy=true;
        try{
            if(settings!=null)settings.Close();
            if(path==null)path=Editor.ChooseFile(null);
            if(path==null){busy=false;return;}
            var b=Editor.LoadPicture(path);
            Editor.Import(b,Screen.FromPoint(Cursor.Position).Bounds).Show();
        }catch(Exception ex){busy=false;Error(ex);}
    }
    void Start(int i){
        if(i==5){OpenPicture(null);return;}
        if(busy)return;
        if(i==2){
            using(Image im=Clipboard.GetImage()){
                if(im==null){tray.ShowBalloonTip(2000,"QuickShot","剪贴板里没有图片",ToolTipIcon.Info);return;}
                new Pin(new Bitmap(im),Cursor.Position).Show();
            }return;
        }
        if(settings!=null)settings.Close();
        busy=true;
        Timer delay=new Timer{Interval=130};
        delay.Tick+=(s,e)=>{
            delay.Dispose();
            try{
                Rectangle r=SystemInformation.VirtualScreen;
                var desktop=Grab(r);
                var editor=i==4?Editor.Picker(desktop,r,Cursor.Position):new Editor(desktop,r,i==1,i==3);
                if(smart&&i!=4)editor.EnableRecognition();
                editor.Show();
            }
            catch(Exception ex){busy=false;Error(ex);}
        };delay.Start();
    }
    public static void TestDesktop(){
        using(var host=new QuickShot()){
            if(!RegisterHotKey(host.Handle,398,0x4007,0x86))throw new Exception("hotkey test");
            UnregisterHotKey(host.Handle,398);
            host.keys=new[]{"F23","Ctrl+Shift+F24"};
            try{
                if(host.RegisterKeys(false)!="")throw new Exception("test key registration");
                host.Options(true);
            }finally{host.ReleaseKeys();host.tray.Dispose();}
        }
    }
    void Options(bool testing=false){
        if(settings!=null){settings.Activate();return;}
        var work=Screen.FromPoint(Cursor.Position).WorkingArea;
        float dpi=UiMap.ScaleAt(work.Location);
        var window=new W.Window{Title="QuickShot  ·  设置",MaxHeight=work.Height/dpi,Width=Math.Min(465,work.Width/dpi),SizeToContent=W.SizeToContent.Height,ResizeMode=W.ResizeMode.NoResize,WindowStartupLocation=W.WindowStartupLocation.CenterScreen,FontFamily=new W.Media.FontFamily("Microsoft YaHei UI"),FontSize=14};
        settings=window;
        var panel=new C.StackPanel{Margin=new W.Thickness(28)};
        window.Content=new C.ScrollViewer{Content=panel,VerticalScrollBarVisibility=C.ScrollBarVisibility.Auto};
        panel.Children.Add(new C.TextBlock{Text="QuickShot 设置",FontSize=23,FontWeight=W.FontWeights.Bold,Margin=new W.Thickness(0,0,0,18)});
        var auto=new C.CheckBox{Content="登录 Windows 后自动启动",IsChecked=Registry.GetValue(@"HKEY_CURRENT_USER\"+run,"QuickShot",null)!=null};
        var clip=new C.CheckBox{Content="完成时复制到剪贴板（关闭后改为另存为）",IsChecked=copy,Margin=new W.Thickness(0,16,0,14)};
        var background=new C.CheckBox{Content="手动启动时直接进入托盘",IsChecked=quiet,Margin=new W.Thickness(0,16,0,0)};
        var recognize=new C.CheckBox{Content="智能识别窗口和控件（按住 Shift 自由框选）",IsChecked=smart,Margin=new W.Thickness(0,16,0,0)};
        panel.Children.Add(auto);panel.Children.Add(background);panel.Children.Add(recognize);panel.Children.Add(clip);
        var format=new C.ComboBox{ItemsSource=new[]{"PNG","JPG"},SelectedIndex=jpg?1:0};
        Row(panel,"默认保存格式",format);
        var lens=new C.ComboBox{ItemsSource=new[]{"关闭","8×","12×","16×"},SelectedIndex=Array.IndexOf(zoomValues,CaptureZoom)};
        Row(panel,"截图放大镜",lens);
        var recorder=new Recorder(this,window,panel);
        var drop=new C.Button{Content="选择图片或将图片拖到此处编辑",Height=38,Margin=new W.Thickness(0,14,0,0),AllowDrop=true};
        drop.Click+=(s,e)=>OpenPicture(null);
        drop.DragOver+=(s,e)=>{e.Effects=e.Data.GetDataPresent(W.DataFormats.FileDrop)?W.DragDropEffects.Copy:W.DragDropEffects.None;e.Handled=true;};
        drop.Drop+=(s,e)=>{
            var files=e.Data.GetData(W.DataFormats.FileDrop) as string[];
            if(files!=null&&files.Length>0)OpenPicture(files[0]);
        };
        panel.Children.Add(drop);
        var ok=new C.Button{Content="保存设置",Background=W.Media.Brushes.RoyalBlue,Foreground=W.Media.Brushes.White,BorderThickness=new W.Thickness(0),Height=40,Margin=new W.Thickness(0,20,0,0)};
        ok.Click+=(s,e)=>{
            var next=recorder.Values();
            string invalid=Shortcut.Validate(next,actions);
            if(invalid!=""){W.MessageBox.Show(window,invalid);return;}
            var old=keys;
            keys=next;
            string fail=Bind();
            if(fail!=""){keys=old;Bind();W.MessageBox.Show(fail+"请修改后重试。");return;}
            int oldZoom=CaptureZoom;
            bool oldSmart=smart,oldQuiet=quiet,oldJpg=jpg,oldCopy=copy;
            CaptureZoom=zoomValues[lens.SelectedIndex];
            smart=recognize.IsChecked==true;
            quiet=background.IsChecked==true;jpg=format.SelectedIndex==1;copy=clip.IsChecked==true;
            try{Persist(auto.IsChecked==true);window.Close();}
            catch(Exception ex){
                keys=old;CaptureZoom=oldZoom;smart=oldSmart;quiet=oldQuiet;jpg=oldJpg;copy=oldCopy;
                Bind();Error(ex);
            }
        };
        panel.Children.Add(ok);
        window.Closed+=(s,e)=>settings=null;if(testing){
            window.Opacity=0;window.ShowInTaskbar=false;window.ShowActivated=false;
            Exception error=null;
            window.ContentRendered+=(s,e)=>{
                try{recorder.Test(window);}
                catch(Exception ex){error=ex;}
                finally{window.Close();}
            };
            window.ShowDialog();
            if(error!=null)throw error;
            return;
        }
        window.ShowDialog();
    }
    static void Row(C.StackPanel panel,string title,C.Control field){
        var row=new C.DockPanel{Margin=new W.Thickness(0,7,0,7)};
        row.Children.Add(new C.TextBlock{Text=title,Width=200,VerticalAlignment=W.VerticalAlignment.Center});
        field.Padding=new W.Thickness(7,4,7,4);row.Children.Add(field);panel.Children.Add(row);
    }
}
