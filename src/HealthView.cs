using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Luma {
partial class Shell {
    int healthMode,surfaceMode;
    Health reading;
    Surface surface;
    string diagnosticReport;
    void ExportReport(string text,Disk device) {
        string path=SaveTo("Luma-Disk"+device.Id+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt","txt");
        if(path==null)return;
        Native.Other(device,path);
        Util.NewFile(path,f=>{
            using(var sw=new StreamWriter(f,new UTF8Encoding(true),4096,true))sw.Write(text);
        });
        bool earned=Earn(ReportBadge);
        ShowSheet("Rapor kaydedildi",Stack(T(path,14,"muted",false,true),earned?AwardPanel(ReportBadge):null,Margin(Btn("Kapat",Dismiss),0,18)),"check","green");
        if(earned)BadgeBurst();
    }
    FrameworkElement SurfacePanel(Surface scan,bool running,Job job=null) {
        string[] keys={"line","green","orange","purple","red","btn"};
        string[] titles={"Bekliyor","Okundu","Yavaş","Tekrar","Hata"};
        var brushes=keys.Select((x,i)=>B(x,(byte)(i==1?193:255))).ToArray();
        var cells=new Border[Surface.Cells];var map=new UniformGrid{Columns=32,Rows=8,Height=running?100:116};
        for(int i=0;i<cells.Length;i++) {
            var rect=new Border{CornerRadius=new CornerRadius(2.5),Margin=new Thickness(1.25),Background=brushes[0]};
            map.Children.Add(rect);cells[i]=rect;
        }
        var legend=new WrapPanel();
        for(int n=0;n<5;n++)legend.Children.Add(Margin(Row(new Border{Width=9,Height=9,Background=brushes[n],CornerRadius=new CornerRadius(3)},Margin(T(titles[n],12,"muted"),6)),0,0,17,3));
        var detail=T("",13,"muted",false,true);
        Action<byte[],int,string> paint=(data,active,summary)=>{
            for(int i=0;i<data.Length;i++) {
                cells[i].Background=brushes[i==active?5:data[i]];
                if(!running)cells[i].ToolTip="Bölge "+(i+1)+"  ·  "+titles[data[i]]+
                    (scan!=null && data[i]>0?"\nHedef LBA aralığı  "+scan.FirstSector[i]+" – "+(scan.EndSector[i]-1):"");
            }
            detail.Text=summary;
        };
        if(scan!=null) paint(scan.Map,scan.Active,scan.Stats);
        if(job!=null)job.OnSurface=snap=>{
            var data=(byte[])snap.Map.Clone();
            int active=snap.Active;
            string stats=snap.Stats;
            Dispatcher.BeginInvoke(new Action(()=>paint(data,active,stats)));
        };
        return Stack(map,Margin(legend,2,9),Margin(detail,1,6));
    }
    FrameworkElement Metric(int i,string value,string color="ink") {
        return Box(Stack(T(Health.Titles[i],12,"muted",false,true),Margin(T(value,16,color,true),0,4)),12,12,"soft",false);
    }
    FrameworkElement SurfaceReview() {
        var scan=surface;
        if(disk==null || scan==null || scan.Size==0 || scan.Key!=disk.Key || scan.Layout!=disk.Layout)return null;
        string title=(scan.Quick?"Hızlı örnekleme":"Tam yüzey")+"   ·   "+(scan.Finished?"Tamamlandı":"Kısmi tarama");
        var line=T(title,14,"ink",true,true);
        var metrics=EqualGrid(10,
            Labelled("Taranan alan",T("%"+(100.0*scan.Checked/scan.Size).ToString("0.###"),17,"ink",true)),
            Labelled("Okunamayan sektör",T(scan.Bad.ToString(),17,scan.Bad>0?"red":"ink",true)),
            Labelled("Okuma hızı",T(scan.Rate,17,"ink",true)));
        return Box(Stack(line,Margin(metrics,0,12),Margin(T(scan.Summary,13,"muted",false,true),0,11)),16,14,"soft",false);
    }
    void SensorHelp() {
        string err=String.IsNullOrEmpty(reading.Issue)?"":("\n\nWindows yanıtı\n"+reading.Issue);
        ShowSheet("Ölçüm ayrıntıları",Stack(T("Windows disk ve fiziksel aygıt sayaçları, sıcaklık arabirimi ve SMART tahmini ayrı ayrı sorgulanır. USB kutusu bu verileri aktarmıyorsa sonuçlar eksik kalabilir."+err,14,"muted",false,true),
        Margin(Note(Smart.Installed?"smartctl kurulu. Uyumlu aygıtlardan ek SMART verileri de sorgulanır.":"Ek SMART desteği için smartmontools Windows paketini varsayılan konuma kurup tekrar ölçebilirsiniz."),0,14),
        Margin(Btn("smartmontools seçenekleri",()=>Addon(false),"tools","soft"),0,14)),"health");
    }
    void ReadHealth() {
        if(!Need())return;
        var d=disk;
        Run("Disk sağlığı",j=>{
            var snapshot=Health.Read(d,j);
            reading=snapshot;
            if(snapshot.Alert)j.Notice="Aygıt uyarısı";else if(snapshot.Count==0)j.Notice="Sensörler okunamadı";
            j.TextReport=snapshot.Report();j.ReportTarget=d;
            var values=snapshot.Values;
            string metrics=String.Join("\n",new[]{0,1,2,3,4,5,6,12,13,14}.Where(i=>values[i]!=Health.Unknown).Select(i=>Health.Titles[i]+"  ·  "+values[i]));
            return d.TypeTitle+"  ·  Disk "+d.Id+"\n"+metrics+"\n\n"+snapshot.Diagnostic+"\n\n"+snapshot.Summary;
        },false);
    }
    void StartSurface(bool quick) {
        if(!Need(false,false,true))return;
        if(!disk.CanScan || autoMode && (!quick || AtRisk(disk)))throw new IOException("Bu aygıt için tarama kapalı.");
        var d=disk;var result=new Surface();
        Run("Bad sektör taraması",j=>{string status=Surface.Scan(d,quick,result,j);surface=result;return status;},true,false,result);
    }
    FrameworkElement HealthPage() {
        bool monitor=disk!=null && !disk.Usb,canScan=disk==null||disk.CanScan;
        if(!canScan || monitor && healthMode>1)healthMode=0;
        var tabs=new[]{"Sağlık verileri","Bad sektör taraması","Dosya sistemi","Onarım"};
        var modes=canScan?Segment(tabs.Take(monitor?2:4).ToArray(),healthMode,i=>{healthMode=i;Draw(false);}):Note("Bu disk korumalı. Yalnızca sağlık bilgileri okunabilir.","purple","shield");
        var head=Target(healthMode<2,healthMode==3?"Onarım hedefi":"İncelenecek aygıt");
        FrameworkElement panel;
        if(healthMode==0) {
            var check=Btn(reading==null?"Sağlık verilerini oku":"Yenile",ReadHealth,"health");
            if(reading==null) {
                var intro=SplitGrid(Margin(Tile("health","green",51),0,0,15),Stack(T("Aygıtın bildirdiği değerler",17,"ink",true,true),
                    Margin(T("Desteklenen aygıtlarda SMART arıza tahmini, sıcaklık, aşınma ve okuma/yazma sayaçlarını sorgular.",14,"muted",false,true),0,5)),0,true);
                panel=PanelOf(head,modes,intro,SurfaceReview(),
                    EqualGrid(12,Metric(0,disk==null?"Aygıt seçin":Health.Status(disk.Health)),Box(Stack(T("Bağlantı",12,"muted"),T(disk==null?"Aygıt bekleniyor":disk.Connection+"  ·  "+disk.Style,16,"ink",true)),12,12,"soft",false),Box(Stack(T("Kapasite",12,"muted"),T(disk==null?"—":Util.Bytes(disk.Size),16,"ink",true)),12,12,"soft",false)),
                    Note(monitor?"Windows ve aygıtın desteklediği sayaçlar listelenir. Değişiklik yapılmaz.":"USB bellekler ve bazı USB kutuları sensörleri Windows’a iletmez. Yüzey taraması bu veriler olmadan da çalışır."),
                    check);
            } else {
                var v=reading.Values;
                var strip=SplitGrid(Stack(T(reading.Media+"   ·   "+reading.State+"   ·   "+reading.Time.ToString("HH:mm:ss"),14,"ink",true),
                    Margin(T(reading.Source,12,"muted"),0,3)),Row(Btn("Raporu kaydet",()=>ExportReport(reading.Report(),reading.Device),"file","soft"),Margin(check,9)));
                var grid=new UniformGrid{Columns=3};
                for(int i=0;i<v.Length;i++)if(v[i]!=Health.Unknown)grid.Children.Add(Margin(Metric(i,v[i],i==1 && reading.Failure==true?"red":"ink"),4,3,4,4));
                grid.Children.Add(Margin(Box(Stack(T("Sektör boyutu",12,"muted"),Margin(T(reading.Device.Sector+" bayt",16,"ink",true),0,4)),12,12,"soft",false),4,3,4,4));
                grid.Children.Add(Margin(Box(Stack(T("Doluluk",12,"muted"),Margin(T(volume!=null && volume.Capacity>0?"%"+(100-100.0*volume.Free/volume.Capacity).ToString("0.#"):"Bölüm yok",16,"ink",true),0,4)),12,12,"soft",false),4,3,4,4));
                var next=Btn(surface==null?"Sektörleri incele":"Yüzey haritasını aç",()=>{if(surface!=null)surfaceMode=surface.Quick?0:1;healthMode=1;Draw(false);},"health","tint");
                if(reading.Count==0){
                    grid.Children.Add(Margin(Box(Stack(T("Sensör erişimi",12,"muted"),Margin(T(admin?"Yanıt yok":"Sınırlı",16,"orange",true),0,4)),12,12,"soft",false),4,3,4,4));
                    grid.Children.Add(Margin(Box(Stack(T("Kapasite",12,"muted"),Margin(T(Util.Bytes(reading.Device.Size),16,"ink",true),0,4)),12,12,"soft",false),4,3,4,4));
                    grid.Children.Add(Margin(Box(Stack(T("Bölüm düzeni",12,"muted"),Margin(T(reading.Device.Style+"  ·  "+reading.Device.Parts.Length+" bölüm",16,"ink",true),0,4)),12,12,"soft",false),4,3,4,4));
                }
                panel=PanelOf(head,modes,strip,grid,SurfaceReview(),Note(reading.Diagnostic+" "+reading.Summary,reading.Alert||reading.Count==0?"orange":"blue",reading.Alert?"warn":"info"),
                    canScan&&surface!=null?(FrameworkElement)EqualGrid(10,next,Btn("Ölçüm ayrıntıları",SensorHelp,"info","soft")):Btn("Ölçüm ayrıntıları",SensorHelp,"info","soft"),
                    !admin && (reading.Count==0 || reading.Issue!="")?Btn("Yönetici olarak aç",Elevate,"shield"):null,
                    reading.S.Wear.HasValue?T("Aşınma, üreticinin tahmini ömründen kullanılan payı gösterir.",13,"muted",false,true):null);
            }
        } else if(healthMode==1) {
            bool quick=surfaceMode==0;
            var type=Segment(new[]{"Hızlı örnekleme","Tam yüzey taraması"},surfaceMode,i=>{surfaceMode=i;Draw(false);});
            var scan=surface!=null && surface.Quick==quick?surface:null;
            var desc=T(quick?"256 bölgeden toplam en çok 256 MiB okur. Örneklerin dışında kalan sektörler test edilmez.":"Diskteki tüm mantıksal sektörleri sırayla okur. Hata veren blokları sektör düzeyine kadar inceler.",13.5,"muted",false,true);
            var launch=Btn(quick?"Hızlı tara":"Tam taramayı başlat",()=>StartSurface(quick),"play");
            FrameworkElement left=scan==null?(FrameworkElement)T("Yavaş blok eşiği  ·  250 ms",13,"muted",false,true):
                Btn("Raporu kaydet",()=>ExportReport(scan.Report(disk),disk),"file","soft");
            panel=PanelOf(head,modes,type,desc,SurfacePanel(scan,false),
                scan==null?Note("Fiziksel hasar veya veri kaybı varsa önce kurtarma imajı alın. Yavaş yanıt tek başına arıza kanıtı değildir.","orange","warn"):
                   Note(scan.Summary+(scan.Bad>0?"\n"+scan.Locations(disk):""),scan.Warning?"orange":"green",scan.Warning?"warn":"check"),
                SplitGrid(left,Margin(launch,10)),
                !monitor && scan!=null && scan.Bad>0?(scan.CountIn(volume)>0?
                   Btn("Bölüm onarımını incele",()=>{repairMode=1;healthMode=3;Draw(false);},"tools","tint"):
                   Btn("Kurtarma imajı al",()=>{scanMode=2;Nav("recovery");},"backup","tint")):null);
        } else if(healthMode==3) {
            panel=RepairPanel(head,modes);
        } else {
            panel=PanelOf(head,modes,T("Dosya sistemi denetimi",18,"ink",true),
                T("Windows CHKDSK, seçili bölümdeki dizin ve dosya sistemi yapısını kontrol eder. Onarım veya işaretleme yapmaz.",14,"muted",false,true),
                Note("Denetimden önce USB’deki dosyaları kapatın. Kullanımdaki bir birim hatalı uyarı verebilir. Fiziksel okuma için bad sektör taramasını kullanın."),
                BottomAction("Dosya sistemini denetle",()=>{
                    if(!Need(true,false,true))return;
                    var d=disk;var p=volume;
                    Run("Dosya sistemi denetimi",j=>{var s=Health.FileSystem(d,p,j);diagnosticReport=j.TextReport;return s;},false);
                },"shield","CHKDSK  ·  Salt okunur"),
                diagnosticReport==null?null:Btn("Son raporu kaydet",()=>ExportReport(diagnosticReport,disk),"file","soft"));
        }
        return Start("Disk sağlığı",monitor?"Dahili ve korumalı disklerde değişiklik yapan araçlar kapalıdır.":healthMode==3 && repairMode==2?"Yeni bölüm düzeninin tamamını diske yazmadan önce önizleyin.":healthMode==3?"Onarım seçili bölüme yazar. Önce önemli verileri başka bir diske yedekleyin.":"Salt okunur tanılama  ·  Aygıt bilgileri, sektör hataları ve dosya sistemi denetimi.",panel);
    }
}
}
