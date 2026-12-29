using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

partial class Editor {
    bool imported;
    public static Editor Import(Bitmap image,Rectangle bounds){
        var f=LongImage(image,bounds,null,0,false);
        f.imported=true;f.Text="QuickShot  ·  图片编辑";
        var rect=f.area;
        rect.Y=Math.Max(rect.Y,(bounds.Height-f.ViewMap().Px(144)-image.Height)/2);
        f.area=rect;
        return f;
    }
    public static Bitmap LoadPicture(string path){
        using(var stream=File.OpenRead(path))
        using(var image=Image.FromStream(stream,true,true)){
            if((long)image.Width*image.Height>45000000)
                throw new InvalidDataException("图片超过 4500 万像素，请先缩小后导入。");
            if(Array.IndexOf(image.PropertyIdList,0x112)>=0){
                var data=image.GetPropertyItem(0x112).Value;
                var rotations=new[]{0,0,4,2,6,5,1,7,3};
                if(data.Length>0&&data[0]<rotations.Length)image.RotateFlip((RotateFlipType)rotations[data[0]]);
            }
            var result=new Bitmap(image.Width,image.Height,PixelFormat.Format32bppArgb);
            using(var g=Graphics.FromImage(result)){
                g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                g.DrawImageUnscaled(image,0,0);
            }
            return result;
        }
    }
    public static string ChooseFile(IWin32Window owner){
        using(var picker=new OpenFileDialog{Title="导入图片编辑",Filter="图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|所有文件|*.*",RestoreDirectory=true})
            return picker.ShowDialog(owner)==DialogResult.OK?picker.FileName:null;
    }
    void ImportFromEditor(string path,bool paste){
        if(!area.IsEmpty||dragging||picking)return;
        try{
            Bitmap image;
            if(paste){
                using(var raw=Clipboard.GetImage()){
                    if(raw==null){tip.Show("剪贴板中没有图片",this,PointToClient(Cursor.Position),1500);return;}
                    image=new Bitmap(raw);
                }
            }else{
                if(path==null)path=ChooseFile(this);
                if(path==null)return;
                image=LoadPicture(path);
            }
            var next=Import(image,Screen.FromPoint(Cursor.Position).Bounds);
            Close();QuickShot.busy=true;next.Show();
        }catch(Exception ex){QuickShot.Error(ex);}
    }
    void DrawImport(Graphics g){
        var visible=Rectangle.Intersect(ClientRectangle,area);
        using(var grid=new System.Drawing.Drawing2D.HatchBrush(System.Drawing.Drawing2D.HatchStyle.LargeCheckerBoard,Color.FromArgb(224,228,235),Color.White))
            g.FillRectangle(grid,visible);
        g.DrawImageUnscaled(source,area.Location);
    }
    void ImportHint(Graphics g){
        var map=ViewMap();
        if(map.Logical.Width<840)return;
        string hint="图片编辑    100%";
        if(area.Height>Height-map.Px(248))hint+="    滚轮上下浏览";
        if(area.Width>Width)hint+="    Shift + 滚轮左右浏览";
        var box=new Rectangle(map.Logical.Width-406,9,394,32);
        var hintBox=map.Pixels(box);
        if(frameBar.IntersectsWith(hintBox)||bar.IntersectsWith(hintBox)||palette.IntersectsWith(hintBox))return;
        var state=map.Begin(g);
        Box(g,box,ink,12);
        Label(g,hint,box,Color.White,13);
        g.Restore(state);
    }
    void ImportDrop(){
        AllowDrop=true;
        DragEnter+=(s,e)=>{
            if(!picking&&area.IsEmpty&&!dragging&&e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effect=DragDropEffects.Copy;
        };
        DragDrop+=(s,e)=>{
            var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(paths!=null&&paths.Length>0)ImportFromEditor(paths[0],false);
        };
    }
}
