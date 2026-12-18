using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using System.Windows.Threading;

namespace Luma {
static class Program {
    [STAThread] public static void Main(string[] args) {
        try {
            var app=new Application();
            app.Resources=(ResourceDictionary)XamlReader.Parse(Storage.Resource("Styles.xaml"));
            string page=args.Length>0?args[0]:"home";
            app.Run(new Shell(page,false,args.Length==2?args[1]:""));
        } catch(Exception ex) { MessageBox.Show(ex.Message,"Luma USB",MessageBoxButton.OK,MessageBoxImage.Error); }
    }
}
partial class Shell : Window {
    readonly string[] pages={"home","boot","format","vault","backup","recovery","tools","health","settings"};
    readonly string[] names={"Genel bakış","Önyükleme","Biçimlendir","Şifreleme","Yedekleme","Kurtarma","Araçlar","Disk sağlığı","Ayarlar"};
    readonly string[] pageColors={"blue","blue","purple","green","teal","orange","pink","muted"};
    readonly string[] captions={"","ISO veya IMG ile USB hazırla","Hızlı veya tam biçimlendir","USB, dosya ve klasörleri koru","Dosyaları ya da diski kopyala","Kayıp dosyaları ara","Hız, bütünlük ve disk bilgisi",""};
    string page;
    Grid root,main;
    ScrollViewer scroll;
    FrameworkElement overlay;
    Disk[] disks=new Disk[0];
    Disk disk;
    Part volume;
    string scanError="",lastResult="";
    bool loading=true,busy,scanning,refreshPending;
    readonly DispatcherTimer detect=new DispatcherTimer();
    bool admin=Storage.Admin;
    internal string ViewOptions() {
        string name=System.Text.RegularExpressions.Regex.IsMatch(profile.Computer,@"^[A-Za-z0-9\-]{1,15}$")?profile.Computer:"_";
        return String.Join(",",new[]{healthMode,surfaceMode,backupMode,scanMode,tool,bootMode,bootStyle,dark?1:0,motion?1:0,repairMode,vaultMode,cryptMethod,editing?1:0,profile.Turkish?1:0,profile.Local?1:0,profile.Private?1:0,Math.Max(0,profile.Index)})+","+name;
    }
    void ReadViewOptions(string options) {
        var parts=options.Split(',');
        int[] max={3,1,3,1,4,1,1,1,1,2,3,2,1,1,1,1,99}, selected=new int[max.Length];
        if(parts.Length!=max.Length+1 || !System.Text.RegularExpressions.Regex.IsMatch(parts[max.Length],@"^(_|[A-Za-z0-9\-]{1,15})$"))return;
        for(int i=0;i<max.Length;i++)if(!Int32.TryParse(parts[i],out selected[i])||selected[i]<0||selected[i]>max[i])return;
        healthMode=selected[0];surfaceMode=selected[1];backupMode=selected[2];scanMode=selected[3];tool=selected[4];
        bootMode=selected[5];bootStyle=selected[6];dark=selected[7]==1;motion=selected[8]==1;repairMode=selected[9];
        vaultMode=selected[10];cryptMethod=selected[11];editing=selected[12]==1;
        profile.Turkish=selected[13]==1;profile.Local=selected[14]==1;profile.Private=selected[15]==1;
        profile.Index=selected[16];profile.Computer=parts[17]=="_"?"":parts[17];
    }
    internal Shell(string section="home",bool preview=false,string options="") {
        page=pages.Contains(section)?section:"home";
        Title="Luma USB"; FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize=14; TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        UseLayoutRounding=true; SnapsToDevicePixels=true;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        var area=SystemParameters.WorkArea;
        Width=preview?1120:Math.Min(1120,area.Width);Height=preview?766:Math.Min(766,area.Height);
        MinWidth=Math.Min(860,area.Width);MinHeight=Math.Min(545,area.Height);
        WindowStyle=WindowStyle.None;
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(12),UseAeroCaptionButtons=false});
        ReadAppearance(preview);LoadBadges();
        if(!preview && !String.IsNullOrEmpty(options))ReadViewOptions(options);
        SourceInitialized+=(s,e)=>HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(Hook);
        detect.Interval=TimeSpan.FromMilliseconds(1400);
        detect.Tick+=(s,e)=>{detect.Stop(); if(busy||overlay!=null||scanning) refreshPending=true;else Reload();};
        Closed+=(s,e)=>detect.Stop();
        Closing+=(s,e)=>{if(busy)e.Cancel=true;};
        StateChanged+=(s,e)=>SetFrame();
        PreviewKeyDown+=(s,e)=>{
            if(overlay!=null) {if(e.Key==Key.Escape && !busy){Dismiss();e.Handled=true;} return;}
            if(e.Key==Key.F5) {Reload(); e.Handled=true;}
            if(Keyboard.Modifiers==ModifierKeys.Control && e.Key>=Key.D1 && e.Key<=Key.D9) {Nav(pages[(int)e.Key-(int)Key.D1]); e.Handled=true;}
        };
        if(preview) loading=false;
        Draw();
        if(!preview) Loaded+=(s,e)=>Reload();
    }
    void SetFrame() {if(root!=null)root.Margin=WindowState==WindowState.Maximized?new Thickness(7):new Thickness(0);}
    IntPtr Hook(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled) {
        if(msg==0x219 && (w.ToInt64()==0x8000 || w.ToInt64()==0x8004 || w.ToInt64()==7)) {detect.Stop();detect.Start();}
        return IntPtr.Zero;
    }
    async void Reload() {
        if(busy||overlay!=null||scanning){refreshPending=true;return;}
        scanning=true;refreshPending=false;loading=true;
        Draw(false);
        string key=disk==null?null:disk.Key,layout=disk==null?null:disk.Layout;
        int n=volume==null?-1:volume.Number;
        Reply result=null;string err="";
        try { result=await Task.Run(()=>Storage.Call("list")); }
        catch(Exception ex) {err=ex.Message;}
        scanning=false;loading=false;
        if(busy || overlay!=null) { refreshPending=true;return; }
        disks=result==null?new Disk[0]:(result.Disks??new Disk[0]);
        disk=disks.FirstOrDefault(x=>x.Key==key && x.Layout==layout);
        volume=disk==null?null:disk.Parts.FirstOrDefault(x=>x.Number==n);
        scanError=err;
        if(result!=null && result.Skipped>0) scanError=result.Skipped+" USB güvenle tanımlanamadı.";
        if(key!=null && disk==null) {ClearSelection();lastResult="Aygıt veya bölüm düzeni değişti. Hedefi tekrar seçin.";}
        Draw(false);
        if(refreshPending){ detect.Stop();detect.Start(); }
    }
    void ClearSelection() {
        disk=null; volume=null;reading=null;surface=null;diagnosticReport=null;repairReport=null;
        formatLabel="LUMA"; rename=""; reset=false; full=false; fs=0; unit=0;
    }
    void Select(Disk d,Part p) {
        bool same=disk!=null && d.Key==disk.Key && d.Layout==disk.Layout;
        var priorScan=surface;var priorHealth=reading;
        Dismiss(); ClearSelection(); disk=d;volume=p; lastResult="";
        if(same){surface=priorScan;reading=priorHealth;}
        if(p!=null) { rename=p.Label; if(!String.IsNullOrEmpty(rename))formatLabel=rename; }
        if(p==null || !p.Ready) reset=true;
        bool award=Earn(LinkBadge);Draw();
        if(award && motion)Burst(root,Math.Max(330,Width-266),49);
    }
    void Nav(string next) {if(!busy){page=next;Draw();}}
    void Theme() {dark=!dark;SaveAppearance();Draw(false);}
    void Draw(bool animate=true) {
        double saved=scroll==null||animate?0:scroll.VerticalOffset;
        Background=B("bg");
        root=new Grid{Background=B("bg")};main=new Grid();
        root.Children.Add(main); Content=root;
        SetFrame();
        var right=new DockPanel{LastChildFill=true};
        var header=Header(); DockPanel.SetDock(header,Dock.Top);right.Children.Add(header);
        FrameworkElement view=Page();
        view.MaxWidth=1090;view.HorizontalAlignment=HorizontalAlignment.Stretch;
        view.Margin=new Thickness(32,11,32,21);
        if(animate)Appear(view);
        scroll=new ScrollViewer{Content=view,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,PanningMode=PanningMode.VerticalOnly,CanContentScroll=false};
        if(motion)EnableWheel(scroll);
        right.Children.Add(scroll);
        main.Children.Add(SplitGrid(Sidebar(),right,218,true));
        if(saved>0)scroll.ScrollToVerticalOffset(saved);
    }
    void EnableWheel(ScrollViewer view) {
        var timer=new DispatcherTimer(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(16)};
        double goal=0;
        timer.Tick+=(s,e)=>{
            double delta=goal-view.VerticalOffset;
            if(view!=scroll || Math.Abs(delta)<2) {timer.Stop();if(view==scroll)view.ScrollToVerticalOffset(goal);return;}
            view.ScrollToVerticalOffset(view.VerticalOffset+delta*.32);
        };
        view.Unloaded+=(s,e)=>timer.Stop();
        view.PreviewMouseWheel+=(s,e)=>{
            if(view.ScrollableHeight<=0)return;
            if(!timer.IsEnabled)goal=view.VerticalOffset;
            goal=Math.Max(0,Math.Min(view.ScrollableHeight,goal-e.Delta*.83));
            timer.Start();e.Handled=true;
        };
    }
    void Drag(object sender,MouseButtonEventArgs e) {
        if(e.ChangedButton!=MouseButton.Left || e.ButtonState!=MouseButtonState.Pressed)return;
        var v=e.OriginalSource as DependencyObject;
        while(v!=null && v!=sender) { if(v is Button) return;v=VisualTreeHelper.GetParent(v); }
        if(e.ClickCount==2) Maximize(); else if(WindowState!=WindowState.Maximized) DragMove();
    }
    void Maximize() {WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
    FrameworkElement Sidebar() {
        var side=new DockPanel{Background=B("side")};
        var logo=Margin(Row(LoadArt("Logo.xaml",39),Margin(T("Luma",23,"ink",true),11),Margin(T("USB",16,"muted",true),5,4)),24,25,0,27);
        logo.MouseLeftButtonDown+=Drag;DockPanel.SetDock(logo,Dock.Top);side.Children.Add(logo);
        var top=Stack(Margin(T("ÇALIŞMA ALANI",11,"muted",true),15,0,0,12));
        var bottom=Stack();
        for(int i=0;i<pages.Length;i++) {
            int pos=i;bool active=page==pages[pos];
            string fg=active?"blue":"muted";
            var b=Clickable(Row(Icon(pages[pos],fg,19),Margin(T(names[pos],14.5,active?"blue":"ink",active),12)),()=>Nav(pages[pos]),names[pos],active?"nav":null,12);
            b.Height=43;b.Padding=new Thickness(15,0,0,0);b.HorizontalContentAlignment=HorizontalAlignment.Left;
            if(active)b.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=8,ShadowDepth=2,Opacity=.06,Direction=270};
            if(i==4)top.Children.Add(Margin(T("VERİ VE BAKIM",11,"muted",true),15,23,0,12));
            (pages[i]=="settings"?bottom:top).Children.Add(Margin(b,0,0,0,4));
        }
        bottom.Children.Add(Margin(new Border {Height=1,Background=B("line")},12,7,12,12));
        var access=Clickable(Row(Icon("shield",admin?"green":"muted",17),Margin(T(admin?"Yönetici modu":"Yönetici olarak aç",12.5,"muted",true),9)),()=>{if(admin)Nav("settings");else Elevate();},"Yönetici erişimi",null,9,10);
        access.HorizontalContentAlignment=HorizontalAlignment.Left;
        bottom.Children.Add(access);
        DockPanel.SetDock(bottom,Dock.Bottom);
        side.Children.Add(Margin(bottom,15,0,15,15));
        side.Children.Add(new ScrollViewer {Content=Margin(top,15,0,15),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        side.SizeChanged+=(s,e)=>{
            bool small=side.ActualHeight<662;
            logo.Margin=small?new Thickness(24,15,0,17):new Thickness(24,25,0,27);
            foreach(var nav in top.Children.OfType<Button>())nav.Height=small?36:43;
            foreach(var label in top.Children.OfType<TextBlock>())label.Visibility=small?Visibility.Collapsed:Visibility.Visible;
        };
        return side;
    }
    string TargetTitle() {
        if(loading)return "USB’ler taranıyor…";
        if(disk==null)return disks.Length>0?"USB seç  ·  "+disks.Length+" aygıt":"USB seç";
        return (volume==null?"Disk "+disk.Id:volume.Title)+"  ·  "+Util.Bytes(disk.Size);
    }
    FrameworkElement Header() {
        var choice=Clickable(SplitGrid(SplitGrid(Margin(Icon("format","blue",18),0,0,10),T(TargetTitle(),13.5,"ink",true),0,true),Margin(Icon("down","muted",14),14)),PickDisk,"USB seç","card",12);
        choice.Padding=new Thickness(14,0,14,0);choice.Height=39;choice.MinWidth=160;choice.MaxWidth=340;choice.HorizontalContentAlignment=HorizontalAlignment.Stretch;choice.HorizontalAlignment=HorizontalAlignment.Left;
        var refresh=Tiny("refresh","Aygıtları yenile (F5)",Reload);refresh.IsEnabled=!loading;
        if(loading && motion) {
            var turn=new RotateTransform();refresh.RenderTransform=turn;
            turn.BeginAnimation(RotateTransform.AngleProperty,new DoubleAnimation(0,360,TimeSpan.FromSeconds(1.2)){RepeatBehavior=RepeatBehavior.Forever});
        }
        var controls=Row(quests?BadgeButton():null,Tiny(dark?"sun":"moon",dark?"Açık tema":"Koyu tema",Theme),Margin(new Border{Background=B("line"),Width=1,Height=20},10,0,10),Tiny("min","Küçült",()=>WindowState=WindowState.Minimized),Tiny("max","Boyutu değiştir",Maximize),Tiny("close","Kapat",Close));
        var left=SplitGrid(choice,Margin(refresh,6));left.HorizontalAlignment=HorizontalAlignment.Left;
        var g=SplitGrid(left,controls);g.Height=69;g.Background=Brushes.Transparent;g.MouseLeftButtonDown+=Drag;
        return Margin(g,32,0,14);
    }
    FrameworkElement Page() {
        switch(page) {
            case "boot":return BootPage();
            case "format":return FormatPage();
            case "vault":return VaultPage();
            case "backup":return BackupPage();
            case "recovery":return RecoveryPage();
            case "tools":return ToolsPage();
            case "health":return HealthPage();
            case "settings":return SettingsPage();
            default:return Home();
        }
    }
    FrameworkElement Start(string title,string sub,params FrameworkElement[] items) {
        var stack=Stack(T(title,30,"ink",true),Margin(T(sub,14,"muted",false,true),0,6,0,7));
        foreach(var e in items)if(e!=null)stack.Children.Add(Margin(e,0,14));
        return stack;
    }
    FrameworkElement Home() {
        var health=Btn("Disk sağlığı",()=>Nav("health"),"health","tint",37);
        var title=Margin(SplitGrid(T("Genel bakış",30,"ink",true),health),0,0,0,19);
        var stack=Stack(title,Hero());
        if(scanError!="")stack.Children.Add(Margin(Note("USB taraması tamamlanamadı. "+scanError,"orange","warn"),0,12));
        if(lastResult!="")stack.Children.Add(Margin(Note(lastResult),0,12));
        stack.Children.Add(Margin(T("Hızlı işlemler",19,"ink",true),0,24,0,14));
        var cards=new List<FrameworkElement>();
        for(int n=1;n<=6;n++) {
            int i=n;
            var tile=Tile(pages[i],pageColors[i],41);tile.HorizontalAlignment=HorizontalAlignment.Left;
            var badge=SplitGrid(tile,Icon("right","muted",15));
            var body=Stack(badge,Margin(T(names[i],16,"ink",true),0,11),Margin(T(captions[i],13,"muted",false,true),0,3));
            var card=Clickable(body,()=>Nav(pages[i]),names[i],"card",18,17);
            card.HorizontalContentAlignment=HorizontalAlignment.Stretch;card.VerticalContentAlignment=VerticalAlignment.Top;
            card.BorderBrush=B("line");card.BorderThickness=new Thickness(1);
            var wrap=new Grid();wrap.Children.Add(card);
            if(motion)Appear(wrap,14,30*i);cards.Add(wrap);
        }
        stack.Children.Add(EqualGrid(14,cards[0],cards[1],cards[2]));
        stack.Children.Add(Margin(EqualGrid(14,cards[3],cards[4],cards[5]),0,14));
        return stack;
    }
    FrameworkElement Hero() {
        var b=Box(null,0,22,"hero1",false);
        var brush=new LinearGradientBrush{StartPoint=new Point(.04,.17),EndPoint=new Point(.98,.82)};
        brush.GradientStops.Add(new GradientStop(ColorOf("hero1"),.02));brush.GradientStops.Add(new GradientStop(ColorOf("hero2"),.65));brush.GradientStops.Add(new GradientStop(ColorOf("hero3"),1));b.Background=brush;
        var art=DriveArt(342);art.HorizontalAlignment=HorizontalAlignment.Right;
        if(motion) {
            var tr=new TranslateTransform();art.RenderTransform=tr;
            tr.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(-5,5,TimeSpan.FromSeconds(2.8)){EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever});
        }
        var visuals=new Grid{IsHitTestVisible=false,ClipToBounds=true,Height=230};
        visuals.SizeChanged+=(s,e)=>visuals.Clip=new RectangleGeometry(new Rect(0,0,visuals.ActualWidth,visuals.ActualHeight),22,22);
        for(int i=0;i<7;i++) {
            var ring=new System.Windows.Shapes.Ellipse{Stroke=B("white",dark?(byte)23:(byte)92),StrokeThickness=1.1,Width=330+i*32,Height=137+i*22,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,RenderTransformOrigin=new Point(.5,.5),RenderTransform=new RotateTransform(-24),Margin=new Thickness(0,0,8-i*16,0)};
            visuals.Children.Add(ring);
        }
        visuals.Children.Add(art);
        var all=new Grid();all.Children.Add(visuals);
        string head=disk!=null?disk.Name.Trim():loading?"USB’ler aranıyor":disks.Length>0?"Bir USB seçin":"USB’nizi bağlayın";
        string sub=disk!=null?disk.Title.Split(new[]{"  ·  "},StringSplitOptions.None).First()+"   ·   "+Util.Bytes(disk.Size)+"   ·   "+disk.Style+"   ·   "+disk.Parts.Length+" bölüm":
            loading?"Bağlı aygıtlar kontrol ediliyor.":disks.Length>0?"Bağlı "+disks.Length+" aygıttan işlem yapılacak olanı seçin.":"Hazır olduğunda USB’niz burada görünecek.";
        var text=Stack(Row(new Border{Background=B(disk!=null?"green":"blue"),CornerRadius=new CornerRadius(4),Width=8,Height=8},Margin(T(disk==null?"USB AYGITLARI":disk.ReadOnly?"SALT OKUNUR":"BAĞLI AYGIT",11.5,"heroText",true),8)),
            Margin(T(head,26,"heroText",true),0,9),Margin(T(sub,14,"heroSub",false,true),0,4));
        text.VerticalAlignment=VerticalAlignment.Center;
        if(volume!=null && volume.Capacity>0) {
            var track=Box(null,0,4,"card",false);track.Height=6;track.Background=B("white",100);
            var fill=Box(null,0,4,"btn",false);fill.HorizontalAlignment=HorizontalAlignment.Left;
            double ratio=Math.Max(0,Math.Min(1,1-(double)volume.Free/volume.Capacity));
            track.SizeChanged+=(s,e)=>{fill.Width=ratio*track.ActualWidth;if(motion)fill.BeginAnimation(WidthProperty,new DoubleAnimation(0,fill.Width,TimeSpan.FromMilliseconds(620)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});};
            track.Child=fill;
            text.Children.Add(Margin(track,0,12));
            text.Children.Add(Margin(T(volume.Title+"  ·  "+volume.Fs+"  ·  "+Util.Bytes(volume.Free)+" boş",13,"heroSub"),0,4));
        }
        var action=Btn(disk==null?(disks.Length>0?"Aygıt seç":"Yenile"):"Aygıtı değiştir",()=>{if(disks.Length==0) Reload();else PickDisk();},disks.Length==0?"refresh":"down","btn",39);
        action.IsEnabled=!loading;
        text.Children.Add(Margin(Row(action,disk==null?null:Margin(Btn("Ayrıntılar",()=>Nav("tools"),null,"card",39),10)),0,volume!=null?12:19));
        var cols=new Grid();cols.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        cols.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(.8,GridUnitType.Star)});
        cols.Children.Add(Margin(text,28,19,4,19));all.Children.Add(cols);
        all.SizeChanged+=(s,e)=>art.Width=Math.Min(342,all.ActualWidth*.45);
        all.MinHeight=230; b.Child=all;
        return b;
    }
}
}
