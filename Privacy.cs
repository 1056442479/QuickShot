using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class PrivacyHit {
    public Rectangle Box;
    public string Kind;
    static readonly Regex rules=new Regex(
        @"(?<id>(?<![0-9])[1-9][0-9]{5}(?:18|19|20)[0-9]{2}(?:0[1-9]|1[012])(?:0[1-9]|[12][0-9]|3[01])[0-9]{3}[0-9Xx](?![0-9]))"+
        @"|(?<phone>(?<![0-9])(?:\+?86-?)?1[3-9](?:-?[0-9]){9}(?![0-9]))"+
        @"|(?<card>(?<![0-9])[0-9](?:-?[0-9]){12,18}(?![0-9]))"+
        @"|(?<mail>[a-zA-Z0-9._%+-]{1,128}@[a-zA-Z0-9.-]{1,190}\.[a-zA-Z]{2,63})"+
        @"|(?<ip>(?<![0-9])(?:(?:25[0-5]|2[0-4][0-9]|[01]?[0-9]?[0-9])\.){3}(?:25[0-5]|2[0-4][0-9]|[01]?[0-9]?[0-9])(?![0-9]))");
    static string Compact(string text){
        var s=new StringBuilder();
        foreach(char c in text.Normalize(NormalizationForm.FormKC))
            if(!char.IsWhiteSpace(c))s.Append(c=='。'?'.':c=='–'||c=='—'?'-':c);
        return s.ToString();
    }
    public static List<PrivacyHit> Find(List<List<Paddle.Word>> rows,string keywords,Size size){
        var hits=new List<PrivacyHit>();
        var custom=Array.ConvertAll(keywords.Split(',', '，',';','；'),Compact);
        foreach(var row in rows){
            // Map matches back to complete OCR boxes, including split numbers.
            var owners=new List<int>();
            var line=new StringBuilder();
            var labels=new string[row.Count];
            Action<int,int,string> flag=(start,length,kind)=>{
                for(int i=owners[start];i<=owners[start+length-1];i++)
                    if(labels[i]==null)labels[i]=kind;
            };
            for(int i=0;i<row.Count;i++){
                string word=Compact(row[i].Text);
                int start=line.Length;
                line.Append(word);
                for(int j=0;j<word.Length;j++)owners.Add(i);
                Detect(word,start,flag);
            }
            string text=line.ToString();
            if(row.Count>1)Detect(text,0,flag);
            foreach(var key in custom){
                if(key.Length==0)continue;
                int at=0;
                while((at=text.IndexOf(key,at,StringComparison.OrdinalIgnoreCase))>=0){
                    flag(at,key.Length,"关键词");at++;
                }
            }
            for(int i=0;i<row.Count;i++)if(labels[i]!=null){
                var box=Rectangle.Inflate(row[i].Box,3,3);
                box.Intersect(new Rectangle(Point.Empty,size));
                if(box.Width>0&&box.Height>0)hits.Add(new PrivacyHit{Box=box,Kind=labels[i]});
            }
        }
        return hits;
    }
    static void Detect(string text,int offset,Action<int,int,string> flag){
        foreach(Match m in rules.Matches(text)){
            string kind=m.Groups["id"].Success?"身份证号":m.Groups["phone"].Success?"手机号":
                m.Groups["card"].Success?"疑似银行卡号":m.Groups["mail"].Success?"邮箱":"IPv4 地址";
            flag(offset+m.Index,m.Length,kind);
        }
    }
}

partial class Editor {
    const int PrivacyTool=100;
    void ScanPrivacy(){
        activeMask=selected=null;Invalidate();
        using(var dialog=new PrivacyDialog(Compose(false),RectangleToScreen(area))){
            if(dialog.ShowDialog(this)==DialogResult.OK)ApplyPrivacy(dialog.Selection);
        }
        Focus();Invalidate();
    }
    void ApplyPrivacy(IEnumerable<Rectangle> boxes){
        // Store corner pairs so long-image panning also moves undo/redo history.
        var batch=new Mark{tool=PrivacyTool};
        foreach(var box in boxes){
            batch.points.Add(new Point(area.Left+box.Left,area.Top+box.Top));
            batch.points.Add(new Point(area.Left+box.Right,area.Top+box.Bottom));
        }
        if(batch.points.Count>0)Commit(batch);
    }
    void PaintPrivacy(Graphics g,int start){
        // Draw last, even after manual masks that resample the original bitmap.
        for(int i=start;i<marks.Count;i++){
            var m=marks[i];
            if(m.tool!=PrivacyTool)continue;
            for(int j=0;j<m.points.Count;j+=2){
                var a=m.points[j];var b=m.points[j+1];
                g.FillRectangle(Brushes.Black,a.X,a.Y,b.X-a.X,b.Y-a.Y);
            }
        }
    }
}

sealed class PrivacyDialog:Form {
    readonly CheckedListBox list=new CheckedListBox{CheckOnClick=true,IntegralHeight=false,BorderStyle=BorderStyle.FixedSingle};
    readonly TextBox keywords=new TextBox{MaxLength=256};
    readonly Button apply=new Button(),filter=new Button(),toggle=new Button();
    readonly Label status=new Label();
    readonly Panel preview=new Panel{BackColor=Color.FromArgb(239,243,249)};
    readonly CancellationTokenSource cancel=new CancellationTokenSource();
    List<List<Paddle.Word>> rows;
    List<PrivacyHit> hits=new List<PrivacyHit>();
    public readonly List<Rectangle> Selection=new List<Rectangle>();
    Bitmap image;
    float scale;
    int D(int n){return (int)Math.Round(n*scale);}
    void Place(Control c,int x,int y,int w,int h){
        c.Bounds=new Rectangle(D(x),D(y),D(w),D(h));Controls.Add(c);
    }
    void ButtonAt(Button b,string title,int x,int y,int w){
        b.Text=title;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
        b.BackColor=Color.FromArgb(236,242,251);b.Cursor=Cursors.Hand;Place(b,x,y,w,34);
    }
    public PrivacyDialog(Bitmap bitmap,Rectangle area){
        image=bitmap;
        var screen=Screen.FromRectangle(area).WorkingArea;
        using(var g=Graphics.FromHwnd(IntPtr.Zero))
            scale=Math.Min(Math.Min(screen.Width/470f,screen.Height/600f),Math.Max(1,g.DpiX/96f));
        Text="QuickShot  ·  智能隐私打码";TopMost=true;ShowInTaskbar=false;
        FormBorderStyle=FormBorderStyle.FixedDialog;MinimizeBox=MaximizeBox=false;
        AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
        Font=Mark.TextFont(D(14));BackColor=Color.White;ForeColor=Color.FromArgb(31,44,67);
        ClientSize=new Size(D(434),D(536));
        Location=OcrPanel.Position(area,screen,Width,Height).Location;
        Place(new Label{Text="本机识别   ·   勾选要用黑色覆盖的完整文字框"},18,16,400,24);
        Place(new Label{Text="追加关键词（逗号分隔，仅本次有效）",ForeColor=Color.SlateGray},18,49,400,22);
        Place(keywords,18,79,293,30);ButtonAt(filter,"重新匹配",320,74,96);
        status.Text="正在本机识别…";Place(status,18,119,302,26);
        ButtonAt(toggle,"取消全选",320,114,96);
        Place(list,18,155,398,172);
        Place(new Label{Text="当前框原图预览",ForeColor=Color.SlateGray},18,339,396,22);
        Place(preview,18,364,398,64);
        Place(new Label{Text="可能漏识别或多选，请核对后再导出。",ForeColor=Color.DarkSlateGray},18,443,400,25);
        var back=new Button{DialogResult=DialogResult.Cancel};
        ButtonAt(back,"取消",18,483,100);CancelButton=back;
        ButtonAt(apply,"应用黑色遮挡",130,483,286);
        apply.BackColor=Color.FromArgb(32,108,245);apply.ForeColor=Color.White;
        apply.Enabled=toggle.Enabled=filter.Enabled=false;
        filter.Click+=(s,e)=>RefreshMatches();
        keywords.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;filter.PerformClick();}};
        keywords.TextChanged+=(s,e)=>{
            if(rows==null)return;
            apply.Enabled=toggle.Enabled=list.Enabled=false;status.Text="点击重新匹配以更新结果";
        };
        list.SelectedIndexChanged+=(s,e)=>preview.Invalidate();
        list.ItemCheck+=(s,e)=>UpdateCount(list.CheckedItems.Count+(e.NewValue==CheckState.Checked?1:-1));
        toggle.Click+=(s,e)=>{
            bool check=list.CheckedItems.Count!=hits.Count;
            list.BeginUpdate();
            for(int i=0;i<hits.Count;i++)list.SetItemChecked(i,check);
            list.EndUpdate();
        };
        preview.Paint+=(s,e)=>{
            int i=list.SelectedIndex;
            if(i<0||i>=hits.Count||image==null)return;
            var r=hits[i].Box;
            double fit=Math.Min(2,Math.Min((preview.Width-12.0)/r.Width,(preview.Height-12.0)/r.Height));
            int w=Math.Max(1,(int)(r.Width*fit)),h=Math.Max(1,(int)(r.Height*fit));
            e.Graphics.DrawImage(image,new Rectangle((preview.Width-w)/2,(preview.Height-h)/2,w,h),r,GraphicsUnit.Pixel);
        };
        apply.Click+=(s,e)=>{
            foreach(int i in list.CheckedIndices)Selection.Add(hits[i].Box);
            if(Selection.Count>0)DialogResult=DialogResult.OK;
        };
        Shown+=(s,e)=>{if(rows==null)Scan();};
        FormClosed+=(s,e)=>cancel.Cancel();
    }
    internal void CheckUI(List<List<Paddle.Word>> sample){
        rows=sample;Opacity=0;TopMost=false;Show();filter.Enabled=true;RefreshMatches();
        if(!apply.Enabled||list.CheckedItems.Count==0)throw new Exception("privacy list");
        list.SetItemChecked(0,false);
        if(list.CheckedItems.Count!=hits.Count-1)throw new Exception("privacy deselect");
        list.SetItemChecked(0,true);
        using(var canvas=new Bitmap(Width,Height)){
            DrawToBitmap(canvas,new Rectangle(0,0,Width,Height));
            canvas.Save("bin/privacy.png",System.Drawing.Imaging.ImageFormat.Png);
        }
        apply.PerformClick();
        if(Selection.Count!=hits.Count)throw new Exception("privacy apply");
    }
    async void Scan(){
        var b=image;image=null;
        var token=cancel.Token;
        try{
            rows=await Task.Run(()=>Paddle.ReadRows(b,token));
            if(token.IsCancellationRequested||IsDisposed)return;
            image=b;b=null;filter.Enabled=true;RefreshMatches();
        }catch(Exception ex){
            if(!token.IsCancellationRequested&&!IsDisposed){
                status.Text="识别失败，请重试";QuickShot.Error(ex);
            }
        }finally{if(b!=null)b.Dispose();}
    }
    void RefreshMatches(){
        hits=PrivacyHit.Find(rows,keywords.Text,image.Size);
        list.BeginUpdate();list.Items.Clear();list.Enabled=true;
        int index=0;
        foreach(var hit in hits)
            list.Items.Add((++index)+"    "+hit.Kind+"     ·     X "+hit.Box.Left+"    Y "+hit.Box.Top,true);
        list.EndUpdate();
        if(hits.Count>0)list.SelectedIndex=0;
        preview.Invalidate();UpdateCount(hits.Count);
    }
    void UpdateCount(int n){
        status.Text=hits.Count==0?"未匹配到内容，请手动核对":"已选 "+n+" / "+hits.Count+" 个文字框";
        toggle.Text=n==hits.Count?"取消全选":"全选";
        toggle.Enabled=hits.Count>0;apply.Enabled=n>0;
        apply.Text="应用黑色遮挡"+(n==0?"":"  ("+n+")");
    }
    protected override void Dispose(bool disposing){
        if(disposing&&image!=null){image.Dispose();image=null;}
        base.Dispose(disposing);
    }
}
