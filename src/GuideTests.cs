#if TEST
using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using System.Diagnostics;
using System.Windows.Automation;
using System.Windows.Controls;
namespace Luma {
partial class Shell {
    static Disk Demo(int number,string media,string name,string letter,long gb,bool local=false,bool system=false) {
        long size=gb*1000000000;
        var p=new Part{Letter=letter,Label=system?"Windows":media=="HDD"?"Arşiv":media=="SSD"?"Projeler":"GEZİ",Number=1,Size=size-1048576,Capacity=size-3145728,Free=size*37/100,Fs=local?"NTFS":"exFAT"};
        return new Disk{Bus=local?media=="SSD"?"NVMe":"SATA":"USB",Media=media,Id=number,Size=size,Key="TEST-"+number,Name=name,Layout="TEST-"+number,Serial="ÖRNEK-000"+number,Sector=512,
            Monitor=local,SystemDisk=system,ReadOnly=local,Style=media==""?"MBR":"GPT",Health="Healthy",Parts=new[]{p}};
    }
    bool HasControl(string name) {
        root.Measure(new Size(1120,766));root.Arrange(new Rect(0,0,1120,766));root.UpdateLayout();
        return FindVisual<Button>(overlay??main).Any(b=>AutomationProperties.GetName(b)==name);
    }
    void FailsSafely(Action action,string test){
        try{action();}catch(IOException){UiCheck(true,test);return;}
        UiCheck(false,test);
    }
    void InteractGuide(string dir){
        admin=false;dark=false;ApplyStyle(0);ClearSelection();autoMode=false;page="home";
        var stick=Demo(83,"","Test USB","U",32);
        var ssd=Demo(82,"SSD","Test SSD","T",500);
        var hdd=Demo(81,"HDD","Test HDD","S",1000);
        var system=Demo(80,"SSD","Test Windows","R",512,true,true);
        var local=Demo(84,"HDD","Test SATA","V",2000,true);
        var all=new Reply{Disks=new[]{system,hdd,ssd,stick,local}};
        AcceptInventory(all,"",null,null,-1);Draw();
        UiCheck(disks.Length==5 && HasControl("Disk 80 seç") && HasControl("Disk 84 seç"),"Detailed mode shows USB, NVMe and SATA");
        Touch("Disk 80 seç");
        UiCheck(disk==system && !disk.Writable && !disk.CanScan && !HasControl("Güvenle çıkar"),"System disk selected for inspection only");
        foreach(string op in new[]{"Önyükleme","Biçimlendir","Şifreleme","Yedekleme","Kurtarma","Araçlar"})UiCheck(!Locate(op).IsEnabled,"Protected disk disables "+op);
        Touch("Disk sağlığı");
        UiCheck(HasControl("Sağlık verilerini oku") && !HasControl("Bad sektör taraması") && !HasControl("Dosya sistemi") && !HasControl("Onarım"),"System disk offers sensors only");
        Nav("format");UiCheck(overlay!=null && page=="health","Keyboard navigation cannot unlock internal disk writes");Dismiss();
        FailsSafely(()=>Confirm("Test","",true,j=>"never"),"Confirmation rejects protected disk");
        FailsSafely(()=>local.Check(null,true),"C# disallows SATA writes");
        FailsSafely(()=>Storage.Call("rename",local,null,false),"Read flag cannot bypass internal disk command policy");
        var badBus=Demo(87,"","Unknown connection","Y",32);badBus.Bus=null;
        FailsSafely(()=>badBus.Check(null,true),"Unknown bus cannot be a write target");
        UiCheck(!badBus.Usb && !badBus.CanScan && Available(badBus,null).Count==0,"Unidentified connection fails closed");
        Touch("Değiştir");Touch(local.Parts[0].Title);
        UiCheck(disk==local && disk.CanScan && HasControl("Bad sektör taraması") && !HasControl("Onarım"),"Complete non-system SATA supports read-only scanning");
        Touch("Bad sektör taraması");Touch("Hızlı tara");UiCheck(HasControl("Yeniden aç"),"SATA scan requires elevation");Touch("Vazgeç");
        local.Partial=true;Draw();UiCheck(healthMode==0 && !disk.CanScan && !HasControl("Bad sektör taraması"),"Incomplete partition data disables sector access");local.Partial=false;
        Touch("Tam otomatik");
        UiCheck(autoMode && disk==null && disks.Length==3 && !HasControl("Disk 84 seç") && !HasControl("Şifreleme"),"Guided switch clears internal targets and sidebar");
        AcceptInventory(all,"",null,null,-1);Select(system,system.Parts[0]);UiCheck(disks.All(x=>x.Usb) && disk==null,"Automatic inventory filters internal disks even on direct selection");
        Touch("Disk 81 seç");
        UiCheck(Available(disk,volume).First()==Aim.Backup && !HasControl("Windows USB’si hazırla") && HasControl("Klasör aktar"),"HDD prioritizes backup and file transfer");
        Touch("Dosyalarımı yedekle");UiCheck(goal==Aim.Backup && !busy && HasControl("Konum seç ve yedekle"),"Backup preview makes no file changes");
        Touch("Geri");Touch("Geri");Touch("Disk 82 seç");
        UiCheck(Available(disk,volume).First()==Aim.Health && !HasControl("Türü belirt") && !HasControl("Windows USB’si hazırla"),"USB SSD uses reported media type");
        Touch("Biçimlendir");
        UiCheck(goal==Aim.Format && !HasControl("Eski cihazlar") && !HasControl("Tam  ·  Uzun biçimlendirme"),"Large SSD avoids unsupported FAT32 and full writes");
        Touch("Geri");Touch("Geri");Touch("Disk 83 seç");
        UiCheck(disk==stick && HasControl("Windows USB’si hazırla") && HasControl("Türü belirt"),"USB options for an unknown media type");
        Touch("Türü belirt");Touch("Harici HDD");
        UiCheck(mediaChoice=="HDD" && stick.Media=="" && stick.Usb && !HasControl("Windows USB’si hazırla"),"Manual hint only changes guided presentation");
        Touch("Türü değiştir");Touch("Harici SSD");
        UiCheck(mediaChoice=="SSD" && !busy && goal==Aim.None,"Manual SSD hint never starts an operation");
        Touch("Geri");Touch("Disk 83 seç");UiCheck(mediaChoice=="","Hint discarded on device change");
        Touch("Windows USB’si hazırla");
        UiCheck(goal==Aim.Windows && HasControl("Yönetici olarak aç") && !HasControl("Windows ISO dosyasını seçin"),"Guided ISO asks for elevation before collecting a path");
        admin=true;Draw();
        UiCheck(goal==Aim.Windows && !Locate("İşlemi gözden geçir").IsEnabled && guideIso=="","Windows review requires a fresh ISO");
        guideIso=@"C:\not-transferred\do-not-share.iso";
        string request=ElevationArgs();
        UiCheck(request.StartsWith("guide 4,") && !request.Contains("iso") && !request.Contains(stick.Key),"Elevation omits ISO paths and identity text");
        AllDevices();ReadResume(request.Split(' ')[1]);Draw();
        UiCheck(disk==null && goal==Aim.None && guideIso=="" && !busy,"Elevation has no selected device or ISO");
        Touch("Disk 83 seç");UiCheck(goal==Aim.Windows && guideIso=="" && !busy && overlay==null,"Re-selecting a matching device restores only the form");
        admin=false;Touch("Geri");Touch("Biçimlendir");Touch("Eski cihazlar");
        request=ElevationArgs();AllDevices();ReadResume(request.Split(' ')[1]);Touch("Disk 82 seç");
        UiCheck(goal==Aim.None && disk==ssd && resumeGoal==Aim.None,"Mismatched disk drops elevated state");
        AllDevices();ReadResume("5,2,0,short");UiCheck(resumeGoal==Aim.None,"Invalid resume argument ignored");
        ReadResume(request.Split(' ')[1]);Touch("Disk 83 seç");
        UiCheck(goal==Aim.Format && !busy && overlay==null && !full && unit==0,"Safe format form resumes with no destructive permission");
        UiCheck(AutoFileSystem=="FAT32" && !busy && overlay==null,"Guided legacy format constrained to compatible size");
        Touch("Yalnız Windows");UiCheck(AutoFileSystem=="NTFS","Windows-only recommendation");
        Touch("Karışık kullanım");UiCheck(AutoFileSystem=="exFAT","Mixed-use recommendation");
        Touch("Ayırma birimi nedir?");Touch("Film ve ISO");
        UiCheck(!HasControl("Öneriyi uygula") && HasControl("Anladım") && unit==0,"Automatic help keeps default cluster size");
        Touch("Anladım");Touch("İşlemi gözden geçir");UiCheck(!busy && HasControl("Yeniden aç"),"Automatic format requires elevation");Touch("Vazgeç");
        admin=true;Touch("İşlemi gözden geçir");UiCheck(!Locate("Verileri sil ve başlat").IsEnabled && !busy,"Guided format requires typed confirmation");
        var input=FindVisual<TextBox>(overlay).Single();input.Text="SİL 82";UiCheck(!Locate("Verileri sil ve başlat").IsEnabled,"Guided format rejects another disk number");
        input.Text=disk.Challenge;UiCheck(Locate("Verileri sil ve başlat").IsEnabled && !busy,"Guided phrase never starts formatting");
        Touch("Vazgeç");admin=false;
        bool called=false;Confirm("Test","",true,j=>{called=true;return "";});
        Locate("Verileri sil ve başlat");FindVisual<TextBox>(overlay).Single().Text=disk.Challenge;refreshPending=true;
        Touch("Verileri sil ve başlat");UiCheck(overlay!=null && !busy && !called,"Pending device arrival/removal invalidates confirmation");refreshPending=false;Dismiss();
        Touch("Yalnız Windows");Touch("Detaylı");
        UiCheck(!autoMode && page=="format" && fs==1 && !full && unit==0 && disk==stick,"Detailed switch carries over safe plan options");
        Touch("Ayırma birimi nedir?");Touch("Küçük dosyalar");Touch("Öneriyi uygula");
        UiCheck(unit==1 && overlay==null && !busy && !full,"NTFS small-file recommendation applies without writing");
        Touch("exFAT");Touch("Ayırma birimi nedir?");Touch("Film ve ISO");Touch("Öneriyi uygula");
        UiCheck(unit==5 && clusters[unit]==65536 && !busy,"Large-file exFAT recommendation");
        Touch("Ayırma birimi nedir?");Touch("Anladım");UiCheck(unit==5,"Dismiss keeps current unit");
        Touch("Ayırma birimi nedir?");Touch("Öneriyi uygula");UiCheck(unit==0,"Mixed-use returns to Windows default");
        Touch("FAT32");UiCheck(!HasControl("64 KiB") && !HasControl("128 KiB"),"Only supported size choices shown for FAT32");
        UiCheck(Enumerable.Range(1,6).Select(i=>Occupied(5,clusters[i]/1024)).SequenceEqual(new[]{8,8,16,32,64,128}),"5 KiB example calculation");
        UiCheck(UnitSuggestion("FAT32",1,128L*1024*1024)==0 && UnitSuggestion("exFAT",2,0)==0 && UnitSuggestion("NTFS",1,1L<<44)==0,"Unknown or extreme sizes favor defaults");
        AcceptInventory(all,"",stick.Key,stick.Layout,1);Draw();Touch("Değiştir");
        UiCheck(!HasControl(system.Parts[0].Title) && !HasControl(local.Parts[0].Title) && HasControl(hdd.Parts[0].Title),"Write picker excludes direct connections");
        Dismiss();Touch("Araçlar");UiCheck(!HasControl("Bad sektör") && !HasControl("Aygıt"),"No duplicate tools");
        Touch("Yedekleme");UiCheck(!HasControl("Kurtarma imajı") && !HasControl("Önyüklemeye git"),"Backup only lists backup operations");
        Touch("Tam otomatik");Touch("Biçimlendir");
        var changed=Demo(83,"","Test USB","U",32);changed.Layout="CHANGED";
        AcceptInventory(new Reply{Disks=new[]{changed}},"",stick.Key,stick.Layout,1);Draw();
        UiCheck(disk==null && goal==Aim.None && lastResult!="" && !busy,"Changed partition table clears guided proposal");
        var extra=new Part{Number=2,Letter="Z",Label="Second",Size=1024*Util.Block,Capacity=1023*Util.Block,Fs="NTFS"};
        stick.Parts=new[]{stick.Parts[0],extra};
        AcceptInventory(all,"",null,null,-1);Draw();Touch("Disk 83 seç");
        UiCheck(disk==null && overlay!=null && HasControl(extra.Title),"Explicit choice for multiple partitions");
        Touch(extra.Title);UiCheck(volume==extra && !HasControl("Windows USB’si hazırla") && HasControl("Biçimlendir"),"Multi-volume format is scoped to one partition");
        stick.ReadOnly=true;Draw();
        UiCheck(Available(stick,extra).SequenceEqual(new[]{Aim.Rescue,Aim.Health,Aim.Backup}) && !HasControl("Biçimlendir"),"Read-only hides all writing actions");
        stick.ReadOnly=false;stick.Health="Warning";Draw();
        UiCheck(!HasControl("Biçimlendir") && Available(disk,volume).First()==Aim.Rescue,"Health alert puts recovery first");
        stick.Health="Healthy";reading=new Health{Device=stick,S=new Sensors{ReadErrors=1}};
        UiCheck(!Available(stick,extra).Contains(Aim.Transfer),"SMART warning blocks automatic writes");
        reading=null;surface=new Surface{Key=stick.Key,Bad=1};UiCheck(AtRisk(stick),"Bad sector found in session blocks automatic writes");
        AllDevices();ChooseDisk(stick);Touch(extra.Title);
        UiCheck(!HasControl("Biçimlendir"),"Remember detected risk after reselecting the same drive");
        var raw=Demo(85,"","Empty","B",32);raw.Parts=new Part[0];raw.Style="RAW";
        UiCheck(Available(raw,null).Contains(Aim.Format) && !Available(raw,null).Contains(Aim.Backup),"Empty raw device offers explicit initialization");
        raw.Style="GPT";UiCheck(!Available(raw,null).Contains(Aim.Format),"Unrecognized GPT partitions never invite a reset");
        raw.Parts=new[]{new Part{Letter="B",Fs="RAW",Size=raw.Size}};
        UiCheck(!Available(raw,raw.Parts[0]).Contains(Aim.Format),"Unreadable volume treated as a recovery candidate");
        GuideBack();Touch("Tercihler");Touch("Orkide");Touch("Bitti");
        UiCheck(palette==1 && overlay==null && autoMode,"Preferences available without sidebar");
    }
    void DesignGuide(string dir) {
        var stick=Demo(3,"","USB Bellek","G",32);
        var ssd=Demo(2,"SSD","Taşınabilir SSD","F",500);
        var hdd=Demo(1,"HDD","Harici HDD","E",1000);
        var system=Demo(0,"SSD","NVMe SSD","C",512,true,true);
        var local=Demo(4,"HDD","SATA HDD","D",2000,true,false);
        ClearSelection();page="home";autoMode=true;disks=new Disk[0];Draw();
        Capture(dir,"guide-empty");
        disks=new[]{stick,ssd,hdd};Draw();Capture(dir,"guide");Capture(dir,"guide-small",860,570);
        dark=true;Draw();Capture(dir,"guide-dark");dark=false;
        ChooseDisk(stick);Capture(dir,"actions");Capture(dir,"actions-small",860,570);
        foreach(var action in Available(stick,volume)){
            admin=action==Aim.Windows;SetGoal(action);Capture(dir,"plan-"+action);admin=false;
            if(action==Aim.Format){UnitHelp();Capture(dir,"auto-help");Dismiss();Capture(dir,"plan-small",860,570);}
            GuideBack();
        }
        ChooseDisk(ssd);Capture(dir,"ssd");SetGoal(Aim.Transfer);Capture(dir,"plan-Transfer");
        dark=true;ChooseDisk(hdd);Capture(dir,"hdd");
        hdd.Health="Warning";Draw();Capture(dir,"caution");
        dark=false;hdd.Health="Healthy";AllDevices();SetMode(false);
        disks=new[]{stick,ssd,system,local};Draw();Capture(dir,"all-devices");
        ChooseDisk(system);Capture(dir,"protected");Nav("health");Capture(dir,"protected-health");
        Nav("home");AllDevices();ChooseDisk(stick);Nav("format");Capture(dir,"units");
        UnitAdvice(1);Capture(dir,"units-help");Capture(dir,"units-small",860,570);Dismiss();
        dark=true;Draw();UnitAdvice(2);Capture(dir,"units-dark");Dismiss();
    }
}
}
#endif
