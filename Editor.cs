using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Editor:Form {
    Bitmap source;
    Rectangle area,prior,screen;
    List<Mark> marks=new List<Mark>();
    Stack<Mark> redo=new Stack<Mark>();
    Mark draft;
    Point anchor;
    bool moving,scrollFirst,dragging,pendingSelection;
    // Only a new crop has no established toolbar position.
    bool DrawingCrop {get{return dragging&&!moving&&resize<0&&draft==null;}}
    int resize=-1,tool=-1,weight=3,hue=0,edit=-1;
    TextBox input;
    Mark writing;
    public Editor(Bitmap b,Rectangle bounds,bool scroll,bool ocr=false){
        ocrFirst=ocr;ImportDrop();
        source=b;screen=bounds;scrollFirst=scroll;
        Text="QuickShot  ·  区域截图";FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;Bounds=bounds;
        KeyPreview=true;TopMost=true;DoubleBuffered=true;ShowInTaskbar=false;
        Cursor=Cursors.Cross;
        KeyDown+=(s,e)=>{if(e.KeyCode==Keys.ShiftKey&&targets!=null&&area.IsEmpty){manual=true;Invalidate();}};
        KeyUp+=(s,e)=>{if(e.KeyCode==Keys.ShiftKey&&manual){manual=false;Invalidate();}};
        Shown+=(s,e)=>{Bounds=screen;pointer=PointToClient(Cursor.Position);Activate();Focus();};
        FormClosed+=(s,e)=>{source.Dispose();tip.Dispose();QuickShot.busy=false;};
        Disposed+=(s,e)=>maskCache.Clear();
    }
    protected override void OnPaint(PaintEventArgs e){
        Graphics g=e.Graphics;
        if(longEdit){g.Clear(Color.FromArgb(55,61,73));if(imported)DrawImport(g);else g.DrawImageUnscaled(source,area.Location);}
        else{
            var part=Rectangle.Intersect(e.ClipRectangle,new Rectangle(Point.Empty,source.Size));
            if(part.Width>0&&part.Height>0)g.DrawImage(source,part,part,GraphicsUnit.Pixel);
        }
        if(picking){PaintPicker(g);return;}
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        var state=g.Save();
        Rectangle candidate=Candidate;
        if(!candidate.IsEmpty)g.SetClip(candidate,CombineMode.Exclude);
        else if(area.Width>0&&area.Height>0)using(var path=Mark.Round(area,Radius*2))g.SetClip(path,CombineMode.Exclude);
        using(var shade=new SolidBrush(Color.FromArgb(145,14,23,40)))g.FillRectangle(shade,ClientRectangle);
        g.Restore(state);

        if(!candidate.IsEmpty){PreviewTarget(g,candidate);PaintLens(g);return;}
        if(area.Width<1||area.Height<1){

            if(ShowLens){PaintLens(g);return;}
            Point pt=PointToClient(Cursor.Position);
            Badge(g,ocrFirst?"提取文字   ·   拖动框选文字区域":scrollFirst?"滚动截图   ·   框选可滚动内容，避开固定栏":"拖动框选  ·  Ctrl+O 导入  ·  C 取色  ·  Esc 退出",pt.X+17,pt.Y+19);
            return;
        }
        if(shadow)FrameStyle.Shadow(g,area,Radius);
        state=g.Save();using(var path=Mark.Round(area,Radius*2))g.SetClip(path,CombineMode.Intersect);
        if(e.ClipRectangle.IntersectsWith(area)){PaintMarks(g,true);DrawSelection(g);}
        g.Restore(state);DrawMaskBox(g);
        using(var p=new Pen(blue,2))using(var path=Mark.Round(area,Radius*2))g.DrawPath(p,path);
        if(!longEdit)foreach(Point q in Handles())DrawGrip(g,q,false);
        if(DrawingCrop)Badge(g,area.Width+" × "+area.Height,area.X,area.Y<34?area.Y+6:area.Y-33);
        else {Toolbar(g);FramePanel(g);if(imported)ImportHint(g);}
        PaintLens(g);
    }
    void PaintMarks(Graphics g,bool preview=false){
        int start=MaskStart;
        for(int i=0;i<marks.Count;i++){
            var m=marks[i];
            if(m.tool==PrivacyTool||m.IsHighlight||m.tool==HighlightShade||m.deleted||m.shapeTarget!=null||m==writing||m.tool==WaterTool||m.tool==ClearMasks)continue;
            if(m.IsMask){
                if(i<start||(preview&&m.tool==5&&!g.IsVisible(m.Bounds))||Removed(m))continue;
                m.DrawMask(g,source,longEdit?area.Location:Point.Empty,preview&&m!=activeMask?maskCache:null);
            }else m.Draw(g,source);
        }
        if(draft!=null&&!draft.IsHighlight){if(longEdit&&draft.IsMask)draft.DrawMask(g,source,area.Location);else draft.Draw(g,source);}
        PaintHighlights(g);
        var stamp=Watermark;
        if(waterInput!=null)Stamp(g,area,(waterPreview??waterInput.Text).Trim(),waterColor);
        else if(stamp!=null)Stamp(g,area,stamp.text,stamp.color);
        PaintPrivacy(g,start);
    }
    Point[] Handles(){return Handles(area);}
    Point[] Handles(Rectangle a){
        int x=a.Left+a.Width/2,y=a.Top+a.Height/2;
        return new[]{a.Location,new Point(x,a.Top),new Point(a.Right,a.Top),new Point(a.Left,y),new Point(a.Right,y),new Point(a.Left,a.Bottom),new Point(x,a.Bottom),new Point(a.Right,a.Bottom)};
    }
    int HandleAt(Point p){
        if(longEdit||area.IsEmpty)return -1;
        int i=0;foreach(var q in Handles()){if(NearGrip(q,p))return i;i++;}return -1;
    }
    void Commit(Mark m){marks.Add(m);RenumberAfter(m);redo.Clear();Invalidate();}
    void Type(Point at,int index){
        selected=null;
        edit=index;
        writing=index<0?new Mark{tool=4,color=textColor,fontSize=textSize,width=1,a=at}:marks[index];
        textSize=writing.fontSize;textColor=writing.color;
        input=new TextBox{Location=writing.a,Font=writing.Font(),ForeColor=writing.color,BackColor=writing.color==Color.White?Color.DimGray:Color.White,Text=writing.text,BorderStyle=BorderStyle.FixedSingle,Width=Math.Max(110,Math.Min(440,area.Right-at.X))};
        input.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left)inputDown=PointToClient(input.PointToScreen(e.Location));};
        input.MouseMove+=InputMove;
        input.MouseUp+=(s,e)=>inputDown=null;
        Controls.Add(input);input.Focus();input.SelectAll();Invalidate();
    }
    void EndText(bool cancel){
        if(input==null)return;
        string t=input.Text;var m=writing;
        var font=input.Font;input.Dispose();font.Dispose();input=null;writing=null;
        inputDown=null;
        if(cancel)SelectTextMark(edit>=0?m:null);
        else if(string.IsNullOrWhiteSpace(t)){
            if(edit>=0){marks.RemoveAt(edit);redo.Clear();}
        }else{
            m.text=t;m.fontSize=textSize;m.color=textColor;
            if(edit<0)Commit(m);else redo.Clear();
            SelectTextMark(m);
            PositionText(m.a,TextBounds(m).Size);
        }
        Focus();Invalidate();
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(picking){
            if(e.Button==MouseButtons.Right)Close();
            else if(e.Button==MouseButtons.Left)Pick(e.Location,ModifierKeys==Keys.Shift);
            return;
        }
        if(e.Button==MouseButtons.Right&&waterInput!=null){Capture=false;CloseWater(true);return;}
        if(e.Button==MouseButtons.Right){showColors=false;Capture=false;if(input!=null)EndText(true);else if(tool!=-1){selected=null;tool=-1;Invalidate();}else Close();return;}
        tip.Hide(this);
        if(e.Button!=MouseButtons.Left)return;
        pointer=e.Location;
        pressedTarget=Rectangle.Empty;
        if(targets!=null&&area.IsEmpty){
            TrackTarget(e.Location);
            if((ModifierKeys&Keys.Shift)==0)pressedTarget=Candidate;
            revision++;probeTimer.Stop();
        }
        // Recalculate hit regions even if no paint occurred after the last action.
        Toolbar(null);
        if(barGrip.Contains(e.Location)){BeginBarMove(e);return;}
        if(FrameClick(e.Location))return;
        int id=Hit(e.Location);
        if(id==-2){Capture=false;return;}
        if(waterInput!=null){
            Capture=false;
            if(id>=60){
                if(id==60)waterPalette=!waterPalette;
                else{waterColor=swatches[id-61];waterPalette=false;}
                waterInput.Focus();Invalidate();return;
            }
            CloseWater(false);
            if(id<0||id==13)return;
        }
        if(id>=90&&id<=92){HighlightClick(id,e.X);return;}
        if(id>=70){ShapeStyleClick(id,e.X);return;}
        if(id==34){Capture=true;maskSlide=true;SlideMask(e.X);return;}
        if(id==41){sizingText=true;Capture=true;Slide(e.X);return;}
        if(id==40||id>=50){
            Capture=false;
            if(id==40)showColors=!showColors;
            else{PanelColor=swatches[id-50];showColors=false;ApplyTextStyle();}
            if(input!=null)input.Focus();
            Invalidate();return;
        }
        showColors=false;
        bool wasTyping=input!=null;
        EndText(false);
        if(id>=0){Capture=false;Action(id);return;}
        if(longEdit&&!area.Contains(e.Location)){Capture=false;return;}
        if(MaskMode&&BeginMask(e.Location))return;
        if(tool==NumberTool&&area.Contains(e.Location)&&HandleAt(e.Location)<0){BeginNumber(e.Location);return;}
        int index=TextAt(e.Location);
        if(index>=0){
            if(e.Clicks>=2){Capture=false;Type(marks[index].a,index);}
            else BeginTextMove(index,e.Location);
            return;
        }
        if(wasTyping&&area.Contains(e.Location)){Capture=false;return;}
        if(BeginShape(e.Location))return;
        selected=null;
        if(e.Clicks==2&&area.Contains(e.Location)&&tool!=4&&!MaskMode){Action(12);return;}
        anchor=e.Location;prior=area;resize=HandleAt(anchor);moving=false;
        if(resize<0&&area.Contains(anchor)){
            if(tool==4){Capture=false;Type(anchor,-1);return;}
            if(tool==-1&&longEdit){Capture=false;Invalidate();return;}
            if(tool==-1){moving=true;edit=-1;}
            else{
                draft=new Mark{solid=tool==HighlightTool?highlightCircle:ShapeTool&&Filled,a=anchor,b=anchor,tool=tool,width=tool==HighlightTool?1:MaskMode?strength:weight,blur=soft,color=colors[hue]};
                draft.points.Add(anchor);
            }
        }else if(resize<0&&!area.IsEmpty){
            pendingSelection=true;
            Capture=true;
            return;
        }
        dragging=true;
        Capture=true;Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(movingBar){MoveBar(e.Location);return;}
        if(picking){MoveSample(e.Location);return;}
        FollowPointer(e.Location);
        if(shadeSliding){SlideShade(e.X);return;}
        if(styleSliding){SlideWidth(e.X);return;}
        if(beforeShape!=null){AdjustShape(e.Location);return;}
        if(adjustMask){AdjustMask(e.Location);return;}
        if(maskSlide){SlideMask(e.X);return;}
        if(slidingCorner){ChangeRadius(e.X);return;}
        if(sizingText){Slide(e.X);return;}
        if(pendingSelection&&e.Button==MouseButtons.Left){
            if(Math.Abs(e.X-anchor.X)<4||Math.Abs(e.Y-anchor.Y)<4)return;
            pendingSelection=false;
            dragging=true;tool=-1;marks.Clear();redo.Clear();maskCache.Clear();
        }
        if(!dragging||e.Button!=MouseButtons.Left){
            int hit=Hit(e.Location);
            var next=PointerAt(e.Location,hit);
            if(Cursor!=next)Cursor=next;
            if(hit!=hover){
                InvalidateButton(hover);
                hover=hit;
                tip.SetToolTip(this,hit==GripHit?"拖动工具栏 · 双击恢复自动位置":hit>=0&&hit<names.Length?names[hit]:"");
                InvalidateButton(hit);
            }
            if(area.IsEmpty){
                TrackTarget(e.Location);
                if(!ShowLens&&Candidate.IsEmpty)Invalidate();
            }
            return;
        }
        if(!pressedTarget.IsEmpty&&(Math.Abs(e.X-anchor.X)>3||Math.Abs(e.Y-anchor.Y)>3))pressedTarget=Rectangle.Empty;
        Point p=new Point(Math.Min(Width,Math.Max(0,e.X)),Math.Min(Height,Math.Max(0,e.Y)));
        if(draft!=null){
            if(draft.IsMask)p=InArea(p);
            if(draft.IsShape)p=ShapePoint(p);
            draft.b=p;
            if(tool==6){
                Point last=draft.points[draft.points.Count-1];int n=Math.Max(Math.Abs(p.X-last.X),Math.Abs(p.Y-last.Y))/weight;
                for(int j=1;j<n;j++)draft.points.Add(new Point(last.X+(p.X-last.X)*j/n,last.Y+(p.Y-last.Y)*j/n));
            }
            draft.points.Add(p);
        }else if(moving){
            Point q=new Point(Math.Max(0,Math.Min(Width-prior.Width,prior.X+p.X-anchor.X)),Math.Max(0,Math.Min(Height-prior.Height,prior.Y+p.Y-anchor.Y)));
            if(tool==NumberTool)PositionNumber(q);else if(edit>=0)PositionText(q,prior.Size);else area.Location=q;
        }else{
            int x=anchor.X,y=anchor.Y,u=p.X,v=p.Y;
            if(resize>=0){
                x=resize==0||resize==3||resize==5?p.X:prior.Left;
                y=resize<=2?p.Y:prior.Top;
                u=resize==2||resize==4||resize==7?p.X:prior.Right;
                v=resize>=5?p.Y:prior.Bottom;
            }
            area=Rectangle.FromLTRB(Math.Min(x,u),Math.Min(y,v),Math.Max(x,u),Math.Max(y,v));
        }
        Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        if(movingBar&&e.Button==MouseButtons.Left){
            MoveBar(e.Location);EndBarMove();Capture=false;
            hover=Hit(e.Location);Cursor=PointerAt(e.Location,hover);
            if(hover!=GripHit)tip.SetToolTip(this,"");
            Invalidate();return;
        }
        if(shadeSliding){
            SlideShade(e.X);shadeSliding=false;Capture=false;
            if(Shade!=liveShade)Commit(new Mark{tool=HighlightShade,width=liveShade});
            return;
        }
        if(styleSliding){SlideWidth(e.X);EndWidth();Capture=false;return;}
        if(beforeShape!=null){AdjustShape(e.Location);FinishShape();Capture=false;return;}
        if(adjustMask||maskSlide){
            if(adjustMask)AdjustMask(e.Location);else SlideMask(e.X);
            adjustMask=maskSlide=false;Capture=false;return;
        }
        if(slidingCorner){ChangeRadius(e.X);slidingCorner=false;Capture=false;return;}
        if(sizingText){
            Slide(e.X);sizingText=false;Capture=false;
            if(input!=null)input.Focus();
            return;
        }
        if(e.Button!=MouseButtons.Left)return;
        pendingSelection=false;
        if(!dragging)return;
        dragging=false;Capture=false;moving=false;resize=-1;
        if(draft!=null){
            if(tool==HighlightTool||tool==5||tool==0||tool==1?draft.Bounds.Width>0&&draft.Bounds.Height>0:draft.a!=draft.b||tool==6||tool==3){
                Commit(draft);
                if(draft.IsMask)activeMask=draft;
                if(draft.IsShape)selected=draft;
            }
            draft=null;
        }
        if(!pressedTarget.IsEmpty&&Math.Abs(e.X-anchor.X)<=3&&Math.Abs(e.Y-anchor.Y)<=3)
            area=pressedTarget;
        pressedTarget=Rectangle.Empty;
        if(area.Width<3||area.Height<3)area=Rectangle.Empty;
        Invalidate();
        if(ocrFirst&&!area.IsEmpty){ocrFirst=false;ExtractText();return;}
        if(scrollFirst&&!area.IsEmpty){scrollFirst=false;Action(9);}
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(picking)return PickerKey(key);
        if(PrecisionKey(key))return true;
        if((key==Keys.Tab||key==(Keys.Shift|Keys.Tab))&&CycleTarget(key!=Keys.Tab))return true;
        if(area.IsEmpty&&!Capture&&!dragging){
            if(key==(Keys.Control|Keys.O)||key==(Keys.Control|Keys.V)){
                ImportFromEditor(null,key==(Keys.Control|Keys.V));return true;
            }
            if(key==Keys.C||key==Keys.R){
                Pick(PointToClient(Cursor.Position),key==Keys.R);return true;
            }
        }
        if(waterInput!=null){
            if(key==Keys.Escape&&waterPalette){waterPalette=false;Invalidate();return true;}
            if(key==Keys.Enter||key==Keys.Escape){CloseWater(key==Keys.Escape);return true;}
            if(key==(Keys.Control|Keys.S)){CloseWater(false);Action(10);return true;}
            return base.ProcessCmdKey(ref msg,key);
        }
        if(showColors&&key==Keys.Escape){showColors=false;Invalidate();return true;}
        if(input!=null){
            if(key==Keys.Enter||key==Keys.Escape){EndText(key==Keys.Escape);return true;}
            return base.ProcessCmdKey(ref msg,key);
        }
        if((key==Keys.Delete||key==Keys.Back)&&!Capture&&!dragging){
            if(MaskMode&&activeMask!=null){
                Commit(new Mark{tool=ClearMasks,removed=activeMask});activeMask=null;return true;
            }
            if(selected!=null&&!selected.deleted&&(selected.IsShape||selected.tool==4||selected.tool==NumberTool)){
                var change=selected.Snapshot();
                selected.deleted=true;selected=null;Commit(change);return true;
            }
        }
        if(key==Keys.Escape){Close();return true;}
        if(longEdit&&(key==Keys.PageUp||key==Keys.PageDown)){Pan((key==Keys.PageUp?1:-1)*Math.Max(100,Height-300));return true;}
        if(key==(Keys.Control|Keys.A)&&!longEdit){area=ClientRectangle;Invalidate();return true;}
        if(!area.IsEmpty&&!Capture){
            if(key==Keys.Enter||key==(Keys.Control|Keys.C)){Action(12);return true;}
            if(key==(Keys.Control|Keys.S)){Action(10);return true;}
            if(key==(Keys.Control|Keys.Z)){Action(6);return true;}
            if(key==(Keys.Control|Keys.Y)){Action(7);return true;}
            if(key==Keys.Space){selected=null;tool=-1;Invalidate();return true;}
        }
        return base.ProcessCmdKey(ref msg,key);
    }
    public Bitmap Result(){return Compose(true);}
    Bitmap Compose(bool frame){
        Bitmap result=source.Clone(longEdit?new Rectangle(Point.Empty,source.Size):area,imported?System.Drawing.Imaging.PixelFormat.Format32bppArgb:System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        using(Graphics g=Graphics.FromImage(result)){
            g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;g.TranslateTransform(-area.X,-area.Y);PaintMarks(g);
        }
        if(frame&&(Radius>0||shadow))using(result)return FrameStyle.Render(result,Radius,shadow);
        return result;
    }
    bool startingLong;
    void Action(int i){
        if(i==HighlightTool){selected=activeMask=null;tool=tool==HighlightTool?-1:HighlightTool;Invalidate();return;}
        if(i==18){ExtractText();return;}
        if(i==36){ScanPrivacy();return;}
        if(i>=30&&i<=35){MaskAction(i);return;}
        if(i<=7||i==13||i==14)activeMask=null;
        if(i==14){selected=null;tool=tool==NumberTool?-1:NumberTool;Invalidate();return;}
        if(i==13){OpenWater();return;}
        if(i<=7)selected=null;
        if(i==0&&(tool==1||tool==11))tool=0;
        else if(i<6)tool=tool==i||(i==5&&tool==6)?-1:i;
        else if(i==6&&marks.Count>0){
            var m=marks[marks.Count-1];
            m.SwapShape();redo.Push(m);marks.RemoveAt(marks.Count-1);RenumberAfter(m);
        }
        else if(i==7&&redo.Count>0){
            var m=redo.Pop();m.SwapShape();marks.Add(m);RenumberAfter(m);
        }
        else if(i==11){Close();return;}
        else if(i==8){var pos=PointToScreen(area.Location);if(shadow)pos.Offset(-FrameStyle.Padding,-FrameStyle.Padding);var p=new Pin(Result(),pos);Close();p.Show();return;}
        else if(i==9){
            if(longEdit||startingLong)return;
            startingLong=true;
            try{
                if(area.Width<90||area.Height<100){tip.Show("滚动区域至少需要 90 × 100 像素。",this,area.Location,1800);return;}
                if(marks.Exists(m=>m.tool!=WaterTool&&m.tool!=HighlightShade&&!m.deleted)&&MessageBox.Show(this,"滚动截图将重新采集原始画面，当前标注不会保留。继续吗？","QuickShot",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
                var r=RectangleToScreen(area);
                var sc=new LongShot(r,Watermark,Radius,shadow);
                if(!sc.CanShow){sc.Dispose();tip.Show("请缩小选区，为长图工具栏留出空间。",this,area.Location,1800);return;}
                sc.Seed(source,wheelStart);
                Close();QuickShot.busy=true;sc.Show();return;
            }finally{startingLong=false;}
        }
        else if(i==10||i==12){
            using(var b=Result()){Hide();if(QuickShot.Export(b,i==10))Close();else{Show();Activate();}}return;
        }

        else if(i>=15&&i<=27&&ShapeSelected){
            var change=selected.Snapshot();
            if(i>=20){hue=i-20;selected.color=colors[hue];}
            else{weight=new[]{2,3,6}[i-15];selected.width=weight;}
            if(change.IsChanged())Commit(change);
        }
        else if(i>=20)hue=i-20;
        else if(i>=15)weight=new[]{2,3,6}[i-15];
        Invalidate();
    }
}
