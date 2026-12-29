using System.Windows.Forms;
using System.Collections.Generic;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
class Tests {
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);}
    static void TestPinClose(){
        using(var first=new Pin(new Bitmap(180,96),new Point(80,80)))
        using(var second=new Pin(new Bitmap(140,80),new Point(290,80))){
            first.Show();second.Show();
            var a=(Button)first.Controls[0];
            var b=(Button)second.Controls[0];
            foreach(var size in new[]{new Size(60,30),new Size(240,100)}){
                first.ClientSize=size;
                Check(first.ClientRectangle.Contains(a.Bounds)&&size.Width-a.Right<=13&&a.Top<=13,"pin close layout");
            }
            var outside=new Point(10,10);
            var inside=first.PointToScreen(new Point(10,10));
            first.UpdateCloseButton(outside);second.UpdateCloseButton(outside);
            Check(!a.Visible&&!b.Visible,"pin close hidden");
            first.UpdateCloseButton(inside);
            Check(a.Visible&&!b.Visible,"pin close hover");
            first.UpdateCloseButton(a.PointToScreen(new Point(8,8)));
            Check(a.Visible,"moving onto close button");
            first.UpdateCloseButton(inside);
            Check(a.Visible,"return to image");
            first.UpdateCloseButton(outside);
            Check(!a.Visible,"pin close leave");
            second.UpdateCloseButton(second.PointToScreen(new Point(10,10)));
            Check(b.Visible&&!a.Visible,"independent hover");
            b.PerformClick();
            Check(second.IsDisposed&&first.Visible&&!first.IsDisposed,"close only second pin");
            first.UpdateCloseButton(inside);
            a.PerformClick();
            Check(first.IsDisposed,"close first pin");
        }
    }
    public static int Run(bool screen){
        try{
            foreach(string name in new[]{"F8","PrintScreen","7","NumPad7","Ctrl+Shift+A","Alt+S","Ctrl+Alt+I","Win+Shift+F9","Oemplus","Enter"}){
                Shortcut first,second;
                Check(Shortcut.Parse(name,out first)&&Shortcut.Parse(first.ToString(),out second)&&
                    first.Key==second.Key&&first.Mods==second.Mods,"shortcut "+name);
            }
            Shortcut invalid;
            Check(!Shortcut.Parse("Ctrl",out invalid)&&!Shortcut.Parse("Shift+LShiftKey",out invalid),"modifier only");
            Check(Shortcut.Validate(new[]{"Alt+Ctrl+C","Ctrl+Alt+C"},new[]{"a","b"})!="","equivalent shortcut");
            foreach(var display in Screen.AllScreens)
                Editor.TestDisplay(display.Bounds);
            UiMap.TestScale=1; // Baseline pixel fixtures use a 96-DPI display.
            using(var b=new Bitmap(420,730,PixelFormat.Format32bppRgb))
            using(var join=new Stitcher()){
                if(screen){Editor.TestTargets();TestPinClose();QuickShot.TestDesktop();LongShot.TestFloating();}if(screen)using(var tiny=QuickShot.Grab(new Rectangle(0,0,1,1))) Check(tiny.Width==1,"screen");Random rng=new Random(23);
                using(var g=Graphics.FromImage(b)){
                    for(int y=0;y<b.Height;y++)using(var pen=new Pen(Color.FromArgb(rng.Next(256),rng.Next(256),rng.Next(256))))g.DrawLine(pen,0,y,b.Width,y);
                }
                foreach(int y in new[]{0,112,238,430})using(var f=b.Clone(new Rectangle(0,y,420,300),b.PixelFormat)){
                    int n=join.Add(f);Check(n>0,"scroll match "+y+" "+n);Check(join.height==y+300,"scroll height");Check(join.Add(f)==0,"duplicate");
                }
                using(var reverse=new Stitcher()){
                    int lo=220,hi=520;
                    foreach(int pos in new[]{220,120,30,135,210,330,250,180,60,0,170,295,430,310,130,30,150}){
                        lo=Math.Min(lo,pos);hi=Math.Max(hi,pos+300);
                        using(var frame=b.Clone(new Rectangle(0,pos,420,300),b.PixelFormat)){
                            int added=reverse.Add(frame);
                            Check(added>=0&&reverse.ViewY==pos-lo&&reverse.height==hi-lo,"reverse at "+pos);
                            Check(reverse.Add(frame)==0,"no duplicate while stopped");
                        }
                    }
                    using(var stitched=reverse.Finish()){
                        for(int y=0;y<730;y++)Check(stitched.GetPixel(90,y)==b.GetPixel(90,y),"reverse order "+y);
                    }
                }
                using(var result=join.Finish())for(int y=0;y<730;y++)Check(result.GetPixel(25,y)==b.GetPixel(25,y),"pixels");
                using(var g=Graphics.FromImage(b)){
                    for(int t=0;t<7;t++){
                        var m=new Mark{a=new Point(10,10),b=new Point(150,200),width=t>=5?9:3,tool=t,color=Color.Red,text="中文测试"};
                        m.points.Add(m.a);m.points.Add(m.b);m.Draw(g,b);
                    }
                }
                Check(b.GetPixel(10,10)==b.GetPixel(12,12),"mosaic "+b.GetPixel(10,10)+" "+b.GetPixel(12,12));
                using(var f=new Editor(new Bitmap(1100,640),new Rectangle(0,0,1100,640),false)){f.TestLayout();}
                using(var highlight=new Editor(new Bitmap(1100,640),new Rectangle(0,0,1100,640),false))highlight.TestHighlights();
                using(var pin=new Pin(new Bitmap(b),Point.Empty)){pin.Close();}
                using(var edit=Editor.LongImage(new Bitmap(720,1800),new Rectangle(0,0,1100,640),null,0,false)){edit.TestPan();}
                Editor.TestDpi();
                Editor.TestBarMove();
                Editor.TestControlCache();
                Editor.TestPrecision();
                Editor.TestPrivacy();
                Editor.TestDeleteKeys();
                Editor.TestMaskPreview();
                Editor.TestPictureTools();
                LongShot.TestDocument();
                using(var scroll=new LongShot(new Rectangle(10,10,200,220))){scroll.Close();}
            }
            return 0;
        }catch(Exception e){File.WriteAllText("test-error.log",e.ToString());return 1;}
    }
}
partial class Editor{
    void TestGesture(int x,int y,int u,int v){
        OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,x,y,0));
        OnMouseMove(new MouseEventArgs(MouseButtons.Left,1,u,v,0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,u,v,0));
    }
    public void TestHighlights(){
        area=new Rectangle(60,60,980,370);
        using(var g=Graphics.FromImage(source)){
            g.Clear(Color.White);
            using(var title=new Font("Microsoft YaHei UI",24,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var body=new Font("Microsoft YaHei UI",16,GraphicsUnit.Pixel)){
                g.DrawString("QuickShot    截图与标注",title,Brushes.MidnightBlue,130,110);
                g.DrawLine(Pens.Gainsboro,130,165,960,165);
                g.DrawString("高亮工具",body,Brushes.DimGray,132,203);
                g.DrawString("支持矩形与椭圆",title,Brushes.RoyalBlue,130,245);
                g.DrawString("在截图上拖动鼠标，突出显示重点区域。",body,Brushes.DimGray,132,325);
                using(var value=new Font("Segoe UI",38,FontStyle.Bold,GraphicsUnit.Pixel))
                    g.DrawString("37%",value,Brushes.RoyalBlue,760,218);
            }
        }
        Toolbar(null);
        var button=buttons[HighlightTool];
        TestGesture(button.X+20,button.Y+18,button.X+20,button.Y+18);
        if(tool!=HighlightTool)throw new Exception("highlight tool");
        Toolbar(null);
        var rect=buttons[90];
        TestGesture(rect.X+10,rect.Y+10,rect.X+10,rect.Y+10);
        TestGesture(115,235,355,290);
        TestGesture(400,180,400,180);
        var circle=buttons[91];
        TestGesture(circle.X+10,circle.Y+10,circle.X+10,circle.Y+10);
        TestGesture(710,181,905,301);
        if(marks.Count!=2||marks[0].solid||!marks[1].solid)throw new Exception("highlight shapes");
        using(var result=Result()){
            if(result.GetPixel(10,10).R!=161||result.GetPixel(60,180).R!=255||
               result.GetPixel(700,145).R!=255||result.GetPixel(652,123).R!=161)
                throw new Exception("highlight export "+result.GetPixel(10,10));
        }
        if(Environment.GetEnvironmentVariable("QUICKSHOT_FIXTURE")=="1"){
            using(var frame=new Bitmap(1100,640))using(var g=Graphics.FromImage(frame)){
                OnPaint(new PaintEventArgs(g,ClientRectangle));frame.Save("bin/highlight.png",ImageFormat.Png);
            }
        }
        var slider=buttons[92];
        TestGesture(slider.X+20,slider.Y+15,slider.Right-10,slider.Y+15);
        if(Shade!=100)throw new Exception("highlight shade");
        Action(6);if(Shade!=37)throw new Exception("shade undo");
        Action(7);if(Shade!=100)throw new Exception("shade redo");
        TestGesture(790,235,760,225);
        if(selected.a.X!=680)throw new Exception("move highlight");
        TestGesture(875,291,885,301);
        if(selected.b.X!=885)throw new Exception("resize highlight");
        var msg=new Message();
        ProcessCmdKey(ref msg,Keys.Delete);
        if(!marks[1].deleted)throw new Exception("delete highlight");
        Action(6);if(marks[1].deleted)throw new Exception("restore highlight");
        Commit(new Mark{tool=HighlightTool,a=new Point(190,240),b=new Point(390,320),solid=true});
        using(var result=Result())if(result.GetPixel(230,220).R!=255||result.GetPixel(10,10).R!=0)
            throw new Exception("overlapping highlights");
        source.Dispose();tip.Dispose();
    }
    public static void TestDisplay(Rectangle bounds){
        using(var image=new Bitmap(bounds.Width,bounds.Height))
        using(var editor=new Editor(image,bounds,false)){
            editor.area=new Rectangle(0,0,bounds.Width,bounds.Height);
            editor.tool=5;
            editor.Toolbar(null);editor.FramePanel(null);
            var viewport=editor.ClientRectangle;
            if(!viewport.Contains(editor.bar)||!viewport.Contains(editor.palette)||!viewport.Contains(editor.frameBar))
                throw new Exception("native DPI layout "+bounds);
            var button=editor.buttons[36];
            if(editor.Hit(new Point(button.X+button.Width/2,button.Y+button.Height/2))!=36)
                throw new Exception("native DPI hit test");
            editor.tip.Dispose();
        }
    }
    public static void TestMaskPreview(){
        using(var image=new Bitmap(400,240))
        using(var frame=new Bitmap(400,240))
        using(var editor=new Editor(image,new Rectangle(0,0,400,240),false))
        using(var g=Graphics.FromImage(frame)){
            using(var bg=Graphics.FromImage(image)){
                bg.Clear(Color.Navy);bg.FillRectangle(Brushes.Gold,200,0,200,240);
            }
            editor.area=editor.ClientRectangle;
            var mask=new Mark{tool=5,width=5,a=new Point(10,20),b=new Point(110,70)};
            editor.Commit(mask);
            editor.PaintMarks(g,true);
            var first=editor.maskCache.Find(mask.Bounds,20,10);
            editor.PaintMarks(g,true);
            if(first==null||editor.maskCache.Find(mask.Bounds,20,10)!=first)throw new Exception("mask cache reuse");
            mask.a.Offset(200,0);mask.b.Offset(200,0);
            g.SetClip(new Rectangle(0,0,150,100));
            editor.PaintMarks(g,true);
            if(editor.maskCache.Find(mask.Bounds,20,10)!=null)throw new Exception("offscreen mask");
            g.ResetClip();
            editor.PaintMarks(g,true);
            if(frame.GetPixel(240,40).R!=255)throw new Exception("stale mask location");
            mask.blur=true;
            editor.PaintMarks(g,true);
            if(editor.maskCache.Find(mask.Bounds,10,5)==null)throw new Exception("stale mask strength");
            editor.maskCache.Clear();
            using(var result=editor.Result()){
                if(result.GetPixel(240,40).R!=255||editor.maskCache.Find(mask.Bounds,10,5)!=null)
                    throw new Exception("mask export depends on preview");
            }
            editor.tip.Dispose();
        }
    }
    public static void TestBarMove(){
        using(var image=new Bitmap(1100,640))
        using(var editor=new Editor(image,new Rectangle(0,0,1100,640),false)){
            editor.CheckBarMove();
            editor.tip.Dispose();
        }
    }
    void CheckBarMove(){
        var crop=new Rectangle(50,90,980,330);
        area=crop;tool=0;showColors=true;
        Toolbar(null);FramePanel(null);
        var original=bar;
        int x=barGrip.Left+10,y=barGrip.Top+10;
        if(Hit(new Point(x,y))!=GripHit)throw new Exception("missing toolbar grip");
        TestGesture(x,y,x,y);
        if(barPointer.HasValue)throw new Exception("click detached toolbar");
        TestGesture(x,y,70,150);
        Toolbar(null);
        var moved=bar;
        if(bar==original||area!=crop||marks.Count!=0||!showColors||movingBar||!barGrip.Contains(70,150))
            throw new Exception("drag toolbar");
        var mask=buttons[5];
        TestGesture(mask.X+10,mask.Y+10,mask.X+10,mask.Y+10);
        Toolbar(null);
        if(tool!=5||bar!=moved||!palette.Contains(buttons[36]))throw new Exception("moved toolbar hit");
        OnMouseDown(new MouseEventArgs(MouseButtons.Left,2,70,150,0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left,2,70,150,0));
        Toolbar(null);
        if(bar!=original||barPointer.HasValue||area!=crop)throw new Exception("restore toolbar");
        longEdit=true;Toolbar(null);
        TestGesture(barGrip.X+10,barGrip.Y+10,1099,639);
        Toolbar(null);
        if(bar.Bottom!=640||bar.Right!=1100||palette.Bottom>=bar.Top||!ClientRectangle.Contains(palette))
            throw new Exception("dock toolbar at corner");
        OpenWater();
        int relocations=0;
        waterInput.LocationChanged+=(s,e)=>relocations++;
        using(var frame=new Bitmap(1100,640))
        using(var g=Graphics.FromImage(frame)){
            foreach(var text in new[]{"","内部资料"}){
                waterInput.Text=text;waterInput.Select(0,text.Length);
                waterPalette=text.Length>0;Toolbar(null);
                var start=waterInput.Bounds;
                relocations=0;
                OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,barGrip.X+10,barGrip.Y+10,0));
                int yEnd=text.Length==0?135:610;
                for(int i=0;i<120;i++){
                    OnMouseMove(new MouseEventArgs(MouseButtons.Left,1,40+i,yEnd-i%25,0));
                    if(i%20==0)OnPaint(new PaintEventArgs(g,ClientRectangle));
                }
                if(waterPreview!=text||waterInput.Bounds!=start||relocations!=0)
                    throw new Exception("native watermark field moved during drag");
                OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,159,yEnd,0));
                if(relocations!=1||waterPreview!=null||!palette.Contains(waterInput.Bounds)||
                    waterInput.Text!=text||waterInput.SelectionLength!=text.Length||waterPalette!=(text.Length>0))
                    throw new Exception("watermark field restore "+relocations);
            }
        }
        OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,barGrip.X+10,barGrip.Y+10,0));
        OnMouseMove(new MouseEventArgs(MouseButtons.Left,1,40,125,0));
        Capture=false;
        if(movingBar||waterPreview!=null||!palette.Contains(waterInput.Bounds))throw new Exception("drag interrupted");
        CloseWater(false);
        if(Watermark.text!="内部资料")throw new Exception("watermark after moving toolbar");
    }
    public static void TestDpi(){
        using(var source=new Bitmap(1100,640))
        using(var editor=new Editor(source,new Rectangle(0,0,1100,640),false)){
            editor.CheckScaledPanels();
            UiMap.TestScale=1.5f;
            try{
                editor.scales.Clear();
                var p=new Point(100,100);
                editor.pointer=p;editor.area=Rectangle.Empty;
                source.SetPixel(p.X,p.Y,Color.Red);
                using(var output=new Bitmap(1100,640))
                using(var g=Graphics.FromImage(output)){
                    var map=editor.FloatingAt(p,224,198);
                    editor.PaintLens(g);
                    var grid=map.Pixels(new Rectangle(12,12,200,96));
                    if(output.GetPixel(grid.X+grid.Width/2,grid.Y+grid.Height/2).ToArgb()!=Color.Red.ToArgb())
                        throw new Exception("DPI lens alignment");
                }
            }finally{UiMap.TestScale=1;}
            editor.tip.Dispose();
        }
    }
    void CheckScaledPanels(){
        var sizes=new[]{new Size(640,480),new Size(768,1366),new Size(1024,768),new Size(1366,768),
            new Size(1920,1080),new Size(2560,1440),new Size(2560,1600),new Size(3840,2160)};
        foreach(var size in sizes)foreach(float scale in new[]{1f,1.25f,1.5f,1.75f,2f,2.5f}){
            var monitor=new Rectangle(-size.Width,120,size.Width,size.Height);
            var map=UiMap.EditorMap(monitor,scale);
            foreach(bool longMode in new[]{true,false}){
                longEdit=longMode;
                area=Rectangle.Inflate(monitor,-10,-10);
                foreach(int mode in new[]{0,2,3,4,5,NumberTool,HighlightTool}){
                    tool=mode;showColors=true;buttons.Clear();palette=Rectangle.Empty;
                    LayoutToolbar(null,map);LayoutFrame(null,map);
                    if(!bar.Contains(barGrip)||!monitor.Contains(bar)||!monitor.Contains(palette)||!monitor.Contains(frameBar)||
                        frameBar.IntersectsWith(bar)||frameBar.IntersectsWith(palette))
                        throw new Exception("panel layout "+monitor+" "+scale+" "+bar+" "+palette+" "+frameBar);
                    foreach(var item in buttons){
                        var r=item.Value;
                        if(!monitor.Contains(r)||Hit(new Point(r.Left+r.Width/2,r.Top+r.Height/2))!=item.Key)
                            throw new Exception("button "+item.Key+" "+monitor+" "+scale);
                    }
                    if(tool==5){
                        var slider=buttons[34];
                        SlideMask(slider.Right-map.Px(9));if(strength!=30)throw new Exception("scaled maximum");
                        SlideMask(slider.Left+map.Px(9));if(strength!=2)throw new Exception("scaled minimum");
                    }
                    barPointer=new Point(monitor.Right-1,monitor.Bottom-1);
                    barOffset=new Point(15,20);
                    buttons.Clear();LayoutToolbar(null,map);LayoutFrame(null,map);
                    if(!monitor.Contains(bar)||!monitor.Contains(palette)||palette.Bottom>=bar.Top||
                        frameBar.IntersectsWith(bar)||frameBar.IntersectsWith(palette))
                        throw new Exception("floating toolbar "+scale+" "+monitor);
                    barPointer=null;
                }
            }
        }
        longEdit=false;showColors=false;tool=5;area=new Rectangle(45,70,1000,235);
        using(var frame=new Bitmap(1100,640))
        using(var g=Graphics.FromImage(frame)){
            g.Clear(Color.Gray);
            var map=UiMap.EditorMap(ClientRectangle,1.5f);
            buttons.Clear();LayoutToolbar(g,map);LayoutFrame(g,map);
            var r=buttons[36];
            if(frame.GetPixel(r.X+8,r.Y+r.Height/2).B<200)throw new Exception("scaled paint and hit alignment");
            if(Environment.GetEnvironmentVariable("QUICKSHOT_FIXTURE")=="1")frame.Save("bin/dpi.png",ImageFormat.Png);
            using(var output=Result())if(output.Size!=area.Size)throw new Exception("scaled image export");
        }
    }
    public static void TestDeleteKeys(){
        var bounds=new Rectangle(0,0,800,480);
        using(var image=new Bitmap(800,480))
        using(var editor=new Editor(image,bounds,false)){
            editor.area=bounds;
            var msg=new Message();
            foreach(Keys key in new[]{Keys.Back,Keys.Delete}){
                foreach(int kind in new[]{0,2,4,NumberTool,HighlightTool,5,6}){
                    editor.marks.Clear();editor.redo.Clear();editor.tool=kind;
                    var m=new Mark{tool=kind,a=new Point(80,80),b=new Point(150,150),text="1",width=3};
                    editor.Commit(m);
                    if(m.IsMask)editor.activeMask=m;else editor.selected=m;
                    if(!editor.ProcessCmdKey(ref msg,key)||editor.selected!=null||editor.activeMask!=null||
                        !(m.IsMask?editor.Removed(m):m.deleted))throw new Exception("delete "+key+" "+kind);
                    if(editor.TextAt(m.a)>=0||editor.NumberAt(m.a)!=null)throw new Exception("deleted mark hit");
                    editor.Action(6);
                    if(m.deleted||editor.Removed(m)||kind==4&&editor.TextAt(m.a)<0||
                        kind==NumberTool&&editor.NumberAt(m.a)!=m)throw new Exception("undo delete "+kind);
                    editor.Action(7);
                    if(!(m.IsMask?editor.Removed(m):m.deleted))throw new Exception("redo delete "+kind);
                }
            }
            editor.tip.Dispose();
        }
    }
    public static void TestPrivacy(){
        var rows=new List<List<Paddle.Word>>();
        int y=12;
        foreach(var text in new[]{"138 0013 8000","11010119900101123X","4111-1111-1111-1111",
            "test@example.com","192。168.0.1","项目 Z","300.289.398.500","普通文字"}){
            rows.Add(new List<Paddle.Word>{new Paddle.Word(new Rectangle(20,y,240,30),text)});
            y+=44;
        }
        rows.Add(new List<Paddle.Word>{new Paddle.Word(new Rectangle(20,380,100,28),"１３８００"),
            new Paddle.Word(new Rectangle(130,380,114,28),"138000")});
        var size=new Size(700,1200);
        var hits=PrivacyHit.Find(rows,"项目Z，abc",size);
        if(hits.Count!=8||hits[0].Kind!="手机号"||hits[1].Kind!="身份证号"||hits[2].Kind!="疑似银行卡号"||
            hits[3].Kind!="邮箱"||hits[4].Kind!="IPv4 地址"||hits[5].Kind!="关键词"||hits[7].Box.X!=127)
            throw new Exception("privacy rules "+hits.Count);
        var bounds=new Rectangle(0,0,1100,640);
        using(var image=new Bitmap(size.Width,size.Height))
        using(var editor=LongImage(image,bounds,null,0,false)){
            using(var g=Graphics.FromImage(image))g.Clear(Color.White);
            editor.Action(5);editor.Toolbar(null);
            var menu=editor.palette;
            if(!menu.Contains(editor.buttons[36]))throw new Exception("missing privacy button");
            editor.ApplyPrivacy(hits.ConvertAll(h=>h.Box));
            editor.Action(6);editor.Pan(-220);
            using(var result=editor.Result())if(result.GetPixel(50,20).R!=255)throw new Exception("privacy undo");
            editor.Action(7);
            var crop=editor.area;
            var origin=crop.Location;
            editor.Commit(new Mark{tool=5,width=5,a=new Point(origin.X+10,origin.Y+10),b=new Point(origin.X+200,origin.Y+50)});
            using(var result=editor.Result()){
                foreach(var hit in hits)if(result.GetPixel(hit.Box.X+5,hit.Box.Y+5).ToArgb()!=Color.Black.ToArgb())
                    throw new Exception("privacy export");
                if(result.GetPixel(30,325).R!=255)throw new Exception("privacy false positive");
            }
            editor.Action(35);
            using(var result=editor.Result())if(result.GetPixel(50,20).R!=255)throw new Exception("privacy clear");
            editor.Action(6);editor.shadow=true;
            using(var result=editor.Result())if(result.GetPixel(50+FrameStyle.Padding,20+FrameStyle.Padding).R!=0)
                throw new Exception("privacy frame");
            editor.tip.Dispose();
        }
    }
    public static void TestPrecision(){
        var display=new Rectangle(-1100,-80,1100,640);
        foreach(int x in new[]{display.Left,-1})foreach(int y in new[]{display.Top,display.Bottom-1}){
            var point=new Point(x,y);
            var box=LensBounds(point,display);
            if(!display.Contains(box)||box.Contains(point))throw new Exception("lens placement");
        }
        var bounds=new Rectangle(0,0,1100,640);
        using(var image=new Bitmap(bounds.Width,bounds.Height))
        using(var editor=new Editor(image,bounds,false))
        using(var canvas=new Bitmap(1100,640))
        using(var g=Graphics.FromImage(canvas)){
            using(var bg=Graphics.FromImage(image)){
                bg.Clear(Color.WhiteSmoke);
                bg.FillRectangle(Brushes.RoyalBlue,0,0,155,156);
            }
            var p=new Point(155,155);
            image.SetPixel(p.X,p.Y,Color.Crimson);
            editor.pointer=p;
            foreach(int step in new[]{8,12,16}){
                editor.zoom=step;
                editor.OnPaint(new PaintEventArgs(g,bounds));
                var box=editor.LensAt(p);
                int x=box.X+112,y=box.Y+60;
                if(canvas.GetPixel(x,y).ToArgb()!=Color.Crimson.ToArgb()||
                    canvas.GetPixel(x-step,y-2).ToArgb()!=Color.RoyalBlue.ToArgb())
                    throw new Exception("pixel alignment "+step);
                if(step==12&&Environment.GetEnvironmentVariable("QUICKSHOT_FIXTURE")=="1")
                    canvas.Save("bin/lens.png",ImageFormat.Png);
            }
            editor.PrecisionKey(Keys.M);
            if(editor.ShowLens)throw new Exception("hide lens");
            editor.PrecisionKey(Keys.M);
            editor.PrecisionKey(Keys.Add);
            if(editor.zoom!=16)throw new Exception("zoom");
            editor.area=new Rectangle(0,0,100,90);
            editor.PrecisionKey(Keys.Left);
            editor.PrecisionKey(Keys.Down);
            editor.PrecisionKey(Keys.Shift|Keys.Right);
            editor.PrecisionKey(Keys.Shift|Keys.Up);
            if(editor.ShowLens||editor.area!=new Rectangle(0,1,101,89))throw new Exception("precision keys");
            editor.area=new Rectangle(1097,637,3,3);
            editor.PrecisionKey(Keys.Shift|Keys.Left);
            editor.PrecisionKey(Keys.Shift|Keys.Down);
            editor.PrecisionKey(Keys.Right);
            if(editor.area!=new Rectangle(1097,637,3,3))throw new Exception("crop limits");
            editor.tip.Dispose();
        }
    }
    public static void TestControlCache(){
        var cache=new ControlCache();
        var root=new IntPtr(1);
        var window=new Rectangle(0,0,800,500);
        var panel=new Rectangle(20,20,500,300);
        var button=new Rectangle(30,30,120,50);
        var other=new Rectangle(160,30,120,50);
        var hits=new System.Collections.Generic.List<Rectangle>{window};
        cache.Update(root,hits,new Point(40,40),new[]{panel,button});
        if(hits[0]!=button||hits[1]!=panel||hits[2]!=window)throw new Exception("target order");
        for(int x=45;x<150;x+=5){
            hits.Clear();hits.Add(window);
            cache.Update(root,hits,new Point(x,40),null);
            if(hits[0]!=button||hits.Count!=3)throw new Exception("control flicker");
        }
        hits.Clear();hits.Add(window);
        cache.Update(root,hits,new Point(180,40),new[]{panel,other});
        if(hits[0]!=other||hits.Contains(button))throw new Exception("switch control");
        hits.Clear();hits.Add(window);
        cache.Update(root,hits,new Point(50,40),null);
        if(hits[0]!=button)throw new Exception("return to control");
        hits.Clear();hits.Add(window);
        cache.Update(new IntPtr(2),hits,new Point(50,40),null);
        if(hits.Count!=1)throw new Exception("window isolation");
    }
    public static void TestTargets(){
        var display=Screen.PrimaryScreen.Bounds;
        var bounds=new Rectangle(display.X+40,display.Y+45,Math.Min(960,display.Width-80),Math.Min(540,display.Height-90));
        using(var host=new Form{FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,Bounds=bounds,TopMost=true,ShowInTaskbar=false,BackColor=Color.WhiteSmoke})
        using(var panel=new Panel{Bounds=new Rectangle(60,90,550,240),BackColor=Color.White})
        using(var button=new Button{Text="选择图片",Bounds=new Rectangle(55,65,160,48),BackColor=Color.RoyalBlue,ForeColor=Color.White,FlatStyle=FlatStyle.Flat}){
            host.Controls.Add(panel);panel.Controls.Add(button);host.Show();host.Refresh();
            Application.DoEvents();System.Threading.Thread.Sleep(160);
            var coord=button.PointToScreen(new Point(40,20));
            var expected=button.RectangleToScreen(button.ClientRectangle);
            var test=new WindowTargets(bounds);IntPtr root;
            var hits=test.At(coord,out root);
            if(root!=host.Handle||hits.Count<3||hits[0]!=expected||hits[1]!=panel.RectangleToScreen(panel.ClientRectangle)||hits[2]!=bounds)
                throw new Exception("recognition "+hits.Count+" "+string.Join(",",hits));
            using(var shot=QuickShot.Grab(bounds))
            using(var editor=new Editor(shot,bounds,false)){
                editor.EnableRecognition();
                var handle=editor.Handle;
                var p=editor.PointToClient(coord);
                editor.TrackTarget(p);
                var rect=editor.Candidate;
                if(rect!=editor.ToLocal(expected))throw new Exception("hover "+rect);
                if(Environment.GetEnvironmentVariable("QUICKSHOT_FIXTURE")=="1"){
                    using(var canvas=new Bitmap(bounds.Width,bounds.Height))using(var g=Graphics.FromImage(canvas)){
                        editor.OnPaint(new PaintEventArgs(g,editor.ClientRectangle));
                        canvas.Save("bin/targets.png",ImageFormat.Png);
                    }
                }
                editor.CycleTarget(false);
                editor.TrackTarget(new Point(p.X+2,p.Y+1));
                if(editor.Candidate!=editor.ToLocal(hits[1]))throw new Exception("panel target");
                editor.CycleTarget(false);
                if(editor.Candidate!=editor.ClientRectangle)throw new Exception("window target");
                editor.CycleTarget(false);
                editor.TestGesture(p.X,p.Y,p.X+1,p.Y);
                if(editor.area!=rect)throw new Exception("click recognition "+editor.area);
                editor.area=Rectangle.Empty;
                editor.TestGesture(p.X,p.Y,p.X+99,p.Y+75);
                if(editor.area!=new Rectangle(p.X,p.Y,99,75))throw new Exception("free draw "+editor.area);
                editor.area=Rectangle.Empty;editor.manual=true;
                editor.TestGesture(p.X,p.Y,p.X,p.Y);
                if(editor.area!=Rectangle.Empty)throw new Exception("bypass recognition");
                editor.tip.Dispose();
            }
        }
        var control=new System.Windows.Controls.Button{Width=120,Height=50,Content="QuickShot"};
        var window=new System.Windows.Window{WindowStyle=System.Windows.WindowStyle.None,Width=500,Height=300,
            ShowInTaskbar=false,Topmost=true,Content=control,WindowStartupLocation=System.Windows.WindowStartupLocation.CenterScreen};
        try{
            window.Show();window.UpdateLayout();Application.DoEvents();
            var root=new System.Windows.Interop.WindowInteropHelper(window).Handle;
            var start=control.PointToScreen(new System.Windows.Point(0,0));
            var end=control.PointToScreen(new System.Windows.Point(control.ActualWidth,control.ActualHeight));
            var expected=Rectangle.FromLTRB((int)Math.Round(start.X),(int)Math.Round(start.Y),(int)Math.Round(end.X),(int)Math.Round(end.Y));
            var coord=new Point(expected.X+20,expected.Y+20);
            var query=System.Threading.Tasks.Task.Run(()=>WindowTargets.ControlsAt(root,display,coord));
            var wait=System.Diagnostics.Stopwatch.StartNew();
            while(!query.IsCompleted&&wait.ElapsedMilliseconds<3000){Application.DoEvents();System.Threading.Thread.Sleep(5);}
            if(!query.IsCompleted||!query.Result.Contains(expected))throw new Exception("control geometry provider "+expected+" "+(query.IsCompleted?string.Join(",",query.Result):"timeout"));
        }finally{window.Close();}
    }
    public static void TestPictureTools(){
        var bounds=new Rectangle(0,0,1100,640);
        var color=Color.FromArgb(9,108,245);
        if(ColorCode(color,false)!="#096CF5"||ColorCode(color,true)!="rgb(9, 108, 245)")
            throw new Exception("color values");
        using(var desktop=new Bitmap(1100,640))
        using(var picker=Picker(desktop,bounds,new Point(404,292)))
        using(var output=new Bitmap(1100,640)){
            using(var g=Graphics.FromImage(desktop)){
                g.Clear(Color.WhiteSmoke);
                using(var fill=new SolidBrush(color))g.FillEllipse(fill,278,222,130,130);
            }
            using(var g=Graphics.FromImage(output)){
                picker.OnPaint(new PaintEventArgs(g,bounds));
                if(output.GetPixel(404,292).ToArgb()!=color.ToArgb())throw new Exception("picker sample");
                if(Environment.GetEnvironmentVariable("QUICKSHOT_FIXTURE")=="1")output.Save("bin/picker.png",ImageFormat.Png);
                foreach(var p in new[]{Point.Empty,new Point(1099,639)}){
                    picker.sample=p;picker.OnPaint(new PaintEventArgs(g,bounds));
                }
            }
        }
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".png");
        try{
            using(var original=new Bitmap(1700,1260)){
                original.SetPixel(5,5,Color.FromArgb(128,90,110,120));
                original.SetPixel(1699,1259,color);
                original.Save(path,ImageFormat.Png);
            }
            using(var image=LoadPicture(path))
            using(var editor=Import(image,bounds)){
                using(var stream=File.Open(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}
                var a=editor.area;
                editor.Commit(new Mark{tool=0,solid=true,width=2,color=Color.Red,a=new Point(a.Left+80,a.Top+90),b=new Point(a.Left+130,a.Top+140)});
                editor.Pan(-240,true);editor.Pan(-480);
                using(var result=editor.Result()){
                    if(result.Size!=image.Size||result.GetPixel(5,5).A!=128||result.GetPixel(1,1).A!=0||
                       result.GetPixel(1699,1259).ToArgb()!=color.ToArgb()||result.GetPixel(100,110).R!=255)
                        throw new Exception("import alpha, pan or annotation");
                }
            }
        }finally{if(File.Exists(path))File.Delete(path);}
    }
    public void TestPan(){
        using(var g=Graphics.FromImage(source))g.Clear(Color.White);
        Commit(new Mark{tool=HighlightTool,a=new Point(area.X+300,area.Y+1000),b=new Point(area.X+500,area.Y+1300),solid=true});
        Pan(-500);
        using(var result=Result())if(result.GetPixel(400,1150).R!=255||result.GetPixel(100,100).R!=161)
            throw new Exception("long highlight export");
        Pan(500);marks.Clear();
        var m=new Mark{a=new Point(area.X+30,area.Y+100),b=new Point(area.X+130,area.Y+210),tool=0,width=3,color=Color.Red};
        Commit(m);
        Pan(-900);
        if(m.a.Y!=area.Y+100)throw new Exception("long editor coordinates");
        Commit(new Mark{a=new Point(area.X+80,area.Y+1000),b=new Point(area.X+200,area.Y+1100),tool=0,width=3,color=Color.Blue});
        Pan(600);
        using(var result=Result()){
            if(result.Height!=1800||result.GetPixel(30,170).R<220||result.GetPixel(80,1050).B<220)
                throw new Exception("long editor export");
        }
        source.Dispose();tip.Dispose();
    }
    void CheckPanelsDuringPress(MouseEventArgs press,MouseEventArgs moveTo){
        using(var frame=new Bitmap(1100,640))
        using(var g=Graphics.FromImage(frame)){
            var paint=new PaintEventArgs(g,ClientRectangle);
            OnPaint(paint);
            var panels=new[]{frameBar,bar,palette};
            OnMouseDown(press);
            if(moveTo!=null)OnMouseMove(moveTo);
            OnPaint(paint);
            foreach(var panel in panels){
                if(panel.IsEmpty||frame.GetPixel(panel.Left+9,panel.Top+6).R<200)
                    throw new Exception("panel hidden during press: "+tool+" "+panel);
            }
            if(panels[0]!=frameBar||panels[1]!=bar||panels[2]!=palette)throw new Exception("panel moved "+press.Location);
            OnMouseUp(moveTo??press);
        }
    }
    public void TestLayout(){
                using(var g=Graphics.FromImage(source)){
            g.Clear(Color.WhiteSmoke);
            g.FillRectangle(Brushes.White,100,80,900,350);
            using(var font=new Font("Microsoft YaHei UI",20))g.DrawString("QuickShot     桌面截图与标注",font,Brushes.MidnightBlue,150,120);
        }
        area=new Rectangle(100,80,900,350);tool=2;
        Commit(new Mark{a=new Point(190,250),b=new Point(350,316),width=3,tool=0,color=colors[0]});
        Commit(new Mark{a=new Point(530,210),b=new Point(367,276),width=3,tool=2,color=colors[0]});
        Commit(new Mark{a=new Point(542,187),text="重点区域",width=3,tool=4,color=colors[0]});
        Action(6);if(marks.Count!=2)throw new Exception("undo");
        Action(7);if(marks.Count!=3)throw new Exception("redo");
        using(var b=new Bitmap(1100,640))using(var g=Graphics.FromImage(b)){
            OnPaint(new System.Windows.Forms.PaintEventArgs(g,ClientRectangle));
            if(Environment.GetEnvironmentVariable("QUICKSHOT_FIXTURE")=="1")b.Save("bin/fixture.png",ImageFormat.Png);if(buttons.Count!=23)throw new Exception("buttons");
        }
                using(var r=Result()){
            if(r.Size!=area.Size||r.GetPixel(90,190).R<200||r.GetPixel(90,190).G>120)throw new Exception("crop");
            foreach(var fmt in new[]{ImageFormat.Png,ImageFormat.Jpeg})using(var stream=new MemoryStream()){
                r.Save(stream,fmt);stream.Position=0;using(var sample=Image.FromStream(stream))if(sample.Size!=area.Size)throw new Exception("codec");
            }
        }
        var original=area;
        using(var frame=new Bitmap(1100,640))using(var g=Graphics.FromImage(frame)){
            var paint=new PaintEventArgs(g,ClientRectangle);
            foreach(int id in new[]{0,75,76,82,4,5,31,2,6,7}){
                OnPaint(paint);
                var r=buttons[id];
                var click=new MouseEventArgs(MouseButtons.Left,1,r.X+(id==75?36:10),r.Y+10,0);
                // WinForms takes capture before dispatching the mouse press.
                Capture=true;
                OnPaint(paint);
                OnMouseDown(click);OnMouseUp(click);
                if(area!=original||marks.Count!=(id==6?2:3))throw new Exception("selection lost at button "+id);
                if((id<6&&tool!=id)||(id==75&&weight!=6)||(id==82&&hue!=2)||(id==31&&tool!=6))
                    throw new Exception("button ignored "+id);
            }
            OnPaint(paint);
            var gap=buttons[6];
            var blank=new MouseEventArgs(MouseButtons.Left,1,gap.X-5,gap.Y+9,0);
            OnMouseDown(blank);OnMouseUp(blank);
            if(area!=original||marks.Count!=3||tool!=2)throw new Exception("toolbar gap");
            var outside=new MouseEventArgs(MouseButtons.Left,1,20,15,0);
            OnMouseDown(outside);OnMouseUp(outside);
            if(area!=original||marks.Count!=3)throw new Exception("outside click");
            var start=new MouseEventArgs(MouseButtons.Left,1,150,200,0);
            var end=new MouseEventArgs(MouseButtons.Left,1,260,240,0);
            CheckPanelsDuringPress(start,end);
            if(area!=original||marks.Count!=4||marks[3].tool!=2||marks[3].width!=6||marks[3].color!=colors[2])
                throw new Exception("draw after toolbar change");
            Action(6);
        }
        Action(4);showColors=true;
        using(var frame=new Bitmap(1100,640))using(var g=Graphics.FromImage(frame)){
            OnPaint(new PaintEventArgs(g,ClientRectangle));
            if(Environment.GetEnvironmentVariable("QUICKSHOT_FIXTURE")=="1")frame.Save("bin/text.png",ImageFormat.Png);
        }
        var clickColor=buttons[53];
        Type(new Point(200,330),-1);
        input.Text="字号演示";
        var pick=new MouseEventArgs(MouseButtons.Left,1,clickColor.X+10,clickColor.Y+10,0);
        OnMouseDown(pick);OnMouseUp(pick);
        if(input==null||input.ForeColor!=swatches[3]||showColors)throw new Exception("live color");
        var rail=buttons[41];
        var begin=new MouseEventArgs(MouseButtons.Left,1,rail.X,rail.Y+12,0);
        var mid=new MouseEventArgs(MouseButtons.Left,1,rail.X+rail.Width/2,rail.Y+12,0);
        OnMouseDown(begin);
        if(textSize!=8)throw new Exception("minimum size");
        OnMouseMove(mid);OnMouseUp(mid);
        if(input.Font.Size!=52||input.Text!="字号演示"||weight!=6||area!=original)throw new Exception("live sizing");
        EndText(false);
        Type(marks[3].a,3);
        OnMouseDown(begin);Slide(rail.Right);OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,rail.Right,rail.Y+12,0));
        if(input.Font.Size!=96)throw new Exception("maximum size");
        EndText(true);
        if(marks[3].fontSize!=52||marks[3].color!=swatches[3])throw new Exception("cancel style");
        using(var result=Result()){
            int pixels=0;
            for(int y=285;y<320;y++)for(int x=100;x<330;x++)if(result.GetPixel(x,y).R<100)pixels++;
            if(pixels<15)throw new Exception("export size");
        }
        var other=marks[2];
        var label=marks[3];
        var down=new MouseEventArgs(MouseButtons.Left,1,210,345,0);
        var move=new MouseEventArgs(MouseButtons.Left,1,520,320,0);
        OnMouseDown(down);OnMouseMove(move);OnMouseUp(move);
        if(selected!=label||label.a!=new Point(510,305)||area!=original)throw new Exception("text drag");
        var twice=new MouseEventArgs(MouseButtons.Left,2,520,320,0);
        OnMouseDown(twice);OnMouseUp(twice);
        if(input==null||input.Text!="字号演示")throw new Exception("double click");
        input.Text="双击编辑";
        EndText(false);
        if(selected!=label||marks.Count!=4||label.text!="双击编辑")throw new Exception("text commit");
        SelectTextMark(null);
        OnMouseDown(move);OnMouseUp(move);
        if(selected!=label||input!=null)throw new Exception("single click");
        var shorter=new MouseEventArgs(MouseButtons.Left,1,rail.X+45,rail.Y+12,0);
        OnMouseDown(shorter);OnMouseUp(shorter);
        showColors=true;Toolbar(null);
        var green=buttons[52];
        var choose=new MouseEventArgs(MouseButtons.Left,1,green.X+9,green.Y+8,0);
        OnMouseDown(choose);OnMouseUp(choose);
        if(label.fontSize!=32||label.color!=swatches[2]||other.fontSize!=18||other.color!=colors[0])
            throw new Exception("independent style");
        using(var frame=new Bitmap(1100,640))using(var g=Graphics.FromImage(frame)){
            OnPaint(new PaintEventArgs(g,ClientRectangle));
            if(Environment.GetEnvironmentVariable("QUICKSHOT_FIXTURE")=="1")frame.Save("bin/selection.png",ImageFormat.Png);
        }
        Type(new Point(400,250),-1);
        input.Text="直接拖动";
        inputDown=new Point(404,254);
        InputMove(input,new MouseEventArgs(MouseButtons.Left,1,34,24,0));
        OnMouseUp(move);
        if(input!=null||selected==null||selected.a!=new Point(430,270))throw new Exception("drag from input");
        Toolbar(null);
        var wmButton=buttons[13];
        var wmClick=new MouseEventArgs(MouseButtons.Left,1,wmButton.X+7,wmButton.Y+7,0);
        OnMouseDown(wmClick);OnMouseUp(wmClick);
        if(waterInput==null||waterInput.MaxLength!=16)throw new Exception("watermark input");
        waterInput.Text="内部资料";
        var picker=buttons[60];
        var menu=new MouseEventArgs(MouseButtons.Left,1,picker.X+7,picker.Y+7,0);
        OnMouseDown(menu);OnMouseUp(menu);
        using(var frame=new Bitmap(1100,640))using(var g=Graphics.FromImage(frame)){
            OnPaint(new PaintEventArgs(g,ClientRectangle));
            if(!waterPalette||!buttons.ContainsKey(67))throw new Exception("watermark palette");
            if(Environment.GetEnvironmentVariable("QUICKSHOT_FIXTURE")=="1"){
                using(var child=new Bitmap(waterInput.Width,waterInput.Height)){
                    waterInput.DrawToBitmap(child,waterInput.ClientRectangle);
                    g.DrawImageUnscaled(child,waterInput.Location);
                }
                frame.Save("bin/watermark.png",ImageFormat.Png);
            }
        }
        var tile=buttons[64];
        var blueClick=new MouseEventArgs(MouseButtons.Left,1,tile.X+9,tile.Y+9,0);
        OnMouseDown(blueClick);OnMouseUp(blueClick);
        CloseWater(false);
        if(Watermark.text!="内部资料"||Watermark.color!=swatches[3]||original!=area)throw new Exception("watermark commit");
        using(var stamped=Result()){
            Action(6);
            if(Watermark!=null)throw new Exception("watermark undo");
            using(var plain=Result()){
                int diff=0;
                for(int x=0;x<area.Width;x+=2)for(int y=0;y<area.Height;y+=2)
                    if(stamped.GetPixel(x,y)!=plain.GetPixel(x,y))diff++;
                if(diff<100)throw new Exception("missing watermark");
            }
        }
        Action(7);Action(13);waterInput.Text="取消";CloseWater(true);
        if(Watermark.text!="内部资料")throw new Exception("watermark cancel");
        Action(13);waterInput.Clear();CloseWater(false);
        if(Watermark.text!="")throw new Exception("watermark clear");
        marks.Clear();redo.Clear();Toolbar(null);
        var numberButton=buttons[14];
        var toggle=new MouseEventArgs(MouseButtons.Left,1,numberButton.X+10,numberButton.Y+10,0);
        OnMouseDown(toggle);OnMouseUp(toggle);
        if(tool!=NumberTool||PanelSize!=24)throw new Exception("number button");
        Point[] positions={new Point(195,245),new Point(380,325),new Point(535,235),new Point(710,190),new Point(800,310)};
        for(int k=0;k<10;k++){
            Point pt=k<5?positions[k]:new Point(205+(k-5)*140,388);
            var ev=new MouseEventArgs(MouseButtons.Left,1,pt.X,pt.Y,0);
            CheckPanelsDuringPress(ev,null);
            if(marks.Count!=k+1||marks[k].text!=(k+1).ToString())throw new Exception("sequence");
        }
        var first=new MouseEventArgs(MouseButtons.Left,1,195,245,0);
        var dest=new MouseEventArgs(MouseButtons.Left,1,240,255,0);
        CheckPanelsDuringPress(first,dest);
        if(marks.Count!=10||marks[0].a!=dest.Location||area!=original)throw new Exception("move number");
        using(var frame=new Bitmap(1100,640))using(var g=Graphics.FromImage(frame)){
            OnPaint(new PaintEventArgs(g,ClientRectangle));
            if(Environment.GetEnvironmentVariable("QUICKSHOT_FIXTURE")=="1")frame.Save("bin/numbers.png",ImageFormat.Png);
        }
        using(var result=Result()){
            if(result.GetPixel(127,175).G>120)throw new Exception("number export");
        }
        int previousTextSize=textSize;
        PanelColor=swatches[3];PanelSize=32;ApplyTextStyle();
        if(marks[0].fontSize!=32||marks[0].color!=swatches[3]||marks[1].fontSize!=24||textSize!=previousTextSize)throw new Exception("number style");
        Action(6);Action(7);Action(6);
        var again=new MouseEventArgs(MouseButtons.Left,1,920,200,0);
        OnMouseDown(again);OnMouseUp(again);
        if(marks.Count!=10||marks[9].text!="10"||redo.Count!=0)throw new Exception("number after undo");
        var numberMsg=new Message();
        var fourth=marks[3];
        TestGesture(positions[2].X,positions[2].Y,positions[2].X,positions[2].Y);
        ProcessCmdKey(ref numberMsg,Keys.Delete);
        if(!marks[2].deleted||fourth.text!="3"||marks[4].text!="4"||marks[9].text!="9"||fourth.a!=positions[3])
            throw new Exception("close numbering gap");
        Action(6);
        if(marks[2].deleted||fourth.text!="4"||marks[9].text!="10")throw new Exception("undo renumber");
        Action(7);
        if(fourth.text!="3"||marks[9].text!="9")throw new Exception("redo renumber");
        TestGesture(positions[1].X,positions[1].Y,positions[1].X,positions[1].Y);
        ProcessCmdKey(ref numberMsg,Keys.Back);
        TestGesture(positions[2].X,positions[2].Y,positions[2].X,positions[2].Y);
        if(fourth.text!="2"||marks[9].text!="8"||selected==null||selected.text!="9")
            throw new Exception("number after consecutive deletes");
        Action(6);Action(6);Action(6);
        Toolbar(null);FramePanel(null);
        if(frameBar.Bottom>=area.Top||frameBar.Left!=area.Left)throw new Exception("frame location");
        var slideStart=new MouseEventArgs(MouseButtons.Left,1,cornerRail.Left,cornerRail.Y,0);
        var slideEnd=new MouseEventArgs(MouseButtons.Left,1,cornerRail.Left+48,cornerRail.Y,0);
        OnMouseDown(slideStart);OnMouseMove(slideEnd);OnMouseUp(slideEnd);
        if(Radius!=40||area!=original||marks.Count!=10)throw new Exception("corner slider");
        using(var cut=Result()){
            if(cut.Size!=area.Size||cut.GetPixel(0,0).A!=0||cut.GetPixel(140,175).A!=255)throw new Exception("round alpha");
        }
        var toggleShadow=new MouseEventArgs(MouseButtons.Left,1,shadowButton.Right-20,shadowButton.Top+14,0);
        OnMouseDown(toggleShadow);OnMouseUp(toggleShadow);
        if(!shadow||area!=original||marks.Count!=10)throw new Exception("shadow toggle");
        using(var frame=new Bitmap(1100,640))using(var g=Graphics.FromImage(frame)){
            OnPaint(new PaintEventArgs(g,ClientRectangle));
            if(Environment.GetEnvironmentVariable("QUICKSHOT_FIXTURE")=="1")frame.Save("bin/corners.png",ImageFormat.Png);
        }
        using(var styled=Result()){
            if(styled.Width!=area.Width+48||styled.Height!=area.Height+48||styled.GetPixel(0,0).A!=0)throw new Exception("shadow bounds");
            int a=styled.GetPixel(450,area.Height+25).A;
            if(a<1||a>=255||styled.GetPixel(450,area.Height+40).A>=a)throw new Exception("shadow fade");
            using(var flat=FrameStyle.White(styled))if(flat.GetPixel(0,0).R!=255)throw new Exception("white matte");
            if(Environment.GetEnvironmentVariable("QUICKSHOT_FIXTURE")=="1")styled.Save("bin/styled.png",ImageFormat.Png);
        }
        OnMouseDown(toggleShadow);OnMouseUp(toggleShadow);
        OnMouseDown(slideStart);OnMouseUp(slideStart);
        if(shadow||Radius!=0)throw new Exception("reset frame");
        area=new Rectangle(0,0,80,60);Toolbar(null);FramePanel(null);
        if(frameBar.Top<0||FrameStyle.Limit(area)!=30)throw new Exception("small frame");
        area=original;marks.Clear();redo.Clear();tool=-1;Action(5);
        using(var canvas=Graphics.FromImage(source))
        using(var f=new Font("Microsoft YaHei UI",22,GraphicsUnit.Pixel)){
            canvas.Clear(Color.White);
            canvas.DrawString("QuickShot    手动打码",f,Brushes.MidnightBlue,150,110);
            canvas.DrawString("马赛克        项目内部资料    2026.12.29    仅供成员查阅",f,Brushes.DarkSlateGray,150,204);
            canvas.DrawString("模糊           会议纪要    联系方式    示例数据",f,Brushes.DarkSlateGray,150,302);
        }
        var boxStart=new MouseEventArgs(MouseButtons.Left,1,265,192,0);
        var boxEnd=new MouseEventArgs(MouseButtons.Left,1,588,238,0);
        CheckPanelsDuringPress(boxStart,boxEnd);
        var mask=activeMask;
        if(mask==null||mask.Bounds.Width!=323||mask.blur)throw new Exception("mask draw");
        var cornerMove=new MouseEventArgs(MouseButtons.Left,1,732,251,0);
        OnMouseDown(boxEnd);OnMouseMove(cornerMove);OnMouseUp(cornerMove);
        if(mask.b!=cornerMove.Location||area!=original)throw new Exception("mask resize "+mask.b+" "+area+" "+maskHandle+" "+marks.Count);
        var grab=new MouseEventArgs(MouseButtons.Left,1,400,220,0);
        var shift=new MouseEventArgs(MouseButtons.Left,1,405,220,0);
        OnMouseDown(grab);OnMouseMove(shift);OnMouseUp(shift);
        if(mask.a.X!=270||marks.Count!=1)throw new Exception("mask move");
        using(var block=Result()){
            Action(33);
            using(var blurred=Result()){
                int changed=0;
                for(int x=190;x<400;x++)if(block.GetPixel(x,139)!=blurred.GetPixel(x,139))changed++;
                if(changed<20||!mask.blur)throw new Exception("blur");
            }
        }
        Action(32);
        var s2=new MouseEventArgs(MouseButtons.Left,1,270,290,0);
        var e2=new MouseEventArgs(MouseButtons.Left,1,635,350,0);
        OnMouseDown(s2);OnMouseMove(e2);OnMouseUp(e2);Action(33);
        if(mask.blur||!activeMask.blur)throw new Exception("mask independence");
        using(var frame=new Bitmap(1100,640))using(var g=Graphics.FromImage(frame)){
            OnPaint(new PaintEventArgs(g,ClientRectangle));
            if(Environment.GetEnvironmentVariable("QUICKSHOT_FIXTURE")=="1")frame.Save("bin/masks.png",ImageFormat.Png);
        }
        using(var clean=Result()){
            if(clean.GetPixel(170,210).R<240)throw new Exception("mask handles in export");
        }
        Rectangle slider=buttons[34];
        var slideMask=new MouseEventArgs(MouseButtons.Left,1,slider.Right-9,slider.Top+12,0);
        OnMouseDown(slideMask);OnMouseUp(slideMask);
        if(strength!=30||activeMask.width!=30||mask.width!=5||area!=original)throw new Exception("mask strength");
        var keyMsg=new Message();
        var target=activeMask;
        ProcessCmdKey(ref keyMsg,Keys.Delete);
        if(!Removed(target)||Removed(mask))throw new Exception("clear single");
        Action(6);
        if(Removed(target))throw new Exception("undo delete");
        Action(31);
        CheckPanelsDuringPress(boxStart,boxEnd);
        if(activeMask.tool!=6||!activeMask.blur)throw new Exception("brush");
        using(var brushed=Result()){}
        Commit(new Mark{tool=0,width=3,color=Color.Red,a=new Point(160,175),b=new Point(210,235)});
        Action(35);
        using(var cleared=Result()){
            if(cleared.GetPixel(60,120).G>100||cleared.GetPixel(240,140)!=source.GetPixel(340,220))throw new Exception("clear masks only");
        }
        Action(6);
        if(MaskStart!=0)throw new Exception("undo clear");
        // A taller palette must not displace either bar near the lower screen edge.
        var display=Screen.FromPoint(PointToScreen(new Point(250,200))).Bounds;
        display.Offset(-screen.X,-screen.Y);
        area=new Rectangle(display.Left+20,display.Bottom-380,Math.Min(900,display.Width-40),220);
        tool=2;Toolbar(null);FramePanel(null);
        Rectangle lowerBar=bar,upperBar=frameBar;
        foreach(int mode in new[]{4,5,NumberTool,0,-1}){
            tool=mode;Toolbar(null);FramePanel(null);
            if(bar!=lowerBar||frameBar!=upperBar||bar.IntersectsWith(frameBar))
                throw new Exception("bars shifted on tool change");
        }
        area=original;marks.Clear();redo.Clear();selected=null;tool=0;weight=3;hue=0;
        using(var canvas=Graphics.FromImage(source))
        using(var f=new Font("Microsoft YaHei UI",21,GraphicsUnit.Pixel)){
            canvas.Clear(Color.White);
            canvas.DrawString("QuickShot    图形标注",f,Brushes.MidnightBlue,150,110);
            canvas.DrawString("拖动矩形调整位置",f,Brushes.DarkSlateGray,242,252);
            canvas.DrawString("拖动端点调整方向",f,Brushes.DarkSlateGray,640,185);
        }
        Action<int,int,int,int> dragShape=(x1,y1,x2,y2)=>{
            CheckPanelsDuringPress(new MouseEventArgs(MouseButtons.Left,1,x1,y1,0),
                new MouseEventArgs(MouseButtons.Left,1,x2,y2,0));
        };
        dragShape(170,170,390,260);
        Mark rect=selected;
        if(rect==null||rect.tool!=0||Grips(rect).Length!=8)throw new Exception("select rectangle");
        dragShape(300,220,340,270);
        if(rect.a!=new Point(210,220)||rect.b!=new Point(430,310))throw new Exception("move rectangle");
        dragShape(430,310,452,318);
        dragShape(331,220,331,215);
        if(rect.Bounds!=new Rectangle(210,215,242,103))throw new Exception("resize rectangle");
        Action(21);Action(17);
        if(rect.width!=6||rect.color!=colors[1])throw new Exception("rectangle style");
        Action(2);Action(16);Action(20);
        dragShape(640,290,500,290);
        Mark arrow=selected;
        if(arrow==null||arrow.tool!=2||Grips(arrow).Length!=2)throw new Exception("arrow select");
        dragShape(570,290,550,270);
        if(arrow.a!=new Point(620,270)||arrow.b!=new Point(480,270))throw new Exception("move arrow");
        dragShape(620,270,715,235);
        if(arrow.a!=new Point(715,235)||arrow.b!=new Point(480,270))throw new Exception("arrow tail");
        dragShape(480,270,470,295);
        if(arrow.b!=new Point(470,295)||arrow.a!=new Point(715,235))throw new Exception("arrow tip");
        Action(17);Action(23);
        if(arrow.width!=6||arrow.color!=colors[3]||rect.color!=colors[1])throw new Exception("arrow style");
        using(var frame=new Bitmap(1100,640))using(var g=Graphics.FromImage(frame)){
            OnPaint(new PaintEventArgs(g,ClientRectangle));
            if(Environment.GetEnvironmentVariable("QUICKSHOT_FIXTURE")=="1")frame.Save("bin/shapes.png",ImageFormat.Png);
        }
        ProcessCmdKey(ref keyMsg,Keys.Delete);
        if(!arrow.deleted||rect.deleted)throw new Exception("delete arrow");
        Action(6);if(arrow.deleted)throw new Exception("undo delete");
        Action(7);if(!arrow.deleted)throw new Exception("redo delete");
        Action(6);Action(6);Action(6);Action(6);
        if(arrow.b!=new Point(480,270)||arrow.color!=colors[0]||arrow.width!=3)throw new Exception("undo geometry and style");
        Action(7);Action(7);Action(7);
        dragShape(210,265,210,265);
        if(selected!=rect||tool!=0)throw new Exception("reselect rectangle");
        ProcessCmdKey(ref keyMsg,Keys.Delete);
        if(!rect.deleted||arrow.deleted||area!=original)throw new Exception("delete rectangle");
        using(var result=Result())if(result.GetPixel(110,185).R<240)throw new Exception("deleted shape exported");
        Action(6);
        int changes=0;
        CursorChanged+=(sender,args)=>changes++;
        Cursor=Cursors.Cross;
        changes=0;
        for(int i=0;i<120;i++)
            OnMouseMove(new MouseEventArgs(MouseButtons.None,0,235+i,215,0));
        if(changes!=1||Cursor!=Cursors.SizeAll)throw new Exception("rectangle cursor "+changes);
        changes=0;
        for(int i=0;i<100;i++){
            int x=550+i;
            OnMouseMove(new MouseEventArgs(MouseButtons.None,0,x,295-(x-470)*60/245,0));
        }
        if(changes!=0||Cursor!=Cursors.SizeAll)throw new Exception("arrow cursor "+changes);
        dragShape(590,266,590,266);
        Action(20);
        dragShape(210,265,210,265);
        Toolbar(null);
        var widthBar=buttons[75];
        var adjust=new MouseEventArgs(MouseButtons.Left,1,widthBar.Left+20,widthBar.Top+10,0);
        OnMouseDown(adjust);OnMouseUp(adjust);
        if(rect.width!=3||arrow.width!=6)throw new Exception("independent shape slider");
        Action(6);if(rect.width!=6)throw new Exception("width undo");
        Action(7);
        dragShape(210,265,210,265);
        ShapeStyleClick(76,0);
        using(var frame=new Bitmap(1100,640))using(var g=Graphics.FromImage(frame)){
            OnPaint(new PaintEventArgs(g,ClientRectangle));
            if(Environment.GetEnvironmentVariable("QUICKSHOT_FIXTURE")=="1")frame.Save("bin/style.png",ImageFormat.Png);
        }
        ShapeStyleClick(74,0);
        if(!rect.solid)throw new Exception("solid rectangle");
        Action(6);if(rect.solid)throw new Exception("solid undo");
        ShapeStyleClick(71,0);
        dragShape(775,160,905,260);
        if(selected.tool!=1||Grips(selected).Length!=8)throw new Exception("ellipse");
        ShapeStyleClick(72,0);
        dragShape(740,350,880,350);
        dragShape(880,350,910,310);
        if(selected.tool!=11||selected.b!=new Point(910,310))throw new Exception("line endpoint");
        source.Dispose();tip.Dispose();
    }
}

partial class LongShot {
    public static void TestBurst(){
        var bounds=Screen.PrimaryScreen.Bounds;
        var previous=Cursor.Position;
        var area=new Rectangle(bounds.Left+100,bounds.Top+60,Math.Min(bounds.Width-200,1088),Math.Min(bounds.Height-150,600));
        using(var host=new Form{FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,Bounds=bounds,TopMost=true,ShowInTaskbar=false})
        using(var list=new ListBox{Dock=DockStyle.Fill,IntegralHeight=false,Font=new Font("Segoe UI",15)})
        using(var sc=new LongShot(area,null,0,false,bounds)){
            try{
                host.Controls.Add(list);
                var rng=new Random(159);
                for(int i=0;i<800;i++)list.Items.Add(i+"     "+rng.Next()+"    "+rng.Next()+"    "+rng.Next()+"    "+rng.Next());
                host.Show();list.Focus();list.TopIndex=350;host.Refresh();
                Application.DoEvents();System.Threading.Thread.Sleep(150);
                Cursor.Position=sc.center;
                if(WindowFromPoint(sc.center)!=list.Handle)throw new Exception("burst window obscured");
                using(var screen=QuickShot.Grab(bounds))sc.Seed(screen,0);
                sc.Show();Application.DoEvents();
                int lo=350,hi=350;
                foreach(int burst in new[]{-16,24,-18,10}){
                    if(WindowFromPoint(sc.center)!=list.Handle||GetForegroundWindow()!=host.Handle)
                        throw new Exception("burst test lost focus");
                    int start=list.TopIndex;
                    for(int i=0;i<Math.Abs(burst);i++)
                        mouse_event(0x800,0,0,Math.Sign(burst)*120,UIntPtr.Zero);
                    var watch=System.Diagnostics.Stopwatch.StartNew();
                    int expected=start-burst*SystemInformation.MouseWheelScrollLines;
                    while(watch.ElapsedMilliseconds<5000){
                        Application.DoEvents();System.Threading.Thread.Sleep(5);
                        if(list.TopIndex==expected&&sc.join.ViewY==(expected-Math.Min(lo,expected))*list.ItemHeight&&
                           sc.join.height==area.Height+(Math.Max(hi,expected)-Math.Min(lo,expected))*list.ItemHeight&&watch.ElapsedMilliseconds>200)break;
                    }
                    lo=Math.Min(lo,expected);hi=Math.Max(hi,expected);
                    string result="burst "+burst+" list "+list.TopIndex+" expected "+expected+" view "+sc.join.ViewY+" height "+sc.join.height+" expected "+(area.Height+(hi-lo)*list.ItemHeight)+" ms "+watch.ElapsedMilliseconds;
                    Console.WriteLine(result);
                    if(list.TopIndex!=expected||sc.join.ViewY!=(expected-lo)*list.ItemHeight||sc.join.height!=area.Height+(hi-lo)*list.ItemHeight)
                        throw new Exception(result);
                }
            }finally{sc.Close();host.Close();Cursor.Position=previous;}
        }
    }

    // Exercise the same automatic wheel path against a real Win32 list.
    public static void TestFullScroll(){
        var bounds=Screen.PrimaryScreen.Bounds;
        var previous=Cursor.Position;
        using(var host=new Form{FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,Bounds=bounds,TopMost=true,ShowInTaskbar=false})
        using(var list=new ListBox{Dock=DockStyle.Fill,IntegralHeight=false,Font=new Font("Segoe UI",15)})
        using(var sc=new LongShot(bounds,null,0,false,bounds)){
            try{
                host.Controls.Add(list);
                for(int i=0;i<500;i++)list.Items.Add(i+"    "+new string((char)(65+i%26),12+i%45));
                host.Show();list.Focus();list.TopIndex=150;host.Refresh();
                Application.DoEvents();System.Threading.Thread.Sleep(150);
                if(WindowFromPoint(sc.center)!=list.Handle)throw new Exception("test list obscured");
                Cursor.Position=sc.center;
                using(var screen=QuickShot.Grab(bounds))sc.Seed(screen,-120);
                sc.Show();Application.DoEvents();sc.timer.Stop();
                if(!sc.fullScreen||sc.Bounds.IntersectsWith(sc.region)||sc.floating==null||!sc.floating.Visible)
                    throw new Exception("full screen routing");
                foreach(int delta in new[]{-120,-120,120,120,120}){
                    int start=list.TopIndex;
                    if(WindowFromPoint(sc.center)!=list.Handle||GetForegroundWindow()!=host.Handle)
                        throw new Exception("page focus lost "+GetForegroundWindow()+" expected "+host.Handle+" sc "+sc.Handle+" float "+sc.floating.Handle+" center "+WindowFromPoint(sc.center)+" list "+list.Handle+" start "+start);
                    if(sc.firstWheel!=0)sc.TickFrame();
                    else{sc.Auto(delta);sc.TickFrame();sc.Pause();}
                    for(int wait=0;wait<20&&start==list.TopIndex;wait++){
                        System.Threading.Thread.Sleep(20);Application.DoEvents();
                    }
                    if(Math.Sign(start-list.TopIndex)!=Math.Sign(delta))throw new Exception("no wheel movement "+delta);
                    list.Refresh();System.Threading.Thread.Sleep(100);sc.TickFrame();
                    int expect=(list.TopIndex-150)*list.ItemHeight;
                    if(sc.join.ViewY!=Math.Max(0,expect)||sc.join.height<sc.join.ViewHeight+Math.Abs(expect))
                        throw new Exception("list scroll "+expect+" view "+sc.join.ViewY+" height "+sc.join.height);
                }
            }finally{sc.Close();host.Close();Cursor.Position=previous;}
        }
    }
    public static void TestFloating(){
        Rectangle area=new Rectangle(60,60,240,160);
        using(var backdrop=new Form{StartPosition=FormStartPosition.Manual,FormBorderStyle=FormBorderStyle.None,Bounds=area,TopMost=true,BackColor=Color.Navy,ShowInTaskbar=false})
        using(var overlay=new FloatingPreview(area))
        using(var join=new Stitcher())
        using(var page=new Bitmap(240,160)){
            using(var g=Graphics.FromImage(page))g.Clear(Color.Orange);
            join.Add(page);backdrop.Show();backdrop.Refresh();
            overlay.UpdateImage(join);overlay.Show(backdrop);overlay.Refresh();
            Application.DoEvents();System.Threading.Thread.Sleep(150);
            using(var render=new Bitmap(240,160)){
                overlay.DrawToBitmap(render,overlay.ClientRectangle);
                if(render.GetPixel(100,80).ToArgb()!=Color.Orange.ToArgb())throw new Exception("preview not drawn");
            }
            using(var shot=overlay.CaptureArea(area)){
                if(!overlay.Visible||shot.GetPixel(100,80).ToArgb()!=Color.Navy.ToArgb())
                    throw new Exception("floating preview in capture "+shot.GetPixel(100,80));
            }
        }
    }
    public static void TestDocument(){
        var screen=new Rectangle(0,0,1920,1080);
        using(var full=new LongShot(screen,null,0,false,screen)){
            Rectangle capture=full.region,bar=full.controls,overlay=full.floatingBounds;
            if(overlay.IsEmpty||!capture.Contains(overlay)||!full.CanShow||capture.Height!=1030||capture.Width!=1920||
               full.Bounds.IntersectsWith(capture)||!full.ClientRectangle.Contains(bar))
                throw new Exception("full screen scroll toolbar");
            full.timer.Dispose();
        }
        try{
            foreach(float scale in new[]{1.25f,1.5f,1.75f,2f,2.5f}){
                UiMap.TestScale=scale;
                using(var full=new LongShot(screen,null,0,false,screen)){
                    if(!full.CanShow||full.Bounds.IntersectsWith(full.region)||full.Controls.Count!=7)
                        throw new Exception("scaled scroll overlap");
                    var strip=full.controls;
                    int end=strip.Left;
                    foreach(Control b in full.Controls){
                        if(b.Left!=end||!full.ClientRectangle.Contains(b.Bounds))throw new Exception("scroll buttons");
                        end=b.Right;
                    }
                    if(end!=strip.Right)throw new Exception("scroll bar width");
                    full.timer.Dispose();
                }
            }
        }finally{UiMap.TestScale=1;}
        var r=new Rectangle(374,84,764,500);
        using(var scene=new Bitmap(1200,690))
        using(var doc=new Bitmap(r.Width,1580,PixelFormat.Format32bppRgb))
        using(var f=new LongShot(r,null,0,false,new Rectangle(Point.Empty,scene.Size)))
        using(var font=new Font("Microsoft YaHei UI",18,GraphicsUnit.Pixel))
        using(var head=new Font("Microsoft YaHei UI",24,FontStyle.Bold,GraphicsUnit.Pixel)){
            Rectangle previewBox=f.preview;
            if(!f.CanShow||f.Region.IsVisible(f.center)||previewBox.IntersectsWith(r))throw new Exception("overlay");
            using(var g=Graphics.FromImage(doc)){
                g.Clear(Color.White);
                var headings=new[]{"选取页面内容","上下滚动截图","检查长图预览","编辑与保存"};
                var body=new[]{"将鼠标放到选区内，直接滚动鼠标滚轮。","向上滚动时，新内容会接到长图顶部。","向下滚动时，新内容会接到长图底部。","滚回已经截取的内容时，不会重复添加。","左侧蓝框会跟随页面移动，显示当前查看的位置。","点击编辑可继续给长图添加文字、箭头和标注。"};
                for(int section=0;section<4;section++){
                    int top=section*395;
                    g.DrawString("0"+(section+1)+"    "+headings[section],head,Brushes.MidnightBlue,35,top+36);
                    for(int j=0;j<body.Length;j++)g.DrawString(body[(section+j)%body.Length],font,Brushes.DarkSlateGray,35,top+104+41*j);
                    g.DrawLine(Pens.Gainsboro,35,top+370,725,top+370);
                }
            }
            using(var g=Graphics.FromImage(scene)){
                g.Clear(Color.LightSlateGray);
                g.DrawImage(doc,r,new Rectangle(0,400,r.Width,r.Height),GraphicsUnit.Pixel);
            }
            f.Seed(scene,0);
            int minY=400;
            foreach(int y in new[]{261,137,0,99,312,486,702,904,1080,890,697,480,400}){
                using(var shot=doc.Clone(new Rectangle(0,y,r.Width,r.Height),doc.PixelFormat)){
                    minY=Math.Min(minY,y);
                    if(f.join.Add(shot)<0||f.join.ViewY!=y-minY)throw new Exception("text scroll "+y+" "+f.join.ViewY);
                }
            }
            if(f.join.height!=doc.Height)throw new Exception("document height");
            using(var final=f.join.Finish()){
                for(int y=0;y<doc.Height;y++)for(int x=0;x<doc.Width;x+=11)
                    if(final.GetPixel(x,y)!=doc.GetPixel(x,y))throw new Exception("text seam");
            }
            // Emulate a chat view with a white fade at both viewport edges.
            using(var chat=new Stitcher()){
                int lo=400,hi=400;
                foreach(int pos in new[]{400,261,137,0,99,312,486,702,904,1080,890,697,480,400}){
                    lo=Math.Min(lo,pos);hi=Math.Max(hi,pos);
                    using(var frame=doc.Clone(new Rectangle(0,pos,r.Width,r.Height),doc.PixelFormat)){
                        using(var g=Graphics.FromImage(frame))
                            for(int j=0;j<60;j++)using(var p=new Pen(Color.FromArgb(255-j*4,Color.White))){
                                if(pos>0)g.DrawLine(p,0,j,r.Width,j);
                                if(pos+r.Height<doc.Height)g.DrawLine(p,0,r.Height-1-j,r.Width,r.Height-1-j);
                            }
                        if(chat.Add(frame)<0||chat.ViewY!=pos-lo||chat.height!=hi-lo+r.Height)
                            throw new Exception("chat position "+pos);
                    }
                }
                using(var result=chat.Finish())
                    for(int y=0;y<doc.Height;y++)for(int x=0;x<doc.Width;x+=7)
                        if(result.GetPixel(x,y)!=doc.GetPixel(x,y))throw new Exception("chat seam "+y);
            }
            // Sparse, evenly spaced table rows and a hover action over one cell.
            using(var table=new Bitmap(1088,1200,PixelFormat.Format32bppRgb)){
                using(var g=Graphics.FromImage(table)){
                    g.Clear(Color.White);
                    for(int y=0;y<1200;y+=51){
                        g.DrawLine(Pens.Gainsboro,60,y,995,y);
                        g.DrawString("参数 "+y,font,Brushes.Black,60,y+12);
                        g.DrawString((3000-y)+" 毫秒",font,Brushes.Black,530,y+12);
                    }
                }
                using(var start=table.Clone(new Rectangle(0,0,1088,600),table.PixelFormat))
                foreach(int shift in new[]{0,51,153,301,340,390,417,450,600}){
                    using(var next=table.Clone(new Rectangle(0,shift,1088,600),table.PixelFormat))
                    using(var up=new Stitcher())
                    using(var down=new Stitcher()){
                        using(var g=Graphics.FromImage(next)){
                            g.FillRectangle(Brushes.LightGray,902,60,86,40);
                            g.DrawString("复制",font,Brushes.Black,918,70);
                        }
                        down.Add(start);up.Add(next);
                        int d=down.Add(next),u=up.Add(start);
                        if(shift==600){
                            if(d!=-1||u!=-1||down.height!=600||up.height!=600)
                                throw new Exception("disjoint table "+d+" "+u);
                            if(down.Add(start)!=0)throw new Exception("resume after gap");
                        }else if(d!=shift||u!=shift||down.ViewY!=shift||up.ViewY!=0)
                            throw new Exception("table shift "+shift+" got "+d+" "+u);
                    }
                }
            }
            // Fixed navigation on three sides, then a jump back beyond the last viewport.
            using(var desktop=new Stitcher()){
                int hi=0;
                foreach(int pos in new[]{0,140,280,420,560,700,840,27,815,0,840,980,1080}){
                    using(var frame=new Bitmap(1000,800,PixelFormat.Format32bppRgb)){
                        using(var g=Graphics.FromImage(frame)){
                            g.Clear(Color.AliceBlue);
                            for(int y=0;y<800;y+=13)g.DrawLine(Pens.Black,0,y,999,y);

                            g.DrawImage(doc,new Rectangle(220,140,764,500),new Rectangle(0,pos,764,500),GraphicsUnit.Pixel);
                        }
                        hi=Math.Max(hi,pos);
                        if(desktop.Add(frame)<0||desktop.ViewY!=pos||desktop.height!=hi+800)
                            throw new Exception("fixed chrome at "+pos+" actual "+desktop.ViewY);
                    }
                }
                using(var result=desktop.Finish())
                    for(int y=0;y<doc.Height;y++)for(int x=0;x<doc.Width;x+=11)
                        if(result.GetPixel(220+x,y+140)!=doc.GetPixel(x,y))throw new Exception("desktop seam "+y);
            }
            if(Environment.GetEnvironmentVariable("QUICKSHOT_FIXTURE")=="1"){
                using(var frame=new Bitmap(scene.Width,scene.Height)){
                    f.DrawToBitmap(frame,f.ClientRectangle);
                    using(var g=Graphics.FromImage(frame))g.DrawImage(doc,r,new Rectangle(0,400,r.Width,r.Height),GraphicsUnit.Pixel);
                    foreach(Control button in f.Controls)button.DrawToBitmap(frame,button.Bounds);
                    frame.Save("bin/longshot.png",ImageFormat.Png);
                }
            }
            f.join.Dispose();f.background.Dispose();f.timer.Dispose();
        }
    }
}
