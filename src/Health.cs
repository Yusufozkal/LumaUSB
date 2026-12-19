using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Luma {
public sealed class Sensors {
    public int? Temperature {get;set;}
    public int? Maximum {get;set;}
    public int? Wear {get;set;}
    public long? Hours {get;set;}
    public ulong? ReadErrors {get;set;}
    public ulong? WriteErrors {get;set;}
    public ulong? ReadTotal {get;set;}
    public ulong? WriteTotal {get;set;}
    public ulong? ReadLatency {get;set;}
    public ulong? WriteLatency {get;set;}
}
public sealed class Health {
    public Disk Device;
    public Sensors S;
    public bool? Failure;
    public long? Pending,Reallocated,MediaErrors;
    public string Source="Windows",Media="",State="",Issue="";
    public bool ExtraFailed;
    public int Count {get{return Values.Skip(2).Count(x=>x!=Unknown)+(Failure.HasValue?1:0);}}
    public string Diagnostic {get{
        if(!Storage.Admin && (Count==0||!String.IsNullOrWhiteSpace(Issue)))return "Sıcaklık ve SMART için erişim sınırlı olabilir. Yönetici modunda aygıtı tekrar seçip ölçün.";
        if(Count==0)return "Bu bağlantıda ölçüm alınamadı. Disk veya bağlantı sensör verisi sunmuyor olabilir.";
        string missing=Values[2]==Unknown?(Failure.HasValue?"Sıcaklık":"Sıcaklık ve SMART tahmini"):!Failure.HasValue?"SMART tahmini":"";
        return "Aygıt "+Count+" değer bildirdi."+(missing!=""?" "+missing+" alınamadı.":"")+(ExtraFailed?" smartctl sorgusu tamamlanamadı.":"");
    }}
    public DateTime Time=DateTime.Now;
    public const string Unknown="Veri yok";
    public static string Intro(Disk d,DateTime date) {
        return "Luma USB   •   "+date.ToString("dd.MM.yyyy HH:mm:ss")+"\r\n"+d.Title+
            "\r\n"+d.Size+" bayt   ·   "+d.Sector+" bayt/sektör   ·   "+d.Style+"\r\n\r\n";
    }
    public static string Status(string x) {
        return x=="Healthy"?"Normal":x=="Warning"?"Uyarı":x=="Unhealthy"?"Sorun var":"Bilinmiyor";
    }
    public string Smart {get{return Failure==null?Unknown:Failure.Value?"Arıza uyarısı":"Uyarı yok";}}
    public bool Alert {get{return Pending>0 || MediaErrors>0 || Reallocated>0 || Failure==true || Device.Health=="Unhealthy" || Device.Health=="Warning" ||
        S.ReadErrors>0 || S.WriteErrors>0 || S.Wear==100 ||
        S.Temperature>0 && S.Temperature<255 && S.Maximum>0 && S.Temperature>S.Maximum;}}
    public string Summary {get{
        if(Alert)return "Uyarı var. Verilerinizi yedekleyin. Hata kaynağı disk, bağlantı veya USB kutusu olabilir.";
        if(Failure==null)return "SMART arıza tahmini bildirilmedi. Windows durumu yalnızca işletim sisteminin gözlemidir.";
        return "Cihaz şu anda bir arıza uyarısı vermiyor. Bu sonuç tüm sektörlerin okunabildiğini garanti etmez.";
    }}
    static string Value(object value,string unit="") {return value==null?Unknown:value.ToString()+unit;}
    public string[] Values {get{
        return new[]{Status(Device.Health),Smart,S.Temperature>0 && S.Temperature<255?Value(S.Temperature," °C"):Unknown,
            S.Wear>=0 && S.Wear<=100?Value(S.Wear," %"):Unknown,Value(S.Hours," saat"),Value(S.ReadErrors),
            Value(S.WriteErrors),S.Maximum>0 && S.Maximum<255?Value(S.Maximum," °C"):Unknown,
            Value(S.ReadTotal),Value(S.WriteTotal),Value(S.ReadLatency," ms"),Value(S.WriteLatency," ms"),Value(Reallocated),Value(Pending),Value(MediaErrors)};
    }}
    public static readonly string[] Titles={"Windows durumu","SMART tahmini","Sıcaklık","Aşınma","Çalışma süresi","Düzeltilmeyen okuma hatası","Düzeltilmeyen yazma hatası","Sıcaklık sınırı","Toplam okuma hatası","Toplam yazma hatası","En uzun okuma","En uzun yazma","Taşınan sektörler","Bekleyen sektörler","NVMe ortam hataları"};
    public string Report() {
        string[] values=Values;
        return Intro(Device,Time)+"AYGIT SAĞLIĞI\r\n"+String.Join("\r\n",Titles.Select((h,i)=>values[i]==Unknown?null:h+"    "+values[i]).Where(t=>t!=null))+"\r\n\r\n"+Summary+"\r\n"+Diagnostic+"\r\nKaynak    "+Source+"  "+Media+"  "+State+"\r\n"+Issue+
           "\r\nAşınma, varsa üreticinin bildirdiği kullanılan ömür oranıdır. %100 tahmini aşınma sınırını ifade eder.";
    }
    public static Health Read(Disk d,Job job) {
        job.Report(-1,"Windows güvenilirlik sayaçları okunuyor",true);
        Reply r=Storage.Call("health",d);
        bool? prediction=Native.PredictFailure(d);
        var result=new Health{Device=r.Disk,S=r.Sensor??new Sensors(),Failure=prediction,Source=String.IsNullOrEmpty(r.SensorSource)?"Windows":r.SensorSource,
            Media=r.Disk.TypeTitle,State=r.Status=="Online"||String.IsNullOrWhiteSpace(r.Status)?"Çevrimiçi":r.Status,Issue=r.SensorError??""};
        if(!result.S.Temperature.HasValue||result.S.Temperature==0||result.S.Temperature==255){
            int? t=Native.QueryTemperature(d);
            if(t.HasValue) {result.S.Temperature=t;result.Source+="  ·  Aygıt sıcaklığı";}
        }
        Luma.Smart.Supplement(result);
        Storage.Guard(d);
        return result;
    }
    [DllImport("kernel32.dll")] static extern uint GetOEMCP();
    public static string FileSystem(Disk d,Part p,Job job) {
        if(!d.Usb)throw new IOException("Dosya sistemi denetimi yalnızca uygun USB bölümlerinde çalışır.");
        Storage.Guard(d,p);
        if(!p.Ready || String.IsNullOrWhiteSpace(p.Fs))throw new IOException("Dosya sistemi olan bir bölüm seçin.");
        job.Report(-1,"CHKDSK salt okunur çalışıyor  ·  "+p.Title,true);
        var enc=Encoding.GetEncoding((int)GetOEMCP());
        var psi=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"chkdsk.exe"),p.Letter+":") {
           UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Environment.SystemDirectory,
           RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=enc,StandardErrorEncoding=enc};
        using(var proc=Process.Start(psi)) {
            proc.StandardInput.Close();
            var output=proc.StandardOutput.ReadToEndAsync();var error=proc.StandardError.ReadToEndAsync();
            proc.WaitForExit();
            string text=(output.Result.Trim()+"\r\n"+error.Result.Trim()).Trim();
            Native.Match(d,p);
            string result=proc.ExitCode==0?"CHKDSK hata bildirmedi.":"Windows temiz bir sonuç doğrulamadı. Ayrıntıları rapordan inceleyin.";
            if(proc.ExitCode!=0)job.Notice="Dosya sistemini kontrol edin";
            job.ReportTarget=d;
            job.TextReport=Intro(d,DateTime.Now)+"CHKDSK   "+p.Letter+":   ·   Salt okunur   ·   Çıkış kodu "+proc.ExitCode+"\r\n"+result+"\r\n\r\n"+text;
            if(text.Length>720)text="…"+text.Substring(text.Length-720);
            return result+"\nÇıkış kodu "+proc.ExitCode+". Onarım istenmedi.\n\n"+text;
        }
    }
}

public sealed class Surface {
    internal string Key,Layout;
    public const int Cells=256;
    public readonly byte[] Map=new byte[Cells];
    public readonly long[] FirstSector=new long[Cells],EndSector=new long[Cells];
    public long FirstBad=-1;
    public readonly List<long> BadAddresses=new List<long>();
    public int CountIn(Part p) {
        if(p==null)return 0;
        return BadAddresses.Count(a=>a*Sector>=p.Offset && a*Sector-p.Offset<p.Size);
    }
    public string Locations(Disk d) {
        if(Bad==0)return "";
        int remaining=BadAddresses.Count;
        var lines=new List<string>();
        foreach(Part p in d.Parts) {
            int n=CountIn(p);if(n==0)continue;
            lines.Add(p.Title+"  ·  "+n+" sektör");remaining-=n;
        }
        if(remaining>0)lines.Add("Bölüm dışında  ·  "+remaining+" sektör");
        return String.Join("    /    ",lines);
    }
    public long Size,Planned,Checked,Good,Bad,Slow,Retry;
    public int Sector,Active=-1;
    public int MaxDelay;
    public bool Quick,Finished;
    public string Reason="";
    public DateTime Started;
    public TimeSpan Duration;
    public readonly List<string> Events=new List<string>();
    public string Rate {get{return (Good/1048576.0/Math.Max(.001,Duration.TotalSeconds)).ToString("0.0")+" MiB/sn";}}
    public string Stats {get{return Util.Bytes(Checked)+" / "+Util.Bytes(Planned)+"    ·    "+Rate+"\nOkunamayan sektör  "+Bad+"     ·     Yavaş blok  "+Slow+"     ·     Tekrarla okunan blok  "+Retry;}}
    public bool Warning {get{return Bad>0 || Retry>0 || Slow>0 || !Finished;}}
    public string Summary {get{
        if(!Finished)return "Tarama tamamlanmadı. "+Reason;
        if(Bad>0)return Bad+" mantıksal sektör tekrar denenince de okunamadı. İlk hata LBA "+FirstBad+" konumunda. Önce verilerinizi yedekleyin.";
        if(Retry>0 || Slow>0)return "Okunamayan sektör saptanmadı. Gecikme veya geçici okuma hatası görüldü. Kabloyu ve bağlantıyı da kontrol edin.";
        return Checked==Size?"Taranan diskte bu geçişte okuma hatası saptanmadı.":"Örneklenen alanlarda okuma hatası saptanmadı. Taranmayan alanlar hakkında sonuç vermez.";
    }}
    public string Report(Disk d) {
        var sb=new StringBuilder(Health.Intro(d,Started));
        sb.AppendLine(Quick?"HIZLI ÖRNEKLEME":"TAM YÜZEY TARAMASI").AppendLine("Kaynak salt okunur açıldı. LBA, sıfırdan başlayan mantıksal sektör adresidir.")
          .AppendLine(Summary).AppendLine(Locations(d)).AppendLine("Süre    "+Duration.ToString(@"hh\:mm\:ss")).AppendLine(Stats.Replace("\n","\r\n"))
          .AppendLine("Kapsama    %"+(100.0*Checked/Size).ToString("0.0000")).AppendLine("Taranan bayt    "+Checked)
          .AppendLine("Başarıyla okunan bayt    "+Good).AppendLine("En uzun istek    "+MaxDelay+" ms")
          .AppendLine("Yavaş blok eşiği    250 ms (en fazla 1 MiB okuma isteği)")
          .AppendLine("G/Ç hataları ortam, kablo, USB bağlantısı veya sürücü kaynaklı olabilir. Fiziksel arızayı tek başına kanıtlamaz.")
          .AppendLine().AppendLine("Bölge haritası    . taranmadı, + okundu, ~ yavaş, ? tekrar okundu, X okunamadı");
        for(int i=0;i<Cells;i++){sb.Append(".+~?X"[Map[i]]); if(i%32==31)sb.AppendLine();}
        sb.AppendLine().AppendLine("Olaylar");
        foreach(string e in Events)sb.AppendLine(e);
        if(Events.Count==0)sb.AppendLine("Olay yok.");
        return sb.ToString();
    }
    public static string Scan(Disk d,bool quick,Surface scan,Job job) {
        scan.Key=d.Key;scan.Layout=d.Layout;
        job.Report(-1,"Fiziksel disk kimliği doğrulanıyor",true);
        using(var stream=Native.Physical(d,false)) scan.Read(stream,d.Size,d.Sector,quick,job);
        job.ReportTarget=d;job.TextReport=scan.Report(d);
        if(scan.Warning)job.Notice=scan.Finished?"Tarama uyarıları":"Kısmi tarama";
        return scan.Summary+"\n"+scan.Locations(d)+"\n"+scan.Stats+"\n\nBölge haritası ve varsa hata adresleri raporda yer alır.";
    }
    sealed class Halt : Exception { public Halt(string why):base(why){} }
    readonly Stopwatch watch=new Stopwatch(),pulse=new Stopwatch();
    readonly byte[] block=new byte[Util.Block];
    int errors,consecutive;
    Stream source;
    Job current;
    void Notify(bool now=false) {
        if(!now && pulse.ElapsedMilliseconds<110)return;
        Duration=watch.Elapsed;
        if(current.OnSurface!=null)current.OnSurface(this);
        string note=Quick?"Hızlı örnekleme":"Tam yüzey taraması";
        if(Duration.TotalSeconds>3 && Checked>0 && Checked<Planned) {
            double remaining=Duration.TotalSeconds*(Planned-Checked)/Checked;
            if(remaining<864000)note+="    ·    Yaklaşık "+Math.Max(1,Math.Ceiling(remaining/60.0))+" dk kaldı";
        }
        if(current.Progress!=null)current.Progress((double)Checked/Planned,note);
        pulse.Restart();
    }
    void Mark(byte state) { Map[Active]=Math.Max(Map[Active],state); }
    void Event(string name,long offset,int bytes,int code) {
        if(Events.Count<4096 || name.StartsWith("OKUNAMADI")) {
            Events.Add(name+"    LBA "+offset/Sector+"–"+((offset+bytes)/Sector-1)+"    Bayt "+offset+"    "+(code!=0?"Windows kodu "+code:""));
        } else if(Events.Count==4096) Events.Add("Sonraki yavaşlık olayları listelenmiyor. Tüm okunamayan sektörler kayda alınır.");
    }
    void Probe(long offset,int n,bool recovered=false,bool retry=false) {
        current.Stop.ThrowIfCancellationRequested();
        int code=0;
        long start=Stopwatch.GetTimestamp();
        try {
            if(source.Position!=offset || recovered || retry)source.Position=offset;
            Util.Exact(source,block,n);
        } catch(IOException e) {
            var inner=e.InnerException as Win32Exception;
            code=inner==null?-1:inner.NativeErrorCode;
            if(code!=23 && code!=27 && code!=30 && code!=1117 && code!=483)throw new Halt("Bağlantı veya erişim sorunu. "+e.Message);
        }
        int ms=(int)Math.Min(Int32.MaxValue,(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency);
        MaxDelay=Math.Max(ms,MaxDelay);
        if(code==0) {
            Checked+=n;Good+=n;consecutive=0;
            Mark(1);
            if(ms>=250) {Slow++;Mark(2);Event("YAVAŞ "+ms+" ms",offset,n,0);}
            if(recovered || retry) {Retry++;Mark(3);Event("TEKRAR OKUNDU",offset,n,0);}
            Notify();return;
        }
        if(++errors>160)throw new Halt("Aygıtı zorlamamak için hata sınırında duruldu. Kurtarma imajı alın.");
        if(n>Sector) {
            int first=n/Sector/2*Sector;
            Probe(offset,first,true);
            Probe(offset+first,n-first,true);
        } else if(!retry) {
            Probe(offset,n,true,true);
        } else {
            if(FirstBad<0)FirstBad=offset/Sector;
            BadAddresses.Add(offset/Sector);
            Bad++;Checked+=n;consecutive++;Mark(4);
            Event("OKUNAMADI",offset,n,code);
            if(consecutive>=8)throw new Halt("Art arda 8 mantıksal sektör okunamadı. Yeniden taramadan önce verilerinizi koruyun.");
        }
        Notify();
    }
    internal void Read(Stream input,long size,int sector,bool quick,Job job) {
        if(sector<=0 || Util.Block%sector!=0 || size<=0 || size%sector!=0)throw new IOException("Sektör geometrisi geçersiz.");
        Size=size;Quick=quick;Sector=sector;source=input;current=job;Started=DateTime.Now;
        Planned=quick?Math.Min(size,(long)Cells*Util.Block):size;
        long sectors=size/sector;
        watch.Start();pulse.Start();
        try{
            Notify(true);
            for(int cell=0;cell<Cells;cell++) {
                long a=(sectors/Cells*cell+(sectors%Cells)*cell/Cells)*sector;
                long b=(sectors/Cells*(cell+1)+(sectors%Cells)*(cell+1)/Cells)*sector;
                if(a==b) continue;
                Active=cell;
                if(quick && b-a>Util.Block) {
                    if(cell==Cells-1)a=b-Util.Block;
                    else if(cell>0)a+=((b-a-Util.Block)/2/sector)*sector;
                    b=a+Util.Block;
                }
                FirstSector[cell]=a/sector;EndSector[cell]=b/sector;
                for(long offset=a;offset<b;offset+=Util.Block) Probe(offset,(int)Math.Min(Util.Block,b-offset));
            }
            Finished=Checked==Planned;
        } catch(OperationCanceledException) {Reason="Kullanıcı durdurdu.";}
        catch(Halt e){Reason=e.Message;}
        finally {
            Active=-1;watch.Stop();Notify(true);source=null;current=null;
        }
    }
}
}
