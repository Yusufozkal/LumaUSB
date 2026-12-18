using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
namespace Luma {
internal static class DriveLock {
    static string InstalledFile(string name) {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"VeraCrypt",name);}
    internal static string Wizard {get{return InstalledFile("VeraCrypt Format.exe");}}
    internal static string Client {get{return InstalledFile("VeraCrypt.exe");}}
    internal static string Target(Disk d,Part p) {
        if(d==null || p==null || p.Number<=0 || d.Id<0)throw new IOException("Bir USB bölümü seçin.");
        return @"\Device\Harddisk"+d.Id+@"\Partition"+p.Number;
    }
    internal static void VerifyTarget(Disk d,Part p,bool write) {
        Target(d,p);d.Check(p,write);
        Storage.Guard(d,null,write);
        if(p.Ready && !String.IsNullOrEmpty(p.Guid))Native.Match(d,p);
    }
    internal static string Microsoft(Disk d,Part p,string pass,string backup,Job job) {
        if(!Storage.Admin || String.IsNullOrEmpty(pass) || pass.Trim().Length<12 || pass.Length>128)throw new IOException("Yönetici izni ve 12–128 karakterlik parola gerekiyor.");
        Native.Other(d,backup);
        if(File.Exists(backup))throw new IOException("Yeni bir kurtarma dosyası adı seçin.");
        if(Storage.Call("repairGuard",d,p,true).Value!=p.Guid)throw new IOException("Birim kontrol edilemedi.");
        Native.Match(d,p);
        var req=new{d.Id,d.Size,d.Key,Part=p.Number,p.Offset,PartSize=p.Size,p.Letter,p.Guid,Password=pass,Backup=backup};
        string command=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
        string arg="-NoLogo -NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(Storage.Resource("Protect.ps1")));
        var psi=new ProcessStartInfo(command,arg){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Environment.SystemDirectory,
          RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8};
        psi.EnvironmentVariables["PSModulePath"]=Path.Combine(Path.GetDirectoryName(command),"Modules");
        job.Report(-1,"Kurtarma anahtarı hazırlanıyor. BitLocker başlatılıyor.",true);
        using(var process=Process.Start(psi)){
            var output=process.StandardOutput.ReadToEndAsync();var err=process.StandardError.ReadToEndAsync();
            process.StandardInput.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(req))));
            process.StandardInput.Close();process.WaitForExit();err.Wait();
            int pct;
            var lines=output.Result.Trim().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
            string last=lines.Length==0?"":lines[lines.Length-1];
            if(process.ExitCode!=0 || !last.StartsWith("LUMA_OK ") || !Int32.TryParse(last.Substring(8),out pct) || pct<0 || pct>100)
                throw new IOException((last.StartsWith("LUMA_ERR ")?last.Substring(9):"Windows şifreleme durumunu doğrulayamadı.")+"\n\nWindows BitLocker durumunu kontrol edin. Varsa anahtar dosyasını koruyun.");
            job.Notice=pct<100?"Şifreleme başlatıldı":null;
            return "BitLocker  ·  %"+pct+"\n"+(pct<100?"İşlem Windows’ta devam ediyor. Tamamlanana kadar USB’yi çıkarmayın.":"Birim şifrelendi.")+"\n\nKurtarma anahtarını güvenli ve ayrı bir yerde tutun.\n"+backup;
        }
    }
}
partial class Shell {
    int cryptMethod=SupportsBitLocker()?0:1;
    FrameworkElement DriveLockPage(FrameworkElement menu) {
        bool can=SupportsBitLocker(),installed=File.Exists(DriveLock.Wizard);
        var method=Segment(new[]{"BitLocker","VeraCrypt","USB içerik kasası"},cryptMethod,i=>{cryptMethod=i;Draw(false);});
        var pwd=Password("USB parolası");var again=Password("Parola tekrarı");
        var fields=EqualGrid(12,Labelled("Parola  ·  en az 12 karakter",pwd),Labelled("Parolayı tekrar girin",again));
        var target=Target(false,"USB");
        if(cryptMethod==0) {
            var start=Btn("USB bölümünü şifrele",()=>{
                if(!Need(true,true,true))return;
                var d=disk;var p=volume;var pass=pwd.Password;
                if(pass.Trim().Length<12 || pass.Length>128 || pass!=again.Password)throw new IOException("12–128 karakterlik iki eşleşen parola girin.");
                string backup=SaveTo("BitLocker-"+p.Letter+"-"+DateTime.Now.ToString("yyyyMMdd")+".txt","txt");if(backup==null)return;
                d.Avoid(backup);pwd.Clear();again.Clear();
                ShowSheet("BitLocker ile şifrele",Stack(T(d.Title+"\n"+p.Title+"  ·  "+Util.Bytes(p.Size),15,"ink",true,true),
                    Margin(Note("Seçili bölümün tamamı şifrelenecek. Önceden yedek alın. Kurtarma anahtarı ayrı bir sürücüye düz metin olarak yazılacak.\n"+backup,"orange","warn"),0,16),
                    Margin(EqualGrid(10,Btn("Vazgeç",Dismiss,null,"soft"),Btn("Şifrelemeyi başlat",()=>Run("USB şifreleme",j=>DriveLock.Microsoft(d,p,pass,backup,j),false),"vault")),0,16)),"vault");
            },"vault");start.IsEnabled=can;
            return Start("Şifreleme","Windows sürücü şifrelemesi",PanelOf(menu,target,method,
                can?Note("USB’nin seçili veri bölümü AES-256 ile şifrelenecek. Kurtarma anahtarı farklı bir diske kaydedilip doğrulanır."):Note("Bu Windows sürümünde yeni BitLocker bölüm şifrelemesi kullanılamıyor. Home için VeraCrypt’i seçin.","orange","info"),
                can?fields:null,can?start:Btn("VeraCrypt’e geç",()=>{cryptMethod=1;Draw(false);},"vault"),
                can?Btn("Windows’ta durumu gör",()=>Process.Start(Path.Combine(Environment.SystemDirectory,"control.exe"),"/name Microsoft.BitLockerDriveEncryption"),"link","soft"):null));
        }
        if(cryptMethod==2) {
            return Start("Şifreleme","USB dosyalarının tamamını tek bir şifreli yedeğe alın.",PanelOf(menu,target,method,fields,
                Note("Şifreli .luma kasası farklı bir sürücüye kaydedilir. Kaynaktaki dosyalar değişmez. USB bölümünün kendisini şifrelemek için VeraCrypt veya BitLocker seçin.","blue","info"),
                Btn("Tüm dosyaları şifreli yedekle",()=>{
                    if(!Need(true))return;
                    string pass=pwd.Password;
                    if(pass.Trim().Length<12 || pass!=again.Password)throw new IOException("En az 12 karakterlik iki eşleşen parola girin.");
                    var d=disk;var p=volume;
                    var targetPath=SaveTo("USB-"+DateTime.Now.ToString("yyyyMMdd")+".luma","luma");
                    if(targetPath==null)return;
                    pwd.Clear();again.Clear();
                    Run("USB içerik kasası",j=>{Storage.Guard(d,p);Native.Other(d,targetPath);return Vault.Seal(p.Root,targetPath,pass,j);},mission:ArchiveBadge);
                },"vault")));
        }
        var launch=Btn(installed?"Şifreleme sihirbazını aç":"VeraCrypt’i edin",()=>{
            if(!File.Exists(DriveLock.Wizard)){Addon(true);return;}
            if(!Need(false,true))return;
            if(volume==null)throw new IOException("VeraCrypt için USB üzerindeki bir bölümü seçin.");
            var d=disk;var p=volume;
            ShowSheet("VeraCrypt ile USB şifreleme",Stack(
                T(d.Title+"\n"+p.Title+"   ·   "+Util.Bytes(p.Size)+"\n"+DriveLock.Target(d,p),15,"ink",true,true),
                Margin(Note("Açılacak pencerede sistem dışı bölümü şifreleme seçeneğini, ardından yukarıdaki aygıtı seçin. VeraCrypt hedefi otomatik seçmez. Yanlış seçim veya biçimlendirme veri kaybına yol açabilir.","orange","warn"),0,12),
                Margin(Btn("VeraCrypt’i aç",()=>{
                    Run("Birim doğrulaması",j=>{
                        DriveLock.VerifyTarget(d,p,true);
                        Util.Local(DriveLock.Wizard);
                        Process.Start(new ProcessStartInfo(DriveLock.Wizard){WorkingDirectory=Path.GetDirectoryName(DriveLock.Wizard),UseShellExecute=true});
                        return "Şifrelemeyi VeraCrypt penceresinde tamamlayın. Hedefi tekrar doğrulayın.\n\n"+DriveLock.Target(d,p)+"\n"+p.Title;
                    },false);
                },"vault"),0,16)),"vault");
        },installed?"vault":"link");
        return Start("Şifreleme","Windows Home dâhil, veri bölümünü parolayla koruyun.",
            PanelOf(menu,target,method,T("VeraCrypt ile bölüm şifreleme",17,"ink",true),
                T("1. Dosyalarınızı başka bir diske yedekleyin.\n2. VeraCrypt’te sistem dışı bölüm şifrelemeyi seçin.\n3. USB’nin numarasını ve kapasitesini doğrulayın. Parolayı VeraCrypt’te belirleyin.",14,"muted",false,true),
                Note(installed?"Windows şifreli bölümü takınca biçimlendirme önerirse reddedin. Birimi VeraCrypt’le bağlayın.":"VeraCrypt ayrı kurulur. Resmî Windows kurulumunu tamamladıktan sonra burada Yenile’ye basın. Bu aşamada USB’ye yazılmaz.","orange","info"),
                EqualGrid(12,launch,installed?Btn("Şifreli birimi bağla",()=>{
                    if(!Need())return;if(volume==null)throw new IOException("Şifreli USB bölümünü seçin.");var d=disk;var p=volume;
                    Run("VeraCrypt",j=>{DriveLock.VerifyTarget(d,p,false);Util.Local(DriveLock.Client);
                        Process.Start(new ProcessStartInfo(DriveLock.Client,"/v "+DriveLock.Target(d,p)+" /a"){WorkingDirectory=Path.GetDirectoryName(DriveLock.Client),UseShellExecute=true});
                        return "Parola istemi VeraCrypt tarafından yönetilir.";},false);
                },"vault","soft"):Btn("Yenile",()=>Draw(false),"refresh","soft"))));
    }
}
}
