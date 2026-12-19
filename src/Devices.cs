using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Collections.Generic;

namespace Luma {
partial class Shell {
    FrameworkElement Hardware(Disk d,int size) {
        if(d==null || Medium(d)!="HDD" && Medium(d)!="SSD")return DriveArt(size);
        return LoadArt(Medium(d)=="HDD"?"Platter.xaml":"Solid.xaml",size);
    }
    FrameworkElement Welcome(Disk d) {
        bool first=d==null;
        var bg=new LinearGradientBrush{StartPoint=new Point(0,.15),EndPoint=new Point(1,.83)};
        bg.GradientStops.Add(new GradientStop(ColorOf("hero1"),0));
        bg.GradientStops.Add(new GradientStop(ColorOf("hero2"),.62));
        bg.GradientStops.Add(new GradientStop(ColorOf("hero3"),1));
        var box=Box(null,0,23,"hero1",false);box.Background=bg;
        var grid=new Grid{ClipToBounds=true,MinHeight=first?161:138};
        grid.SizeChanged+=(s,e)=>grid.Clip=new RectangleGeometry(new Rect(0,0,grid.ActualWidth,grid.ActualHeight),23,23);
        var decor=new Grid{Height=first?162:140,IsHitTestVisible=false};
        for(int i=0;i<6;i++) {
            var ring=new Ellipse{Width=222+i*39,Height=94+i*22,Stroke=B("white",dark?(byte)29:(byte)108),StrokeThickness=1.25,
                Margin=new Thickness(0,-110,44-i*19,-110),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,
                RenderTransformOrigin=new Point(.5,.5),RenderTransform=new RotateTransform(-23)};
            decor.Children.Add(ring);
        }
        var art=Hardware(d,first?245:205);
        art.HorizontalAlignment=HorizontalAlignment.Right;art.VerticalAlignment=VerticalAlignment.Center;art.Margin=new Thickness(0,0,44,0);
        if(motion){
            var tr=new TranslateTransform();art.RenderTransform=tr;
            tr.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(-4,4,TimeSpan.FromSeconds(2.4)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}});
        }
        decor.Children.Add(art);grid.Children.Add(decor);
        string caption=first?(loading?"AYGITLAR ARANIYOR":"LUMA USB   /   3.0"):(mediaChoice==""?d.TypeTitle:mediaChoice+"   ·   USB   ·   Seçiminiz")+"    •    Disk "+d.Id;
        string title=first?(loading?"Biraz bekleyin":disks.Length==0?"USB aygıtınızı bağlayın":"Bir aygıt seçin"):d.DisplayName;
        string desc=first?(loading?"Windows bağlı diskleri tanımlıyor.":disks.Length==0?"Bir USB bellek, harici SSD veya HDD takın. Liste kendiliğinden yenilenir.":"Aygıtın adını ve kapasitesini kontrol edin. Seçim yapmak dosyalarınızı değiştirmez."):
            (volume==null?"Harfsiz disk":volume.Title+"   ·   "+volume.Fs)+"   ·   "+Util.Bytes(d.Size)+(volume!=null && volume.Capacity>0?"   ·   "+Util.Bytes(volume.Free)+" boş":"");
        var head=T(title,first?29:24,"heroText",true);head.ToolTip=title;
        var body=Stack(T(caption,12,"heroSub",true),Margin(head,0,7),Margin(T(desc,14,"heroSub",false,true),0,6));
        if(d!=null && volume!=null && volume.Capacity>0){
            var fill=Box(null,0,4,"btn",false);fill.HorizontalAlignment=HorizontalAlignment.Left;
            var track=Box(fill,0,4,"card",false);track.Height=5;track.Background=B("white",119);
            double ratio=Math.Max(0,Math.Min(1,1.0-(double)volume.Free/volume.Capacity));
            track.SizeChanged+=(s,e)=>{fill.Width=ratio*track.ActualWidth;if(motion){var a=Ease(fill.Width,530);a.From=0;fill.BeginAnimation(WidthProperty,a);}};
            body.Children.Add(Margin(track,0,12));
        }
        body.VerticalAlignment=VerticalAlignment.Center;
        grid.Children.Add(Margin(body,28,18,306,18));box.Child=grid;
        return box;
    }
    string DiskDetails(Disk d){
        return d.SystemDisk?"Windows / sistem   ·   Korumalı":d.Partial?"Eksik bölüm bilgisi   ·   Korumalı":
            d.Monitor?"Yalnızca inceleme":d.ReadOnly?"Yazma korumalı":d.Health=="Unhealthy"||d.Health=="Warning"?"Windows uyarısı":d.TypeTitle;
    }
    FrameworkElement TagLabel(string label,string tone) {
        var b=Box(T(label,12.5,tone,true),0,13,"soft",false);
        b.Padding=new Thickness(11,6,11,6);b.Background=B(tone,dark?(byte)35:(byte)19);
        b.VerticalAlignment=VerticalAlignment.Center;b.HorizontalAlignment=HorizontalAlignment.Left;
        return b;
    }
    FrameworkElement DiskRow(Disk d,bool simple) {
        var art=Hardware(d,74);art.Height=52;
        var left=Box(art,3,14,"soft",false);left.Width=89;left.Height=63;
        string text=d.DisplayName;
        var head=T(text,16.5,"ink",true);head.ToolTip=text;
        var line="Disk "+d.Id+"   ·   "+Util.Bytes(d.Size)+"   ·   "+(d.Letters!=""?d.Letters:"Harfsiz");
        var label=Stack(head,Margin(T(line,13.5,"muted"),0,4));
        if(!simple || d.Media=="HDD"||d.Media=="SSD") {
            string detail=simple?(d.Media=="SSD"?"Harici katı hâl sürücüsü":"Harici sabit disk"):(d.ReadOnly||d.Monitor?d.TypeTitle+"   ·   ":"")+d.Style+"   ·   "+d.Parts.Length+" bölüm";
            label.Children.Add(Margin(T(detail,12.5,"muted"),0,2));
        }else label.Children.Add(Margin(T("Windows ortam türünü bildirmedi.",12.5,"muted"),0,2));
        var content=SplitGrid(Margin(left,0,0,17),label,0,true);
        string tone=d.Monitor||d.ReadOnly?"purple":d.Health=="Unhealthy"||d.Health=="Warning"?"orange":d.Media=="SSD"?"teal":d.Media=="HDD"?"purple":"blue";
        var end=Row(TagLabel(DiskDetails(d),tone),Margin(Icon("right","muted",17),14));
        var b=Clickable(SplitGrid(content,Margin(end,14)),()=>ChooseDisk(d),"Disk "+d.Id+" seç","card",17,14);
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.BorderBrush=B("line");b.BorderThickness=new Thickness(1);
        b.IsEnabled=!loading;
        System.Windows.Automation.AutomationProperties.SetHelpText(b,d.Title+" "+d.TypeTitle+" "+d.Letters);
        return b;
    }
    void ChooseDisk(Disk d) {
        if(loading || !disks.Contains(d) || (autoMode&&!d.Usb))return;
        var list=d.Parts.Where(x=>x.Ready).ToArray();
        if(list.Length<=1 || !d.Usb){ Select(d,list.FirstOrDefault());return; }
        var rows=Stack(T(d.Title,15,"ink",true,true),Margin(Note("Bu diskte birden fazla bölüm var. Dosyalarınızın bulunduğu bölümü seçin. Tüm diski etkileyen işlemler ayrıca belirtilir."),0,12,0,5));
        foreach(var p in list) rows.Children.Add(Margin(PartitionRow(d,p),0,9));
        ShowSheet("Hangi bölüm?",rows,"format","blue",535);
    }
    FrameworkElement PartitionRow(Disk d,Part p) {
        string name=p==null?"Harfsiz disk":p.Ready?p.Title:p.Title+"  ·  Harfsiz";
        string desc=p==null?"Tüm disk işlemleri":(String.IsNullOrEmpty(p.Fs)?"Tanımsız":p.Fs)+"   ·   "+Util.Bytes(p.Size)+"   ·   Bölüm "+p.Number;
        var item=SplitGrid(Stack(T(name,14.5,"ink",true),Margin(T(desc,13,"muted"),0,3)),Icon(disk==d && volume==p?"check":"right","blue",18));
        var b=Clickable(item,()=>Select(d,p),name,"soft",12,13);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        return b;
    }
    Button RefreshControl() {
        var b=Btn(loading?"Aranıyor…":"Yenile",Reload,"refresh","soft",36);
        b.IsEnabled=!loading;b.ToolTip="Aygıtları yenile  ·  F5";return b;
    }
    FrameworkElement DevicePage(bool simple) {
        if(!simple && disk!=null)return Inspector();
        var body=Stack();
        if(simple)body.Children.Add(Margin(Welcome(null),0,0,0,20));
        else body.Children.Add(Margin(SplitGrid(T("Aygıtlar",29,"ink",true),RefreshControl()),0,0,0,8));
        if(simple && resumeGoal!=Aim.None)body.Children.Add(Margin(Note(AimName(resumeGoal)+"   ·   Kaldığınız yerden devam etmek için aynı aygıtı ve bölümü seçin. İşlem otomatik başlamaz.","blue","shield"),0,0,0,13));
        if(scanError!="")body.Children.Add(Margin(Note("Aygıt listesi eksik olabilir. "+scanError,"orange","warn"),0,8,0,10));
        if(lastResult!="")body.Children.Add(Margin(Note(lastResult),0,6,0,8));
        var usb=disks.Where(d=>d.Usb).ToArray();
        var local=disks.Where(d=>d.Monitor).ToArray();
        if(simple)body.Children.Add(SplitGrid(T("Bağlı aygıtlar"+(loading?"":"   ·   "+usb.Length),18,"ink",true),RefreshControl()));
        else body.Children.Add(Margin(T("USB üzerinden bağlı   ·   "+usb.Length,16,"ink",true),0,9,0,2));
        foreach(var d in usb)body.Children.Add(Margin(DiskRow(d,simple),0,10));
        if(usb.Length==0 && !simple)body.Children.Add(Margin(Note(loading?"Bağlı aygıtlar aranıyor…":"Uygun bir USB aygıtı bulunamadı."),0,9));
        if(!simple) {
            body.Children.Add(Margin(SplitGrid(T("Dahili ve diğer diskler   ·   "+local.Length,16,"ink",true),TagLabel("Salt okunur","purple")),0,21,0,1));
            foreach(var d in local)body.Children.Add(Margin(DiskRow(d,false),0,10));
            if(local.Length==0&&!loading)body.Children.Add(Margin(Note("Windows desteklenen bir dahili disk bildirmedi."),0,9));
            body.Children.Add(Margin(T("Dahili disklerde yalnızca bilgi ve tanılama sunulur. Sistem diskinde ham sektör taraması da kapalıdır.",13,"muted",false,true),1,14));
        } else {
            var hint=T("Bilgisayarın içindeki diskler için Detaylı modu seçin.",13,"muted",false,true);
            body.Children.Add(Margin(Row(Icon("shield","muted",16),Margin(hint,8)),2,17));
        }
        if(!admin&&scanError!="")body.Children.Add(Margin(Btn("Yönetici olarak aç",Elevate,"shield","tint"),0,12));
        return body;
    }
    void AllDevices(){
        ClearSelection();lastResult="";page="home";Draw();
    }
    FrameworkElement Inspector() {
        var d=disk;
        var title=SplitGrid(Btn("Tüm aygıtlar",AllDevices,"back","soft",36),RefreshControl());
        var parts=Stack(T("Bölümler",16,"ink",true));
        foreach(var p in d.Parts) {
            string unit=p.Capacity>0?Util.Bytes(p.Free)+" boş":p.Ready?"Kapasite bildirilmedi":"Sürücü harfi yok";
            parts.Children.Add(Margin(SplitGrid(T(p.Title+"   ·   "+p.Fs,14,"ink",true),T(Util.Bytes(p.Size)+"   ·   "+unit,13,"muted")),0,10));
        }
        if(d.Parts.Length==0)parts.Children.Add(Margin(T(d.Partial?"Bölüm bilgileri alınamadı.":"Listelenebilen bölüm yok.",14,"muted"),0,9));
        string note=d.SystemDisk?"Windows bu diski kullanıyor. Sağlık verilerine bakabilirsiniz. Biçimlendirme, onarım ve sektör taraması kapalıdır.":
            d.Monitor?"Bu aygıtta diski değiştiren işlemler kapalıdır. Desteklenen sağlık verilerini Disk sağlığı bölümünde görebilirsiniz.":
            d.ReadOnly?"Yazma koruması etkin. Kaynak üzerinde değişiklik yapılamaz.":"Sol menüden yapacağınız işlemi seçin. Silme işlemlerinde hedefi ayrıca onaylayacaksınız.";
        var info=EqualGrid(9,Stat("Windows durumu",Health.Status(d.Health)),Stat("Bölüm düzeni",d.Style),Stat("Sektör boyutu",d.Sector+" bayt"));
        var extra=Stack(T(d.TypeTitle+"   ·   Disk "+d.Id+"   ·   "+Util.Bytes(d.Size),14.5,"ink",true,true),Margin(T("Seri sonu   ·   "+SerialHint(d),13,"muted"),0,4));
        var details=SplitGrid(extra,TagLabel(DiskDetails(d),d.Monitor?"purple":"blue"));
        var actions=Stack();
        if(d.Usb && volume!=null && volume.Ready) {
            actions.Children.Add(EqualGrid(10,Btn("Dosyaları aç",OpenFiles,"folder","soft"),Btn("Güvenle çıkar",EjectSheet,"eject","tint")));
        }
        return Stack(title,Margin(T(d.DisplayName,28,"ink",true,true),0,17),Margin(PanelOf(details,info,parts,Note(note,d.Monitor?"purple":"blue","shield"),actions.Children.Count>0?actions:null),0,15),
            lastResult!=""?Margin(Note(lastResult),0,12):null);
    }
    FrameworkElement Stat(string label,string value) {
        return Box(Stack(T(label,12.5,"muted",false,true),Margin(T(value,15,"ink",true,true),0,4)),13,12,"soft",false);
    }
    static string SerialHint(Disk d){return String.IsNullOrWhiteSpace(d.Serial)?"Bildirilmedi":d.Serial.Substring(Math.Max(0,d.Serial.Length-8));}
    void OpenFiles(){if(Need(true)){Native.Match(disk,volume);Explore(volume.Root);}}
    void EjectSheet(){
        if(!Need(true)||!disk.Usb)return;
        var d=disk;var p=volume;
        ShowSheet("USB’yi çıkar",Stack(T(d.Title+"\n"+d.Letters,15,"ink",true,true),Margin(Note("Önce dosyaları kapatın. Windows güvenle çıkarabileceğinizi bildirmeden USB’yi ayırmayın."),0,15),
            Margin(Btn("Çıkarma isteği gönder",()=>Run("USB çıkarılıyor",j=>Eject(d,p),false,true,mission:EjectBadge),"eject"),0,18)),"eject");
    }
}
}
