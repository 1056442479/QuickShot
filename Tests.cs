using System.Windows.Forms;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
class Tests {
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);}
    public static int Run(bool screen){
        try{
            using(var b=new Bitmap(420,730,PixelFormat.Format32bppRgb))
            using(var join=new Stitcher()){
                if(screen)QuickShot.TestDesktop();if(screen)using(var tiny=QuickShot.Grab(new Rectangle(0,0,1,1))) Check(tiny.Width==1,"screen");Random rng=new Random(23);
                using(var g=Graphics.FromImage(b)){
                    for(int y=0;y<b.Height;y++)using(var pen=new Pen(Color.FromArgb(rng.Next(256),rng.Next(256),rng.Next(256))))g.DrawLine(pen,0,y,b.Width,y);
                }
                foreach(int y in new[]{0,112,238,430})using(var f=b.Clone(new Rectangle(0,y,420,300),b.PixelFormat)){
                    int n=join.Add(f);Check(n>0,"scroll match "+y+" "+n);Check(join.height==y+300,"scroll height");Check(join.Add(f)==0,"duplicate");
                }
                using(var result=join.Finish())for(int y=0;y<730;y++)Check(result.GetPixel(25,y)==b.GetPixel(25,y),"pixels");
                using(var g=Graphics.FromImage(b)){
                    for(int t=0;t<7;t++){
                        var m=new Mark{a=new Point(10,10),b=new Point(150,200),width=3,tool=t,color=Color.Red,text="中文测试"};
                        m.points.Add(m.a);m.points.Add(m.b);m.Draw(g,b);
                    }
                }
                Check(b.GetPixel(10,10)==b.GetPixel(12,12),"mosaic");
                using(var f=new Editor(new Bitmap(1100,640),new Rectangle(0,0,1100,640),false)){f.TestLayout();}
                using(var pin=new Pin(new Bitmap(b),Point.Empty)){pin.Close();}
                using(var scroll=new LongShot(new Rectangle(10,10,200,220))){scroll.Close();}
            }
            return 0;
        }catch(Exception e){File.WriteAllText("test-error.log",e.ToString());return 1;}
    }
}
partial class Editor{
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
            if(Environment.GetEnvironmentVariable("QUICKSHOT_FIXTURE")=="1")b.Save("bin/fixture.png",ImageFormat.Png);if(buttons.Count!=24)throw new Exception("buttons");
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
            foreach(int id in new[]{0,17,22,4,5,31,2,6,7}){
                OnPaint(paint);
                var r=buttons[id];
                var click=new MouseEventArgs(MouseButtons.Left,1,r.X+10,r.Y+10,0);
                // WinForms takes capture before dispatching the mouse press.
                Capture=true;
                OnPaint(paint);
                OnMouseDown(click);OnMouseUp(click);
                if(area!=original||marks.Count!=(id==6?2:3))throw new Exception("selection lost at button "+id);
                if((id<6&&tool!=id)||(id==17&&weight!=6)||(id==22&&hue!=2)||(id==31&&tool!=6))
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
            OnMouseDown(start);OnMouseMove(end);OnMouseUp(end);
            if(area!=original||marks.Count!=4||marks[3].tool!=2||marks[3].width!=6||marks[3].color!=colors[2])
                throw new Exception("draw after toolbar change");
            Action(6);
        }
        source.Dispose();tip.Dispose();
    }
}

