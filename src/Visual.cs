using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Automation;
using System.Windows.Shapes;

namespace Luma {
partial class Shell {
    static readonly Dictionary<string,string> paths=new Dictionary<string,string> {
        {"back","M20,12 H4 M11,5 L4,12 11,19"},
        {"ask","M2,12 A10,10 0 1 1 22,12 A10,10 0 1 1 2,12 M8.8,9 A3.3,3.3 0 1 1 13.8,11.8 Q12,12.7 12,14 M12,17 V17.2"},
        {"trophy","M6,3 H18 V10 A6,6 0 0 1 6,10Z M6,5 H2 V7 Q2,12 7,12 M18,5 H22 V7 Q22,12 17,12 M12,16 V21 M7,21 H17"},
        {"health","M4,12 H8 L11,6 14,18 16,12 H20 M2,12 A10,10 0 1 1 22,12 A10,10 0 1 1 2,12"},
        {"home","M3,4 Q3,3 4,3 H9 Q10,3 10,4 V10 H3Z M14,3 H20 Q21,3 21,4 V10 H14Z M3,14 H10 V21 H4 Q3,21 3,20Z M14,14 H21 V20 Q21,21 20,21 H14Z"},
        {"boot","M7,8 H17 Q18.5,8 18.5,10 V18 Q18.5,22 14.5,22 H9.5 Q5.5,22 5.5,18 V10 Q5.5,8 7,8Z M8,8 V2 H16 V8 M10.5,4.5 V5 M13.5,4.5 V5 M12,17.5 V12 M9,15 L12,12 15,15"},
        {"format","M3,14 L5.8,5 Q6.2,4 7.5,4 H16.5 Q17.8,4 18.2,5 L21,14 M5,13 H19 Q21,13 21,15 V18 Q21,20 19,20 H5 Q3,20 3,18 V15 Q3,13 5,13Z M16.5,16.5 H17 M13,16.5 H13.4"},
        {"vault","M7,10 V7 A5,5 0 1 1 17,7 V10 M6,10 H18 Q20,10 20,12 V19 Q20,21 18,21 H6 Q4,21 4,19 V12 Q4,10 6,10Z M12,14 V17"},
        {"recovery","M3,10 A9,9 0 1 1 4,16 M3,4 V10 H9 M12,7 V12 L15,14"},
        {"backup","M4,9 H20 V19 Q20,21 18,21 H6 Q4,21 4,19Z M3,4 H21 V9 H3Z M10,13 H14"},
        {"tools","M14,4 A6,6 0 0 1 21,3 L17,7 17,10 20,10 22,8 A6,6 0 0 1 14,14 L7,21 A2.8,2.8 0 0 1 3,17 L10,10 Q9,6 14,4Z"},
        {"settings","M3,6 H6 M11,6 H21 M3,18 H13 M18,18 H21 M6,6 A2.5,2.5 0 1 0 11,6 A2.5,2.5 0 1 0 6,6 M13,18 A2.5,2.5 0 1 0 18,18 A2.5,2.5 0 1 0 13,18 M3,12 H21"},
        {"refresh","M20,10 A8.3,8.3 0 0 0 4,9 M20,4 V10 H14 M4,14 A8.3,8.3 0 0 0 20,15 M4,20 V14 H10"},
        {"sun","M7,12 A5,5 0 1 0 17,12 A5,5 0 1 0 7,12 M12,1 V3 M12,21 V23 M1,12 H3 M21,12 H23 M4,4 L5.5,5.5 M18.5,18.5 L20,20 M20,4 L18.5,5.5 M5.5,18.5 L4,20"},
        {"moon","M20.5,14 A9,9 0 0 1 10,3.5 A9,9 0 1 0 20.5,14Z"},
        {"right","M9,5 L16,12 9,19"}, {"down","M5,9 L12,16 19,9"}, {"arrow","M4,12 H20 M13,5 L20,12 13,19"},
        {"close","M5,5 L19,19 M5,19 L19,5"}, {"min","M4,12 H20"}, {"max","M5,5 H19 V19 H5Z"},
        {"eject","M3,15 L12,4 21,15Z M3,20 H21"},
        {"folder","M3,7 V5 Q3,4 5,4 H10 L13,7 H19 Q21,7 21,9 V18 Q21,20 19,20 H5 Q3,20 3,18Z M4,10 H20"},
        {"file","M5,4 Q5,2 7,2 H14 L20,8 V20 Q20,22 18,22 H7 Q5,22 5,20Z M14,2 V8 H20 M9,13 H16 M9,17 H14"},
        {"check","M4,12 L10,18 20,6"},
        {"shield","M12,2 L21,5 V11 Q21,18 12,22 Q3,18 3,11 V5Z M8,11 L11,14 16,9"},
        {"info","M2,12 A10,10 0 1 1 22,12 A10,10 0 1 1 2,12 M12,11 V17 M12,7 V7.4"},
        {"warn","M10,4 Q12,1 14,4 L22,18 Q23,21 20,21 H4 Q1,21 2,18Z M12,9 V13 M12,17 V17.4"},
        {"hash","M10,3 L6,21 M18,3 L14,21 M4,9 H21 M3,15 H20"},
        {"speed","M4,19 A10,10 0 1 1 20,19Z M12,15 L17,9 M12,7 V8 M6,10 L7,11"},
        {"edit","M4,16 L16,4 Q18,2 20,4 Q22,6 20,8 L8,20 3,21Z M14,6 L18,10"},
        {"copy","M8,8 H21 V21 H8Z M4,16 H3 V3 H16 V4"},
        {"plus","M4,12 H20 M12,4 V20"},
        {"play","M6,3 L20,12 6,21Z"},
        {"link","M13,4 H20 V11 M20,4 L10,14 M10,5 H4 V20 H19 V14"}
    };
    readonly Dictionary<string,string> colors=new Dictionary<string,string> {
        {"bg","F6F8FC 12151C"},{"side","EDF2F9 171C25"},{"card","FFFFFF 202732"},{"ink","151F32 F3F6FC"},
        {"muted","5C6980 ADBBD1"},{"line","DFE6F1 303B4B"},{"blue","1768E8 78AFFF"},{"btn","176DFA 216BEB"},
        {"tint","E5F0FF 213759"},{"soft","F1F5FB 2A3241"},{"nav","FFFFFF 283548"},{"green","087C61 50D3AD"},
        {"purple","8250DD BC98FA"},{"pink","CF426E FF92B4"},{"orange","B86510 FFBA73"},{"teal","087F9C 56D7E8"},
        {"red","CC3348 FF8494"},{"danger","D33142 C52D40"},{"white","FFFFFF FFFFFF"},{"hero1","DCEBFF 1C3458"},
        {"hero2","C7E1FE 204B74"},{"hero3","C6F2FA 1F6074"},{"heroText","102D5A F1FAFF"},{"heroSub","465F82 C4DCF6"}
    };
    bool dark, motion=true;
    Color ColorOf(string key) {
        if(colors.ContainsKey(key)) key=colors[key].Split(' ')[dark?1:0];
        return (Color)ColorConverter.ConvertFromString("#"+key);
    }
    SolidColorBrush B(string key,byte alpha=255) {
        var c=ColorOf(key);c.A=alpha;var b=new SolidColorBrush(c); b.Freeze();return b;
    }
    TextBlock T(string s,double size=14,string color="ink",bool bold=false,bool wrap=false) {
        return new TextBlock{Text=s,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextWrapping=wrap?TextWrapping.Wrap:TextWrapping.NoWrap,TextTrimming=wrap?TextTrimming.None:TextTrimming.CharacterEllipsis};
    }
    new static TEl Margin<TEl>(TEl e,double l=0,double t=0,double r=0,double b=0) where TEl:FrameworkElement {
        e.Margin=new Thickness(l,t,r,b);return e;
    }
    static StackPanel Stack(params UIElement[] items) {
        var s=new StackPanel();
        foreach(var x in items) if(x!=null)s.Children.Add(x);
        return s;
    }
    static StackPanel Row(params UIElement[] items) {
        var s=Stack(items);s.Orientation=Orientation.Horizontal;s.VerticalAlignment=VerticalAlignment.Center;return s;
    }
    static Grid SplitGrid(FrameworkElement left,FrameworkElement right,double width=0,bool leftFixed=false) {
        Grid g=new Grid();
        var w=width==0?GridLength.Auto:new GridLength(width);
        var star=new GridLength(1,GridUnitType.Star);
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=leftFixed?w:star});
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=leftFixed?star:w});
        Grid.SetColumn(right,1);
        g.Children.Add(left);g.Children.Add(right);return g;
    }
    static Grid EqualGrid(int gap,params FrameworkElement[] cells) {
        Grid g=new Grid();
        for(int i=0;i<cells.Length;i++) {
            if(i>0) g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(gap)});
            g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            Grid.SetColumn(cells[i],i*2);g.Children.Add(cells[i]);
        }
        return g;
    }
    new FrameworkElement Icon(string name,string color="ink",double size=20) {
        var canvas=new Canvas{Width=24,Height=24};
        canvas.Children.Add(new Path{Data=Geometry.Parse(paths[name]),Stroke=B(color),StrokeThickness=size<18?2:1.8,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round});
        return new Viewbox{Width=size,Height=size,Child=canvas,VerticalAlignment=VerticalAlignment.Center};
    }
    Border Tile(string name,string color,int size=42) {
        return new Border{CornerRadius=new CornerRadius(size*.31),Width=size,Height=size,Background=B(color,(byte)(dark?36:23)),Child=Icon(name,color,size*.54),VerticalAlignment=VerticalAlignment.Center};
    }
    Border Box(UIElement child,int pad=20,int radius=18,string bg="card",bool line=true) {
        return new Border{Background=B(bg),CornerRadius=new CornerRadius(radius),Padding=new Thickness(pad),Child=child,BorderBrush=B("line"),BorderThickness=new Thickness(line?1:0)};
    }
    DoubleAnimation Ease(double value,int ms) {
        return new DoubleAnimation(value,TimeSpan.FromMilliseconds(ms)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
    }
    void Appear(FrameworkElement e,double y=12,int wait=0) {
        if(!motion) return;
        var tr=new TranslateTransform(); e.RenderTransform=tr;
        var anim=Ease(0,340);anim.From=y;anim.BeginTime=TimeSpan.FromMilliseconds(wait);tr.Y=y;
        tr.BeginAnimation(TranslateTransform.YProperty,anim);
        var fade=Ease(1,285);fade.From=0;fade.BeginTime=anim.BeginTime;
        e.Opacity=0;e.BeginAnimation(OpacityProperty,fade);
    }
    Button Clickable(UIElement content,Action click,string name,string bg=null,int radius=12,int pad=0) {
        var b=new Button{Content=content,Tag=new CornerRadius(radius),Padding=new Thickness(pad),RenderTransformOrigin=new Point(.5,.5)};
        AutomationProperties.SetName(b,name);
        if(bg!=null)b.Background=B(bg);
        b.Click+=(s,a)=>{a.Handled=true;try {click();}catch(Exception ex){Error(ex.Message);}};
        if(motion) {
            var tr=new ScaleTransform();b.RenderTransform=tr;
            Action<double,int> scale=(v,ms)=>{tr.BeginAnimation(ScaleTransform.ScaleXProperty,Ease(v,ms));tr.BeginAnimation(ScaleTransform.ScaleYProperty,Ease(v,ms));};
            b.MouseEnter+=(s,e)=>scale(1.012,170);b.MouseLeave+=(s,e)=>scale(1,200);
            b.PreviewMouseLeftButtonDown+=(s,e)=>scale(.965,90);b.PreviewMouseLeftButtonUp+=(s,e)=>scale(1,190);
        }
        return b;
    }
    Button Btn(string label,Action action,string icon=null,string kind="btn",int height=42) {
        string fg=kind=="btn"||kind=="danger"?"white":kind=="tint"?"blue":"ink";
        var content=Row(icon==null?null:Margin(Icon(icon,fg,17),0,0,8),T(label,14,fg,true));
        var b=Clickable(content,action,label,kind,12); b.Height=height;b.Padding=new Thickness(17,0,17,0);
        return b;
    }
    Button Tiny(string icon,string name,Action action,int size=36) {
        var b=Clickable(Icon(icon,"muted",18),action,name,null,10);
        b.Height=size;b.Width=size;b.ToolTip=name;return b;
    }
    Border Note(string text,string color="blue",string icon="info") {
        var b=Box(SplitGrid(Margin(Icon(icon,color,19),0,1,12),T(text,13,"muted",false,true),0,true),14,12,"soft",false);
        b.Background=B(color,(byte)(dark?22:13));return b;
    }
    TextBox Field(string value,string hint) {
        var f=new TextBox{Text=value,FontSize=14,Height=41,Background=B("bg"),Foreground=B("ink"),CaretBrush=B("blue"),BorderBrush=B("line"),VerticalContentAlignment=VerticalAlignment.Center,ToolTip=hint};
        AutomationProperties.SetName(f,hint);return f;
    }
    PasswordBox Password(string name) {
        var f=new PasswordBox{Height=41,FontSize=15,Background=B("bg"),Foreground=B("ink"),CaretBrush=B("blue"),BorderBrush=B("line"),ToolTip=name};
        AutomationProperties.SetName(f,name);return f;
    }
    FrameworkElement Labelled(string text,FrameworkElement control) {
        return Stack(Margin(T(text,13,"muted",true),0,0,0,7),control);
    }
    string sliding="";
    int previous;
    FrameworkElement Segment(string[] choices,int selected,Action<int> change) {
        string key=String.Join("|",choices);
        var list=new List<FrameworkElement>();
        for(int i=0;i<choices.Length;i++) {
            int n=i;bool on=selected==n;
            var b=Clickable(T(choices[n],13.5,on?"blue":"muted",true),()=>{
                if(on)return;
                previous=selected;sliding=key;
                try{change(n);}finally{sliding="";}
            },choices[n]+(on?" seçili":""),null,9);
            b.Height=35;
            list.Add(b);
        }
        var grid=EqualGrid(4,list.ToArray());
        var highlight=Box(null,0,9,"card",false);
        highlight.Effect=new DropShadowEffect{ShadowDepth=1,BlurRadius=5,Opacity=.13,Direction=270,Color=Colors.Black};
        Grid.SetColumn(highlight,selected*2);grid.Children.Insert(0,highlight);
        if(motion && sliding==key) {
            int distance=previous-selected;
            var move=new TranslateTransform();highlight.RenderTransform=move;
            highlight.Loaded+=(s,e)=>{
                var animation=Ease(0,235);animation.From=distance*(highlight.ActualWidth+4);
                move.BeginAnimation(TranslateTransform.XProperty,animation);
            };
        }
        return Box(grid,4,12,"soft",false);
    }
    FrameworkElement FileRow(string value,string prompt,Action pick,string icon="file") {
        var text=T(String.IsNullOrEmpty(value)?prompt:value,14,String.IsNullOrEmpty(value)?"muted":"ink");
        text.ToolTip=value;
        var b=Clickable(SplitGrid(Margin(Icon(icon,"blue",18),0,0,10),text,0,true),pick,prompt,"bg",11,12);
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch; b.Height=47;
        return SplitGrid(b,Margin(Btn("Seç",pick,null,"tint",46),10));
    }
    FrameworkElement LoadArt(string path,int size) {
        var v=(FrameworkElement)XamlReader.Parse(Storage.Resource(path));v.Width=size;return v;
    }
}
}
