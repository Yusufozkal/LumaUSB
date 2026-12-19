#if INSTALLER
using System;
using System.Text;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using System.Windows.Shapes;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Reflection;
using Path=System.IO.Path;
[assembly: AssemblyTitle("Luma USB Kurulum")]
[assembly: AssemblyProduct("Luma USB")]
[assembly: AssemblyDescription("Luma USB kişisel kurulum ve kaldırma")]
[assembly: AssemblyVersion("3.0.0.0")]
[assembly: AssemblyFileVersion("3.0.0.0")]
namespace Luma {
static class Storage {
    internal static string Resource(string name) {return Encoding.UTF8.GetString(SetupFiles.Resource(name)).TrimStart('\uFEFF');}
}
static class Installer {
    [STAThread] public static void Main(string[] args) {
        try {
            var files=new SetupFiles();
            bool remove=SetupFiles.Same(SetupFiles.Self,files.RemoveExe) || args.Length==1 && args[0]=="/remove";
            if(SetupFiles.Same(SetupFiles.Self,files.RemoveExe)){
                string tmp=Path.Combine(Path.GetTempPath(),"LumaUSB-"+Guid.NewGuid().ToString("N")+".exe");
                File.Copy(SetupFiles.Self,tmp,false);
                if(SetupFiles.Hash(SetupFiles.Bytes(tmp))!=SetupFiles.Hash(SetupFiles.Bytes(SetupFiles.Self)))
                    throw new IOException("Kaldırma aracı doğrulanamadı.");
                Process.Start(new ProcessStartInfo(tmp,"/remove"){UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory});
                return;
            }
            bool owned;
            using(var mutex=new Mutex(true,@"Local\LumaUSB.Setup.6a7e8e0c",out owned)) {
                if(!owned){MessageBox.Show("Luma USB kurulum penceresi zaten açık.","Luma USB");return;}
                var app=new Application();app.Resources=(ResourceDictionary)XamlReader.Parse(Storage.Resource("Styles.xaml"));
                app.Run(new Shell(files,remove));mutex.ReleaseMutex();
            }
        }catch(Exception ex){MessageBox.Show(ex.Message,"Luma USB Kurulum",MessageBoxButton.OK,MessageBoxImage.Error);}
    }
}
partial class Shell : Window {
    const int W=882,H=558;
    readonly SetupFiles files;
    readonly bool remove;
    bool desktop,menu=true,busy,installed;
    int stage,startMode;
    Grid root;
    TextBlock status,value;
    Border bar;
    string warning="";
    internal Shell(SetupFiles package,bool removing,bool preview=false) {
        files=package;remove=removing;installed=files.Installed;
        ReadAppearance(preview);
        startMode=preview?0:Preferences.Read("Mode",0)==1?1:0;
        if(!preview && installed) {
            try {desktop=files.OwnLink(files.Desktop);menu=files.OwnLink(files.Menu);}catch{}
        }
        Title=remove?"Luma USB • Kaldır":"Luma USB • Kurulum";
        FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI");FontSize=14;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.CanMinimize;
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(0),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(16),UseAeroCaptionButtons=false});
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        double scale=Math.Min(1,Math.Min((SystemParameters.WorkArea.Width-14)/W,(SystemParameters.WorkArea.Height-14)/H));
        Width=W*scale;Height=H*scale;SnapsToDevicePixels=true;UseLayoutRounding=true;
        Closing+=(s,e)=>{if(busy)e.Cancel=true;};
        PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape&&!busy){if(stage==1)ShowStep(0);else Close();e.Handled=true;}};
        ShowStep(0,false);
    }
    void Error(string message){MessageBox.Show(this,message,Title,MessageBoxButton.OK,MessageBoxImage.Warning);}
    FrameworkElement Art() {
        var panel=new Grid{ClipToBounds=true,Width=342,Height=H-28};
        panel.Clip=new RectangleGeometry(new Rect(0,0,342,H-28),24,24);
        var gradient=new LinearGradientBrush{StartPoint=new Point(.08,0),EndPoint=new Point(.9,1)};
        gradient.GradientStops.Add(new GradientStop(ColorOf("hero1"),0));
        gradient.GradientStops.Add(new GradientStop(ColorOf("hero2"),.50));
        gradient.GradientStops.Add(new GradientStop(ColorOf("hero3"),1));
        panel.Background=gradient;
        for(int i=0;i<8;i++) {
            var ring=new Ellipse{Stroke=B("white",dark?(byte)29:(byte)115),StrokeThickness=1,Width=298+i*35,Height=131+i*25,Margin=new Thickness(-135,-95,-135,-77),
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,RenderTransformOrigin=new Point(.5,.5)};
            var rotate=new RotateTransform(-29);ring.RenderTransform=rotate;
            if(motion)rotate.BeginAnimation(RotateTransform.AngleProperty,new DoubleAnimation(-26,-22+i,TimeSpan.FromSeconds(4.7+i*.42)){
                EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever});
            panel.Children.Add(ring);
        }
        var head=Margin(Row(LoadArt("Logo.xaml",38),Margin(T("Luma",22,"heroText",true),11),Margin(T("USB",15.5,"heroSub",true),5,5)),25,23);
        head.VerticalAlignment=VerticalAlignment.Top;panel.Children.Add(head);
        var drive=DriveArt(339);drive.VerticalAlignment=VerticalAlignment.Center;drive.Margin=new Thickness(0,0,0,28);
        var bob=new TranslateTransform();drive.RenderTransform=bob;
        if(motion)bob.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(-7,6,TimeSpan.FromSeconds(2.35)){
            EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever});
        panel.Children.Add(drive);
        var badge=Tile(stage==3?"check":remove?"format":stage==1?"settings":stage==2?"refresh":"trophy",stage==3?"green":"blue",56);
        badge.Background=B("card",236);badge.HorizontalAlignment=HorizontalAlignment.Right;badge.VerticalAlignment=VerticalAlignment.Bottom;
        badge.Effect=new System.Windows.Media.Effects.DropShadowEffect{Opacity=.09,ShadowDepth=6,BlurRadius=21,Direction=270};
        panel.Children.Add(Margin(badge,0,0,38,158));Appear(badge,17,160);
        string caption=stage==3?(remove?"Görüşmek üzere":"Başlamaya hazırsın"):remove?"Kaldırma":stage==0?Styles[palette]+"  ·  "+(dark?"Koyu":"Açık"):stage==1?"Kişisel kurulum":"Birazdan hazır";
        var lower=Stack(T(caption,21,"heroText",true),Margin(T("Luma USB 3.0    /    Windows x64",13,"heroSub"),0,6));
        lower.VerticalAlignment=VerticalAlignment.Bottom;
        panel.Children.Add(Margin(lower,26,0,16,27));
        if(stage==3 && !remove)Burst(panel,245,310);
        panel.MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==MouseButtonState.Pressed)DragMove();};
        return panel;
    }
    FrameworkElement Steps() {
        var line=Row();
        for(int i=0;i<3;i++) {
            var dot=Box(null,0,3,stage>=i?"btn":"line",false);
            dot.Height=6;dot.Width=(stage==i || stage==3 && i==2)?28:11;
            line.Children.Add(Margin(dot,0,0,5));
        }
        line.Children.Add(Margin(T(remove?"KALDIRMA":stage==0?"01    GÖRÜNÜM":stage==1?"02    BAŞLANGIÇ":stage==2?"03    KURULUM":"03    TAMAMLANDI",11.5,"muted",true),8));
        return line;
    }
    void ShowStep(int number,bool animate=true) {
        stage=number;Background=B("card");
        root=new Grid{Width=W,Height=H,Background=B("card")};
        var right=new Grid{Margin=new Thickness(38,0,36,31)};
        var top=SplitGrid(Steps(),Row(Tiny("min","Küçült",()=>WindowState=WindowState.Minimized),busy?null:Tiny("close","Kapat",Close)));
        top.Height=46;top.VerticalAlignment=VerticalAlignment.Top;top.Margin=new Thickness(0,14,-21,0);top.Background=Brushes.Transparent;
        top.MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==MouseButtonState.Pressed)DragMove();};
        right.Children.Add(top);
        FrameworkElement body,foot;
        if(stage==3) {
            var ok=Tile("check","green",62);ok.HorizontalAlignment=HorizontalAlignment.Left;
            body=Stack(ok,Margin(T(remove?"Luma USB kaldırıldı":"Kurulum tamamlandı",29,"ink",true),0,19),
                Margin(T(remove?"Yedeklerin, kasaların ve kişisel ayarların korundu.":"İlk aygıtını seçerek başla. Uygulamanın üst kısmından her zaman mod değiştirebilirsin.",15,"muted",false,true),0,8),
                warning==""?null:Margin(Note(warning,"orange","warn"),0,15),
                remove?null:Margin(Btn("Kılavuzu oku",()=>Open(files.Manual,false),"file","soft"),0,21));
            foot=remove?(FrameworkElement)Btn("Bitir",Close,"check","btn",48):SplitGrid(Margin(Btn("Kapat",Close,null,"soft",48),0,0,12),Btn("Luma USB’yi aç",()=>Open(files.Exe,true),"arrow","btn",48),118,true);
        }else if(stage==2){
            status=T("Hazırlanıyor…",14,"muted",false,true);value=T("0%",16,"blue",true);
            bar=Box(null,0,6,"btn",false);bar.HorizontalAlignment=HorizontalAlignment.Left;bar.Width=0;
            var route=Box(bar,0,6,"soft",false);route.Height=10;route.Width=422;route.HorizontalAlignment=HorizontalAlignment.Left;
            body=Stack(T(remove?"Kaldırılıyor":"Luma USB kuruluyor",28,"ink",true),
                Margin(SplitGrid(status,value),0,27,0,13),route,Margin(T("İşlem bitince bu ekran kendiliğinden güncellenir.",13,"muted",false,true),0,18));
            foot=new Border();
        }else if(remove){
            body=Stack(T("Luma USB’yi kaldır",29,"ink",true),Margin(T("Bu hesaba kurulan uygulama, kılavuz ve Luma USB kısayolları kaldırılacak.",15,"muted",false,true),0,9),
                Margin(Location(),0,24),Margin(Note("Kişisel belgeler, yedekler, kasalar ve görev ilerlemesi korunur. USB’ye erişilmez.","green","shield"),0,16));
            foot=EqualGrid(12,Btn("Vazgeç",Close,null,"soft",48),Btn("Kaldır",Apply,"close","danger",48));
        }else if(stage==0) {
            body=Stack(T("Kendi stilini seç",30,"ink",true),
                Margin(T("USB araçlarını nasıl görmek istersin?",15,"muted",false,true),0,7,0,23),
                Labelled("Renk paleti",ColorChoice(()=>ShowStep(0,false))),
                Margin(Labelled("Görünüm",Segment(new[]{"Açık","Koyu"},dark?1:0,n=>{dark=n==1;ShowStep(0,false);})),0,17),
                Margin(Switch("Hareketli geçişler","Menüler ve USB görseli canlansın.",motion,v=>{motion=v;ShowStep(0,false);}),-4,14),
                Margin(Switch("Görevler ve XP","Araçları keşfettikçe rozet kazan.",quests,v=>quests=v),-4,6));
            foot=Btn("Devam et",()=>ShowStep(1),"arrow","btn",48);
        }else{
            body=Stack(T(installed?"Kurulumu yenile":"Son dokunuşlar",29,"ink",true),
                Margin(T("Bu hesaba kurulur. Kurulum USB’ye erişmez.",14,"muted",false,true),0,6,0,12),Location(),
                Margin(Labelled("Başlangıç modu",Segment(new[]{"Tam otomatik","Detaylı"},startMode,i=>{startMode=i;ShowStep(1,false);})),0,13),
                Margin(T(startMode==0?"Üç adımda aygıtına uygun önerileri gör.":"Tüm araçları aç ve dahili diskleri de incele.",13,"muted",false,true),0,6),
                Margin(Switch("Başlat menüsüne ekle","",menu,v=>menu=v),-4,10),
                Margin(Switch("Masaüstü kısayolu oluştur","",desktop,v=>desktop=v),-4,5));
            foot=SplitGrid(Margin(Btn("Geri",()=>ShowStep(0),null,"soft",48),0,0,12),Btn(installed?"Kurulumu yenile":"Luma USB’yi kur",Apply,"check","btn",48),112,true);
        }
        var holder=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,73,0,65),MaxHeight=373};
        right.Children.Add(holder);foot.VerticalAlignment=VerticalAlignment.Bottom;right.Children.Add(foot);
        if(animate){Appear(holder);Appear(foot,8,65);}
        root.Children.Add(SplitGrid(Margin(Art(),14,14,0,14),right,356,true));
        Content=new Viewbox{Child=root,Stretch=Stretch.Uniform};
    }
    FrameworkElement Location(){
        string path=previewMode?@"%LOCALAPPDATA%\Programs\Luma USB":files.Folder;
        string bytes=(files.Size/1048576.0).ToString("0.0")+" MiB";
        return Box(Stack(SplitGrid(T("Kurulum klasörü",14,"ink",true),T(bytes,13,"blue",true)),Margin(T(path,13,"muted",false,true),0,6)),15,14,"soft",false);
    }
    void Open(string path,bool close){
        if(!File.Exists(path))throw new IOException("Dosya bulunamadı.");
        if(path==files.Exe && SetupFiles.Hash(SetupFiles.Bytes(path))!=SetupFiles.Hash(SetupFiles.Resource(SetupFiles.App)))
            throw new IOException("Uygulama doğrulanamadı.");
        Process.Start(new ProcessStartInfo(path){UseShellExecute=true,WorkingDirectory=files.Folder});
        if(close)Close();
    }
    async void Apply() {
        if(busy || previewMode)return;
        busy=true;ShowStep(2);
        try {
            await Task.Delay(motion?280:1);
            await Task.Run(()=>files.Apply(remove,desktop,menu,(n,msg)=>Dispatcher.Invoke(new Action(()=>{
                status.Text=msg;value.Text=n+"%";bar.BeginAnimation(WidthProperty,Ease(422*n/100.0,motion?200:0));
            }))));
            if(!remove && (!Preferences.Set("Appearance",Appearance) | !Preferences.Set("Mode",startMode)))warning="Bazı tercihler kaydedilemedi. Uygulamada yeniden seçebilirsin.";
            await Task.Delay(motion?405:30);
            busy=false;ShowStep(3);
        }catch(Exception e){busy=false;ShowStep(remove?0:1);Error(e.Message);}
    }
}
}
#endif
