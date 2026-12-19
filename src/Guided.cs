using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

namespace Luma {
partial class Shell {
    enum Aim { None,Health,Backup,Rescue,Windows,Format,Protect,Transfer }
    bool autoMode;
    Aim goal;
    int useCase;
    string mediaChoice="";
    string Medium(Disk d){
        return autoMode && disk!=null && disk.Key==d.Key && String.IsNullOrEmpty(d.Media) && mediaChoice!=""?mediaChoice:d.Media;
    }
    void ChooseMedium(){
        if(disk==null || !disk.Usb || !autoMode || !String.IsNullOrEmpty(disk.Media) || goal!=Aim.None)return;
        var head=T("Windows bağlantıyı USB olarak tanıdı. İçindeki diskin türünü biliyorsanız seçebilirsiniz. Bu tercih yalnızca bu seçimdeki önerileri değiştirir.",14,"ink",false,true);
        var body=Stack(head);
        string[] values={"","SSD","HDD"};
        string[] titles={"USB bellek veya emin değilim","Harici SSD","Harici HDD"};
        for(int i=0;i<3;i++){
            string value=values[i];bool active=value==mediaChoice;
            var art=value==""?DriveArt(58):LoadArt(value=="HDD"?"Platter.xaml":"Solid.xaml",58);art.Height=43;
            var label=SplitGrid(Margin(art,0,0,10),T(titles[i],15,"ink",true,true),0,true);
            var option=Clickable(SplitGrid(label,Icon(active?"check":"right","blue",18)),()=>{
                mediaChoice=value;Dismiss();Draw();
            },titles[i],active?"tint":"soft",13,12);
            option.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            body.Children.Add(Margin(option,0,12));
        }
        body.Children.Add(Margin(Note("Bu seçim diski değiştirmez ve yazma korumasını kaldırmaz."),0,15));
        ShowSheet("USB’ye ne bağlı?",body,"boot","blue",515);
    }
    string guideIso="";
    // Only restore a form after a fresh, explicit device selection. Never carry paths, passwords or consent.
    string resumeId="",resumeMedium="";
    int resumeUse;
    Aim resumeGoal;
    static string SelectionId(Disk d,Part p){
        string text=String.Join("\n",new[]{d.Key,d.Layout,d.Bus,d.Media,p==null?"_":p.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)});
        using(var hash=System.Security.Cryptography.SHA256.Create())
            return Util.Hex(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text)));
    }
    string ElevationArgs(){
        if(!autoMode)return page+" "+ViewOptions();
        if(disk==null || goal==Aim.None || !disk.Usb || !Available(disk,volume).Contains(goal))return "guide";
        int hint=mediaChoice=="HDD"?1:mediaChoice=="SSD"?2:0;
        return "guide "+(int)goal+","+useCase+","+hint+","+SelectionId(disk,volume);
    }
    void ReadResume(string text){
        resumeGoal=Aim.None;resumeId="";resumeUse=0;resumeMedium="";
        if(text==null || !System.Text.RegularExpressions.Regex.IsMatch(text,@"\A[1-7],[0-2],[0-2],[a-f0-9]{64}\z"))return;
        resumeGoal=(Aim)(text[0]-'0');resumeUse=text[2]-'0';
        resumeMedium=text[4]=='1'?"HDD":text[4]=='2'?"SSD":"";resumeId=text.Substring(6);
    }
    void ContinuePlan(){
        if(!autoMode || disk==null || resumeGoal==Aim.None)return;
        if(disk.Usb && resumeId==SelectionId(disk,volume)){
            if(String.IsNullOrEmpty(disk.Media))mediaChoice=resumeMedium;
            if(Available(disk,volume).Contains(resumeGoal)){
                goal=resumeGoal;
                if(goal==Aim.Format && (resumeUse!=2 || CanOfferFat))useCase=resumeUse;
            }
        }
        ReadResume("");
    }
    readonly HashSet<string> alerts=new HashSet<string>();
    bool AtRisk(Disk d){
        return d.Health=="Unhealthy" || d.Health=="Warning" || alerts.Contains(d.Key) ||
            reading!=null && reading.Device.Key==d.Key && reading.Alert ||
            surface!=null && surface.Key==d.Key && (surface.Bad>0 || surface.Retry>0);
    }
    static bool CanReadFiles(Part p){
        return p!=null && p.Ready && !String.IsNullOrWhiteSpace(p.Fs) && p.Fs!="RAW" && p.Fs!="Unknown" && p.Capacity>0;
    }
    static bool NewMedium(Disk d){return d.Parts.Length==0 && (d.Style=="RAW" || d.Style=="Raw" || d.Style=="0");}
    List<Aim> Available(Disk d,Part p){
        var choices=new List<Aim>();
        if(d==null || !d.Usb || d.Parts==null || p!=null && !d.Parts.Contains(p))return choices;
        bool files=CanReadFiles(p),caution=AtRisk(d)||!d.Writable || !files && !NewMedium(d);
        if(caution)choices.Add(Aim.Rescue);
        if(Medium(d)=="HDD" && files && !caution)choices.Add(Aim.Backup);
        choices.Add(Aim.Health);
        if(files && !choices.Contains(Aim.Backup))choices.Add(Aim.Backup);
        if(caution)return choices;
        bool flash=Medium(d)!="SSD" && Medium(d)!="HDD";
        if(flash && d.Size>=8000000000L && d.Parts.Length<=1)choices.Add(Aim.Windows);
        else if(files)choices.Add(Aim.Transfer);
        if(files)choices.Add(Aim.Protect);
        choices.Add(Aim.Rescue);
        if((files?p.Size:d.Size)>=64L*1024*1024)choices.Add(Aim.Format);
        return choices;
    }
    void ResetGoal() { goal=Aim.None;guideIso="";useCase=0; }
    void GuideBack(){
        if(!autoMode || busy || overlay!=null || disk==null)return;
        if(goal==Aim.None)AllDevices();
        else {ResetGoal();Draw();}
    }
    void GuidePreferences(){
        Action update=()=>{SaveAppearance();Dismiss();Draw(false);GuidePreferences();};
        ShowSheet("Tercihler",Stack(
            Labelled("Renk paleti",ColorChoice(update)),
            Margin(Labelled("Animasyonlar",Segment(new[]{"Açık","Azaltılmış"},motion?0:1,i=>{motion=i==0;update();})),0,17),
            Margin(Note("Tam otomatik modda aygıtı ve amacınızı seçin. Detaylı modda tüm araçlara, görevlere ve dahili disk bilgilerine ulaşabilirsiniz."),0,16),
            Margin(Btn("Kullanım kılavuzu",Help,"info","soft"),0,13),
            !admin?Margin(Btn("Yönetici olarak aç",Elevate,"shield","tint"),0,10):null,
            Margin(Btn("Bitti",Dismiss,"check"),0,13)),"settings","blue",500);
    }
    FrameworkElement StepLine(int step) {
        var path=Row();
        string[] titles={"Aygıt","İşlem","Hazırlık"};
        for(int i=0;i<3;i++) {
            if(i>0)path.Children.Add(Margin(new Border{Width=41,Height=2,Background=B(i>step?"line":"blue")},12,0,12));
            string tone=i>step?"muted":"blue";
            FrameworkElement badge=i<step?Icon("check","white",15):T((i+1).ToString(),13,i==step?"white":"muted",true);
            badge.HorizontalAlignment=HorizontalAlignment.Center;
            var circle=Box(badge,0,14,i<=step?"btn":"card",i>step);
            circle.Width=circle.Height=27;
            path.Children.Add(circle);path.Children.Add(Margin(T(titles[i],14,tone,i==step),8));
        }
        path.HorizontalAlignment=HorizontalAlignment.Center;
        var bar=new Grid{Height=39};
        AutomationProperties.SetName(bar,"Adım "+(step+1)+" / 3   "+titles[step]);
        if(step>0){
            var back=Btn("Geri",GuideBack,"back","soft",36);back.ToolTip="Bir önceki adım  ·  Esc";
            back.HorizontalAlignment=HorizontalAlignment.Left;bar.Children.Add(back);
        }
        bar.Children.Add(path);
        if(step>0 && loading){
            var waiting=T("Kontrol ediliyor…",12.5,"muted");waiting.HorizontalAlignment=HorizontalAlignment.Right;bar.Children.Add(waiting);
        }
        return bar;
    }
    FrameworkElement GuidePage() {
        int step=disk==null?0:goal==Aim.None?1:2;
        return Stack(Margin(StepLine(step),0,0,0,16),step==0?DevicePage(true):step==1?ChooseAim():Plan());
    }
    static string AimName(Aim which){
        switch(which){
            case Aim.Backup:return "Dosyalarımı yedekle";
            case Aim.Transfer:return "Klasör aktar";
            case Aim.Health:return "Sağlığı kontrol et";
            case Aim.Windows:return "Windows USB’si hazırla";
            case Aim.Format:return "Biçimlendir";
            case Aim.Rescue:return "Dosyalarımı kurtar";
            case Aim.Protect:return SupportsBitLocker()?"Bölümü şifrele":"Şifreli yedek al";
            default:return "";
        }
    }
    static string AimIcon(Aim which){
        return new[]{"home","health","backup","recovery","boot","format","vault","folder"}[(int)which];
    }
    static string AimTone(Aim which){
        return new[]{"blue","green","blue","orange","teal","red","purple","teal"}[(int)which];
    }
    string AimHint(Aim which) {
        switch(which) {
            case Aim.Health:return Medium(disk)=="SSD"?"Sıcaklık ve varsa aşınma bilgisi.":Medium(disk)=="HDD"?"SMART ve okuma hataları.":"Windows durumu ve desteklenen sensörler.";
            case Aim.Backup:return "Ayrı bir diske doğrulanmış kopya al.";
            case Aim.Transfer:return "Bu aygıta bilgisayardan dosya gönder.";
            case Aim.Windows:return "ISO dosyasından kurulum belleği oluştur.";
            case Aim.Format:return NewMedium(disk)?"Yeni bir bölüm oluştur.":"Seçili bölümdeki dosyaları sil ve yenile.";
            case Aim.Protect:return SupportsBitLocker()?"BitLocker ile parola koy.":"Dosyaları parolalı bir kasaya kopyala.";
            default:return "Önce kopyala, sonra kayıp dosyaları ara.";
        }
    }
    void SetGoal(Aim which) {
        if(loading||!autoMode || !Available(disk,volume).Contains(which))return;
        ResetGoal();goal=which;Draw();
    }
    FrameworkElement AimCard(Aim which) {
        var info=Stack(T(AimName(which),16,"ink",true,true),Margin(T(AimHint(which),13,"muted",false,true),0,4));
        var left=SplitGrid(Margin(Tile(AimIcon(which),AimTone(which),44),0,0,14),info,0,true);
        var b=Clickable(SplitGrid(left,Margin(Icon("right","muted",16),8)),()=>SetGoal(which),AimName(which),"card",17,16);
        b.MinHeight=86;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        b.BorderBrush=B("line");b.BorderThickness=new Thickness(1);b.IsEnabled=!loading;
        AutomationProperties.SetHelpText(b,AimHint(which));
        return b;
    }
    FrameworkElement ChooseAim() {
        var d=disk;var choices=Available(d,volume);
        var list=Stack(Welcome(d));
        string caution=AtRisk(d)?"Aygıtta uyarı var. Önce verilerinizi koruyun. Otomatik modda yazma işlemleri kapatıldı.":
            d.ReadOnly?"Yazma koruması açık. Yalnızca diski değiştirmeyen işlemler gösteriliyor.":
            !CanReadFiles(volume) && !NewMedium(d)?"Okunabilir bir bölüm görünmüyor. Kayıp verileriniz varsa önce kurtarma seçin. Bölüm araçları Detaylı modda.":
            d.Parts.Length>1?"Bu diskte birden çok bölüm var. Kurulum medyası için Detaylı modu kullanın.":"";
        if(caution!="")list.Children.Add(Margin(Note(caution,"orange","warn"),0,13));
        var tools=Row();
        if(String.IsNullOrEmpty(d.Media))tools.Children.Add(Margin(Btn(mediaChoice==""?"Türü belirt":"Türü değiştir",ChooseMedium,"down","soft",36),0,0,9));
        if(CanReadFiles(volume))tools.Children.Add(Btn("Dosyaları aç",OpenFiles,"folder","soft",36));
        if(volume!=null && volume.Ready)tools.Children.Add(Margin(Btn("Güvenle çıkar",EjectSheet,"eject","tint",36),9));
        tools.IsEnabled=!loading;
        list.Children.Add(Margin(SplitGrid(T("Ne yapmak istiyorsunuz?",21,"ink",true),tools),0,18,0,3));
        for(int i=0;i<choices.Count;i+=2){
            var line=i+1<choices.Count?EqualGrid(13,AimCard(choices[i]),AimCard(choices[i+1])):EqualGrid(13,AimCard(choices[i]),new Border());
            list.Children.Add(Margin(line,0,11));Appear(line,10,50+i*25);
        }
        var tip=AtRisk(d)?rescueNote:Medium(d)=="HDD"?"Sabit diskinizden alışılmadık ses geliyorsa taramayı başlatmayın.":Medium(d)=="SSD"?"SSD için hızlı biçimlendirme önerilir. Windows kurulumu ve tam biçimlendirme Detaylı modda.":"Tam biçimlendirme, ISO özelleştirme ve diğer araçlar Detaylı modda.";
        list.Children.Add(Margin(SplitGrid(Margin(Icon("info","muted",16),0,0,8),T(tip,13,"muted",false,true),0,true),1,16));
        return list;
    }
}
}
