using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Luma {
partial class Shell {
    int badges;
    TextBlock xpLabel;
    const int LinkBadge=0,InspectBadge=1,DigestBadge=2,ProfileBadge=3,ArchiveBadge=4,CopyBadge=5,ReportBadge=6,EjectBadge=7;
    static readonly string[] Badges={"İlk bağlantı","İmaj kâşifi","Parmak izi","Tasarımcı","Kasa ustası","Çifte kontrol","Gözlemci","Güvenli çıkış"};
    static readonly string[] Hints={"Listeden bir USB seç.","Bir ISO ya da disk imajını incele.","Bir dosyanın SHA-256 değerini hesapla.","Windows yanıt dosyası veya yeni ISO kaydet.","Şifreli bir .luma kasası oluştur.","USB’den doğrulanmış dosya yedeği al.","Disk sağlığı raporunu başka diske kaydet.","USB’yi güvenle çıkar."};
    static readonly string[] Emblems={"boot","file","hash","settings","vault","backup","health","eject"};
    static readonly string[] Tones={"blue","purple","teal","pink","green","teal","orange","blue"};
    static readonly string[] Levels={"Meraklı","Gezgin","Teknisyen","Uzman","Usta"};
    int Won {get{return Enumerable.Range(0,Badges.Length).Count(i=>(badges&(1<<i))!=0);}}
    int Level {get{return Won/2;}}
    string LevelTitle {get{return "Sv. "+(Level+1)+"   ·   "+(Won*25)+" XP";}}
    void LoadBadges(){badges=previewMode?0:Preferences.Read("Badges",0)&255;}
    bool Earn(int n) {
        if(!quests || n<0 || n>=Badges.Length || (badges&(1<<n))!=0)return false;
        if(!previewMode)badges|=Preferences.Read("Badges",0)&255;
        if((badges&(1<<n))!=0)return false;
        badges|=1<<n;
        if(!previewMode)Preferences.Set("Badges",badges);
        if(xpLabel!=null)xpLabel.Text=LevelTitle;
        return true;
    }
    FrameworkElement BadgeButton() {
        xpLabel=T(LevelTitle,12.5,"blue",true);
        var b=Clickable(Row(Icon("trophy","blue",17),Margin(xpLabel,7)),MissionSheet,"Görevler ve rozetler","tint",17);
        b.Height=34;b.Padding=new Thickness(12,0,12,0);b.ToolTip="Görevler ve rozetler  ·  "+Won+"/"+Badges.Length;
        return Margin(b,0,0,9);
    }
    void GoMission(int n) {
        Dismiss();
        switch(n){
            case LinkBadge:PickDisk();return;
            case InspectBadge:editing=false;bootMode=0;Nav("boot");return;
            case DigestBadge:tool=1;Nav("tools");return;
            case ProfileBadge:editing=true;bootMode=0;Nav("boot");return;
            case ArchiveBadge:vaultMode=0;vaultPath="";Nav("vault");return;
            case CopyBadge:backupMode=0;Nav("backup");return;
            case ReportBadge:healthMode=0;Nav("health");return;
            case EjectBadge:tool=0;Nav("tools");return;
        }
    }
    void MissionSheet() {
        var track=Box(null,0,5,"line",false);track.Height=8;
        var fill=Box(null,0,5,"btn",false);fill.HorizontalAlignment=HorizontalAlignment.Left;fill.Width=0;track.Child=fill;
        track.SizeChanged+=(s,e)=>{
            double w=track.ActualWidth*Won/Badges.Length;
            if(motion)fill.BeginAnimation(WidthProperty,Ease(w,550));else fill.Width=w;
        };
        var body=Stack(SplitGrid(T("Seviye "+(Level+1)+"   ·   "+Levels[Level],19,"ink",true),T(Won*25+" / 200 XP",14,"blue",true)),
            Margin(track,0,12),Margin(T(Won==8?"Tüm rozetler senin.":Won+" / 8 rozet    ·    Sonraki seviyeye "+(50-Won%2*25)+" XP",13,"muted"),0,8,0,10));
        for(int i=0;i<Badges.Length;i++){
            int n=i;bool won=(badges&(1<<n))!=0;
            var left=SplitGrid(Margin(Tile(Emblems[n],Tones[n],37),0,0,12),Stack(T(Badges[n],14,"ink",true),Margin(T(Hints[n],12.5,"muted",false,true),0,2)),0,true);
            var right=won?(FrameworkElement)Row(Icon("check","green",16),Margin(T("Alındı",12,"green",true),5)):Row(T("+25 XP",12,"blue",true),Margin(Icon("right","blue",14),6));
            var b=Clickable(SplitGrid(left,Margin(right,7)),()=>GoMission(n),Badges[n],won?"soft":null,12,9);
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;body.Children.Add(Margin(b,0,3));
            if(motion)Appear(b,7,n*27);
        }
        body.Children.Add(Margin(T("Rozetler yalnızca bir kez verilir. Görev seçmek hiçbir disk işlemini başlatmaz.",12,"muted",false,true),0,14));
        ShowSheet("Görevler ve rozetler",body,"trophy","purple",548);
    }
    FrameworkElement AwardPanel(int n) {
        var tile=Tile(Emblems[n],Tones[n],39);
        var message=Stack(T("Rozet kazandın  ·  "+Badges[n],14,"ink",true,true),Margin(T(Won%2==0?"Yeni seviye  ·  "+Levels[Level]:"Seviye "+(Level+1)+"  ·  "+Levels[Level],12.5,"muted"),0,3));
        var reward=Box(SplitGrid(SplitGrid(Margin(tile,0,0,11),message,0,true),Margin(T("+25 XP",14,"blue",true),8)),14,14,"tint",false);
        Appear(reward,16,130);
        return Margin(reward,0,16);
    }
    void BadgeBurst() {var layer=overlay as Grid;if(layer!=null)Burst(layer,ActualWidth*.5,ActualHeight*.5);}
}
}
