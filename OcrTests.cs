using System;
using System.Drawing;
using System.IO;
using System.Threading;
class OcrTests {
    public static int Run(){
        try{
            using(var b=new Bitmap(850,210))
            using(var font=new Font("Microsoft YaHei UI",22,GraphicsUnit.Pixel)){
                using(var g=Graphics.FromImage(b)){
                    g.Clear(Color.White);g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    g.DrawString("截图文字提取测试 QuickShot 2026",font,Brushes.Black,24,22);
                    g.DrawString("Hello World ABC-123",font,Brushes.Black,24,82);
                    g.DrawString("订单编号 56789",font,Brushes.Black,24,142);
                }
                var sw=System.Diagnostics.Stopwatch.StartNew();
                string s=Paddle.Extract(b,CancellationToken.None);
                File.WriteAllText("ocr-test.log",sw.ElapsedMilliseconds+" ms\r\n"+s);
                if(!s.Contains("截图文字提取测试")||!s.Contains("56789")||!s.Contains("Hello"))return 2;
                using(var panel=new OcrPanel(null,new Rectangle(40,80,850,210),96)){
                    panel.Opacity=0;panel.TopMost=false;panel.Show();panel.SelfTest(s);
                    Directory.CreateDirectory("bin");
                    using(var preview=new Bitmap(panel.Width,panel.Height)){
                        panel.DrawToBitmap(preview,panel.ClientRectangle);
                        preview.Save("bin/ocr-panel.png",System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                using(var live=new OcrPanel(new Bitmap(b),new Rectangle(0,40,850,210),144))
                using(var timer=new System.Windows.Forms.Timer{Interval=100}){
                    live.Opacity=0;live.TopMost=false;
                    var watch=System.Diagnostics.Stopwatch.StartNew();
                    timer.Tick+=(sender,args)=>{if(live.CurrentText.Length>0||watch.ElapsedMilliseconds>15000)live.Close();};
                    timer.Start();live.ShowDialog();timer.Stop();
                    if(!live.CurrentText.Contains("56789"))throw new Exception("async OCR");
                }
                if(Paddle.Merge("中 文\r\n识 别")!="中文识别"||Paddle.Merge("Hello\r\nWorld")!="Hello World")return 3;
                using(var tall=new Bitmap(850,2840)){
                    using(var g=Graphics.FromImage(tall)){
                        g.Clear(Color.White);
                        for(int i=0;i<22;i++)g.DrawString("QuickShot  "+(10001+i),font,Brushes.Black,24,42+i*130);
                    }
                    using(var panel=new OcrPanel(new Bitmap(tall),new Rectangle(0,0,850,600),96))
                    using(var timer=new System.Windows.Forms.Timer{Interval=30}){
                        panel.Opacity=0;panel.TopMost=false;
                        var clock=System.Diagnostics.Stopwatch.StartNew();
                        long first=-1;
                        int chunks=0;
                        foreach(System.Windows.Forms.Control c in panel.Controls){
                            var box=c as System.Windows.Forms.TextBox;
                            if(box!=null)box.TextChanged+=(sender,args)=>{
                                if(!box.ReadOnly||box.TextLength==0)return;
                                chunks++;if(first<0)first=clock.ElapsedMilliseconds;
                            };
                        }
                        timer.Tick+=(sender,args)=>{if(panel.CurrentText.Length>0||clock.ElapsedMilliseconds>30000)panel.Close();};
                        timer.Start();panel.ShowDialog();timer.Stop();
                        var output=panel.CurrentText;
                        File.AppendAllText("ocr-test.log","\r\nfirst "+first+" ms, total "+clock.ElapsedMilliseconds+" ms, chunks "+chunks+"\r\n"+output);
                        if(chunks<2||first<0||!output.Contains("10001")||!output.Contains("10022")||
                            output.Split('\n').Length!=22)throw new Exception("streamed long capture: "+chunks+" chunks\r\n"+output);
                    }
                }
                foreach(int width in new[]{1024,1366,1920,3840}){
                    var monitor=new Rectangle(-width,0,width,768);
                    foreach(int offset in new[]{0,width/2,width-200}){
                        var bounds=OcrPanel.Position(new Rectangle(-width+offset,300,180,400),monitor,400,480);
                        if(!monitor.Contains(bounds))return 4;
                    }
                }
                using(var small=new Bitmap(580,110))
                using(var normal=new Font("Microsoft YaHei UI",15,GraphicsUnit.Pixel)){
                    using(var g=Graphics.FromImage(small)){
                        g.Clear(Color.FromArgb(32,33,36));
                        g.DrawString("本地离线识别  Windows 10 / 11",normal,Brushes.White,12,10);
                        g.DrawString("QuickShot  联系电话 13800138000",normal,Brushes.White,12,50);
                    }
                    var dark=Paddle.Extract(small,CancellationToken.None);
                    File.AppendAllText("ocr-test.log","\r\n"+dark);
                    if(!dark.Contains("13800138000"))return 5;
                    var rows=Paddle.ReadRows(small,CancellationToken.None);
                    var hits=PrivacyHit.Find(rows,"",small.Size);
                    if(!hits.Exists(h=>h.Kind=="手机号"&&h.Box.Top<=65&&h.Box.Bottom>=65))return 6;
                    using(var dialog=new PrivacyDialog((Bitmap)small.Clone(),new Rectangle(0,0,580,110)))
                        dialog.CheckUI(rows);
                }
                return 0;
            }
        }catch(Exception ex){File.WriteAllText("ocr-test.log",ex.ToString());return 1;}
    }
}
