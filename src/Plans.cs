using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Luma {
partial class Shell {
    string AutoFileSystem {get{return formats[useCase];}}
    bool CanOfferFat {
        get {long size=volume==null?disk.Size:volume.Size; return size>=512L*1024*1024 && size<=32L*1024*1024*1024;}
    }
    FrameworkElement Plan() {
        bool whole=goal==Aim.Health || goal==Aim.Windows || goal==Aim.Rescue || goal==Aim.Format && NewMedium(disk);
        var d=disk;
        var name=Stack(T(AimName(goal),23,"ink",true),Margin(T(d.Title,14,"muted",false,true),0,4));
        string target=whole?"Tüm disk":volume==null?"Bölüm seçin":volume.Title+"   ·   "+Util.Bytes(volume.Size);
        var info=SplitGrid(SplitGrid(Margin(Tile(AimIcon(goal),AimTone(goal),52),0,0,16),name,0,true),TagLabel(target,goal==Aim.Windows || goal==Aim.Format?"red":"blue"));
        bool permission=!admin && (goal==Aim.Windows || goal==Aim.Protect && SupportsBitLocker());
        var card=permission?PanelOf(T("Önce Windows’tan izin alın",19,"ink",true),
            T("Uygulama yönetici olarak yeniden açılınca aynı aygıtı seçin. Bu adıma geri döneceksiniz. "+(goal==Aim.Windows?"Ardından ISO dosyasını seçebilirsiniz.":"Ardından parolanızı belirleyebilirsiniz."),14,"muted",false,true),
            Note(goal==Aim.Windows?"Windows USB’si hazırlamak diskteki tüm bölümleri siler. Önce yedek alın.":"BitLocker seçili bölümün tamamını şifreler. Kurtarma anahtarını farklı bir sürücüye kaydetmeniz gerekir.","orange","warn"),
            BottomAction("Yönetici olarak aç",Elevate,"shield","İzin vermek işlemi başlatmaz.")):PlanContent();
        card.IsEnabled=!loading;
        var body=Stack(Margin(info,0,6,0,21),card);
        if(!admin && (goal==Aim.Rescue || goal==Aim.Format))
            body.Children.Add(Margin(SplitGrid(Margin(T("Windows yönetici izni istiyor. Yeniden açıldığında aynı aygıtı seçip buradan devam edebilirsiniz.",13,"muted",false,true),0,0,22),Btn("Yönetici olarak aç",Elevate,"shield","tint",38)),0,14));
        body.MaxWidth=838;
        return body;
    }
    FrameworkElement PlanContent() {
        switch(goal){
            case Aim.Health:return HealthPlan();
            case Aim.Windows:return WindowsPlan();
            case Aim.Format:return FormatPlan();
            case Aim.Protect:return ProtectPlan();
            case Aim.Rescue:return PanelOf(T("Önce diskin kopyasını alalım",19,"ink",true),
                T("Başka bir fiziksel diskte en az "+Util.Bytes(disk.Size)+" boş alan seçin. Diskin tamamı ve özel verileriniz bu kopyaya dâhil olabilir.",14,"muted",false,true),
                Note(imageNote),T("Kopya hazır olunca “Kopyada dosya ara” düğmesiyle JPEG, PNG, PDF ve ZIP arayabilirsiniz. Tüm dosyaların bulunması garanti edilmez.",14,"ink",false,true),
                Note(rescueNote,"orange","warn"),BottomAction("Konum seç ve kopyala",()=>BeginBackup(true,true),"backup","Bu USB’ye yazılmaz."));
            case Aim.Backup:
            case Aim.Transfer:
                bool send=goal==Aim.Transfer;
                return PanelOf(T(send?"Hangi klasörü göndermek istersiniz?":"Yedeği nereye kaydedelim?",19,"ink",true,true),
                    T(send?"Bilgisayardan bir klasör seçin. İçeriği USB’de yeni bir klasöre kopyalayacağım.":"Başka bir diskte bir klasör seçin. Açık dosyalarınızı kapatın. Geri dönüşüm kutusu ve sistem bilgileri atlanacak.",14,"muted",false,true),
                    EqualGrid(14,Stat("Kaynak",send?"Seçeceğiniz klasör":volume.Title),Stat("Hedef",send?volume.Title:"Seçeceğiniz klasör"),Stat(send?"Hedefte boş alan":"Bölümde kullanılan",Util.Bytes(send?volume.Free:Math.Max(0,volume.Capacity-volume.Free)))),
                    Note("Her dosya kopyalandıktan sonra doğrulanır. Mevcut dosyalarınız korunur.","green","check"),
                    BottomAction(send?"Klasör seç ve gönder":"Konum seç ve yedekle",()=>BeginBackup(false,false,send),"folder","Klasörü seçtiğinizde kopyalama başlar."));
            default:throw new InvalidOperationException("Geçerli bir işlem seçin.");
        }
    }
    FrameworkElement HealthPlan() {
        var d=disk;
        string[] v=reading==null?null:reading.Values;
        var info=Stack(T("Diskiniz ne durumda?",19,"ink",true),Margin(T("Windows’un bildirdiği durumu ve erişilebilen sensörleri kontrol edin. Hiçbir veri değiştirilmez.",14,"muted",false,true),0,6));
        var tiles=EqualGrid(12,Stat("Windows durumu",v==null?Health.Status(d.Health):v[0]),Stat("Bağlantı",d.Connection),Stat("Ortam",mediaChoice!=""?mediaChoice+" (seçiminiz)":d.Media=="SSD"?"SSD":d.Media=="HDD"?"HDD":"Tür bildirilmedi"));
        var report=Stack();
        if(reading!=null) {
            var metrics=new[]{1,2,3,4,5,6,12,13,14}.Where(i=>v[i]!=Health.Unknown).Take(3).Select(i=>Stat(Health.Titles[i],v[i])).ToArray();
            if(metrics.Length>0)report.Children.Add(Margin(EqualGrid(12,metrics),0,0,0,12));
            report.Children.Add(Note(reading.Diagnostic+" "+reading.Summary,reading.Alert||reading.Count==0?"orange":"green","info"));
        }
        return PanelOf(info,tiles,reading==null?null:report,
            reading==null?(FrameworkElement)Btn("Sağlık verilerini oku",ReadHealth,"health"):EqualGrid(10,Btn("Raporu kaydet",()=>ExportReport(reading.Report(),d),"file","soft"),Btn("Tekrar ölç",ReadHealth,"refresh","tint")),
            SurfaceReview(),AtRisk(d)?Note("Önce kopya alın. Yeni bir tarama aygıtı zorlayabilir.","orange","warn"):
            reading!=null?BottomAction("Hızlı okuma testi",()=>StartSurface(true),"speed","256 bölgeden örnek okur. Tam yüzey taraması Detaylı modda."):null);
    }
    FrameworkElement FormatPlan() {
        bool whole=NewMedium(disk);
        string[] options={"Karışık kullanım","Yalnız Windows","Eski cihazlar"};
        string[] why={"Büyük dosyaları saklayabilir, Windows ve macOS arasında taşıyabilirsiniz.","Windows dosya izinlerini destekler. Farklı cihazlarda uyumluluk değişir.","Cihazınızın FAT32 desteğini kontrol edin. Tek dosya 4 GiB’tan küçük olmalı."};
        var purpose=Segment(options.Take(CanOfferFat?3:2).ToArray(),useCase,i=>{useCase=i;Draw(false);});
        var result=EqualGrid(12,Stat("Dosya sistemi",AutoFileSystem),Stat("Yöntem","Hızlı"),Stat("Birim adı","LUMA"));
        var help=UnitLabel(T("Varsayılan   ·   Windows bölüm boyutuna göre seçer.",14,"ink",true,true));
        string warning=whole?"Disk baştan hazırlanır ve tek bir bölüm oluşturulur. Önceden silinen verilerin kurtarılması zorlaşabilir.":"Seçili bölümdeki tüm dosyalar silinir. Önce yedeğinizi kontrol edin.";
        return PanelOf(T("Bu aygıtı nerede kullanacaksınız?",19,"ink",true,true),purpose,
            T(why[useCase],14,"muted",false,true),result,help,
            Note(warning,"orange","warn"),
            BottomAction("İşlemi gözden geçir",()=>{
                if(useCase==2 && !CanOfferFat || !whole && !CanReadFiles(volume))throw new IOException("Aygıt düzeni değişti. Hedefi tekrar seçin.");
                ReviewFormat(new Options{Fs=AutoFileSystem,Style=useCase==2?"MBR":"GPT",Unit=0,Full=false,Label="LUMA"},whole);
            },"arrow","Son adımda disk numarasıyla onay vermeniz gerekir."));
    }
    FrameworkElement WindowsPlan() {
        var d=disk;string style=d.Size>=2199023255552L?"GPT":"MBR";
        string warning="Tüm USB silinecek."+(d.Size>32L*1024*1024*1024?" Bu yöntemde yalnızca 31 GiB kullanılır. Kalan alan ayrılmadan kalır.":"");
        var select=FileRow(guideIso,"Windows ISO dosyasını seçin",()=>{var f=SelectFile("Windows ISO|*.iso");if(f!=null){d.Avoid(f);guideIso=f;Draw(false);}});
        var next=Btn("İşlemi gözden geçir",()=>{
            if(!Need(false,true,true))return;
            string image=guideIso;
            if(!File.Exists(image))throw new IOException("Windows ISO dosyasını seçin.");
            d.Avoid(image);
            Confirm("Windows kurulumu",Path.GetFileName(image)+"\nUEFI  ·  FAT32  ·  "+style+"\n"+warning,true,j=>Boot.Windows(d,image,style,j,new WindowsProfile()));
        },"arrow");
        next.IsEnabled=guideIso!="";
        return PanelOf(T("Windows kurulum dosyasını seçin",19,"ink",true,true),select,
            T("Güvendiğiniz bir Windows ISO’su kullanın. Büyük install.wim dosyaları otomatik bölünür. ISO özelleştirme seçenekleri Detaylı modun Önyükleme sayfasında.",14,"muted",false,true),
            EqualGrid(12,Stat("Başlatma","UEFI"),Stat("Dosya sistemi","FAT32"),Stat("Bölüm düzeni",style)),
            Note(warning,"orange","warn"),SplitGrid(T("Son adımda disk numarasını onaylayın.",13,"muted",false,true),next));
    }
    FrameworkElement ProtectPlan() {
        bool direct=SupportsBitLocker();
        var pwd=Password("USB parolası");var again=Password("Parola tekrarı");
        return PanelOf(T(direct?"BitLocker ile bölümü koruyun":"Parolalı bir kopya oluşturun",19,"ink",true,true),
            T(direct?"Seçili bölümün tamamı şifrelenir. Önce yedek alın. Kurtarma anahtarını farklı bir diske kaydedin.":"Bu Windows sürümünde BitLocker ile yeni bölüm şifrelemesi sunulmuyor. Dosyalar başka bir diskte tek bir .luma kasasına kopyalanır. USB’deki asıllar şifresiz kalır.",14,"muted",false,true),
            EqualGrid(12,Labelled("Parola  ·  en az 12 karakter",pwd),Labelled("Tekrar girin",again)),
            Note(direct?"Kurtarma anahtarı düz metin olarak saklanır. Kimseyle paylaşmayın.":"Kasayı açmak için Luma USB ve parolanız gerekir. Sürücü şifreleme seçenekleri için Detaylı modda Şifreleme’yi açın.","orange","vault"),
            Btn(direct?"Anahtarı nereye kaydedelim?":"Kasayı kaydet",()=>{if(direct)LockVolume(pwd,again);else LockCopy(pwd,again);},"vault"));
    }
}
}
