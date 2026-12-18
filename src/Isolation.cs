using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
namespace Luma {
sealed class Isolation {
    internal long Start,Length;
    internal const long M=1048576,Guard=16*M,Edge=32*M;
    internal static Isolation Plan(Disk disk,Surface s) {
        if(disk==null || s==null || s.Quick || !s.Finished || s.Checked!=disk.Size ||
            String.IsNullOrWhiteSpace(disk.Key) || String.IsNullOrWhiteSpace(disk.Layout) || disk.Sector<512 || disk.Sector>65536 ||
            disk.Size<=0 || disk.Size%disk.Sector!=0 || M%disk.Sector!=0 || s.Sector!=disk.Sector || s.Size!=disk.Size || s.Key!=disk.Key || s.Layout!=disk.Layout)
            throw new IOException("Bu USB için tamamlanmış bir tam yüzey taraması gerekli.");
        if(s.Bad<=0 || s.BadAddresses.Count!=s.Bad || s.BadAddresses.Distinct().Count()!=s.Bad)throw new IOException("Yalıtılacak doğrulanmış okuma hatası bulunmadı.");
        long begin=Edge,limit=(disk.Size-Edge)/M*M;
        var best=new Isolation();
        Action<long> choose=end=>{if(end-begin>best.Length){best.Start=begin;best.Length=end-begin;}};
        foreach(long sector in s.BadAddresses.OrderBy(x=>x)){
            if(sector<0 || sector>=disk.Size/disk.Sector)throw new IOException("Tarama adresi geçersiz.");
            long pos=sector*disk.Sector;
            if(pos<Edge || pos>=limit)throw new IOException("Diskin başlangıç veya bitiş alanı sorunlu. Yeni bir bölüm tablosuna güvenilemez. Aygıtı değiştirin.");
            choose(pos/M*M-Guard);
            begin=Math.Max(begin,pos/M*M+M+Guard);
        }
        choose(limit);
        if(best.Length<256*M)throw new IOException("Yeterli kesintisiz alan kalmadı. Aygıtı değiştirin.");
        return best;
    }
    internal string Explain(Disk d) {
        return "Kullanılacak alan  "+Util.Bytes(Length)+"    ·    Dışarıda kalan  "+Util.Bytes(d.Size-Length)+
            "\nBaşlangıç  "+(Start/M)+" MiB    ·    Uzunluk  "+(Length/M)+" MiB";
    }
    internal static string Apply(Disk d,Surface s,Job j) {
        var plan=Plan(d,s);
        var opts=new Options{Fs="exFAT",Label="LUMA",Style="GPT",SliceStart=plan.Start,SliceSize=plan.Length};
        j.Report(-1,"Seçilen aralıkta GPT ve exFAT hazırlanıyor",true);
        var reply=Storage.Call("isolate",d,null,true,opts);
        var actual=Storage.ResultPart(reply,opts);
        if(actual.Offset!=plan.Start || actual.Size!=plan.Length || s.CountIn(actual)!=0)
            throw new IOException("Yeni bölüm beklenen aralıkla eşleşmedi. Bu USB’yi kullanmayın.");
        return "Yeni bölüm doğrulandı.\n"+plan.Explain(d)+"\n\nYalnız bu bölümü biçimlendirin. Bölüm tablosunu silmek veya ham imaj yazmak ayrımı kaldırır. Aygıta önemli veriler emanet etmeyin.";
    }
}
partial class Shell {
    FrameworkElement IsolationPreview(Isolation plan,Disk d,Surface scan) {
        var track=new Grid{Height=18,ClipToBounds=true};
        var background=Box(null,0,7,"line",false);track.Children.Add(background);
        var good=Box(null,0,6,"btn",false);good.HorizontalAlignment=HorizontalAlignment.Left;track.Children.Add(good);
        var flags=scan.BadAddresses.Select(addr=>new {Address=addr,Marker=new Border{Width=3,Background=B("red"),HorizontalAlignment=HorizontalAlignment.Left,ToolTip="Okunamayan LBA "+addr}}).ToList();
        foreach(var f in flags)track.Children.Add(f.Marker);
        track.SizeChanged+=(sender,e)=>{
            double k=track.ActualWidth/d.Size;
            good.Margin=new Thickness(plan.Start*k,0,0,0);good.Width=plan.Length*k;
            foreach(var f in flags)f.Marker.Margin=new Thickness(Math.Min(track.ActualWidth-3,f.Address*d.Sector*k),0,0,0);
        };
        var legend=SplitGrid(T("Yeni bölüm  ·  "+Util.Bytes(plan.Length)+"   /   %"+(100.0*plan.Length/d.Size).ToString("0.0"),13,"blue",true),
          T("Dışarıda  ·  "+Util.Bytes(d.Size-plan.Length),13,"muted",true));
        return Box(Stack(legend,Margin(track,0,10,0,9),T("Kırmızı çizgiler okuma hatalarını gösterir. Gri alanlar ayrılmayacak.",12.5,"muted",false,true)),14,13,"soft",false);
    }
    FrameworkElement IsolatePanel(FrameworkElement modes,FrameworkElement choose) {
        string text="Hata veren mantıksal adreslerin iki yanında en az 16 MiB bırakılır. Kalan en büyük kesintisiz aralıkta tek bir exFAT bölümü oluşturulur.";
        Isolation plan=null;string reason="";
        try{plan=Isolation.Plan(disk,surface);}catch(IOException e){reason=e.Message;}
        var d=disk;var s=surface;
        var go=Btn("Planı onayla",()=>{
            if(!Need(false,true,true) || disk!=d || surface!=s)return;
            var latest=Isolation.Plan(d,s);
            Confirm("Hatalı alanları dışarıda bırak",latest.Explain(d)+"\n\nTüm bölümler silinerek GPT ve exFAT oluşturulacak. Bu yöntem aygıtı onarmaz.",true,j=>Isolation.Apply(d,s,j));
        },"warn","danger");
        go.IsEnabled=plan!=null && !disk.ReadOnly;
        return PanelOf(Target(true,"Yeniden bölümlenecek aygıt"),modes,choose,
           T(text,14,"ink",false,true),
           plan!=null?IsolationPreview(plan,d,s):Note(reason),
           Note("Tüm veriler silinir. Aynı bölümü biçimlendirmek ayrımı korur. Diski yeniden bölümlemek veya ham imaj yazmak kaldırır. Bellek denetleyicisi fiziksel hücreleri değiştirebilir.","orange","warn"),
           EqualGrid(12,Btn("Tam taramaya git",()=>{surfaceMode=1;healthMode=1;Draw(false);},"health","soft"),go),
           Btn("Önce kurtarma imajı al",()=>{backupMode=2;Nav("backup");},"backup","tint"));
    }
}
}
