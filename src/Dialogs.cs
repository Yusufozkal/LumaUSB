using System;
using System.ComponentModel;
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
using System.Windows.Media;
using Microsoft.Win32;

namespace Luma {
partial class Shell {
    void ShowSheet(string title,FrameworkElement body,string icon="info",string color="blue",double width=495) {
        if(overlay!=null) root.Children.Remove(overlay);
        main.IsEnabled=false;
        var header=SplitGrid(SplitGrid(Margin(Tile(icon,color,38),0,0,12),T(title,19,"ink",true,true),0,true),
            busy?Tiny("min","Küçült",()=>WindowState=WindowState.Minimized,30):Tiny("close","Kapat",Dismiss,30));
        var sc=new ScrollViewer{Content=Stack(header,Margin(body,0,19)),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        var box=Box(sc,23,23,"card",false);
        box.MaxWidth=width;box.HorizontalAlignment=HorizontalAlignment.Stretch;box.VerticalAlignment=VerticalAlignment.Center;box.Margin=new Thickness(30);
        box.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=45,ShadowDepth=8,Opacity=.22,Direction=270};
        var layer=new Grid{Background=B("091427",110)};
        layer.Children.Add(box);overlay=layer;root.Children.Add(overlay);
        KeyboardNavigation.SetTabNavigation(layer,KeyboardNavigationMode.Cycle);
        Appear(box,22);
        layer.Focusable=true;layer.Focus();
    }
    bool redrawAfterResult;
    void Dismiss() {
        if(busy)return;
        if(overlay!=null)root.Children.Remove(overlay);
        overlay=null;main.IsEnabled=true;main.Focus();
        if(page=="health" || redrawAfterResult){redrawAfterResult=false;Draw(false);}
        if(refreshPending){detect.Stop();detect.Start();}
    }
    void Error(string message) {
        ShowSheet("İşlem tamamlanamadı",Stack(T(message,14,"muted",false,true),Margin(Btn("Kapat",Dismiss),0,20)),"warn","red");
    }
    void PickDisk() {
        bool inspect=!autoMode && (page=="home" || page=="health");
        var choices=disks.Where(d=>d.Usb || inspect && d.Monitor).ToArray();
        if(loading) {ShowSheet("Aygıtlar aranıyor",T("Tarama bittiğinde aygıtlarınız listelenecek.",14,"muted",false,true),"refresh");return;}
        var s=Stack();
        if(!String.IsNullOrEmpty(scanError))s.Children.Add(Margin(Note(scanError,"orange","warn"),0,0,0,12));
        if(choices.Length==0)s.Children.Add(Margin(T(inspect?"İncelenebilecek bir aygıt bulunamadı.":"Uygun USB bulunamadı. Bir USB bağlayın ve listeyi yenileyin.",14,"muted",false,true),0,0,0,18));
        foreach(var d in choices) {
            s.Children.Add(Margin(T(d.Title,15,"ink",true,true),0,4,0,5));
            s.Children.Add(Margin(T(d.TypeTitle+"   ·   "+(d.Monitor?"Yalnızca inceleme":d.ReadOnly?"Salt okunur":d.Style)+"   ·   Seri sonu  "+SerialHint(d),12.5,"muted"),0,0,0,9));
            bool allowUnlettered=page=="vault" && vaultMode==3 && cryptMethod==1;
            foreach(Part p in d.Parts.Where(x=>x.Ready || allowUnlettered && x.Number>0 && x.Size>=64L*Util.Block).DefaultIfEmpty(null)) {
                s.Children.Add(Margin(PartitionRow(d,p),0,0,0,8));
            }
            s.Children.Add(new Border{Height=9});
        }
        s.Children.Add(EqualGrid(10,Btn("Yenile",()=>{Dismiss();Reload();},"refresh","soft"),Btn("Kapat",Dismiss)));
        if(scanError!="" && !admin)s.Children.Add(Margin(Btn("Yönetici olarak aç",Elevate,"shield","tint"),0,10));
        ShowSheet(inspect?"Aygıt seç":"USB seç",s,"format","blue",530);
    }
    void Elevate() {
        try {
            var psi=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,ElevationArgs()){ UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory };
            using(var proc=Process.Start(psi)) if(proc!=null) Close();
        } catch(Win32Exception e) {if(e.NativeErrorCode==1223) Dismiss();else Error(e.Message);}
    }
    bool Need(bool partition=false,bool write=false,bool elevated=false) {
        if(loading||disk==null) {PickDisk();return false;}
        if(!disk.Usb && (autoMode || !disk.Monitor || page!="health" || write || partition)){Error("Bu disk yalnızca sağlık bilgileri için incelenebilir.");return false;}
        if(autoMode && goal!=Aim.None && !Available(disk,volume).Contains(goal)){ResetGoal();Draw();Error("Aygıtın durumu değişti. İşlemi tekrar seçin.");return false;}
        if(partition && (volume==null||!volume.Ready)) {Error("Bu işlem için sürücü harfi atanmış bir bölüm seçin.");return false;}
        disk.Check(partition?volume:null,write);
        if(elevated && !admin) {
            ShowSheet("Yönetici izni gerekiyor",Stack(T("Windows bu işlem için yönetici izni istiyor. Uygulama yeniden açılacak. Aynı aygıtı ve gerekiyorsa dosyaları yeniden seçin. Ayarları kontrol edin. Hiçbir işlem kendiliğinden başlamaz.",14,"muted",false,true),
                Margin(EqualGrid(10,Btn("Vazgeç",Dismiss,null,"soft"),Btn("Yeniden aç",Elevate,"shield")),0,18)),"shield");
            return false;
        }
        return true;
    }
    void Confirm(string title,string detail,bool whole,Func<Job,string> work) {
        Disk target=disk;Part part=volume;
        if(target==null || !target.Writable || !whole && (part==null || !part.Ready || !target.Parts.Contains(part)))throw new IOException("Yazılabilir bir USB seçin.");
        var who=Stack(T(target.Title,15,"ink",true,true),Margin(T((whole?"Tüm disk  ·  "+target.Parts.Length+" bölüm  ·  "+target.Letters:volume.Title+"  ·  "+Util.Bytes(volume.Size))+
           (String.IsNullOrWhiteSpace(target.Serial)?"":"\nSeri numarası  "+target.Serial),13,"muted",false,true),0,5));
        var input=Field("","Onay metni");
        var yes=Btn("Verileri sil ve başlat",()=>{ if(refreshPending || loading || disk!=target || volume!=part || !target.Writable){Error("Aygıtlar değişti. Listeyi yenileyip işlemi yeniden kontrol edin.");return;}
            if(input.Text==target.Challenge)Run(title,work,false,true); },"warn","danger");
        yes.IsEnabled=false;
        input.TextChanged+=(s,e)=>yes.IsEnabled=input.Text==target.Challenge;
        ShowSheet(title,Stack(Box(who,15,14,"soft",false),Margin(T(detail,14,"muted",false,true),0,14),
            Margin(Note(whole?"Bu USB’deki tüm bölümler ve dosyalar silinecek. Devam etmeden önce yedeğinizi kontrol edin.":"Seçili bölümdeki tüm dosyalar silinecek. Devam etmeden önce yedeğinizi kontrol edin.","red","warn"),0,14),
            Margin(Labelled("Onaylamak için aynen  "+target.Challenge+"  yazın",input),0,17),
            Margin(SplitGrid(Margin(Btn("Vazgeç",Dismiss,null,"soft"),0,0,10),yes),0,17)),"warn","red",530);
        input.Focus();
    }
    async void Run(string title,Func<Job,string> work,bool cancellable=true,bool reload=false,Surface live=null,int mission=-1,string rescueImage=null) {
        if(busy)return;
        busy=true;
        var cts=new CancellationTokenSource();
        var label=T("Hazırlanıyor…",14,"muted",false,true);
        var percent=T("",14,"blue",true);
        var progress=new ProgressBar{Minimum=0,Maximum=1,Height=6,Foreground=B("btn"),Background=B("soft"),BorderThickness=new Thickness(0),IsIndeterminate=true};
        var cancel=Btn("Durdur",()=>cts.Cancel(),null,"soft");cancel.Click+=(s,e)=>{cancel.IsEnabled=false;label.Text="Durduruluyor…";};
        var time=T("00:00",13,"muted");
        var watch=Stopwatch.StartNew();
        var tick=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        tick.Tick+=(s,e)=>time.Text=watch.Elapsed.ToString(@"hh\:mm\:ss");tick.Start();
        var job=new Job{Stop=cts.Token};
        ShowSheet(title,Stack(SplitGrid(Margin(label,0,0,10),percent),Margin(progress,0,15,0,9),time,
            live==null?null:Margin(SurfacePanel(null,true,job),0,12),
            Margin(T("İşlem boyunca aygıtı bağlı tutun ve bilgisayarı kapatmayın.",13,"muted",false,true),0,16),
            cancellable?Margin(cancel,0,16):null),"refresh","blue",live==null?495:610);
        job.Progress=(value,status)=>Dispatcher.BeginInvoke(new Action(()=>{
            if(!busy)return;
            label.Text=status;progress.IsIndeterminate=value<0;
            percent.Text=value<0?"":Math.Floor(value*100)+"%";
            if(value>=0)progress.Value=value;
        }));
        string result;bool ok=false,aborted=false;
        try {result=await Task.Run(()=>{
            uint prior=Awake(0x80000001);
            try{return work(job);}finally{if(prior!=0)Awake(prior);}
        });ok=true;}
        catch(OperationCanceledException) {result="İşlem isteğinizle durduruldu. Tamamlanan dosyalar varsa korundu.";aborted=true;}
        catch(Exception e){result=e.Message+(reload?"\n\nİşlem yarıda kalmış olabilir. Aygıtın durumunu kontrol edin.":"");}
        finally {busy=false;cts.Dispose();tick.Stop();watch.Stop();}
        if(disk!=null && AtRisk(disk))alerts.Add(disk.Key);
        if(ok && job.Editions!=null){EditionSheet(job.Editions,job.Notice);return;}
        if(reload){ClearSelection();refreshPending=true;}
        redrawAfterResult=autoMode||reload;
        if(autoMode && ok && goal!=Aim.Health)ResetGoal();
        var stack=Stack(T(result,14,"ink",false,true),Margin(T("Süre  ·  "+watch.Elapsed.ToString(@"hh\:mm\:ss"),13,"muted"),0,13));
        bool earned=ok && String.IsNullOrEmpty(job.Notice) && Earn(mission);
        if(ok && rescueImage!=null){
            var original=disk;
            stack.Children.Add(Margin(Note("Şimdi kopyada JPEG, PNG, PDF ve ZIP dosyalarını arayabilirsiniz. "+searchNote),0,12));
            stack.Children.Add(Margin(Btn("Kopyada dosya ara",()=>BeginSearch(rescueImage,original),"recovery"),0,10));
        }
        if(earned)stack.Children.Add(AwardPanel(mission));
        if(job.TextReport!=null && job.ReportTarget!=null)
            stack.Children.Add(Margin(Btn("Raporu kaydet",()=>ExportReport(job.TextReport,job.ReportTarget),"file","tint"),0,12));
        if(!String.IsNullOrEmpty(job.Folder) && Directory.Exists(job.Folder))stack.Children.Add(Margin(Btn("Klasörü göster",()=>Explore(job.Folder),"folder","soft"),0,14));
        if(!String.IsNullOrEmpty(job.Digest)) {
            var button=Btn("SHA-256 değerini kopyala",()=>Clipboard.SetText(job.Digest),"copy","soft");
            button.Click+=(s,e)=>button.Content=T("Kopyalandı",14,"green",true);
            stack.Children.Add(Margin(button,0,10));
        }
        if(title=="Disk sağlığı" && ok && reading!=null && reading.Count==0) {
            if(!admin)stack.Children.Add(Margin(Btn("Yönetici olarak aç",Elevate,"shield","tint"),0,10));
            stack.Children.Add(Margin(Btn("Ölçüm ayrıntıları",SensorHelp,"info","soft"),0,10));
        }
        stack.Children.Add(Margin(Btn("Tamam",()=>{Dismiss();if(reload)Reload();}),0,14));
        bool warning=ok && !String.IsNullOrEmpty(job.Notice);
        ShowSheet(warning?job.Notice:ok?"İşlem tamamlandı":aborted?"Durduruldu":"İşlem tamamlanamadı",stack,ok&&!warning?"check":"warn",warning||aborted?"orange":ok?"green":"red",530);
        if(earned)BadgeBurst();
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll",EntryPoint="SetThreadExecutionState")]
    static extern uint Awake(uint flags);
    static void Explore(string folder) {
        if(!Directory.Exists(folder))throw new IOException("Klasör bulunamadı.");
        Process.Start(new ProcessStartInfo(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"\""+folder+"\""){UseShellExecute=true});
    }
    string SelectFile(string filter) {
        var dlg=new OpenFileDialog{CheckFileExists=true,Filter=filter,Multiselect=false,Title="Dosya seç"};
        return dlg.ShowDialog(this)==true?dlg.FileName:null;
    }
    string SaveTo(string name,string ext) {
        var save=new SaveFileDialog{Title="Yeni dosyayı kaydet",FileName=name,AddExtension=true,DefaultExt=ext,Filter=ext.ToUpperInvariant()+" dosyası|*."+ext,OverwritePrompt=false};
        if(save.ShowDialog(this)!=true)return null;
        if(File.Exists(save.FileName))throw new IOException("Var olan dosyalar korunur. Lütfen başka bir isim seçin.");
        if(!save.FileName.EndsWith("."+ext,StringComparison.OrdinalIgnoreCase))throw new IOException("Dosya uzantısı ."+ext+" olmalı.");
        return save.FileName;
    }
    string Folder(string title) {
        using(var picker=new System.Windows.Forms.FolderBrowserDialog{Description=title,ShowNewFolderButton=true})
            return picker.ShowDialog(new DialogOwner(new WindowInteropHelper(this).Handle))==System.Windows.Forms.DialogResult.OK?picker.SelectedPath:null;
    }
    class DialogOwner:System.Windows.Forms.IWin32Window {
        public IntPtr Handle{get;private set;}
        public DialogOwner(IntPtr h){Handle=h;}
    }
}
}
