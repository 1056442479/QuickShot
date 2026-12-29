using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Editor{
    static Color blue=Color.FromArgb(32,108,245),ink=Color.FromArgb(31,44,67);
    static Color[] colors={Color.FromArgb(255,76,99),Color.FromArgb(255,183,49),Color.FromArgb(36,216,126),Color.FromArgb(0,151,255),Color.White,Color.FromArgb(153,153,153),Color.Black,Color.MediumPurple};
    string[] names={"矩形、椭圆、直线","椭圆","箭头","画笔","文字","马赛克","撤销 Ctrl+Z","重做 Ctrl+Y","固定贴图","滚动截图","保存 Ctrl+S","取消 Esc","完成 Enter","水印","序号","","","","提取文字 OCR","高亮"};
    Dictionary<int,Rectangle> buttons=new Dictionary<int,Rectangle>();
    ToolTip tip=new ToolTip{InitialDelay=300,ReshowDelay=80};
    int hover=-1;
    Rectangle bar,palette,barGrip;
    const int GripHit=-3,GripWidth=30;
    bool movingBar;
    Point? barPointer;
    Point barOffset,gripStart,grabOffset;
    bool movedBar;
    void BeginBarMove(MouseEventArgs e){
        if(e.Clicks>=2){
            barPointer=null;movingBar=false;Capture=false;
            hover=-1;tip.SetToolTip(this,"");Cursor=Cursors.Default;
            Invalidate();return;
        }
        gripStart=e.Location;movedBar=false;
        grabOffset=new Point(toolsMap.X(e.X)-toolsMap.X(bar.X),toolsMap.Y(e.Y)-toolsMap.Y(bar.Y));
        movingBar=true;Capture=true;Cursor=Cursors.SizeAll;
    }
    void MoveBar(Point p){
        if(!movedBar&&Math.Abs(p.X-gripStart.X)<3&&Math.Abs(p.Y-gripStart.Y)<3)return;
        if(movedBar&&barPointer==p)return;
        if(!movedBar)PreviewWaterField();
        movedBar=true;barOffset=grabOffset;
        var oldFrame=frameBar;
        float oldScale=frameScale;
        RefreshBarRegion();
        barPointer=p;
        Toolbar(null);FramePanel(null);
        RefreshBarRegion();
        if(oldFrame!=frameBar){
            int pad=(int)Math.Ceiling(Math.Max(oldScale,frameScale)*12);
            if(!oldFrame.IsEmpty)Invalidate(Rectangle.Inflate(oldFrame,pad,pad));
            if(!frameBar.IsEmpty)Invalidate(Rectangle.Inflate(frameBar,pad,pad));
        }
    }
    void EndBarMove(){
        movingBar=false;
        RestoreWaterField();
    }
    void RefreshBarRegion(){
        int pad=toolsMap.Px(12);
        Invalidate(Rectangle.Inflate(bar,pad,pad));
        if(!palette.IsEmpty)Invalidate(Rectangle.Inflate(palette,pad,pad));
        if(imported)Invalidate(ViewMap().Pixels(new Rectangle(ViewMap().Logical.Width-420,0,420,54)));
    }
    void InvalidateButton(int id){
        Rectangle r;
        if(id==GripHit)r=barGrip;
        else if(!buttons.TryGetValue(id,out r))return;
        int pad=toolsMap.Px(4);
        Invalidate(Rectangle.Inflate(r,pad,pad));
    }
    int Hit(Point p){
        if(area.IsEmpty||dragging)return -1;
        if(barGrip.Contains(p))return GripHit;
        foreach(var kv in buttons)if(kv.Value.Contains(p))return kv.Key;
        return bar.Contains(p)||palette.Contains(p)?-2:-1;
    }
    void Box(Graphics g,Rectangle r,Color color,int d){
        using(var b=new SolidBrush(color))using(var path=Mark.Round(r,d))g.FillPath(b,path);
    }
    void Label(Graphics g,string s,Rectangle r,Color color,int size){
        using(var f=new Font("Microsoft YaHei UI",size,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
        using(var b=new SolidBrush(color))g.DrawString(s,f,b,r,format);
    }
    void Badge(Graphics g,string s,int x,int y){
        int w=s.Length>16?315:132;
        var map=MapAt(new Point(Math.Min(Width-1,x),Math.Min(Height-1,y)));
        var state=map.Begin(g);
        var r=new Rectangle(Math.Max(0,Math.Min(map.Logical.Width-w,map.X(x))),Math.Max(0,Math.Min(map.Logical.Height-30,map.Y(y))),w,27);
        Box(g,r,ink,11);Label(g,s,r,Color.White,14);
        g.Restore(state);
    }
    void PanelBox(Graphics g,Rectangle r){
        for(int i=7;i>0;i--){var a=Rectangle.Inflate(r,i,i);a.Offset(0,3);Box(g,a,Color.FromArgb(7,5,15,30),22);}
        Box(g,r,Color.White,20);
    }
    void IconDraw(Graphics g,int id,Rectangle r,Color c){
        int x=r.X+12,y=r.Y+10;
        var st=g.Save();g.TranslateTransform(x,y);
        using(var p=new Pen(c,1.9f))using(var b=new SolidBrush(c)){
            p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
            switch(id){
                case HighlightTool:Box(g,new Rectangle(-1,-1,20,20),c,5);g.FillEllipse(Brushes.White,3,3,12,12);break;
                case 18:for(int i=0;i<4;i++){int a=i%2==0?0:18,d=i<2?0:18;g.DrawLine(p,a,d,a+(a==0?5:-5),d);g.DrawLine(p,a,d,a,d+(d==0?5:-5));}g.DrawLine(p,4,14,9,4);g.DrawLine(p,9,4,14,14);g.DrawLine(p,6,11,12,11);break;
                case 14:g.DrawEllipse(p,0,0,18,18);g.DrawLine(p,7,6,10,4);g.DrawLine(p,10,4,10,14);break;
                case 13:g.DrawLine(p,1,8,8,1);g.DrawLine(p,1,17,17,1);g.DrawLine(p,10,17,17,10);break;
                case 0:g.DrawRectangle(p,0,0,13,13);g.FillEllipse(Brushes.White,8,7,12,12);g.DrawEllipse(p,8,7,12,12);break;
                case 1:g.DrawEllipse(p,0,2,18,14);break;
                case 2:g.DrawLine(p,1,17,17,1);g.DrawLine(p,8,1,17,1);g.DrawLine(p,17,1,17,10);break;
                case 3:g.DrawPolygon(p,new[]{new Point(0,18),new Point(2,12),new Point(14,0),new Point(18,4),new Point(6,16)});g.DrawLine(p,11,3,15,7);break;
                case 4:g.DrawLine(p,2,2,16,2);g.DrawLine(p,9,2,9,17);g.DrawLine(p,5,17,13,17);break;
                case 5:for(int j=0;j<9;j++)if(j%2==0)g.FillRectangle(b,j%3*6,j/3*6,6,6);g.DrawRectangle(Pens.LightSlateGray,0,0,18,18);break;
                case 6:case 7:if(id==7){g.TranslateTransform(18,0);g.ScaleTransform(-1,1);}g.DrawBezier(p,1,7,12,7,17,6,17,16);g.DrawLine(p,1,7,7,1);g.DrawLine(p,1,7,7,13);break;
                case 8:g.DrawLine(p,0,18,6,12);g.DrawPolygon(p,new[]{new Point(2,8),new Point(7,7),new Point(12,1),new Point(17,6),new Point(11,11),new Point(10,16)});break;
                case 9:g.DrawLine(p,2,0,16,0);g.DrawLine(p,2,18,16,18);g.DrawLine(p,9,4,9,14);g.DrawLine(p,5,8,9,4);g.DrawLine(p,9,4,13,8);g.DrawLine(p,5,10,9,14);g.DrawLine(p,9,14,13,10);break;
                case 10:g.DrawLines(p,new[]{new Point(1,13),new Point(1,17),new Point(17,17),new Point(17,13)});g.DrawLine(p,9,0,9,12);g.DrawLine(p,4,7,9,12);g.DrawLine(p,9,12,14,7);break;
                case 11:g.DrawLine(p,2,2,16,16);g.DrawLine(p,16,2,2,16);break;
                case 12:g.DrawLine(p,0,10,6,16);g.DrawLine(p,6,16,18,3);break;
            }
        }
        g.Restore(st);
        if(r.Width>50)Label(g,id==8?"固定":id==9?"滚动":id==18?"提取":"完成",new Rectangle(r.X+33,r.Y,39,r.Height),c,14);
    }
    void Toolbar(Graphics g){
        buttons.Clear();
        bar=palette=barGrip=Rectangle.Empty;
        if(area.IsEmpty)return;
        LayoutToolbar(g,longEdit?ViewMap():MapAt(barPointer??new Point(area.Right-1,area.Bottom-1)));
    }
    void LayoutToolbar(Graphics g,UiMap map){
        toolsMap=map;
        var state=map.Begin(g);
        try{DrawToolbar(g,map.Logical);}
        finally{if(g!=null)g.Restore(state);}
        bar=map.Pixels(bar);palette=map.Pixels(palette);barGrip=map.Pixels(barGrip);
        foreach(int id in new List<int>(buttons.Keys))buttons[id]=map.Pixels(buttons[id]);
    }
    void DrawToolbar(Graphics g,Rectangle monitor){
        int available=monitor.Width-GripWidth;
        bool compact=available<875;
        int width=GripWidth+(compact?(available<840?(available<770?735:770):840):875);
        int x=Math.Max(monitor.Left,Math.Min(toolsMap.X(area.Right)-width,monitor.Right-width));
        int y=toolsMap.Y(area.Bottom)+13,topEdge=toolsMap.Y(area.Top);
        const int room=186; // Reserve both palette rows so switching tools never moves the bar.
        bool above=y+room>monitor.Bottom&&topEdge-room-45>=monitor.Top;
        if(above)y=topEdge-101;else y=Math.Max(0,Math.Min(y,monitor.Bottom-room));
        if(longEdit){above=false;width-=available<840?43:78;x=(monitor.Width-width)/2;y=monitor.Height-room;}
        if(barPointer.HasValue){
            var p=barPointer.Value;
            x=Math.Max(0,Math.Min(toolsMap.X(p.X)-barOffset.X,monitor.Width-width));
            y=Math.Max(0,Math.Min(toolsMap.Y(p.Y)-barOffset.Y,monitor.Height-52));
            above=y+room>monitor.Height;
        }
        bar=new Rectangle(x,y,width,52);
        barGrip=new Rectangle(x+3,y+4,GripWidth,44);
        if(g!=null){
            PanelBox(g,bar);
            bool hot=hover==GripHit||movingBar;
            if(hot)Box(g,Rectangle.Inflate(barGrip,-2,-3),Color.AliceBlue,12);
            using(var dots=new SolidBrush(hot?blue:Color.FromArgb(133,145,166)))
                for(int i=0;i<2;i++)for(int j=0;j<3;j++)
                    g.FillEllipse(dots,x+13+i*7,y+17+j*7,4,4);
            g.DrawLine(Pens.Gainsboro,x+34,y+14,x+34,y+38);
        }
        int a=x+7+GripWidth,sel=x;
        foreach(int i in new[]{0,2,3,4,14,5,HighlightTool,13,6,7,8,9,18,10,11,12}){
            if(longEdit&&i==9)continue;
            if(i==6||i==8||i==11){if(g!=null)g.DrawLine(Pens.Gainsboro,a+5,y+14,a+5,y+38);a+=11;}
            var r=new Rectangle(a,y+7,i==12&&available>=770||(i==8||i==9)&&available>=840||i==18&&!compact?77:42,38);
            buttons[i]=r;
            bool active=i==HighlightTool&&tool==HighlightTool||i==0&&(tool==1||tool==11)||i==14&&tool==NumberTool||i==13&&tool==WaterTool||i<6&&(i==tool||i==5&&tool==6);
            if(active)sel=a;
            if(g==null){a+=r.Width+1;continue;}
            if(active||hover==i||i==12)Box(g,r,i==12?blue:Color.AliceBlue,13);
            IconDraw(g,i,r,i==12?Color.White:(i==6&&marks.Count==0||i==7&&redo.Count==0)?Color.LightGray:active||hover==i?blue:ink);
            a+=r.Width+1;
        }
        if(tool<0)return;
        if(tool==HighlightTool){HighlightPanel(g,sel+21,y,above,monitor);return;}
        if(tool==WaterTool){WaterPanel(g,sel+21,y,above,monitor);return;}
        if(tool==4||tool==NumberTool){TextPanel(g,sel+21,y,above,monitor);return;}
        if(MaskMode){MaskPanel(g,Math.Max(monitor.Left,Math.Min(sel-260,monitor.Right-720)),above?y-60:y+62);return;}
        if(ShapeTool){ShapePanel(g,x,y,above);return;}
        int pw=384;
        int left=Math.Min(sel,monitor.Right-pw),top=above?y-56:y+62;
        palette=new Rectangle(left,top,pw,46);if(g!=null)PanelBox(g,palette);
        for(int i=0;i<3;i++){
            int w=new[]{2,3,6}[i];Rectangle r=new Rectangle(left+6+i*33,top+7,30,32);buttons[15+i]=r;if(g==null)continue;
            if(w==weight)Box(g,r,Color.AliceBlue,12);

            g.FillEllipse(w==weight?Brushes.DodgerBlue:Brushes.MidnightBlue,r.X+15-w,r.Y+16-w,w*2,w*2);
        }
        if(g!=null)g.DrawLine(Pens.Gainsboro,left+110,top+10,left+110,top+36);
        for(int i=0;i<colors.Length;i++){
            int cx=left+135+i*33,cy=top+23;buttons[20+i]=new Rectangle(cx-15,cy-15,30,30);if(g==null)continue;
            using(var brush=new SolidBrush(colors[i]))g.FillEllipse(brush,cx-9,cy-9,18,18);
            if(i==7)g.DrawEllipse(Pens.Silver,cx-9,cy-9,18,18);
            if(i==hue)using(var pen=new Pen(i==7?Color.SlateGray:colors[i],2))g.DrawEllipse(pen,cx-12,cy-12,24,24);
        }
    }
}
