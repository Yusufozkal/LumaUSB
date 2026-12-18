using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;
using System.Windows.Automation;

namespace Luma {
static class Preferences {
    const string key=@"Software\Luma USB";
    internal static int Read(string name,int fallback) {
        try {
            using(var k=Registry.CurrentUser.OpenSubKey(key)){
                var raw=k==null?null:k.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
                return raw is int?(int)raw:fallback;
            }
        }catch{return fallback;}
    }
    internal static bool Set(string name,int value) {
        try {
            using(var k=Registry.CurrentUser.CreateSubKey(key))k.SetValue(name,value,RegistryValueKind.DWord);
            return true;
        }catch{return false;}
    }
}
partial class Shell {
    FrameworkElement Switch(string title,string description,bool enabled,Action<bool> set) {
        var ball=Box(null,0,10,"white",false);ball.Width=18;ball.Height=18;ball.HorizontalAlignment=HorizontalAlignment.Left;
        var move=new TranslateTransform(enabled?18:0,0);ball.RenderTransform=move;
        var track=Box(ball,3,15,enabled?"btn":"muted",false);track.Width=42;track.Height=24;
        if(!enabled)track.Opacity=.6;
        var left=Stack(T(title,14,"ink",true,true),description==""?null:Margin(T(description,12.5,"muted",false,true),0,3));
        Button b=null;
        b=Clickable(SplitGrid(Margin(left,0,0,14),track),()=>{
            enabled=!enabled;set(enabled);
            move.BeginAnimation(TranslateTransform.XProperty,Ease(enabled?18:0,motion?225:0));
            track.Background=B(enabled?"btn":"muted");track.Opacity=enabled?1:.6;
            AutomationProperties.SetHelpText(b,enabled?"Açık":"Kapalı");
        },title,null,10,5);
        AutomationProperties.SetHelpText(b,enabled?"Açık":"Kapalı");
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;return b;
    }
    int palette;
    bool quests=true,previewMode;
    static readonly string[] Styles={"Buz","Orkide","Nane"};
    static readonly string[][] Palettes={
        new[]{"DCEBFF 1C3458","C7E1FE 204B74","C6F2FA 1F6074","102D5A F1FAFF","465F82 C4DCF6","1768E8 78AFFF","176DFA 216BEB","E5F0FF 213759"},
        new[]{"ECE7FF 32255D","DED3FF 48377F","FFD6EB 743A72","341B6A F8F0FF","5D4889 D7CCF7","7243CC C5A8FF","7542D5 794BE2","EEE7FF 3D2F61"},
        new[]{"D6F7EA 163933","BCEBDD 175954","BDEAF7 23576D","0D403F E7FFFC","345F60 C4EBE1","007568 62E8CA","008371 008374","D9F6F0 194641"}
    };
    void ApplyStyle(int value) {
        string[] keys={"hero1","hero2","hero3","heroText","heroSub","blue","btn","tint"};
        palette=value<0||value>=Styles.Length?0:value;
        for(int i=0;i<keys.Length;i++)colors[keys[i]]=Palettes[palette][i];
    }
    int Appearance {get{return palette+(dark?4:0)+(motion?0:8)+(quests?0:16);}}
    void ReadAppearance(bool preview) {
        previewMode=preview;
        int choice=preview?0:Preferences.Read("Appearance",SystemParameters.ClientAreaAnimation?0:8);
        if(choice<0 || choice>31)choice=0;
        ApplyStyle(choice&3); dark=(choice&4)!=0; quests=(choice&16)==0;
        motion=!preview && (choice&8)==0;
    }
    void SaveAppearance() {
        if(!previewMode)Preferences.Set("Appearance",Appearance);
    }
    FrameworkElement DriveArt(int size) {
        string source=Storage.Resource("Drive.xaml");
        if(palette==1)source=source.Replace("#41B8FF","#CF80FF").Replace("#1575FE","#8B51F8").Replace("#434AE3","#672CC4").Replace("#224CAC","#652CA9").Replace("#51BAFF","#CC82FD");
        if(palette==2)source=source.Replace("#41B8FF","#40DCBC").Replace("#1575FE","#05AD96").Replace("#434AE3","#007E83").Replace("#224CAC","#087A69").Replace("#51BAFF","#28D4AF");
        var view=(FrameworkElement)System.Windows.Markup.XamlReader.Parse(source);view.Width=size;return view;
    }
    FrameworkElement ColorChoice(Action after) {
        var cells=new FrameworkElement[3];
        for(int i=0;i<3;i++) {
            int n=i;
            var dot=Box(null,0,7,Palettes[n][6].Split(' ')[0],false);dot.Height=14;dot.Width=14;
            var button=Clickable(Row(dot,Margin(T(Styles[n],13,palette==n?"blue":"ink",true),7)),()=>{
                ApplyStyle(n);after();
            },Styles[n],palette==n?"tint":"soft",12);
            button.Height=43;
            if(palette==n){button.BorderBrush=B("blue");button.BorderThickness=new Thickness(1.4);}
            cells[i]=button;
        }
        return EqualGrid(9,cells);
    }
    void Burst(Grid parent,double centerX,double centerY) {
        if(!motion)return;
        var layer=new Canvas{IsHitTestVisible=false,ClipToBounds=true};
        parent.Children.Add(layer);
        layer.Loaded+=(s,e)=>{
            if(layer.Children.Count!=0)return;
            string[] colors2={"488CFF","A37DFF","06D9BB","F9BE51","FB78AC"};
            for(int i=0;i<26;i++){
                double a=i*Math.PI*2/26, dist=85+(31*i)%115;
                var dot=Box(null,0,2,colors2[i%5],false);
                dot.Width=5+(i%3);dot.Height=i%2==0?5:11;dot.RenderTransformOrigin=new Point(.5,.5);
                var rotation=new RotateTransform(i*15);dot.RenderTransform=rotation;
                layer.Children.Add(dot);
                int ms=590+i%7*72;
                var x=Ease(centerX+dist*Math.Cos(a),ms);x.From=centerX;
                var y=Ease(centerY+dist*Math.Sin(a),ms);y.From=centerY;
                dot.BeginAnimation(Canvas.LeftProperty,x);dot.BeginAnimation(Canvas.TopProperty,y);
                rotation.BeginAnimation(RotateTransform.AngleProperty,Ease(390+i*54,ms));
                var fade=Ease(0,390);fade.BeginTime=TimeSpan.FromMilliseconds(ms-360);
                if(i==20)fade.Completed+=(ss,ee)=>parent.Children.Remove(layer);
                dot.BeginAnimation(OpacityProperty,fade);
            }
        };
    }
}
}
