using System;
using System.Collections.Generic;
using System.Windows.Forms;
using W=System.Windows;
using C=System.Windows.Controls;
using I=System.Windows.Input;
using B=System.Windows.Media.Brushes;

struct Shortcut {
    public readonly uint Mods,Key;
    public Shortcut(uint mods,uint key){Mods=mods;Key=key;}
    public static bool MainKey(uint key){
        return key>=8&&key<255&&key!=16&&key!=17&&key!=18&&key!=91&&key!=92&&
            (key<160||key>165)&&key!=229&&key!=231;
    }
    public static bool Parse(string value,out Shortcut result){
        result=new Shortcut();
        if(string.IsNullOrWhiteSpace(value))return false;
        uint mods=0;
        var parts=value.Split('+');
        for(int i=0;i<parts.Length-1;i++){
            switch(parts[i].Trim().ToLowerInvariant()){
                case "ctrl":case "control":mods|=2;break;
                case "shift":mods|=4;break;
                case "alt":mods|=1;break;
                case "win":mods|=8;break;
                default:return false;
            }
        }
        string name=parts[parts.Length-1].Trim();
        Keys k;
        if(name.Length==1&&name[0]>='0'&&name[0]<='9')k=(Keys)name[0];
        else if(!Enum.TryParse<Keys>(name,true,out k)){
            try{k=(Keys)new KeysConverter().ConvertFromString(name);}
            catch{return false;}
        }
        if(!MainKey((uint)k))return false;
        result=new Shortcut(mods,(uint)k);return true;
    }
    public static string Prefix(uint mods){
        return ((mods&2)!=0?"Ctrl+":"")+((mods&1)!=0?"Alt+":"")+
            ((mods&4)!=0?"Shift+":"")+((mods&8)!=0?"Win+":"");
    }
    public override string ToString(){
        string name=((Keys)Key).ToString();
        if(Key>=48&&Key<=57)name=((char)Key).ToString();
        if(Key==44)name="PrintScreen";
        if(Key==13)name="Enter";
        return Prefix(Mods)+name;
    }
    public static string Validate(string[] values,string[] actions){
        var taken=new Dictionary<uint,int>();
        for(int i=0;i<values.Length;i++){
            Shortcut key;
            if(!Parse(values[i],out key))return actions[i]+" 的快捷键无效，请重新录制。";
            uint id=key.Mods*256+key.Key;
            int other;
            if(taken.TryGetValue(id,out other))return actions[other]+" 和 "+actions[i]+" 使用了相同的快捷键 "+key+"，请修改其中一个。";
            taken.Add(id,i);
        }
        return "";
    }
}

partial class QuickShot {
    bool recording;
    void ReleaseKeys(){
        for(int i=0;i<keys.Length;i++)UnregisterHotKey(Handle,100+i);
    }
    string RegisterKeys(bool singlesOnly){
        string error="";
        for(int i=0;i<keys.Length;i++){
            Shortcut key;
            if(!Shortcut.Parse(keys[i],out key)){
                if(!singlesOnly)error+=actions[i]+" 快捷键无效。\n";
                continue;
            }
            if(key.Mods==0?busy:singlesOnly)continue;
            if(!RegisterHotKey(Handle,100+i,key.Mods|0x4000,key.Key))
                error+=actions[i]+" "+keys[i]+" 无法注册，可能已被占用。\n";
        }
        return error;
    }
    void ResumeKeys(bool singlesOnly=false){
        string error=RegisterKeys(singlesOnly);
        if(error!=""&&tray.Visible)tray.ShowBalloonTip(4000,"快捷键不可用",error,ToolTipIcon.Warning);
    }
    sealed class Recorder {
        readonly QuickShot owner;
        readonly C.Button[] fields;
        readonly C.TextBlock hint;
        readonly string[] draft;
        int current=-1;
        const string help="点击右侧按钮，再按单键（如 F8）或组合键（如 Ctrl+Shift+A）。Esc 取消录制，保存后生效。";
        public Recorder(QuickShot app,W.Window window,C.StackPanel panel){
            owner=app;draft=(string[])app.keys.Clone();
            fields=new C.Button[draft.Length];
            var header=new C.DockPanel{Margin=new W.Thickness(0,14,0,2)};
            var reset=new C.Button{Content="恢复默认快捷键",Padding=new W.Thickness(8,3,8,3),FontSize=12,Foreground=B.RoyalBlue,Background=B.AliceBlue,BorderThickness=new W.Thickness(0)};
            C.DockPanel.SetDock(reset,C.Dock.Right);header.Children.Add(reset);
            header.Children.Add(new C.TextBlock{Text="全局快捷键",VerticalAlignment=W.VerticalAlignment.Center,FontWeight=W.FontWeights.Bold});
            panel.Children.Add(header);
            hint=new C.TextBlock{TextWrapping=W.TextWrapping.Wrap,FontSize=12,Margin=new W.Thickness(0,3,0,3)};
            for(int i=0;i<fields.Length;i++){
                int index=i;
                var field=new C.Button{MinHeight=30,Cursor=I.Cursors.Hand,ToolTip="点击录制快捷键"};
                I.InputMethod.SetIsInputMethodEnabled(field,false);
                field.Click+=(s,e)=>Begin(index);
                field.LostKeyboardFocus+=(s,e)=>{if(current==index)Stop();};
                fields[i]=field;Row(panel,app.actions[i],field);
            }
            panel.Children.Add(hint);
            reset.Click+=(s,e)=>{Stop();Array.Copy(defaultKeys,draft,draft.Length);Refresh();};
            window.PreviewKeyDown+=(s,e)=>{
                if(current<0)return;
                e.Handled=true;
                if(!e.IsRepeat)Record(KeyCode(e),(uint)I.Keyboard.Modifiers);
            };
            // PrintScreen can arrive as a key-up only.
            window.PreviewKeyUp+=(s,e)=>{
                if(current<0)return;
                e.Handled=true;
                if(KeyCode(e)==44)Record(44,(uint)I.Keyboard.Modifiers);
                else Prompt((uint)I.Keyboard.Modifiers);
            };
            window.Deactivated+=(s,e)=>Stop();
            window.Closed+=(s,e)=>Stop();
            Refresh();
        }
        static uint KeyCode(I.KeyEventArgs e){
            var key=e.Key==I.Key.System?e.SystemKey:e.Key;
            return (uint)I.KeyInterop.VirtualKeyFromKey(key);
        }
        void Refresh(){
            bool single=false;
            for(int i=0;i<draft.Length;i++){
                Shortcut key;
                if(Shortcut.Parse(draft[i],out key)&&key.Mods==0)single=true;
                fields[i].Content=draft[i];
                fields[i].Background=B.White;fields[i].Foreground=B.MidnightBlue;fields[i].BorderBrush=B.LightSteelBlue;
            }
            string error=Shortcut.Validate(draft,owner.actions);
            hint.Foreground=error!=""?B.Firebrick:single?B.DarkGoldenrod:B.SlateGray;
            hint.Text=error!=""?error:single?"全局单键会占用其他软件的同名按键，建议选择不常用的功能键。保存后生效。":help;
        }
        void Prompt(uint mods){fields[current].Content=Shortcut.Prefix(mods)+"请按键…";}
        public void Begin(int index){
            if(current==index){Stop();return;}
            fields[index].Focus();
            owner.recording=true;owner.ReleaseKeys();
            current=index;
            fields[index].Background=B.AliceBlue;fields[index].Foreground=B.RoyalBlue;fields[index].BorderBrush=B.RoyalBlue;
            hint.Text="正在录制「"+owner.actions[index]+"」，按 Esc 取消。";hint.Foreground=B.RoyalBlue;
            Prompt(0);
        }
        public void Record(uint code,uint mods){
            if(current<0)return;
            if(code==27&&mods==0){Stop();return;}
            if(!Shortcut.MainKey(code)){Prompt(mods);return;}
            draft[current]=new Shortcut(mods,code).ToString();
            Stop();
        }
        void Stop(){
            if(current<0)return;
            current=-1;owner.recording=false;
            Refresh();owner.ResumeKeys();
        }
        public string[] Values(){
            Stop();return (string[])draft.Clone();
        }
        public void Test(W.Window window){
            fields[0].RaiseEvent(new W.RoutedEventArgs(C.Button.ClickEvent));
            if(!owner.recording)throw new Exception("start recording");
            var press=new I.KeyEventArgs(I.Keyboard.PrimaryDevice,W.PresentationSource.FromVisual(window),0,I.Key.F8);
            press.RoutedEvent=I.Keyboard.PreviewKeyDownEvent;
            fields[0].RaiseEvent(press);
            if(!press.Handled||current>=0||draft[0]!="F8")throw new Exception("single key capture");
            Begin(1);Record(17,2);Record(16,6);Record(65,6);
            if(draft[1]!="Ctrl+Shift+A")throw new Exception("combination capture");
            Begin(0);Record(27,0);
            if(draft[0]!="F8"||owner.keys[0]!="F23"||owner.recording)throw new Exception("cancel capture");
            if(!UnregisterHotKey(owner.Handle,100))throw new Exception("restore hotkey");
        }
    }
}
