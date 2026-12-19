using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
namespace Luma {
partial class Shell {
    static readonly string[] unitNames={"Varsayılan","4 KiB","8 KiB","16 KiB","32 KiB","64 KiB","128 KiB"};
    FrameworkElement UnitLabel(FrameworkElement control) {
        var ask=Clickable(Icon("ask","blue",18),UnitHelp,"Ayırma birimi nedir?","tint",13);
        ask.Width=26;ask.Height=26;ask.ToolTip="Hangisini seçmeliyim?   ·   F1";
        AutomationProperties.SetHelpText(ask,"Örnek bir dosyanın kapladığı alanı ve kullanımınıza uygun ayarı gösterir.");
        return Stack(Margin(Row(T("Ayırma birimi",13,"muted",true),Margin(ask,6)),0,0,0,6),control);
    }
    static int UnitSuggestion(string fileSystem,int use,long size) {
        if(use==0 || size<=0 || size>=16L*1024*1024*1024*1024)return 0;
        if(fileSystem=="FAT32" && size<=(use==1?512L:3072L)*1024*1024)return 0;
        return use==1?1:fileSystem=="exFAT"?5:4;
    }
    static int Occupied(int kib,int unitKib){return ((kib+unitKib-1)/unitKib)*unitKib;}
    void UnitHelp(){UnitAdvice(0);}
    void UnitAdvice(int use) {
        string system=autoMode?AutoFileSystem:formats[fs];
        long size=disk==null?0:(autoMode?volume==null:reset)?disk.Size:volume==null?0:volume.Size;
        int choice=UnitSuggestion(system,use,size);
        if(choice>0 && disk!=null && disk.Sector>clusters[choice])choice=0;
        string why=use==0?"Belgeler, fotoğraflar ve videolar bir aradaysa Windows uygun boyutu seçsin. Emin değilseniz bu ayarı koruyun.":
            use==1?"Çok sayıda küçük belge veya kod dosyasında küçük birimler, her dosyanın sonunda boş kalan alanı azaltır.":
            "Çoğunlukla film veya ISO depoluyorsanız daha büyük birimler denenebilir. Hız artışı garanti edilmez.";
        if(use>0 && choice==0)why+=" "+(size==0?"Önce hedefi seçin.":"Bu boyutta Windows’un seçimi daha uygun.");
        if(use==2 && system=="FAT32")why="FAT32’de tek dosya 4 GiB’tan küçük olmalı. Büyük filmler ve ISO dosyaları için exFAT seçin. Birim boyutunu artırmak bu sınırı kaldırmaz.";
        if(use==2 && system=="FAT32")choice=0;
        string hint=unitNames[choice]+(autoMode&&choice!=0?"   ·   Detaylı modda seçilebilir":"");
        var sample=Stack(SplitGrid(T("5 KiB’lık bir dosya",14,"ink",true),T("Diskteki alan   /   Boş kalan",12,"muted",true)));
        for(int i=1;i<unitNames.Length;i++){
            int amount=Occupied(5,clusters[i]/1024);
            var rail=new Grid{Height=8,ClipToBounds=true};
            foreach(int weight in new[]{5,amount-5,128-amount})rail.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(weight,GridUnitType.Star)});
            var used=Box(null,0,3,"btn",false);var waste=Box(null,0,3,"orange",false);
            Grid.SetColumn(waste,1);rail.Children.Add(used);rail.Children.Add(waste);
            var value=T(amount+" KiB   /   "+(amount-5)+" KiB",12.5,"muted");value.Width=147;value.TextAlignment=TextAlignment.Right;
            var name=T(unitNames[i],13,i==choice?"blue":"ink",i==choice);name.Width=79;
            var entry=SplitGrid(SplitGrid(name,rail,0,true),value);
            sample.Children.Add(Margin(entry,0,6));
            Appear(entry,3,i*28);
        }
        var advice=Box(Stack(T(system+" için öneri   ·   "+hint,15,"blue",true,true),Margin(T(why,13.5,"ink",false,true),0,6)),13,12,"tint",false);
        var options=Segment(new[]{"Karışık kullanım","Küçük dosyalar","Film ve ISO"},use,UnitAdvice);
        var close=Btn("Anladım",Dismiss,null,autoMode?"btn":"soft");
        FrameworkElement controls=close;
        if(!autoMode)controls=EqualGrid(10,close,Btn("Öneriyi uygula",()=>{unit=choice;Dismiss();Draw(false);},"check"));
        ShowSheet("Ayırma birimi nedir?",Stack(
            T("Dosya sistemi, alanı bu boyutta parçalar hâlinde ayırır. Örneğin 4 KiB seçerseniz 5 KiB’lık bir dosya iki parça kullanır. Ayrılan 8 KiB’ın 3 KiB’ı boş kalır.",14,"ink",false,true),
            Margin(options,0,15),Margin(advice,0,10),Margin(sample,0,16),
            Margin(T("Örnek, sıkıştırılmamış bir exFAT dosyası içindir. Turuncu kısım boş kalır. Bu ayar bozuk sektörleri onarmaz.",12.5,"muted",false,true),0,12),
            Margin(T(autoMode?"Tam otomatik mod, Windows’un varsayılanını kullanır.":"Öneriyi uygulamak yalnızca ayarı değiştirir. Biçimlendirme başlamaz.",13,"blue",true,true),0,12),
            Margin(controls,0,16)),"ask","blue",620);
    }
}
}
