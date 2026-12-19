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
    readonly string[] names={"Aygıtlar","Önyükleme","Biçimlendir","Şifreleme","Yedekleme","Kurtarma","Araçlar","Disk sağlığı","Ayarlar"};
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
        int[] max={3,1,2,2,2,1,1,1,1,2,3,2,1,1,1,1,99}, selected=new int[max.Length];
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
        autoMode=section=="guide" || (!preview && section=="home" && Preferences.Read("Mode",0)==0 && String.IsNullOrEmpty(options));
        if(!preview && !String.IsNullOrEmpty(options)){if(autoMode)ReadResume(options);else ReadViewOptions(options);}
        SourceInitialized+=(s,e)=>HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(Hook);
        detect.Interval=TimeSpan.FromMilliseconds(1400);
        detect.Tick+=(s,e)=>{detect.Stop(); if(busy||overlay!=null||scanning) refreshPending=true;else Reload();};
        Closed+=(s,e)=>detect.Stop();
        Closing+=(s,e)=>{if(busy)e.Cancel=true;};
        StateChanged+=(s,e)=>SetFrame();
        PreviewKeyDown+=(s,e)=>{
            if(overlay!=null) {if(e.Key==Key.Escape && !busy){Dismiss();e.Handled=true;} return;}
            if(e.Key==Key.F5) {Reload(); e.Handled=true;}
            if(autoMode && e.Key==Key.Escape) { GuideBack();e.Handled=true;return; }
            if(e.Key==Key.F1 && (page=="format"&&!autoMode || autoMode&&goal==Aim.Format)){UnitHelp();e.Handled=true;return;}
            if(!autoMode && Keyboard.Modifiers==ModifierKeys.Control && e.Key>=Key.D1 && e.Key<=Key.D9) {Nav(pages[(int)e.Key-(int)Key.D1]); e.Handled=true;}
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
        bool basic=autoMode;
        string command=basic?"list":"inventory";
        Draw(false);
        string key=disk==null?null:disk.Key,layout=disk==null?null:disk.Layout;
        int n=volume==null?-1:volume.Number;
        Reply result=null;string err="";
        try { result=await Task.Run(()=>Storage.Call(command)); }
        catch(Exception ex) {err=ex.Message;}
        scanning=false;loading=false;
        if(basic!=autoMode) { Reload();return; }
        if(busy || overlay!=null) { refreshPending=true;return; }
        AcceptInventory(result,err,key,layout,n);
        Draw(false);
        if(refreshPending){ detect.Stop();detect.Start(); }
    }
    void AcceptInventory(Reply result,string err,string key,string layout,int n) {
        disks=(result==null?new Disk[0]:(result.Disks??new Disk[0])).Where(d=>d.Usb||(!autoMode && d.Monitor)).ToArray();
        var prior=disk;
        disk=key==null?null:disks.FirstOrDefault(x=>x.Key==key && x.Layout==layout && prior!=null && x.Bus==prior.Bus &&
            x.Monitor==prior.Monitor && x.SystemDisk==prior.SystemDisk && x.Partial==prior.Partial && x.ReadOnly==prior.ReadOnly && x.Media==prior.Media);
        volume=disk==null?null:disk.Parts.FirstOrDefault(x=>x.Number==n);
        scanError=err;
        if(result!=null && result.Skipped>0)scanError=result.Skipped+" aygıt güvenle tanımlanamadı.";
        if(key!=null && (disk==null || n>=0 && volume==null)) {
            ClearSelection();lastResult="Aygıt veya bölüm düzeni değişti. Hedefi tekrar seçin.";
        }
        if(autoMode && disk!=null && !Available(disk,volume).Contains(goal))ResetGoal();
    }
    void ClearSelection() {
        if(disk!=null && AtRisk(disk))alerts.Add(disk.Key);
        mediaChoice="";disk=null; volume=null;reading=null;surface=null;diagnosticReport=null;repairReport=null;
        ResetGoal();
        formatLabel="LUMA"; rename=""; reset=false; full=false; fs=0; unit=0;
    }
    void Select(Disk d,Part p) {
        if(loading || busy || d==null || (!d.Usb && (autoMode || !d.Monitor)) || p!=null && !d.Parts.Contains(p))return;
        bool same=disk!=null && d.Key==disk.Key && d.Layout==disk.Layout && d.Bus==disk.Bus;
        var priorScan=surface;var priorHealth=reading;
        Dismiss(); ClearSelection(); disk=d;volume=p; lastResult="";
        if(same){surface=priorScan;reading=priorHealth;}
        else if(!d.Usb)surfaceMode=0;
        if(p!=null) { rename=p.Label; if(!String.IsNullOrEmpty(rename))formatLabel=rename; }
        if(p==null || !p.Ready) reset=true;
        if(!d.Usb) {healthMode=0;if(page!="home")page="health";}
        if(autoMode)ContinuePlan();
        bool award=d.Usb && Earn(LinkBadge);Draw();
        if(award && motion)Burst(root,Math.Max(330,Width-266),49);
    }
    bool LockedPage(string section){
        return disk!=null && !disk.Usb && section!="home" && section!="health" && section!="settings";
    }
    void Nav(string next) {
        if(busy||overlay!=null||autoMode||!pages.Contains(next))return;
        if(LockedPage(next)){ShowSheet("Bu disk korumalı",Stack(Note("Dahili diskler yalnızca incelenir. Bu işlem için bir USB seçin."),Margin(Btn("Aygıtlara dön",()=>{Dismiss();Nav("home");},"arrow"),0,16)),"shield");return;}
        page=next;Draw();
    }
    void Theme() {dark=!dark;SaveAppearance();Draw(false);}
    void Draw(bool animate=true) {
        double saved=scroll==null||animate?0:scroll.VerticalOffset;
        Background=B("bg");
        root=new Grid{Background=B("bg")};main=new Grid();
        root.Children.Add(main); Content=root;
        SetFrame();
        var right=new DockPanel{LastChildFill=true};
        var header=Header(); DockPanel.SetDock(header,Dock.Top);right.Children.Add(header);
        FrameworkElement view=autoMode?GuidePage():Page();
        view.MaxWidth=autoMode?962:1090;view.HorizontalAlignment=HorizontalAlignment.Stretch;
        view.Margin=autoMode?new Thickness(32,6,32,24):new Thickness(32,11,32,21);
        if(animate)Appear(view);
        scroll=new ScrollViewer{Content=view,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,PanningMode=PanningMode.VerticalOnly,CanContentScroll=false};
        if(motion)EnableWheel(scroll);
        right.Children.Add(scroll);
        if(autoMode)main.Children.Add(right);else main.Children.Add(SplitGrid(Sidebar(),right,218,true));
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
            if(LockedPage(pages[pos])){b.IsEnabled=false;b.ToolTip="Bu işlem için Aygıtlar’dan USB seçin.";ToolTipService.SetShowOnDisabled(b,true);}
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
    void SetMode(bool simple) {
        if(busy || overlay!=null || simple==autoMode)return;
        if(!simple && goal==Aim.Format){
            fs=useCase;unit=0;full=false;reset=NewMedium(disk);partitionStyle=useCase==2?1:0;formatLabel="LUMA";
        }
        string detail=goal==Aim.Format?"format":goal==Aim.Health?"health":goal==Aim.Rescue?"recovery":goal==Aim.Windows?"boot":
            goal==Aim.Protect?"vault":goal==Aim.Backup||goal==Aim.Transfer?"backup":"home";
        if(goal==Aim.Windows){bootMode=0;bootImage=guideIso;bootStyle=disk.Size>=2199023255552L?1:0;profile=new WindowsProfile();}
        if(goal==Aim.Rescue)scanMode=2;
        if(goal==Aim.Backup||goal==Aim.Transfer)backupMode=goal==Aim.Backup?0:2;
        if(goal==Aim.Health)healthMode=0;
        if(goal==Aim.Protect){vaultMode=3;cryptMethod=SupportsBitLocker()?0:2;}
        autoMode=simple;ReadResume("");
        page=simple?"home":detail;ResetGoal();editing=false;
        if(simple && disk!=null && !disk.Usb)ClearSelection();
        if(simple)disks=disks.Where(x=>x.Usb).ToArray();
        if(!previewMode)Preferences.Set("Mode",simple?0:1);
        Draw();
        if(!previewMode && !scanning)Reload();
    }
    FrameworkElement Header() {
        var mode=Segment(new[]{"Tam otomatik","Detaylı"},autoMode?0:1,i=>SetMode(i==0));
        mode.Width=234;mode.VerticalAlignment=VerticalAlignment.Center;mode.HorizontalAlignment=HorizontalAlignment.Left;
        var theme=Tiny(dark?"sun":"moon",dark?"Açık tema":"Koyu tema",Theme);
        var controls=Row(!autoMode&&quests?BadgeButton():null,autoMode?Tiny("settings","Tercihler",GuidePreferences):null,theme,
            Margin(new Border{Background=B("line"),Width=1,Height=20},9,0,9),
            Tiny("min","Küçült",()=>WindowState=WindowState.Minimized),Tiny("max","Boyutu değiştir",Maximize),Tiny("close","Kapat",Close));
        var g=new Grid{Height=72,Background=Brushes.Transparent};
        controls.HorizontalAlignment=HorizontalAlignment.Right;
        if(autoMode) {
            var logo=Row(LoadArt("Logo.xaml",36),Margin(T("Luma",22,"ink",true),10),Margin(T("USB",16,"muted",true),5,4));
            logo.HorizontalAlignment=HorizontalAlignment.Left;
            g.Children.Add(logo);mode.HorizontalAlignment=HorizontalAlignment.Center;
        }
        g.Children.Add(mode);g.Children.Add(controls);g.MouseLeftButtonDown+=Drag;
        return Margin(g,32,0,16);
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
            default:return DevicePage(false);
        }
    }
    FrameworkElement Start(string title,string sub,params FrameworkElement[] items) {
        var stack=Stack(T(title,30,"ink",true),Margin(T(sub,14,"muted",false,true),0,6,0,7));
        foreach(var e in items)if(e!=null)stack.Children.Add(Margin(e,0,14));
        return stack;
    }
}
}
