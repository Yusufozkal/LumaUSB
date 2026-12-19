using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Luma {
internal static class Repair {
    internal static string Arguments(Part p,bool recover) {
        if(p==null || !p.Ready || String.IsNullOrWhiteSpace(p.Guid) ||
          !new[]{"NTFS","FAT32","exFAT","FAT"}.Contains(p.Fs,StringComparer.OrdinalIgnoreCase))
            throw new IOException("Sürücü harfi olan bir NTFS, exFAT veya FAT bölümü seçin. RAW birimi önce imaj olarak kurtarın.");
        const string prefix=@"\\?\Volume";
        string name=p.Guid.TrimEnd('\\');
        Guid id;
        if(!name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) || !Guid.TryParseExact(name.Substring(prefix.Length),"B",out id) || id==Guid.Empty)
            throw new IOException("Birim kimliği doğrulanamadı.");
        return prefix+id.ToString("B")+(recover?" /r":" /f");
    }
    internal static string Outcome(int code) {
        if(code==0)return "CHKDSK hata bildirmedi.";
        if(code==1)return "CHKDSK hata bulduğunu ve düzelttiğini bildirdi.";
        if(code==2)return "CHKDSK temizleme durumu bildirdi. Denetim sonucunu inceleyin.";
        return "Onarım doğrulanamadı. USB kullanımdaysa açık dosyaları kapatın. Yeni bir denemeden önce verilerinizi yedekleyin.";
    }
    internal static string Execute(Disk device,Part partition,bool recover,Job job) {
        if(!Storage.Admin)throw new IOException("Onarım için yönetici izni gerekli.");
        device.Check(partition,true);
        string args=Arguments(partition,recover);
        job.Report(-1,"USB ve birim kimliği doğrulanıyor",true);
        var r=Storage.Call("repairGuard",device,partition,true);
        if(!String.Equals(r.Value,partition.Guid,StringComparison.OrdinalIgnoreCase))
            throw new IOException("Onarılacak birim değişti. USB’yi tekrar seçin.");
        string mode=recover?"CHKDSK /r":"CHKDSK /f";
        var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"chkdsk.exe"),args){
            UseShellExecute=true,WorkingDirectory=Environment.SystemDirectory,WindowStyle=ProcessWindowStyle.Normal};
        Native.Match(device,partition);
        job.Report(-1,mode+" çalışıyor. Windows penceresindeki istemleri kontrol edin. Pencereyi kapatmayın.",true);
        int code;
        // Keep the console interactive. Never force a dismount or answer a repair prompt automatically.
        using(var process=Process.Start(start)){
            if(process==null)throw new IOException("Windows onarım aracı başlatılamadı.");
            process.WaitForExit();code=process.ExitCode;
        }
        string result=Outcome(code);
        string details=Health.Intro(device,DateTime.Now)+partition.Title+"   ·   "+partition.Fs+"\r\n"+mode+"    Çıkış kodu "+code+"\r\n"+result;
        if(code==0 || code==1 || code==2) {
            job.Report(-1,"Onarım sonrası salt okunur denetim yapılıyor",true);
            var check=new Job();
            try {
                var follow=Health.FileSystem(device,partition,check);
                details+="\r\n\r\nSON DENETİM\r\n"+check.TextReport;
                result+="\n\nSon denetim\n"+follow.Split('\n')[0];
                if(check.Notice!=null)job.Notice="Tekrar denetleyin";
            } catch(Exception ex) {
                job.Notice="Son denetim yapılamadı";
                result+="\n\n"+job.Notice+". "+ex.Message;
                details+="\r\n"+job.Notice+". "+ex.Message;
            }
        } else job.Notice="Onarım doğrulanamadı";
        job.ReportTarget=device;
        job.TextReport=details+"\r\n\r\nBu rapor fiziksel onarım garantisi vermez. İşaretlenen kümeler bu dosya sistemi için geçerlidir.";
        return result+"\n\n"+mode+"  ·  Windows çıkış kodu "+code+".\nDosya sistemi düzeltmesi, fiziksel arıza riskini ortadan kaldırmaz.";
    }
}
partial class Shell {
    int repairMode;
    string repairReport;
    FrameworkElement RepairPanel(FrameworkElement head,FrameworkElement menu) {
        bool deep=repairMode==1;
        var choose=Segment(new[]{"Dosya sistemini düzelt","Bozuk kümeleri ayır","Bölüm dışında bırak"},repairMode,i=>{repairMode=i;Draw(false);});
        if(repairMode==2)return IsolatePanel(menu,choose);
        var info=Stack(T(deep?"Bozuk kümeleri tara ve ayır  ·  CHKDSK /r":"Dosya sistemi onarımı  ·  CHKDSK /f",16,"ink",true,true),
            Margin(T(deep?"Windows seçili birimi yeniden tarar, okunabilir verileri kurtarmayı ve sorunlu kümeleri kullanım dışı bırakmayı dener. Dosya sistemi hatalarını da düzeltir. Saatler sürebilir.":"Windows dosya ve dizin yapısındaki mantıksal hataları düzeltmeyi dener. Tüm sektörleri taramaz.",14,"muted",false,true),0,7));
        var warn=Note("Onarım verileri değiştirebilir veya dosya kaybına yol açabilir. Fiziksel hasarı gidermez. Disk bağlantısı kopuyorsa önce verilerinizi kurtarın.","orange","warn");
        var review=Btn("Onarımı gözden geçir",()=>{
            if(!Need(true,true,true))return;
            Repair.Arguments(volume,deep);
            ConfirmRepair(deep);
        },"tools");
        return PanelOf(head,menu,choose,info,warn,
            surface!=null && surface.Bad>0?Note("Son tarama  ·  "+surface.Locations(disk)+"\nSeçili bölümde "+surface.CountIn(volume)+" okunamayan sektör saptandı.","orange","info"):null,
            T("İşlem yalnızca seçilen bölüm için geçerlidir. Tüm disk taramasında bulunan hatalar farklı bir bölümde veya ayrılmamış alanda olabilir.",13,"muted",false,true),
            EqualGrid(12,Btn("Önce imaj al",()=>{scanMode=2;Nav("recovery");},"backup","soft"),review),
            repairReport==null?null:Btn("Son onarım raporunu kaydet",()=>ExportReport(repairReport,disk),"file","soft"));
    }
    void ConfirmRepair(bool deep) {
        var d=disk;var p=volume;
        string phrase="ONAR "+d.Id;
        var input=Field("","Onarım onayı");
        var start=Btn("Onarımı başlat",()=>{
            if(input.Text!=phrase || disk!=d || volume!=p)return;
            Run("Windows onarımı",j=>{
                var text=Repair.Execute(d,p,deep,j);
                repairReport=j.TextReport;diagnosticReport=null;surface=null;reading=null;
                return text;
            },false);
        },"tools","danger");
        start.IsEnabled=false;
        input.TextChanged+=(s,e)=>start.IsEnabled=input.Text==phrase;
        ShowSheet("Onarım onayı",Stack(
            Box(Stack(T(d.Title,15,"ink",true,true),Margin(T(p.Title+"  ·  "+p.Fs+"  ·  "+Util.Bytes(p.Size)+"  ·  Bölüm "+p.Number,14,"muted",false,true),0,5)),13,12,"soft",false),
            Margin(Note((deep?"CHKDSK /r":"CHKDSK /f")+" bu bölüme yazacak. Verileriniz değişebilir veya kaybolabilir. Yedeğinizin okunabildiğinden emin olun.","red","warn"),0,13),
            Margin(T("USB’deki dosyaları kapatın. Windows’un açacağı pencerede sorular çıkabilir. Aygıt kullanımdaysa zorla ayırmayı veya yeniden başlatmada çalıştırmayı kabul etmeyin.",14,"muted",false,true),0,14),
            Margin(Labelled("Onaylamak için aynen  "+phrase+"  yazın",input),0,16),
            Margin(EqualGrid(12,Btn("Vazgeç",Dismiss,null,"soft"),start),0,17)),"warn","orange",550);
        input.Focus();
    }
}
}
