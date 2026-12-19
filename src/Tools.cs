using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace Luma {
partial class Shell {
    int speed=0;
    FrameworkElement ToolsPage() {
        var menu=Segment(new[]{"Ad değiştir","SHA-256","Hız testi"},tool,i=>{tool=i;Draw(false);});
        FrameworkElement content;
        if(tool==1) {
            var expected=Field(checkHash,"İsteğe bağlı SHA-256");
            expected.TextChanged+=(s,e)=>checkHash=expected.Text;
            content=PanelOf(menu,FileRow(hashPath,"Dosya seçin",()=>{var p=SelectFile("Tüm dosyalar|*.*");if(p!=null){hashPath=p;Draw(false);}}),
                Labelled("Beklenen SHA-256  ·  isteğe bağlı",expected),Note("Bir yayıncının verdiği değeri girerek karşılaştırabilir veya alanı boş bırakıp sadece dosyanın özetini hesaplayabilirsiniz."),
                BottomAction("Hesapla",()=>{
                    if(!File.Exists(hashPath))throw new IOException("Bir dosya seçin.");
                    string file=hashPath,hash=checkHash;
                    Run("Dosya doğrulama",j=>Util.HashFile(file,hash,j),mission:DigestBadge);
                },"hash","Dosyada değişiklik yapılmaz."));
        } else if(tool==2) {
            content=PanelOf(menu,Target(false),Labelled("Test boyutu",Segment(new[]{"64 MiB","256 MiB","1 GiB"},speed,i=>{speed=i;Draw(false);})),
              Note("Windows dosya önbelleği kullanılmadan geçici bir dosya yazılır, okunur ve karşılaştırılır. Test dosyası kapanınca silinir.","orange","speed"),
              BottomAction("Testi başlat",()=>{
                  if(!Need(true,true))return;
                  var d=disk;var p=volume;int size=new[]{64,256,1024}[speed];
                  Run("Hız testi",j=>Util.Speed(d,p,size,j));
              },"speed","Arızalı veya veri kurtarılacak bir USB’de kullanmayın."));
        } else {
            var input=Field(rename,"Yeni birim adı");input.TextChanged+=(s,e)=>rename=input.Text;
            content=PanelOf(menu,Target(false),Labelled("Yeni birim adı",input),
              BottomAction("Adı kaydet",()=>{
                  if(!Need(true,true,true))return;
                  var d=disk;var p=volume;
                  var o=new Options{Label=rename};
                  Options.CheckLabel(rename,p.Fs);
                  Run("Ad değiştiriliyor",j=>{Storage.Call("rename",d,p,true,o);return "Yeni birim adı  ·  "+o.Label;},false,true);
              },"edit","Dosyalar korunur."));
        }
        return Start("Araçlar","Birim adını değiştirin, dosya doğrulayın veya USB hızını ölçün.",content);
    }
    static string Eject(Disk d,Part p) {
        Storage.Guard(d,p);
        Type t=Type.GetTypeFromProgID("Shell.Application",true);
        object shell=Activator.CreateInstance(t),folder=null,item=null;
        try {
            folder=t.InvokeMember("NameSpace",BindingFlags.InvokeMethod,null,shell,new object[]{17});
            item=folder.GetType().InvokeMember("ParseName",BindingFlags.InvokeMethod,null,folder,new object[]{p.Letter+":"});
            if(item==null) throw new IOException("Windows bu birimi bulamadı.");
            Native.Match(d,p);
            item.GetType().InvokeMember("InvokeVerb",BindingFlags.InvokeMethod,null,item,new object[]{"Eject"});
        } finally {
            foreach(var obj in new[]{item,folder,shell}) if(obj!=null && Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);
        }
        Thread.Sleep(1800);
        var remaining=Storage.Call("list").Disks;
        if(remaining.Any(x=>x.Key==d.Key)) throw new IOException("USB hâlâ bağlı. Açık dosyaları kapatıp görev çubuğundaki Donanımı Güvenle Kaldır menüsünü kullanın.");
        return "USB listeden ayrıldı. Fiziksel olarak çıkarmadan önce Windows’un güvenli çıkarma bildirimini kontrol edin.";
    }
    FrameworkElement SettingsPage() {
        return Start("Ayarlar","Tercihler bu bilgisayardaki Windows hesabınıza kaydedilir.",
            PanelOf(Labelled("Renk paleti",ColorChoice(()=>{SaveAppearance();Draw(false);})),Labelled("Görünüm",Segment(new[]{"Açık","Koyu"},dark?1:0,i=>Theme())),
              Labelled("Animasyonlar",Segment(new[]{"Açık","Azaltılmış"},motion?0:1,i=>{motion=i==0;SaveAppearance();Draw(false);})),
              Switch("Görevler ve XP","Rozetleri ve seviye göstergesini göster.",quests,v=>{quests=v;SaveAppearance();Draw(false);}),
              SplitGrid(Stack(T("Windows erişimi",15,"ink",true),Margin(T(admin?"Yönetici olarak çalışıyor":"Standart kullanıcı",13,"muted"),0,4)),
                  admin?(FrameworkElement)Tile("shield","green"):Btn("Yönetici olarak aç",Elevate,"shield","tint"))),
            PanelOf(T("İsteğe bağlı araçlar",17,"ink",true),AddonRow(true),AddonRow(false)),
            PanelOf(SplitGrid(Row(LoadArt("Logo.xaml",42),Margin(Stack(T("Luma USB",17,"ink",true),T("Sürüm 3.0  ·  Windows x64",13,"muted")),12)),
               Btn("Kullanım kılavuzu",Help,"info","soft")),
               T("F5 ile aygıtları yenileyin. Ctrl + 1–9 ile sayfalar arasında geçin. Esc ile açık iletişim kutusunu kapatın.",14,"muted",false,true),
               Note("Tam otomatik modda USB’ler görünür. Detaylı modda dahili diskleri de inceleyebilirsiniz. Bu diskler yazma işlemlerine kapalıdır.","green","shield")));
    }
    void Help() {
        var manual=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"LumaUSB-Kilavuz.html");
        ShowSheet("Kullanım kılavuzu",Stack(
            T("1. Aygıtı ve işlemi seçin",15,"ink",true),Margin(T("Tam otomatik mod size uygun işlemleri gösterir. Disk numarası, kapasite ve sürücü harfini eşleştirin. Biçimlendirirken ayırma biriminin yanındaki ? düğmesiyle yardım alın. Yönetici moduna geçişte hedefi yeniden seçin.",14,"muted",false,true),0,6,0,16),
            T("2. Verileri koruyun",15,"ink",true),Margin(T("Önce yedek alın. Silinmiş dosya arıyorsanız USB’ye hiçbir şey yazmayın ve kurtarma kopyasından çalışın.",14,"muted",false,true),0,6,0,16),
            T("3. Doğru yöntemi seçin",15,"ink",true),Margin(T("Windows ISO için UEFI, IMG ve Linux hibrit ISO için ham yazma kullanın. USB’yi tekrar normal kullanıma döndürmek için tek bölüme dönüştürün.",14,"muted",false,true),0,6,0,16),
            Note("Tam biçimlendirme, flash bellekte güvenli veri imhası garantisi vermez. Kasa parolasını ve BitLocker kurtarma anahtarını ayrı saklayın.","orange","warn"),
            File.Exists(manual)?Margin(Btn("Resimli kılavuzu aç",()=>{Util.Local(manual);Process.Start(new ProcessStartInfo(manual){UseShellExecute=true});},"file","tint"),0,14):null,
            Margin(Btn("Anladım",Dismiss),0,12)),"info");
    }
}
}
