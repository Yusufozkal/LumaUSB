using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace Luma {
partial class Shell {
    static string Winget {
        get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Microsoft\WindowsApps\winget.exe");}
    }
    static bool CanInstallAddon {get{return !Storage.Admin && File.Exists(Winget);}}
    static string AddonId(bool vera){return vera?"IDRIX.VeraCrypt":"smartmontools.smartmontools";}
    static string AddonName(bool vera){return vera?"VeraCrypt":"smartmontools";}
    static string AddonUrl(bool vera){return vera?"https://veracrypt.io/en/Downloads.html":"https://www.smartmontools.org/";}
    static bool HasAddon(bool vera){return vera?File.Exists(DriveLock.Wizard):Smart.Installed;}
    void Addon(bool vera) {
        string name=AddonName(vera);
        var info=T(vera?"VeraCrypt, USB bölümlerini parolayla şifreleyebilen ayrı bir uygulamadır. Bölüm seçimi ve parola girişi kendi sihirbazında yapılır.":"smartmontools uyumlu USB disklerde ek SMART sayaçlarını okuyabilir. Fiziksel olarak desteklenmeyen bir sensörü etkinleştiremez.",14,"muted",false,true);
        var text=Note(CanInstallAddon?"Windows Paket Yöneticisi şu paketi kurmak için açılacak. Onayları kontrol edin, varsayılan konumu kullanın ve işlem bittikten sonra Yenile’ye basın.\n\n"+AddonId(vera):"Kurulumu resmî siteden indirip varsayılan konumuyla tamamlayın. Windows Paket Yöneticisi seçeneği, desteklenen sistemlerde Luma USB standart kullanıcı olarak açıldığında görünür.");
        var check=T(HasAddon(vera)?"Kurulu":"Henüz algılanmadı",14,HasAddon(vera)?"green":"muted",true);
        var launch=Btn("WinGet ile kur",()=>{
            if(!CanInstallAddon || HasAddon(vera))return;
            Process.Start(new ProcessStartInfo(Winget,"install --id "+AddonId(vera)+" --exact --source winget --interactive"){
                WorkingDirectory=Environment.SystemDirectory,UseShellExecute=true});
            check.Text="Kurulum sonucunu yenileyin";
        },"plus");
        ShowSheet(name,Stack(info,Margin(SplitGrid(check,Btn("Yenile",()=>{if(HasAddon(vera)){Dismiss();Draw(false);}else Addon(vera);},"refresh","soft",38)),0,17),
            HasAddon(vera)?null:Margin(text,0,12),
            Margin(Btn("Resmî siteyi aç",()=>Process.Start(AddonUrl(vera)),"link","tint"),0,14),
            CanInstallAddon && !HasAddon(vera)?Margin(launch,0,11):null,
            Margin(Btn("Kapat",Dismiss,null,"soft"),0,12)),vera?"vault":"health");
    }
    FrameworkElement AddonRow(bool vera) {
        bool on=HasAddon(vera);
        var title=Stack(T(AddonName(vera),15,"ink",true),Margin(T(vera?"USB bölümü şifreleme":"İlave SMART ölçümleri",13,"muted",false,true),0,3));
        return SplitGrid(SplitGrid(Margin(Tile(vera?"vault":"health",on?"green":"blue",39),0,0,11),title,0,true),
            Btn(on?"Kurulu":"Kurulum seçenekleri",()=>Addon(vera),on?"check":"plus",on?"soft":"tint",39));
    }
}
}
