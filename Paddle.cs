using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

static class Paddle {
    static readonly object gate=new object();
    static readonly string[] alphabet=Ort.Dictionary();
    public static string Clean(string s){
        return Regex.Replace(s,@"(?<=[\u3400-\u9fff])[ \t]+(?=[\u3400-\u9fff])","").Trim();
    }
    public static string Merge(string s){
        return Clean(Regex.Replace(s.Trim(),@"[ \t]*\r?\n\s*"," "));
    }
    static float[] Tensor(Bitmap b,Rectangle box,int w,int h,int padded){
        using(var scaled=new Bitmap(w,h,PixelFormat.Format32bppArgb)){
            using(var g=Graphics.FromImage(scaled))using(var attr=new ImageAttributes()){
                g.Clear(Color.White);g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.Half;attr.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(b,new Rectangle(0,0,w,h),box.X,box.Y,box.Width,box.Height,GraphicsUnit.Pixel,attr);
            }
            var bits=scaled.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            int[] rgb=new int[w*h];Marshal.Copy(bits.Scan0,rgb,0,rgb.Length);scaled.UnlockBits(bits);
            int n=padded*h;float[] data=new float[n*3];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                int p=rgb[y*w+x],i=y*padded+x;
                data[i]=(p&255)/127.5f-1;data[n+i]=(p>>8&255)/127.5f-1;data[2*n+i]=(p>>16&255)/127.5f-1;
            }
            return data;
        }
    }
    static List<Rectangle> Detect(Ort ort,Bitmap b,Rectangle region){
        double scale=Math.Min(2.0,1536.0/Math.Max(region.Width,region.Height));
        int w=Math.Max(32,(int)Math.Round(region.Width*scale/32)*32),h=Math.Max(32,(int)Math.Round(region.Height*scale/32)*32);
        var map=ort.Run(true,Tensor(b,region,w,h,w),w,h);
        if(map.Length!=w*h)throw new InvalidOperationException("检测模型输出不匹配");
        var list=new List<Rectangle>();int[] queue=new int[map.Length];
        for(int start=0;start<map.Length;start++){
            if(map[start]<.30f)continue;
            int l=w,t=h,r=0,d=0,end=1;float total=map[start];queue[0]=start;map[start]=0;
            for(int k=0;k<end;k++){
                int p=queue[k],x=p%w,y=p/w;
                l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);d=Math.Max(d,y);
                for(int yy=Math.Max(0,y-1);yy<=Math.Min(h-1,y+1);yy++)
                for(int xx=Math.Max(0,x-1);xx<=Math.Min(w-1,x+1);xx++){
                    int i=yy*w+xx;if(map[i]<.30f)continue;
                    total+=map[i];map[i]=0;queue[end++]=i;
                }
            }
            if(end<10||d-t<2||r-l<2||total/end<.47)continue;
            double pad=(d-t+1.0)*(r-l+1)*.8/(d-t+r-l+2);
            double sx=region.Width/(double)w,sy=region.Height/(double)h;
            var box=Rectangle.FromLTRB(region.X+(int)((l-pad)*sx),region.Y+(int)((t-pad)*sy),
                region.X+(int)Math.Ceiling((r+1+pad)*sx),region.Y+(int)Math.Ceiling((d+1+pad)*sy));
            box.Intersect(region);if(box.Width>1&&box.Height>1)list.Add(box);
        }
        list.Sort((a,c)=>(a.Top+a.Bottom).CompareTo(c.Top+c.Bottom));return list;
    }
    static string Read(Ort ort,Bitmap b,Rectangle box){
        int w=Math.Min(2048,Math.Max(8,(int)Math.Ceiling(box.Width*48.0/box.Height)));
        int pad=Math.Max(320,(w+7)/8*8);
        var values=ort.Run(false,Tensor(b,box,w,48,pad),pad,48);
        int n=alphabet.Length;
        if(values.Length%n!=0)throw new InvalidOperationException("识别字典不匹配");
        int prev=-1,count=0;double score=0;var s=new StringBuilder();
        for(int i=0;i<values.Length;i+=n){
            int best=0;for(int j=1;j<n;j++)if(values[i+j]>values[i+best])best=j;
            if(best!=prev&&best!=0){s.Append(alphabet[best]);score+=values[i+best];count++;}
            prev=best;
        }
        return count>0&&score/count>=.50?Clean(s.ToString()):"";
    }
    internal sealed class Word {
        public Rectangle Box;
        public string Text;
        public Word(Rectangle box,string text){Box=box;Text=text;}
    }
    public static string Extract(Bitmap b,CancellationToken token,Action<string> emit=null){
        var text=new StringBuilder();
        ReadRows(b,token,(word,first)=>{
            string chunk=word;
            if(text.Length>0){
                if(first)chunk=Environment.NewLine+word;
                else chunk=Clean(text[text.Length-1]+" "+word).Substring(1);
            }
            text.Append(chunk);
            if(emit!=null)emit(chunk);
        });
        return text.ToString();
    }
    internal static List<List<Word>> ReadRows(Bitmap b,CancellationToken token,Action<string,bool> emit=null){
        lock(gate){
            token.ThrowIfCancellationRequested();
            using(var ort=new Ort()){
                var lines=new List<List<Word>>();
                var pending=new List<Rectangle>();
                var seen=new List<Rectangle>();
                for(int y=0;y<b.Height;y+=1280){
                    // A later band cannot overlap boxes that end above its top.
                    seen.RemoveAll(q=>q.Bottom<=y);
                    for(int x=0;x<b.Width;x+=1792){
                        token.ThrowIfCancellationRequested();
                        var region=new Rectangle(x,y,Math.Min(2048,b.Width-x),Math.Min(1472,b.Height-y));
                        foreach(var box in Detect(ort,b,region)){
                            if(seen.Exists(q=>{var overlap=Rectangle.Intersect(q,box);return overlap.Width*overlap.Height>.6*Math.Min(q.Width*q.Height,box.Width*box.Height);}))continue;
                            seen.Add(box);pending.Add(box);
                        }
                        if(region.Right==b.Width)break;
                    }
                    if(pending.Count==0&&b.Height<=120&&b.Width>b.Height*2)pending.Add(new Rectangle(Point.Empty,b.Size));
                    pending.Sort((a,c)=>(a.Top+a.Bottom).CompareTo(c.Top+c.Bottom));
                    int i=0,next=y+1280;
                    while(i<pending.Count){
                        var first=pending[i];
                        // Hold seam rows until no box in the next band can join them.
                        if(next<b.Height&&first.Top+first.Bottom+first.Height*.78>=2*next)break;
                        i++;
                        var row=new List<Rectangle>{first};
                        while(i<pending.Count&&pending[i].Top+pending[i].Bottom-first.Top-first.Bottom<Math.Min(first.Height,pending[i].Height)*.78)
                            row.Add(pending[i++]);
                        row.Sort((a,c)=>a.Left.CompareTo(c.Left));
                        var words=new List<Word>();
                        foreach(var rect in row){
                            token.ThrowIfCancellationRequested();
                            string s=Read(ort,b,rect);
                            token.ThrowIfCancellationRequested();
                            if(s.Length==0)continue;
                            if(emit!=null)emit(s,words.Count==0);
                            words.Add(new Word(rect,s));
                        }
                        if(words.Count>0&&emit==null)lines.Add(words);
                    }
                    pending.RemoveRange(0,i);
                }
                return lines;
            }
        }
    }
}
