using System;
using System.Drawing;
using System.Windows.Forms;

partial class Editor {
    int textSize=18;
    Color textColor=Color.FromArgb(255,76,99);
    static readonly Color[] swatches={Color.FromArgb(255,76,99),Color.FromArgb(255,183,49),
        Color.FromArgb(36,216,126),Color.FromArgb(0,151,255),Color.White,Color.FromArgb(153,153,153),Color.Black};
    bool showColors,sizingText;
    const int minSize=8,maxSize=96;
    void TextPanel(Graphics g,int center,int y,bool above,Rectangle monitor){
        int x=Math.Max(monitor.Left,Math.Min(center-160,monitor.Right-320));
        int top=above?y-64:y+62;
        var panel=new Rectangle(x,top,320,54);
        var tray=new Rectangle(x,top+(above?-62:64),310,52);
        palette=showColors?Rectangle.Union(panel,tray):panel;
        var picker=new Rectangle(x+18,top+11,52,32);
        var track=new Rectangle(x+140,top+24,128,6);
        buttons[40]=picker;
        buttons[41]=Rectangle.Inflate(track,10,14);
        if(g!=null){
            PanelBox(g,panel);
            Box(g,picker,showColors||hover==40?Color.FromArgb(233,235,238):Color.WhiteSmoke,10);
            Label(g,"A",new Rectangle(x+21,top+10,27,27),ink,20);
            Box(g,new Rectangle(x+25,top+36,20,3),PanelColor,2);
            using(var p=new Pen(ink,1.5f))g.DrawLines(p,new[]{new Point(x+51,top+24),new Point(x+55,top+28),new Point(x+59,top+24)});
            g.DrawLine(Pens.Gainsboro,x+84,top+16,x+84,top+38);
            Label(g,"大小",new Rectangle(x+91,top,42,54),ink,15);
            Box(g,track,Color.FromArgb(229,231,235),6);
            int pos=track.X+(int)Math.Round((PanelSize-minSize)*track.Width/(double)(maxSize-minSize));
            g.FillEllipse(Brushes.Gainsboro,pos-10,top+18,21,21);
            g.FillEllipse(Brushes.White,pos-10,top+17,20,20);
            g.DrawEllipse(Pens.Gainsboro,pos-10,top+17,20,20);
            Label(g,PanelSize.ToString(),new Rectangle(x+279,top,34,54),ink,15);
            if(showColors)PanelBox(g,tray);
        }
        if(!showColors)return;
        for(int i=0;i<swatches.Length;i++){
            var r=new Rectangle(x+14+40*i,tray.Y+10,32,32);
            buttons[50+i]=r;
            if(g==null)continue;
            if(swatches[i]==PanelColor||hover==50+i)Box(g,r,Color.FromArgb(230,233,238),9);
            var tile=Rectangle.Inflate(r,-6,-6);
            Box(g,tile,swatches[i],4);
            if(swatches[i]==Color.White)g.DrawRectangle(Pens.Silver,tile);
        }
    }
    void Slide(int x){
        var track=Rectangle.Inflate(buttons[41],-10,-14);
        int n=minSize+(int)Math.Round((maxSize-minSize)*(x-track.X)/(double)track.Width);
        n=Math.Max(minSize,Math.Min(maxSize,n));
        if(n!=PanelSize){PanelSize=n;ApplyTextStyle();}
    }
    void ApplyTextStyle(){
        if(tool==NumberTool){
            if(selected!=null&&selected.tool==NumberTool){
                selected.fontSize=numberSize;selected.color=numberColor;
                PositionNumber(selected.a);redo.Clear();
            }
        }else if(input!=null){
            if(input.Font.Size!=textSize){
                var old=input.Font;
                input.Font=Mark.TextFont(textSize);
                old.Dispose();
            }
            input.ForeColor=textColor;
            input.BackColor=textColor==Color.White?Color.DimGray:Color.White;
        }else if(selected!=null){
            selected.fontSize=textSize;
            selected.color=textColor;
            PositionText(selected.a,TextBounds(selected).Size);
            redo.Clear();
        }
        Invalidate();
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        base.OnMouseCaptureChanged(e);
        if(!Capture){EndWidth();FinishShape();adjustMask=maskSlide=false;sizingText=false;slidingCorner=false;}
    }
}
