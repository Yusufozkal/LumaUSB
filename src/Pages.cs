using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Luma {
partial class Shell {
    string formatLabel="LUMA", rename="", bootImage="", vaultPath="", scanPath="", hashPath="", checkHash="";
    bool reset,full;
    int fs,unit,partitionStyle,bootStyle,bootMode,vaultMode=3,backupMode,scanMode=0,tool;
    readonly string[] formats={"exFAT","NTFS","FAT32"};
    readonly int[] clusters={0,4096,8192,16384,32768,65536,131072};
    const string imageFilter="Disk imajları|*.img;*.bin;*.dd;*.raw;*.iso|Tüm dosyalar|*.*";
    FrameworkElement PanelOf(params FrameworkElement[] elements) {
        var s=Stack();
        foreach(var e in elements) if(e!=null) s.Children.Add(Margin(e,0,s.Children.Count==0?0:17));
        return Box(s,21);
    }
    FrameworkElement Target(bool whole,string label="Hedef") {
        string desc=disk==null?"Yukarıdan bir USB seçin":whole?disk.Title:(volume==null?"Harfsiz disk":volume.Title+"  ·  "+volume.Fs+"  ·  "+Util.Bytes(volume.Size));
        var lines=Stack(T(label+"  ·  "+(whole?"Tüm disk":"Seçili bölüm"),12.5,"muted",true),Margin(T(desc,15,"ink",true),0,3));
        var b=Clickable(SplitGrid(Margin(Tile("format","blue",38),0,0,13),lines,0,true),PickDisk,"USB seç");
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        return SplitGrid(b,Margin(Btn(disk==null?"USB seç":"Değiştir",PickDisk,"down","soft",39),10));
    }
    FrameworkElement BottomAction(string label,Action action,string icon,string helper=null) {
        var b=Btn(label,action,icon);
        return SplitGrid(Margin(T(helper??"",12.5,"muted",false,true),0,0,15),b);
    }
    FrameworkElement BootPage() {
        if(editing)return Studio();
        bool win=bootMode==0;
        var pick=FileRow(bootImage,win?"Windows ISO dosyasını seçin":"IMG, hibrit ISO, DD, RAW veya BIN seçin",()=>{
            var path=SelectFile(win?"Windows ISO|*.iso":imageFilter);if(path!=null){bootImage=path;profile.Index=0;Draw(false);}
        });
        var inspect=Btn("İmajı incele",()=>Run("İmaj analizi",j=>Boot.Inspect(bootImage,j),mission:InspectBadge),"hash","soft");
        inspect.IsEnabled=bootImage!="";
        var launch=Btn("USB hazırla",()=>{
            if(!Need(false,true,true))return;
            if(!File.Exists(bootImage))throw new IOException("Önce bir imaj dosyası seçin.");
            disk.Avoid(bootImage);
            string layout=bootStyle==0?"MBR":"GPT";string image=bootImage;var d=disk;var cfg=profile.Copy();if(win)cfg.Validate();
            Confirm("Önyükleme USB’si",System.IO.Path.GetFileName(image)+"\n"+(win?"Windows UEFI  ·  FAT32  ·  "+layout+"\n"+cfg.Summary:"Ham imaj yazımı ve SHA-256 karşılaştırması. Bölüm dışında bırakılmış alanlar tekrar kullanıma girebilir."),true,
                j=>win?Boot.Windows(d,image,layout,j,cfg):Boot.Raw(d,image,j));
        },"boot");
        return Start("Önyükleme","Kurulum medyası oluşturun veya bir disk imajını USB’ye geri yükleyin.",
            PanelOf(Target(true),Labelled("Yazma yöntemi",Segment(new[]{"Windows ISO  ·  UEFI","Ham imaj  ·  IMG / ISO"},bootMode,i=>{bootMode=i;bootImage="";profile.Index=0;Draw(false);})),
                Labelled("Kaynak imaj",pick),
                win?SplitGrid(Stack(T("Windows ISO atölyesi",15,"ink",true),Margin(T(profile.Summary,13,"muted",false,true),0,4)),Btn("Özelleştir",()=>{editing=true;Draw();},"settings","tint")):null,win?Labelled("Bölüm düzeni",Segment(new[]{"MBR","GPT"},bootStyle,i=>{bootStyle=i;Draw(false);})):null,
                Note(win?"UEFI kurulum dosyaları FAT32’ye kopyalanır. 4 GiB’ı aşan install.wim otomatik bölünür. 32 GiB üzerindeki disklerde 31 GiB kullanılır.":"Linux hibrit ISO’ları ve sıkıştırılmamış disk imajları içindir. İmajın bölüm düzeni korunur. USB’deki tüm bölümler silinir.","blue","info"),
                SplitGrid(inspect,Margin(launch,14))),
            Note("Yalnızca güvendiğiniz kurulum imajlarını kullanın. Hazırlama sırasında USB’yi çıkarmayın.","orange","shield"));
    }
    FrameworkElement FormatPage() {
        var label=Field(formatLabel,"Birim adı");label.MaxLength=32;label.TextChanged+=(s,e)=>formatLabel=label.Text;
        string[] hints={"Büyük dosyalar ve güncel cihazlar için.","Windows ağırlıklı kullanım ve dosya izinleri için.","Eski cihazlar için. Tek dosya 4 GiB’tan küçük olmalı."};
        int count=fs==0?7:fs==1?6:5;
        var units=new[]{"Varsayılan","4 KiB","8 KiB","16 KiB","32 KiB","64 KiB","128 KiB"}.Take(count).ToArray();
        var mode=Segment(new[]{"Seçili bölümü biçimlendir","Diski tek bölüme dönüştür"},reset?1:0,i=>{reset=i==1;Draw(false);});
        var info=full?"Tam biçimlendirme seçili birimin her sektörüne yazar. Uzun sürebilir.":"Hızlı biçimlendirme dosya sistemini yeniler. Veriler kurtarılabilir.";
        if(reset)info+=" USB’deki tüm bölümler silinir. Önceden bölüm dışında bırakılan adresler tekrar kullanıma girebilir.";
        if(fs==2 && reset)info+=" 32 GiB üzerindeki disklerde 31 GiB kullanılır.";
        var cfg=Labelled("Dosya sistemi",Segment(formats,fs,i=>{fs=i;unit=0;Draw(false);}));
        var style=Labelled("Bölüm düzeni",Segment(new[]{"GPT","MBR"},partitionStyle,i=>{partitionStyle=i;Draw(false);}));
        return Start("Biçimlendir","Bir bölümü yenileyin veya USB’nin bölüm düzenini baştan oluşturun.",
            PanelOf(Target(reset),mode,EqualGrid(16,Labelled("Birim adı",label),cfg),T(hints[fs],13,"muted",false,true),
                reset?style:null,Labelled("Ayırma birimi",Segment(units,unit,i=>{unit=i;Draw(false);})),
                Labelled("Biçimlendirme türü",Segment(new[]{"Hızlı","Tam  ·  Uzun biçimlendirme"},full?1:0,i=>{full=i==1;Draw(false);})),
                Note(info,"orange","warn"),
                BottomAction("İşlemi gözden geçir",()=>{
                    if(!Need(!reset,true,true))return;
                    var o=new Options{Label=formatLabel,Fs=formats[fs],Style=partitionStyle==0?"GPT":"MBR",Unit=clusters[unit],Full=full};
                    bool all=reset;Disk d=disk;Part p=volume;
                    o.Validate(all?d.Size:p.Size,all);
                    Confirm("Biçimlendirmeyi onayla",(full?"Tam":"Hızlı")+" biçimlendirme  ·  "+o.Fs+"  ·  "+o.Label+"  ·  "+units[unit]+(all?"  ·  "+o.Style:""),all,j=>{
                        j.Report(-1,(o.Full?"Tam biçimlendirme sürüyor. Büyük disklerde saatler sürebilir.":"Hızlı biçimlendirme sürüyor.")+"  ·  "+o.Fs,true);
                        return Storage.Format(d,p,o,all);
                    });
                },"arrow","Verileriniz son onaya kadar korunur.")));
    }
    static bool SupportsBitLocker() {
        string id=Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","EditionID",""));
        return id.StartsWith("Professional")||id.StartsWith("Enterprise")||id.StartsWith("Education");
    }
    FrameworkElement VaultPage() {
        int[] sections={3,0,1,2};
        var modes=Segment(new[]{"USB’yi şifrele","Dosyayı şifrele","Klasörü şifrele","Kasayı aç"},Array.IndexOf(sections,vaultMode),i=>{vaultMode=sections[i];vaultPath="";Draw(false);});
        bool decrypt=vaultMode==2,folder=vaultMode==1;
        if(vaultMode==3)return DriveLockPage(modes);
        var pwd=Password("Parola");var confirm=Password("Parola tekrarı");
        var fields=decrypt?Labelled("Kasa parolası",pwd):EqualGrid(16,Labelled("Parola  ·  en az 12 karakter",pwd),Labelled("Parolayı tekrar girin",confirm));
        string prompt=decrypt?"Bir .luma kasası seçin":folder?"Klasör seçin":"Dosya seçin";
        return Start("Şifreleme","Bir parola ile taşınabilir kasa oluşturun. USB takılı olmadan da çalışır.",
            PanelOf(modes,Labelled(decrypt?"Şifreli kasa":"Kaynak",FileRow(vaultPath,prompt,()=>{
                string f=folder?Folder(prompt):SelectFile(decrypt?"Luma kasası|*.luma":"Tüm dosyalar|*.*");
                if(f!=null){vaultPath=f;Draw(false);}
            },folder?"folder":"file")),fields,
            Note(decrypt?"Kasa doğrulandıktan sonra şifresiz bir ZIP kaydedilir. Orijinal kasa korunur.":"Parolanızı kaybederseniz kasa açılamaz. Kaynak dosyalar şifresiz kalır. Kasayı açıp kontrol etmeden asılları silmeyin.","orange","shield"),
            BottomAction(decrypt?"Şifreyi çöz":"Kasa oluştur",()=>{
                string src=vaultPath, pass=pwd.Password;
                if(String.IsNullOrEmpty(src))throw new IOException(prompt);
                if(!decrypt && pass!=confirm.Password)throw new IOException("Parolalar aynı değil.");
                if(!decrypt && pass.Trim().Length<12 || decrypt && pass=="") throw new IOException("Geçerli bir parola girin.");
                string name=decrypt?System.IO.Path.GetFileNameWithoutExtension(src):"Özel kasa";
                string dest=SaveTo(name+(decrypt?".zip":".luma"),decrypt?"zip":"luma");if(dest==null)return;
                pwd.Clear();confirm.Clear();
                Run(decrypt?"Kasa açılıyor":"Kasa oluşturuluyor",j=>decrypt?Vault.Open(src,dest,pass,j):Vault.Seal(src,dest,pass,j),mission:decrypt?-1:ArchiveBadge);
            },"vault","AES-256  ·  HMAC-SHA-256")),
            Note("Kasayı başka bir bilgisayarda açmak için Luma USB ve parolanız gerekir. Dosya adları da kasanın içinde şifrelenir.","green","shield"));
    }
    FrameworkElement BackupPage() {
        bool toUsb=backupMode==3, image=backupMode==1 || backupMode==2, rescue=backupMode==2;
        string text=image?(rescue?"Okuma hatalarında küçük bloklarla yeniden dener. Okunamayan aralıkları sıfırla doldurur ve ayrı bir hata günlüğüne kaydeder.":"Bölüm tablosu ve boş alan dâhil diskin tamamını IMG olarak kopyalar. İlk okuma hatasında durur."):toUsb?"Seçtiğiniz klasördeki dosyalar USB’de yeni bir klasöre kopyalanır. Mevcut dosyalar korunur.":"Seçili bölümdeki dosyaları yeni bir klasöre kopyalar. Sistem birimi bilgisi ve geri dönüşüm kutusu atlanır.";
        return Start("Yedekleme","Dosyalarınızı aktarın veya disk imajı alın. Her kopya SHA-256 ile kontrol edilir.",
           PanelOf(Target(image,toUsb?"Hedef":"Kaynak"),Segment(new[]{"USB’den al","Tam disk imajı","Kurtarma imajı","USB’ye kopyala"},backupMode,i=>{backupMode=i;Draw(false);}),
             T(text,15,"ink",false,true),Note(image?"Kopya sırasında USB’deki diğer uygulamaları ve dosyaları kapatın. İmaj, özel veriler ve silinmiş dosyalar içerebilir.":"Yedek için farklı bir fiziksel disk seçin. Mevcut dosyalarınızın üzerine yazılmaz.","blue","backup"),
             BottomAction(toUsb?"Klasör seç ve kopyala":"Konum seç ve yedekle",()=>{
                 if(!Need(!image,toUsb,image))return;
                 var d=disk;var p=volume;
                 string dst=image?SaveTo("USB-Disk"+d.Id+"-"+DateTime.Now.ToString("yyyyMMdd")+".img","img"):Folder(toUsb?"USB’ye kopyalanacak klasörü seçin":"Yedeği farklı bir fiziksel diske kaydedin");
                 if(dst!=null)Run("Yedekleniyor",j=>image?Recovery.Image(d,dst,rescue,j):Util.CopyFiles(d,p,dst,j,toUsb),mission:image||toUsb?-1:CopyBadge);
             },"folder",image && disk!=null?"Gerekli alan  ·  "+Util.Bytes(disk.Size):"Kaynağa yazılmaz.")),
           PanelOf(SplitGrid(Stack(T("İmajı geri yükle",16,"ink",true),Margin(T("Bir IMG dosyasını USB’ye yeniden yazın.",13,"muted",false,true),0,5)),
             Btn("Önyüklemeye git",()=>{bootMode=1;bootImage="";editing=false;Nav("boot");},"arrow","soft"))));
    }
    FrameworkElement RecoveryPage() {
        bool img=scanMode==0;
        return Start("Kurtarma","Kayıp dosyaları imzalarından arayın. Kaynak diske yazılmaz.",
            PanelOf(Segment(new[]{"İmaj dosyasını tara","USB’yi doğrudan tara"},scanMode,i=>{scanMode=i;Draw(false);}),
                img?FileRow(scanPath,"Bir disk imajı seçin",()=>{var f=SelectFile(imageFilter);if(f!=null){scanPath=f;Draw(false);}}):Target(true,"Kaynak"),
                T("Aranacak dosya türleri",14,"ink",true),EqualGrid(12,new[]{"JPEG","PNG","PDF","ZIP"}.Select(x=>(FrameworkElement)Box(T(x,14,"blue",true),12,11,"tint",false)).ToArray()),
                Note("512 MiB’a kadar kesintisiz dosyalar aranır. Orijinal adlar ve klasörler geri gelmez. Sonuçlarda bozuk veya mevcut dosyalar olabilir.","blue","info"),
                BottomAction("Konum seç ve tara",()=>{
                    if(!img && !Need(false,false,true))return;
                    var d=disk;string source=scanPath;
                    if(img && !File.Exists(source))throw new IOException("Taranacak imajı seçin.");
                    var dest=Folder("Kurtarılan dosyalar için sağlıklı bir disk seçin");
                    if(dest!=null)Run("Kurtarma taraması",j=>img?Recovery.ScanFile(source,dest,j):Recovery.ScanDisk(d,dest,j));
                },"recovery","Çıkan dosyaları kullanmadan önce denetleyin.")),
            PanelOf(T("USB okuma hatası mı veriyor?",16,"ink",true),T("Biçimlendirmeyin. Önce sağlıklı bir diske kurtarma imajı alın ve taramayı bu imaj üzerinde yapın. Fiziksel hasar varsa aygıtı zorlamayın.",14,"muted",false,true),
             Btn("Kurtarma imajı oluştur",()=>{backupMode=2;Nav("backup");},"backup","soft")));
    }
}
}
