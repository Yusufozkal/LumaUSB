using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Luma {
public sealed class Job {
    public CancellationToken Stop;
    public Action<double,string> Progress;
    public string Folder;
    public string Digest;
    public string Notice;
    public Action<Surface> OnSurface;
    public string TextReport;
    public SortedDictionary<int,string> Editions;
    public Disk ReportTarget;
    readonly Stopwatch tick=Stopwatch.StartNew();
    public void Report(double value,string status,bool now=false) {
        Stop.ThrowIfCancellationRequested();
        if(Progress!=null && (now||tick.ElapsedMilliseconds>=90)) { tick.Restart(); Progress(Math.Min(value,1),status); }
    }
}
public static class Util {
    public const int Block=1048576;
    public static string Bytes(long n) {
        if(n<1024) return n+" B";
        double d=n; int i=0;
        while(d>=1024 && i<4){ d/=1024.0;i++; }
        return d.ToString("0.#")+" "+new[]{"B","KiB","MiB","GiB","TiB"}[i];
    }
    public static void Local(string path) {
        if(String.IsNullOrWhiteSpace(path)||path.Length<3 || path[1]!=':' || path[2]!='\\' || path.IndexOf(':',2)>=0 ||
            !String.Equals(path,Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase) || new DriveInfo(path[0].ToString()).DriveType==DriveType.Network)
            throw new IOException("Doğrudan bir yerel sürücü seçin.");
        var d=Directory.Exists(path)?new DirectoryInfo(path):new FileInfo(path).Directory;
        for(;d!=null;d=d.Parent) if(!d.Exists || (d.Attributes&FileAttributes.ReparsePoint)!=0) throw new IOException("Klasör bağlantısı veya eksik konum kullanılamaz. Yerel bir klasör seçin.");
        if(File.Exists(path)) Regular(path);
    }
    public static void Regular(string path) {
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) throw new IOException("Bağlantı içeren konum kullanılamaz. "+path);
    }
    public static string NewFolder(string parent,string name) {
        Local(parent);
        string target=Path.Combine(parent,name+" "+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,5));
        if(Directory.Exists(target)) throw new IOException("Hedef zaten var.");
        Directory.CreateDirectory(target);
        return target;
    }
    public static void Free(string path,long size,bool oneFile=true) {
        var drive=new DriveInfo(Path.GetPathRoot(path));
        if(oneFile && size>UInt32.MaxValue && (drive.DriveFormat=="FAT32"||drive.DriveFormat=="FAT")) throw new IOException("Bu dosya FAT32 sınırını aşıyor. exFAT veya NTFS bir hedef seçin.");
        if(drive.AvailableFreeSpace<size) throw new IOException("Yetersiz boş alan. Gerekli alan yaklaşık "+Bytes(size)+".");
    }
    public static void NewFile(string result,Action<FileStream> write,string incomplete=null) {
        Local(result);
        if(File.Exists(result)||Directory.Exists(result)) throw new IOException("Hedef zaten var. Yeni bir ad seçin.");
        string tmp=Path.Combine(Path.GetDirectoryName(result),".luma-"+Guid.NewGuid().ToString("N")+".part");
        bool ours=false;
        try {
            using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,65536,FileOptions.SequentialScan)) {
                ours=true; write(f); f.Flush(true);
            }
            File.Move(tmp,result);
            ours=false;
        } catch(Exception ex) {
            if(ours && incomplete!=null && File.Exists(tmp) && new FileInfo(tmp).Length>0) {
                string location=tmp;
                ours=false;
                try { File.Move(tmp,incomplete);location=incomplete; } catch(IOException){} catch(UnauthorizedAccessException){}
                throw new IOException("Kurtarma durdu. O ana kadar alınan, doğrulanmamış kısmi kopya korundu. Bu kopyayı yalnızca dosya taraması için kullanın.\n\n"+location+"\n\n"+ex.Message,ex);
            }
            throw;
        } finally { if(ours) try{ File.Delete(tmp); }catch{} }
    }
    public static IEnumerable<string> Tree(string dir,bool root=false) {
        Regular(dir);
        foreach(string f in Directory.EnumerateFiles(dir)) {
            Regular(f); yield return f;
        }
        foreach(string d in Directory.EnumerateDirectories(dir)) {
            var name=Path.GetFileName(d);
            if(root && (name.Equals("System Volume Information",StringComparison.OrdinalIgnoreCase)||name.Equals("$RECYCLE.BIN",StringComparison.OrdinalIgnoreCase))) continue;
            foreach(string f in Tree(d)) yield return f;
        }
    }
    public static string Hex(byte[] hash) { return BitConverter.ToString(hash).Replace("-","").ToLowerInvariant(); }
    public static void Exact(Stream f,byte[] b,int n) {
        int pos=0; while(pos<n) {
            int r=f.Read(b,pos,n-pos); if(r==0) throw new EndOfStreamException("Beklenmeyen dosya sonu. Bağlantıyı kontrol edin."); pos+=r;
        }
    }
    public static string Transfer(Stream src,Stream dst,long length,Job job,string phase,double start=0,double span=1,bool hash=true) {
        var b=new byte[(int)Math.Min(Block,Math.Max(1,length))]; long pos=0;
        using(var h=hash?SHA256.Create():null) {
            while(pos<length) {
                job.Stop.ThrowIfCancellationRequested();
                int n=(int)Math.Min(b.Length,length-pos);
                Exact(src,b,n);
                if(dst!=null) dst.Write(b,0,n);
                if(h!=null) h.TransformBlock(b,0,n,null,0);
                pos+=n;
                job.Report(start+span*pos/length,phase+"  ·  "+Bytes(pos)+" / "+Bytes(length));
            }
            if(h==null) return null;
            h.TransformFinalBlock(b,0,0); return Hex(h.Hash);
        }
    }
    public static string HashFile(string src,string expected,Job job) {
        expected=expected.Trim().Replace(" ","").ToLowerInvariant();
        if(expected!="" && (expected.Length!=64 || expected.Any(c=>!Uri.IsHexDigit(c)))) throw new IOException("SHA-256 değeri 64 onaltılık karakter içermeli.");
        using(var file=File.OpenRead(src)) {
            string digest=Transfer(file,null,file.Length,job,"SHA-256 hesaplanıyor");
            job.Digest=digest;
            if(expected!="" && digest!=expected) throw new IOException("SHA-256 eşleşmedi. Hesaplanan değer\n\n"+digest);
            return (expected==""?"SHA-256":"SHA-256 eşleşti")+"\n\n"+digest;
        }
    }
    public static string CopyFiles(Disk d,Part p,string path,Job job,bool toUsb=false) {
        Storage.Guard(d,p,toUsb); Native.Other(d,path);
        return CopyTree(toUsb?path:p.Root,toUsb?p.Root:path,job,()=>Native.Match(d,p));
    }
    internal static string CopyTree(string source,string parent,Job job,Action guard) {
        Local(source);Local(parent);
        string root=source.TrimEnd('\\')+"\\";
        if((parent.TrimEnd('\\')+"\\").StartsWith(root,StringComparison.OrdinalIgnoreCase)) throw new IOException("Hedef, kaynak klasörün içinde olamaz.");
        job.Report(-1,"Dosyalar listeleniyor",true);
        var sources=Tree(root,root==Path.GetPathRoot(root)).Select(x=>{job.Stop.ThrowIfCancellationRequested();return new FileInfo(x);}).ToList();
        long size=sources.Sum(x=>x.Length), done=0;
        if(sources.Count==0) throw new IOException("Kopyalanabilecek dosya yok.");
        Free(parent,size,false); Free(parent,sources.Max(file=>file.Length));
        guard();
        string dir=job.Folder=NewFolder(parent,"Luma Yedek");
        int count=0;
        foreach(var info in sources) {
            job.Stop.ThrowIfCancellationRequested();
            guard();
            string target=Path.Combine(dir,info.FullName.Substring(root.Length));
            Regular(info.FullName);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            double start=(double)done/Math.Max(1,size), half=0.5*info.Length/Math.Max(1,size);
            using(var input=info.OpenRead()) {
                if(input.Length!=info.Length) throw new IOException("Kaynak dosya değişti.");
                NewFile(target,output=>{
                    string digest=Transfer(input,output,info.Length,job,"Kopyalanıyor  ·  "+info.Name,start,half);
                    output.Flush(true); output.Position=0;
                    if(Transfer(output,null,info.Length,job,"Doğrulanıyor  ·  "+info.Name,start+half,half)!=digest) throw new IOException("Kopya doğrulanamadı. "+info.Name);
                });
            }
            File.SetLastWriteTimeUtc(target,info.LastWriteTimeUtc);
            done+=info.Length; count++;
            job.Report(size>0?(double)done/size:(double)count/sources.Count,"Doğrulanan dosya sayısı "+count);
        }
        return count+" dosya kopyalandı ve SHA-256 ile doğrulandı.\n"+Bytes(done)+"  ·  "+dir;
    }
    public static string Speed(Disk d,Part p,int mib,Job job) {
        Storage.Guard(d,p,true);
        return SpeedFile(p.Root,mib,job);
    }
    internal static string SpeedFile(string dir,int mib,Job job) {
        long n=mib*(long)Block; Free(dir,n+Block);
        string tmp=Path.Combine(dir,"Luma-"+Guid.NewGuid().ToString("N")+".tmp");
        var buf=new byte[Block];
        using(var rnd=RandomNumberGenerator.Create()) rnd.GetBytes(buf);
        using(var f=Native.Temporary(tmp,n)) {
            var timer=Stopwatch.StartNew();
            for(int i=0;i<mib;i++){
                Buffer.BlockCopy(BitConverter.GetBytes(i),0,buf,0,4);
                f.Write(buf,0,buf.Length); job.Report(0.5*(i+1)/mib,"Geçici dosya yazılıyor");
            }
            f.Flush();
            double write=mib/Math.Max(0.001,timer.Elapsed.TotalSeconds);
            f.Position=0;
            var b=new byte[Block]; timer.Restart();
            for(int i=0;i<mib;i++){
                Exact(f,b,b.Length);
                timer.Stop();
                Buffer.BlockCopy(BitConverter.GetBytes(i),0,buf,0,4);
                if(!Equal(b,buf)) throw new IOException("Yazılan test verisi tekrar okunduğunda farklı çıktı.");
                job.Report(.5+.5*(i+1)/mib,"Okunuyor ve karşılaştırılıyor");
                timer.Start();
            }
            double read=mib/Math.Max(0.001,timer.Elapsed.TotalSeconds);
            return "Yazma    "+write.ToString("0.0")+" MiB/sn\nOkuma    "+read.ToString("0.0")+" MiB/sn\n\n"+mib+" MiB doğrulandı. Windows dosya önbelleği kullanılmadı.";
        }
    }
    public static bool Equal(byte[] a,byte[] b) {
        if(a.Length!=b.Length) return false;
        int diff=0;
        for(int i=0;i<a.Length;i++) diff|=a[i]^b[i];
        return diff==0;
    }
}
}
