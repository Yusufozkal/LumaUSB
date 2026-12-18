using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Luma {
public static class Boot {
    static bool Signature(Stream image) {
        if(image.Length<512) return false;
        var sector=new byte[512]; Util.Exact(image,sector,512); image.Position=0;
        return sector[510]==85 && sector[511]==170;
    }
    public static string Inspect(string path,Job job) {
        using(var f=File.OpenRead(path)) {
            if(f.Length<512) throw new IOException("Seçilen dosya disk imajı için çok küçük.");
            bool boot=Signature(f);
            string hash=Util.Transfer(f,null,f.Length,job,"İmaj inceleniyor");
            job.Digest=hash;
            return Path.GetFileName(path)+"  ·  "+Util.Bytes(f.Length)+"\n"+(boot?"İlk sektörde 55 AA imzası var. Tek başına açılış garantisi vermez.":"İlk sektörde 55 AA imzası yok. Windows ISO için UEFI modunu kullanın.")+"\n\nSHA-256\n"+hash;
        }
    }
    internal static void ValidateImage(Stream image,string path,long capacity,int sector) {
        if(path.EndsWith(".eksik.img",StringComparison.OrdinalIgnoreCase) || File.Exists(path+".hata.txt"))
            throw new IOException("Bu kopyada eksik alanlar olabilir. Kurtarma menüsünden dosya taraması için kullanın.");
        if(image.Length<512 || image.Length>capacity) throw new IOException("İmaj boyutu hedef disk için uygun değil.");
        if(sector<512 || image.Length%sector!=0) throw new IOException("İmaj uzunluğu hedefin sektör boyutuna uygun değil.");
        string ext=Path.GetExtension(path).ToLowerInvariant();
        if(!new[]{".img",".iso",".bin",".dd",".raw"}.Contains(ext)) throw new IOException("Sıkıştırılmamış bir IMG, ISO, BIN, RAW veya DD dosyası seçin.");
        if(ext==".iso" && !Signature(image)) throw new IOException("ISO’da ham yazım için disk imzası yok. Windows ISO ise Windows UEFI seçeneğini kullanın.");
    }
    public static string Raw(Disk d,string path,Job job) {
        Native.Other(d,path);
        using(var image=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
            ValidateImage(image,path,d.Size,d.Sector);
            string expected=Util.Transfer(image,null,image.Length,job,"İmaj önceden okunuyor",0,.2);
            image.Position=0;
            using(var device=Native.Physical(d,true)) {
                job.Report(-1,"Bölüm tablosu temizleniyor",true);
                Storage.Call("clear",d,null,true);
                device.Position=0;
                var hash=WriteImage(image,device,expected,job);
                Native.Refresh(device);
                job.Digest=hash;
                return "İmaj yazıldı ve USB’den tekrar okunarak doğrulandı.\n\nSHA-256\n"+hash;
            }
        }
    }
    internal static string WriteImage(Stream input,Stream target,string expected,Job job) {
        input.Position=0;
        target.Position=0;
        long size=input.Length;
        Util.Transfer(input,target,size,job,"İmaj yazılıyor",.2,.4,false);
        var file=target as FileStream;
        if(file!=null) file.Flush(true); else target.Flush();
        target.Position=0;
        string actual=Util.Transfer(target,null,size,job,"Yazılan veri doğrulanıyor",.6,.4);
        if(actual!=expected) throw new IOException("Yazma doğrulanamadı. Bu USB’yi önyükleme için kullanmayın.");
        return actual;
    }
    static bool InstallWim(string rel) {return rel.Equals(@"sources\install.wim",StringComparison.OrdinalIgnoreCase);}
    internal static List<FileInfo> WindowsFiles(string root,long bytes,bool fat=true) {
        string[] efi={@"efi\boot\bootx64.efi",@"efi\boot\bootaa64.efi",@"efi\boot\bootia32.efi"};
        string[] install={@"sources\install.wim",@"sources\install.esd",@"sources\install.swm"};
        Func<string,bool> exists=name=>File.Exists(Path.Combine(root,name)) && new FileInfo(Path.Combine(root,name)).Length>0;
        if(!efi.Any(exists) || !install.Any(exists) || !exists(@"sources\boot.wim") || !exists("setup.exe"))
            throw new IOException("Windows kurulum dosyaları veya UEFI önyükleyicisi bulunamadı. Hedefe dokunulmadı.");
        var files=Util.Tree(root,true).Select(x=>new FileInfo(x)).ToList();
        if(fat && files.Any(x=>x.Length>UInt32.MaxValue && !InstallWim(x.FullName.Substring(root.Length))))
            throw new IOException("install.wim dışında FAT32 sınırını aşan bir dosya var. Farklı bir Windows ISO seçin.");
        if(files.Sum(x=>x.Length)+256L*Util.Block>bytes) throw new IOException("Windows kurulumu için USB’de yeterli alan yok.");
        return files;
    }
    static void Split(string source,string target) {
        string args="/English /Split-Image /ImageFile:\""+source+"\" /SWMFile:\""+target+"\" /FileSize:3800 /CheckIntegrity";
        var psi=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"dism.exe"),args){ UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true };
        using(var p=Process.Start(psi)) {
            var errors=p.StandardError.ReadToEndAsync();
            var output=p.StandardOutput.ReadToEndAsync();
            p.WaitForExit(); errors.Wait(); output.Wait();
            if(p.ExitCode!=0 || !File.Exists(target) || !File.Exists(Path.Combine(Path.GetDirectoryName(target),"install2.swm")))
                throw new IOException("DISM, Windows imajını bölemedi. Kod "+p.ExitCode+". USB kurulumu eksik.");
        }
    }
    public static string Windows(Disk d,string path,string style,Job job,WindowsProfile profile=null) {
        Native.Other(d,path);
        if(!Path.GetExtension(path).Equals(".iso",StringComparison.OrdinalIgnoreCase)) throw new IOException("Windows ISO dosyası seçin.");
        var opts=new Options{Style=style,Fs="FAT32",Label="WINDOWS"};
        opts.Validate(d.Size,true);
        job.Report(-1,"ISO salt okunur bağlanıyor",true);
        var iso=Storage.Call("mount",path:path);
        bool failedDetach=false;
        try {
            string root=iso.Value+@":\";
            if(new DriveInfo(root).DriveType!=DriveType.CDRom) throw new IOException("ISO birimi doğrulanamadı.");
            if(profile==null)profile=new WindowsProfile();
            var extras=profile.CheckSource(root,d);
            var answer=profile.Answer?profile.Xml(profile.Architecture(root)):null;
            long extra=extras.Sum(x=>x.Length);
            var files=WindowsFiles(root,(d.Size>32L*1024*Util.Block?31L*1024*Util.Block:d.Size)-extra);
            long size=files.Sum(x=>x.Length), done=0;
            job.Report(-1,"USB hazırlanıyor  ·  FAT32",true);
            var r=Storage.Call("reset",d,null,true,opts);
            var part=Storage.ResultPart(r,opts);
            Storage.Guard(r.Disk,part,true);
            Util.Free(part.Root,size+extra,false);
            bool split=false;
            foreach(var file in files) {
                Native.Match(r.Disk,part);
                string rel=file.FullName.Substring(root.Length);
                string dst=Path.Combine(part.Root,rel);
                Util.Local(part.Root);
                Directory.CreateDirectory(Path.GetDirectoryName(dst)); Util.Local(dst);
                if(InstallWim(rel) && file.Length>UInt32.MaxValue) {
                    job.Report(-1,"Büyük install.wim, DISM ile bölünüyor",true);
                    Split(file.FullName,Path.ChangeExtension(dst,"swm"));
                    split=true;
                } else {
                    double begin=(double)done/size, fraction=.5*file.Length/size;
                    using(var src=file.OpenRead())
                    using(var dest=new FileStream(dst,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)) {
                        string digest=Util.Transfer(src,dest,src.Length,job,"Kopyalanıyor  ·  "+file.Name,begin,fraction);
                        dest.Flush();dest.Position=0;
                        if(Util.Transfer(dest,null,dest.Length,job,"Doğrulanıyor  ·  "+file.Name,begin+fraction,fraction)!=digest)
                            throw new IOException("Kopya doğrulanamadı. "+rel);
                    }
                }
                done+=file.Length;
            }
            Native.Match(r.Disk,part);
            profile.ApplyUsb(r.Disk,part,answer,extras,job);
            WindowsFiles(part.Root,Int64.MaxValue);
            string result="Windows UEFI kurulum USB’si hazır. "+part.Title+"  ·  FAT32\n"+(split?"install.wim, DISM ile bölündü.":"Kurulum dosyaları kopyalandı ve doğrulandı.");
            return result;
        } finally {
            if(iso.Own) {
                try { Storage.Call("unmount",path:path); }
                catch { failedDetach=true; }
                if(failedDetach) job.Notice="ISO’yu Dosya Gezgini’nden çıkarın";
            }
        }
    }
}
}
