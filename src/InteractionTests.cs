#if TEST
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Luma {
partial class Shell {
    static IEnumerable<T> FindVisual<T>(DependencyObject parent) where T:DependencyObject {
        if(parent==null)yield break;
        if(parent is T)yield return (T)parent;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
            foreach(var child in FindVisual<T>(VisualTreeHelper.GetChild(parent,i)))yield return child;
    }
    Button Locate(string name) {
        Tests.Render(root,1120,766);
        var result=FindVisual<Button>(overlay??main).FirstOrDefault(b=>AutomationProperties.GetName(b)==name);
        if(result==null)throw new Exception("Missing control: "+name);
        return result;
    }
    void Touch(string name) {
        var b=Locate(name);
        if(!b.IsEnabled)throw new Exception("Disabled: "+name);
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));
    }
    void UiCheck(bool success,string test) {
        if(!success)throw new Exception("FAILED "+test); Console.WriteLine("PASS "+test);
    }
    internal void Interact(string dir) {
        admin=false;
        var p=new Part{Number=1,Letter="R",Size=16*Util.Block,Capacity=16*Util.Block,Free=8*Util.Block,Fs="exFAT",Label="TEST"};
        var d=new Disk{Bus="USB",Id=42,Name="Sanal aygıt",Size=p.Size,Parts=new[]{p},Health="Healthy",Layout="FAKE",Key="FAKE",Serial="TEST",Style="MBR",Sector=512};
        disks=new[]{d};
        Draw();
        Touch("Disk 42 seç");UiCheck(disk==d && volume==p,"Device chooser");
        UiCheck(Won==1 && !Earn(LinkBadge) && Won==1,"First connection earns once");
        Touch("Görevler ve rozetler");Touch("Parmak izi");UiCheck(page=="tools" && tool==1 && !busy,"Mission opens page without automatic job");
        Touch("Biçimlendir");Touch("Tam  ·  Uzun biçimlendirme");
        Touch("NTFS");Touch("8 KiB");
        UiCheck(full && fs==1 && unit==2,"Format controls");
        Touch("İşlemi gözden geçir");UiCheck(Locate("Yeniden aç")!=null,"Admin required before format");
        Touch("Vazgeç");
        bool action=false;
        Confirm("Test","Simülasyon",true,j=>{action=true;return "";});
        var accept=Locate("Verileri sil ve başlat");var input=FindVisual<TextBox>(overlay).Single();
        UiCheck(!accept.IsEnabled && !action,"Confirmation starts disabled");
        input.Text="SİL 41"; UiCheck(!accept.IsEnabled && !action,"Wrong disk number blocked");
        input.Text=d.Challenge;UiCheck(accept.IsEnabled && !action,"Correct phrase requires second click");
        Touch("Vazgeç");UiCheck(!action && overlay==null,"Cancel never starts write");
        Touch("Disk sağlığı");Touch("Bad sektör taraması");Touch("Tam yüzey taraması");
        UiCheck(page=="health" && healthMode==1 && surfaceMode==1,"Surface scan navigation");
        Touch("Tam taramayı başlat");UiCheck(Locate("Yeniden aç")!=null,"Physical scan requires elevated UI");Touch("Vazgeç");
        string saved=ViewOptions();healthMode=0;surfaceMode=0;ReadViewOptions(saved);
        UiCheck(healthMode==1 && surfaceMode==1,"Preserve health tab on elevation");
        var sample=new Surface();
        Run("Test taraması",j=>{
            var stream=new Tests.DiagnosticStream{FailedOffset=3102*512,SlowRead=true};
            sample.Read(stream,stream.Length,512,false,j);
            surface=sample;
            j.TextReport=sample.Report(d);j.ReportTarget=d;
            j.Notice="Tarama uyarıları";
            return sample.Summary;
        },true,false,sample);
        UiCheck(busy && !main.IsEnabled,"Navigation disabled during scan");
        Capture(dir,"scan-active");
        var timer=Stopwatch.StartNew();
        while(busy && timer.ElapsedMilliseconds<5000) {
            Dispatcher.CurrentDispatcher.Invoke(new Action(()=>{}),DispatcherPriority.ApplicationIdle);
            Thread.Sleep(10);
        }
        UiCheck(!busy && surface!=null && surface.Bad==1 && Locate("Raporu kaydet")!=null,"Live asynchronous scan and report");
        Touch("Tamam");
        UiCheck(overlay==null && main.IsEnabled && Locate("Raporu kaydet")!=null,"Report retained on health page");
        Touch("Dosya sistemi");UiCheck(healthMode==2 && Locate("Dosya sistemini denetle")!=null,"Read-only check accessible");
        Touch("Onarım");Touch("Bozuk kümeleri ayır");
        UiCheck(healthMode==3 && repairMode==1 && Locate("Onarımı gözden geçir")!=null,"Repair requires explicit action");
        Touch("Onarımı gözden geçir");UiCheck(Locate("Yeniden aç")!=null,"Repair requests admin");Touch("Vazgeç");
        ConfirmRepair(true);
        var go=Locate("Onarımı başlat");input=FindVisual<TextBox>(overlay).Single();
        input.Text=d.Challenge;UiCheck(!go.IsEnabled,"Erase phrase never authorizes repair");
        input.Text="ONAR 43";UiCheck(!go.IsEnabled,"Repair wrong disk number blocked");
        input.Text="ONAR 42";UiCheck(go.IsEnabled && !busy,"Correct phrase does not launch repair automatically");
        Touch("Vazgeç");UiCheck(!busy && overlay==null,"Repair cancellation");
        Touch("Ayarlar");Touch("Koyu");UiCheck(dark,"Dark appearance");
        Touch("Açık");UiCheck(!dark,"Light appearance");
        Touch("Şifreleme");Touch("Kasayı aç");UiCheck(vaultMode==2,"Vault open action");
        Touch("Yedekleme");Touch("USB’ye kopyala");UiCheck(backupMode==2,"Copy to USB mode");
        Touch("Kurtarma");Touch("İmaj dosyasını tara");Touch("Kurtarma imajı al");UiCheck(scanMode==2 && page=="recovery" && Locate("Kurtarma imajı oluştur")!=null,"Rescue image is in recovery");
        Touch("Önyükleme");Touch("Ham imaj  ·  IMG / ISO");UiCheck(page=="boot" && bootMode==1,"Image restore mode");
        Touch("Windows ISO  ·  UEFI");Touch("Özelleştir");Touch("Türkiye ayarları");Touch("Yerel kurulum tercihi");
        UiCheck(profile.Turkish && profile.Local && !profile.Private && editing,"Windows ISO profile switches");
        profile.Computer="LUMA-DESK";profile.Index=2;profile.Extra=@"C:\NotTransferred";
        string savedProfile=ViewOptions();
        profile=new WindowsProfile();editing=false;ReadViewOptions(savedProfile);
        UiCheck(editing && profile.Turkish && profile.Local && profile.Computer=="LUMA-DESK" && profile.Extra=="" && profile.Index==2,"Elevation restores profile but not paths");
        EditionSheet(new SortedDictionary<int,string>{{1,"Örnek Home"},{2,"Örnek Pro"}},null);
        Touch("Örnek Home");UiCheck(profile.Index==1 && editing && !busy,"Edition selection updates ISO profile only");
        Touch("USB ayarlarına dön");UiCheck(!editing && !busy,"ISO profile returns to boot screen");
        Touch("Şifreleme");Touch("USB’yi şifrele");Touch("USB içerik kasası");UiCheck(vaultMode==3 && cryptMethod==2,"USB encrypted archive option");
        Touch("BitLocker");UiCheck(cryptMethod==0,"BitLocker selector");
        Touch("VeraCrypt");UiCheck(cryptMethod==1 && !busy,"VeraCrypt selector");
        var hiddenPart=new Part{Number=3,Size=100*Util.Block,Fs="",Letter=""};d.Parts=new[]{p,hiddenPart};
        Touch("Değiştir");Touch("Bölüm 3  ·  Harfsiz");UiCheck(volume==hiddenPart && !busy,"VeraCrypt unlettered partition selectable");
        Select(d,p);
        Touch("Disk sağlığı");UiCheck(healthMode==3,"Return to previously selected repair tab");Touch("Bölüm dışında bırak");
        UiCheck(!Locate("Planı onayla").IsEnabled,"Cannot repartition without matching full scan");
        Touch("Tam taramaya git");UiCheck(surfaceMode==1 && healthMode==1 && !busy,"Isolation links to scan without auto-start");
        Touch("Ayarlar");Touch("Nane");UiCheck(palette==2,"Change palette");
        Touch("Görevler ve XP");UiCheck(!quests && !Earn(CopyBadge) && Won==1,"Disabled missions grant nothing");
        Touch("Görevler ve XP");UiCheck(quests && Earn(DigestBadge) && Level==1,"Unlock level exactly once");
        for(int i=0;i<8;i++)Earn(i);
        UiCheck(Won==8 && Level==4 && LevelTitle.Contains("200 XP"),"Maximum XP and level");
        InteractGuide(dir);
    }
}
}
#endif
