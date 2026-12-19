using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32.SafeHandles;

namespace Luma {
public sealed class Part {
    public int Number { get;set; }
    public string Letter { get;set; }
    public string Label { get;set; }
    public string Guid { get;set; }
    public string Fs { get;set; }
    public long Size { get;set; }
    public long Offset { get;set; }
    public long Capacity { get;set; }
    public long Free { get;set; }
    public string Root { get { if(!Ready) throw new IOException("Sürücü harfi olan bir USB bölümü seçin."); return Letter + @":\"; } }
    public bool Ready { get { return Letter!=null && Letter.Length==1 && Letter[0]>='A' && Letter[0]<='Z'; } }
    public string Title { get { return Ready ? Letter + ":  " + (String.IsNullOrWhiteSpace(Label)?"USB":Label) : "Bölüm " + Number; } }
}
public sealed class Disk {
    public int Id {get;set;}
    public string Key {get;set;}
    public string Layout {get;set;}
    public string Name {get;set;}
    public string Style {get;set;}
    public string Serial {get;set;}
    public long Size {get;set;}
    public bool ReadOnly {get;set;}
    public int Sector {get;set;}
    public string Bus {get;set;}
    public string Media {get;set;}
    public bool Monitor {get;set;}
    public bool SystemDisk {get;set;}
    public bool Partial {get;set;}
    public bool Usb { get { return !Monitor && !SystemDisk && !Partial && (Bus=="7" || String.Equals(Bus,"USB",StringComparison.OrdinalIgnoreCase)); } }
    public bool Writable { get { return Usb && !ReadOnly; } }
    public bool CanScan { get { return Usb || (Monitor && !SystemDisk && !Partial); } }
    public string Connection {
        get {
            switch(Bus) {
                case "1":return "SCSI";case "3":return "ATA";case "7":return "USB";case "8":return "RAID";
                case "10":return "SAS";case "11":return "SATA";case "12":return "SD";case "13":return "MMC";
                case "17":return "NVMe";case "19":return "UFS";
                default:return String.IsNullOrWhiteSpace(Bus)?"Bilinmiyor":Bus;
            }
        }
    }
    public string Kind { get {return Media=="HDD"||Media=="SSD"?Media:Usb?"USB aygıtı":"Tür bildirilmedi";} }
    public string TypeTitle { get {return Media=="HDD"||Media=="SSD"?Kind+"  ·  "+Connection:Usb?Kind:Connection+"  ·  "+Kind;} }
    public string DisplayName {get{return String.IsNullOrWhiteSpace(Name)?Kind:Name.Trim();}}
    public string Health {get;set;}
    public Part[] Parts {get;set;}
    public string Title { get {return "Disk " + Id + "  ·  " + DisplayName + "  ·  " + Util.Bytes(Size); } }
    public string Letters { get {return String.Join("  ", Parts.Where(p=>p.Ready).Select(p=>p.Letter+":"));} }
    public string Challenge { get {return "SİL " + Id;} }
    public void Check(Part p, bool write) {
        if (String.IsNullOrEmpty(Key) || String.IsNullOrEmpty(Layout) || Size<=0 || Id<0 || Parts==null ||
            (p!=null && !Parts.Contains(p))) throw new IOException("Aygıt değişti. Yeniden seçin.");
        if(write && !Writable) throw new IOException(Usb?"Bu USB yazma korumalı.":"Dahili veya korunan bir disk üzerinde değişiklik yapılamaz.");
        if(write) Avoid(Assembly.GetExecutingAssembly().Location);
    }
    public void Avoid(string path) {
        Util.Local(path);
        if(Parts.Any(p=>p.Ready && path.StartsWith(p.Root,StringComparison.OrdinalIgnoreCase))) throw new IOException("Program, kaynak ve çıktı için işlem yapılan USB dışında bir konum kullanın.");
    }
}
public sealed class Reply {
    public string SensorSource {get;set;}
    public string SensorError {get;set;}
    public string Media {get;set;}
    public string Status {get;set;}
    public Sensors Sensor {get;set;}
    public Disk[] Disks {get;set;}
    public int Skipped {get;set;}
    public string Error {get;set;}
    public string Value {get;set;}
    public bool Own {get;set;}
    public Disk Disk {get;set;}
}
public sealed class Options {
    public long SliceStart,SliceSize;
    public string Fs="exFAT", Label="LUMA", Style="GPT";
    public int Unit;
    public bool Full;
    public void Validate(long size,bool reset) {
        if(!new[]{"NTFS","exFAT","FAT32"}.Contains(Fs) || !new[]{"MBR","GPT"}.Contains(Style)) throw new IOException("Geçersiz disk ayarı.");
        if(!new[]{0,4096,8192,16384,32768,65536,131072}.Contains(Unit) || (Fs=="NTFS" && Unit>65536) || (Fs=="FAT32" && Unit>32768))
            throw new IOException("Bu ayırma birimi uygun değil. Varsayılanı kullanın.");
        if(reset && Style=="MBR" && size>=2199023255552L) throw new IOException("2 TiB ve üzeri diskler için GPT seçin.");
        if(Fs=="FAT32" && !reset && size>32L*1024*1024*1024) throw new IOException("Bu sürümde FAT32 için en çok 32 GiB seçilebilir. exFAT kullanın veya tek bölüm oluşturun.");
        if(Fs=="FAT32" && size<64L*1024*1024) throw new IOException("Bu bölüm FAT32 için çok küçük.");
        CheckLabel(Label,Fs);
    }
    public static void CheckLabel(string s,string fs) {
        int max=fs=="NTFS"?32:fs=="exFAT"?15:11;
        if(String.IsNullOrWhiteSpace(s) || s.Length>max || s.Trim()!=s || s.Any(c=>Char.IsControl(c) || "\"*?/:<>\\|+,;=[]".Contains(c)))
            throw new IOException("Birim adını 1–"+max+" karakterle yazın. Özel işaretleri ve baştaki veya sondaki boşlukları kaldırın.");
    }
}
public static class Storage {
    public static bool Admin {get { using(var id=WindowsIdentity.GetCurrent()) return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator); }}
    public static string Resource(string file) {
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(file))
        using(var sr=new StreamReader(s,Encoding.UTF8)) return sr.ReadToEnd();
    }
    internal static string Script(bool inspect) {
        return Resource("Storage.ps1").Replace("    #LUMA_OPERATIONS",Resource(inspect?"Inventory.ps1":"Manage.ps1"));
    }
    internal static bool ReadCommand(string op,bool write) {
        return !write && (op=="inventory" || op=="list" || op=="health" || op=="guard");
    }
    public static Reply Call(string op, Disk d=null, Part p=null,bool write=false,Options o=null,string path=null) {
        bool inspect=ReadCommand(op,write);
        if(d!=null) {
            d.Check(p,write);
            if(!d.Usb && (!d.Monitor || !inspect || (op!="health" && op!="guard")))
                throw new IOException("Bu disk yalnızca tanılama için kullanılabilir.");
        }
        if(write && op!="guard" && !Admin) throw new IOException("Yönetici erişimi gerekli.");
        if(write && op!="guard") {
            Native.Other(d,Assembly.GetExecutingAssembly().Location);
            if(p!=null && !String.IsNullOrEmpty(p.Guid))Native.Match(d,p);
        }
        if(op=="format"||op=="reset") o.Validate(op=="format"?p.Size:d.Size,op=="reset");
        if(op=="rename") Options.CheckLabel(o.Label,p.Fs);
        if(o==null) o=new Options();
        var json=new JavaScriptSerializer();
        var req=new{Op=op,Monitor=d!=null&&d.Monitor,SystemDisk=d!=null&&d.SystemDisk,Partial=d!=null&&d.Partial,Bus=d==null?"":d.Bus,Id=d==null?-1:d.Id,Key=d==null?"":d.Key,Layout=d==null?"":d.Layout,Part=p==null?-1:p.Number,Letter=p==null?"":p.Letter,Write=write,Path=path,o.Label,o.Fs,o.Style,o.Unit,o.Full,o.SliceStart,o.SliceSize};
        string ps=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
        string arg="-NoLogo -NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(Script(inspect)));
        var start=new ProcessStartInfo(ps,arg) { WorkingDirectory=Environment.SystemDirectory,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8 };
        start.EnvironmentVariables["LUMA_REQUEST"]=Convert.ToBase64String(Encoding.UTF8.GetBytes(json.Serialize(req)));
        start.EnvironmentVariables["PSModulePath"]=Path.Combine(Path.GetDirectoryName(ps),"Modules");
        using (var proc=Process.Start(start)) {
            var err=proc.StandardError.ReadToEndAsync();
            var output=proc.StandardOutput.ReadToEndAsync();
            if(inspect || op=="guard") {
                if(!proc.WaitForExit(45000)) { try {proc.Kill();} catch{} throw new IOException("Disk sorgusu zaman aşımına uğradı. Bağlantıyı kontrol edin."); }
            } else proc.WaitForExit();
            string data=output.Result.Trim();
            err.Wait();
            if(!data.StartsWith("{")) throw new IOException("Windows Depolama hizmetinden yanıt alınamadı. Yönetici olarak yeniden deneyin.");
            var result=json.Deserialize<Reply>(data);
            if(!String.IsNullOrEmpty(result.Error)) throw new IOException(result.Error);
            if(proc.ExitCode!=0) throw new IOException("Windows işlemi tamamlayamadı.");
            return result;
        }
    }
    public static void Guard(Disk d, Part p=null,bool write=false) { Call("guard",d,p,write); if(p!=null) Native.Match(d,p); }
    public static string Format(Disk d, Part p, Options o, bool reset) {
        var r=Call(reset?"reset":"format",d,reset?null:p,true,o);
        Part actual=ResultPart(r,o);
        return actual.Title+"  ·  "+actual.Fs+"  ·  "+Util.Bytes(actual.Size)+"\n"+(o.Full?"Tam biçimlendirme":"Hızlı biçimlendirme")+" tamamlandı.";
    }
    public static Part ResultPart(Reply r,Options o) {
        var x=r.Disk.Parts.SingleOrDefault(t=>t.Number.ToString()==r.Value);
        if(x==null || !x.Ready || !String.Equals(x.Fs,o.Fs,StringComparison.OrdinalIgnoreCase))
            throw new IOException("Biçimlendirme sonrası bölüm doğrulanamadı. Aygıt listesini yenileyin.");
        return x;
    }
}

public static class Native {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool DeviceIoControl(SafeFileHandle h,uint code,IntPtr input,uint nIn,byte[] output,uint nOut,out uint returned,IntPtr overlapped);
    [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
    static extern bool GetVolumeNameForVolumeMountPoint(string mount,StringBuilder s,int size);
    [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
    static extern bool GetVolumePathName(string path,StringBuilder volume,int length);
    static SafeFileHandle Open(string path,uint flags) {
        var h=CreateFile(path,flags,3,IntPtr.Zero,3,0,IntPtr.Zero);
        if(h.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        return h;
    }
    static byte[] Control(SafeFileHandle h,uint code,int size) {
        uint n; var b=new byte[size];
        if(!DeviceIoControl(h,code,IntPtr.Zero,0,b,(uint)size,out n,IntPtr.Zero)) throw new Win32Exception(Marshal.GetLastWin32Error());
        if(n<size) throw new IOException("Aygıt bilgisi eksik.");
        return b;
    }
    static int DeviceId(SafeFileHandle h) {return BitConverter.ToInt32(Control(h,0x2d1080,12),4);}
    internal static int? Temperature(byte[] data,int length) {
        if(length<28 || length>data.Length || BitConverter.ToUInt16(data,12)==0)return null;
        int c=BitConverter.ToInt16(data,26);
        if(c<=0 || c>150)return null;
        return c;
    }
    public static int? QueryTemperature(Disk d) {
        try {
            using(var h=Open(@"\\.\PhysicalDrive"+d.Id,0)){
                if(DeviceId(h)!=d.Id)return null;
                var query=new byte[12];query[0]=52;
                IntPtr mem=Marshal.AllocHGlobal(query.Length);
                try{
                    Marshal.Copy(query,0,mem,query.Length);
                    byte[] output=new byte[4096];uint returned;
                    if(!DeviceIoControl(h,0x2D1400,mem,12,output,4096,out returned,IntPtr.Zero))return null;
                    return Temperature(output,(int)returned);
                }finally{Marshal.FreeHGlobal(mem);}
            }
        }catch(Win32Exception){return null;} catch(IOException){return null;}
    }
    internal static bool? PredictFailure(Disk disk) {
        try {
            using(var h=Open(@"\\.\PhysicalDrive"+disk.Id,Storage.Admin?0x80000000u:0u)) {
                if(DeviceId(h)!=disk.Id) return null;
                return BitConverter.ToUInt32(Control(h,0x2d1100,516),0)!=0;
            }
        } catch(Win32Exception){return null;} catch(IOException){return null;}
    }
    public static void Match(Disk d,Part p) {
        var vol=new StringBuilder(128);
        if(String.IsNullOrWhiteSpace(p.Guid)||!GetVolumeNameForVolumeMountPoint(p.Root,vol,128) || !String.Equals(vol.ToString(),p.Guid,StringComparison.OrdinalIgnoreCase))
            throw new IOException("Birim kimliği eşleşmiyor. USB’yi yeniden seçin.");
        using(var h=Open(@"\\.\"+p.Letter+":",0)) if(DeviceId(h)!=d.Id) throw new IOException("Sürücü harfi artık başka bir diske ait.");
    }
    public static void Other(Disk d,string path) {
        d.Avoid(path);
        string dir=Directory.Exists(path)?path:Path.GetDirectoryName(path);
        var root=new StringBuilder(512);
        if(!GetVolumePathName(dir,root,512) || !String.Equals(root.ToString(),Path.GetPathRoot(path),StringComparison.OrdinalIgnoreCase)) throw new IOException("Bağlı klasör yerine doğrudan farklı bir yerel sürücü seçin.");
        using(var h=Open(@"\\.\"+root.ToString().Substring(0,2),0))
            if(DeviceId(h)==d.Id) throw new IOException("Aynı fiziksel diske işlem yapılamaz.");
    }
    public static DirectIO Physical(Disk d,bool write) {
        if(!d.CanScan || (write && !d.Writable))throw new IOException("Bu diskte fiziksel erişim kapalı.");
        if(!Storage.Admin) throw new IOException("Fiziksel erişim için yönetici yetkisi gerekli.");
        Storage.Guard(d,null,write);
        if(write) Other(d,Assembly.GetExecutingAssembly().Location);
        var h=Open(@"\\.\PhysicalDrive"+d.Id,write?0xC0000000u:0x80000000u);
        try {
            if(DeviceId(h)!=d.Id || BitConverter.ToInt64(Control(h,0x7405c,8),0)!=d.Size ||
                d.Sector<512 || d.Sector>65536 || 1048576%d.Sector!=0 || d.Size%d.Sector!=0)
                throw new IOException("Fiziksel aygıt bilgisi doğrulanamadı.");
            Storage.Guard(d,null,write);
            return new DirectIO(h,d.Sector,d.Size,write);
        } catch { h.Dispose(); throw; }
    }
    public static void Refresh(DirectIO f) { Control(f.Handle,0x70140,0); }
    internal static DirectIO Temporary(string path,long size) {
        // CREATE_NEW, DELETE_ON_CLOSE, NO_BUFFERING, WRITE_THROUGH.
        var h=CreateFile(path,0xC0010000,0,IntPtr.Zero,1,0xA4000080,IntPtr.Zero);
        if(h.IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error());
        try {return new DirectIO(h,4096,size,true);}
        catch {h.Dispose();throw;}
    }
}
}
