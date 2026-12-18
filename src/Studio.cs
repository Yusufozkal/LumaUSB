using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Automation;
namespace Luma {
partial class Shell {
    WindowsProfile profile=new WindowsProfile();
    bool editing;
    void RequireSource() {
        if(!File.Exists(bootImage) || !bootImage.EndsWith(".iso",StringComparison.OrdinalIgnoreCase))throw new IOException("Windows ISO dosyası seçin.");
        profile.Validate();
    }
    FrameworkElement Studio() {
        var name=Field(profile.Computer,"Bilgisayar adı");name.MaxLength=15;
        name.TextChanged+=(s,e)=>profile.Computer=name.Text.Trim();
        var index=Field(profile.Index==0?"":profile.Index.ToString(),"İmaj dizini");index.MaxLength=2;
        index.TextChanged+=(s,e)=>{int n;profile.Index=index.Text.Trim()==""?0:Int32.TryParse(index.Text,out n)&&n>0?n:-1;};
        var list=Btn("Sürümleri gör",()=>{
            if(!File.Exists(bootImage) || !bootImage.EndsWith(".iso",StringComparison.OrdinalIgnoreCase))throw new IOException("Windows ISO dosyası seçin.");
            string file=bootImage;Run("ISO’daki sürümler",j=>WindowsEditions.Inspect(file,j),false);
        },null,"tint",41);
        var source=FileRow(bootImage,"Windows ISO dosyası seçin",()=>{string f=SelectFile("Windows ISO|*.iso");if(f!=null){bootImage=f;profile.Index=0;Draw(false);}});
        var save=Btn("Yeni ISO kaydet",()=>{
            RequireSource();
            if(!profile.Enabled)throw new IOException("Önce bir ayar veya ek dosya klasörü seçin.");
            string dest=SaveTo("Windows-Luma.iso","iso");if(dest==null)return;
            string iso=bootImage;var settings=profile.Copy();
            Run("Windows ISO oluşturuluyor",j=>IsoWriter.FromIso(iso,dest,settings,j),mission:ProfileBadge);
        },"file");
        var toUsb=Btn("USB ayarlarına dön",()=>{profile.Validate();editing=false;Draw();},"boot","tint");
        var folder=FileRow(profile.Extra,"İsteğe bağlı klasör  ·  LumaEkler",()=>{string f=Folder("Kurulum medyasına kopyalanacak ek dosyalar");if(f!=null){profile.Extra=f;Draw(false);}},"folder");
        return Start("Windows ISO atölyesi","Ayarlar yeni bir ISO’ya veya kurulum USB’sine uygulanır. Kaynak ISO değişmez.",
            PanelOf(source,EqualGrid(12,toUsb,save)),
            PanelOf(EqualGrid(15,Labelled("Bilgisayar adı  ·  isteğe bağlı",name),Labelled("İmaj dizini  ·  boşsa varsayılan",SplitGrid(index,Margin(list,10)))),
              Switch("Türkiye ayarları","Türkçe Q klavye, bölge ve İstanbul saat dilimi",profile.Turkish,v=>profile.Turkish=v),
              Switch("Yerel kurulum tercihi","Çevrimiçi hesap ve Wi-Fi ekranlarını gizlemeyi ister. Bazı sürümler yine hesap isteyebilir.",profile.Local,v=>profile.Local=v),
              Switch("Hızlı ayarları kapat","İlk açılışta Windows’un hızlı ayarlar paketini kullanmaz.",profile.Private,v=>profile.Private=v),
              SplitGrid(folder,Margin(Tiny("close","Ekleri kaldır",()=>{profile.Extra="";Draw(false);}),10)),
              Note("Otomatik disk silme, ürün anahtarı veya parola eklenmez. Ek dosyalar çalıştırılmadan kopyalanır. Kurulumdan önce hedefi ve lisansınıza uygun sürümü kontrol edin."),
              EqualGrid(10,Btn("Sıfırla",()=>{profile=new WindowsProfile();Draw(false);},"refresh","soft"),Btn("Yanıt dosyasını kaydet",()=>{
                var data=profile.Xml("amd64");
                string file=SaveTo("Autounattend.xml","xml");if(file==null)return;
                Util.NewFile(file,f=>f.Write(data,0,data.Length));bool earned=Earn(ProfileBadge);
                ShowSheet("x64 yanıt dosyası hazır",Stack(T(file,14,"muted",false,true),earned?AwardPanel(ProfileBadge):null,Margin(Btn("Kapat",Dismiss),0,14)),"check","green");
                if(earned)BadgeBurst();
              },"file","soft"))));
    }
}
}
