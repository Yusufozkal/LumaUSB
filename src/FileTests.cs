#if TEST
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Luma {
static partial class Tests {
    static int count;
    static void Check(bool ok,string name) {
        if(!ok)throw new Exception("FAIL "+name); Console.WriteLine("OK "+name);count++;
    }
    static void Reject<T>(Action action,string name) where T:Exception {
        try{action();}catch(T){Check(true,name);return;}throw new Exception("Unexpected pass "+name);
    }
    class Broken:MemoryStream {
        public Broken(byte[] b):base(b){}
        public override int Read(byte[] b,int off,int n) {
            if(Position<=65536 && Position+n>65536)throw new IOException("Simulated read error");
            return base.Read(b,off,n);
        }
    }
    static partial void CoreChecks(string parent) {
        Directory.CreateDirectory(parent);
        string dir=Util.NewFolder(parent,"Test");
        string src=Path.Combine(dir,"Çalışma");
        Directory.CreateDirectory(Path.Combine(src,"iç"));
        string name=Path.Combine(src,@"iç\dosya 🐬.bin");
        byte[] b=new byte[Util.Block*2+512];
        new Random(9124).NextBytes(b);File.WriteAllBytes(name,b);
        File.WriteAllText(Path.Combine(src,"az.txt"),"abc",new UTF8Encoding(false));
        File.WriteAllBytes(Path.Combine(src,"empty"),new byte[0]);
        var job=new Job();
        const string sha="ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
        Util.HashFile(Path.Combine(src,"az.txt"),sha.ToUpperInvariant(),job);
        Check(job.Digest==sha,"SHA-256 reference vector");
        Reject<IOException>(()=>Util.HashFile(name,sha,job),"Hash mismatch");
        Reject<IOException>(()=>Util.HashFile(name,"zzz",job),"Invalid SHA");
        string pass="Örnek deneme parolası 79/ğ",pack=Path.Combine(dir,"Kasa.luma"),output=Path.Combine(dir,"aç.zip");
        Reject<IOException>(()=>Vault.Seal(src,pack,"short",job),"Short password");
        Reject<IOException>(()=>Vault.Seal(src,Path.Combine(src,"nested.luma"),pass,job),"Reject nested output");
        Vault.Seal(src,pack,pass,job);
        Check(File.ReadAllBytes(name).SequenceEqual(b),"Original file retained");
        var encrypted=File.ReadAllBytes(pack);
        Check(!Encoding.UTF8.GetString(encrypted).Contains("dosya"),"No plaintext filename");
        Reject<CryptographicException>(()=>Vault.Open(pack,output,"Not the password",job),"Wrong password");
        Check(!File.Exists(output),"No output with wrong password");
        encrypted[116]^=1; File.WriteAllBytes(pack,encrypted);
        Reject<CryptographicException>(()=>Vault.Open(pack,output,pass,job),"Reject changed data");
        Check(!File.Exists(output),"No output for changed vault");
        encrypted[116]^=1;File.WriteAllBytes(pack,encrypted);
        Vault.Open(pack,output,pass,job);
        using(var f=File.OpenRead(output))using(var zip=new ZipArchive(f,ZipArchiveMode.Read)) {
            Check(zip.Entries.Count==3 && zip.GetEntry("empty").Length==0,"Empty and nested files");
            using(var item=zip.GetEntry("iç/dosya 🐬.bin").Open()){
                var copy=new byte[b.Length]; Util.Exact(item,copy,b.Length);Check(b.SequenceEqual(copy),"Multi-block Unicode vault round trip");
            }
        }
        Reject<IOException>(()=>Vault.Open(pack,output,pass,job),"Existing output protected");
        var single=Path.Combine(dir,"single.luma");Vault.Seal(name,single,pass,job);Vault.Open(single,single+".zip",pass,job);
        Check(File.Exists(single+".zip"),"One file vault");
        var health=new Job();string image=Path.Combine(dir,"copy.img");
        Recovery.SaveImage(new MemoryStream(b),b.Length,image,false,health);
        Check(File.ReadAllBytes(image).SequenceEqual(b),"Full image verified");
        string broken=Path.Combine(dir,"broken.img");
        Reject<IOException>(()=>Recovery.SaveImage(new Broken(b),b.Length,broken,false,job),"Read error in strict backup");
        Check(!File.Exists(broken),"Incomplete strict backup not published");
        Recovery.SaveImage(new Broken(b),b.Length,broken,true,job);
        byte[] zeros=(byte[])b.Clone();Array.Clear(zeros,65536,65536);
        Check(File.ReadAllBytes(broken).SequenceEqual(zeros),"Unreadable area replaced with zeroes");
        Check(File.ReadAllText(broken+".hata.txt").Contains("65536, 65536"),"Error map offset and length");
        string interrupted=Path.Combine(dir,"incomplete.img");
        var brokenStream=new DiagnosticStream{Limit=16L*Util.Block,FailedOffset=Util.Block*2,FailedLength=Util.Block*12};
        Reject<IOException>(()=>Recovery.SaveImage(brokenStream,brokenStream.Length,interrupted,true,new Job()),"Stop damaged device recovery");
        string preserved=Path.ChangeExtension(interrupted,"eksik.img");
        Check(File.Exists(preserved) && new FileInfo(preserved).Length>=2L*Util.Block && !File.Exists(interrupted),"Interrupted recovery kept as partial");
        Reject<IOException>(()=>Boot.ValidateImage(new MemoryStream(b),preserved,b.Length,512),"Partial image never used for raw write");
        Reject<IOException>(()=>Boot.ValidateImage(new MemoryStream(b),broken,b.Length,512),"Reject disk image with error map");
        var cancelled=new Job{Stop=new CancellationToken(true)};
        string cancel=Path.Combine(dir,"cancel.img");
        Reject<OperationCanceledException>(()=>Recovery.SaveImage(new MemoryStream(b),b.Length,cancel,false,cancelled),"Cancellation");
        Check(!File.Exists(cancel) && Directory.GetFiles(dir,"*.part").Length==0,"No partial files");
        using(var source=new MemoryStream(b))using(var dest=new MemoryStream(new byte[b.Length+512])) {
            Boot.ValidateImage(source,"test.img",dest.Length,512);
            Check(Boot.WriteImage(source,dest,health.Digest,job)==health.Digest && b.SequenceEqual(dest.ToArray().Take(b.Length)),"Raw image writer and readback");
            source.Position=0;Reject<IOException>(()=>Boot.WriteImage(source,dest,sha,job),"Raw write verification mismatch");
            Reject<IOException>(()=>Boot.ValidateImage(source,"x.iso",dest.Length,512),"Nonhybrid ISO");
            Reject<IOException>(()=>Boot.ValidateImage(source,"x.img",512,512),"Oversized image");
            Reject<IOException>(()=>Boot.ValidateImage(source,"x.bin",dest.Length,4096),"Misaligned image");
            Reject<IOException>(()=>Boot.ValidateImage(source,"x.exe",dest.Length,512),"Non-image extension");
            source.Position=0;b[510]=85;b[511]=170;
            Boot.ValidateImage(source,"x.iso",dest.Length,512);Check(source.Position==0,"Hybrid ISO preflight");
        }
        string root=Path.Combine(dir,"Win")+"\\";
        Directory.CreateDirectory(root);
        Reject<IOException>(()=>Boot.WindowsFiles(root,Int64.MaxValue),"Missing Windows UEFI files");
        foreach(string path in new[]{"setup.exe",@"efi\boot\bootx64.efi",@"sources\install.wim",@"sources\boot.wim"}){
            string dst=Path.Combine(root,path);Directory.CreateDirectory(Path.GetDirectoryName(dst));File.WriteAllText(dst,"test");
        }
        Check(Boot.WindowsFiles(root,Int64.MaxValue).Count==4,"Windows setup preflight");
        Reject<IOException>(()=>Boot.WindowsFiles(root,1024),"Small target");
        var opts=new Options{Fs="FAT32"};
        Reject<IOException>(()=>opts.Validate(64L*1024*Util.Block,false),"FAT32 size limit");
        opts.Validate(64L*1024*Util.Block,true);
        opts.Unit=65536;Reject<IOException>(()=>opts.Validate(Util.Block*1024L,false),"FAT32 invalid unit");
        Reject<IOException>(()=>Options.CheckLabel("bad:name","NTFS"),"Invalid volume label");
        var fake=new Disk{Id=99,Size=100,Key="example",Layout="one",ReadOnly=true,Parts=new[]{new Part{Letter="Z"}}};
        Reject<IOException>(()=>fake.Check(null,true),"Read-only guard");
        Reject<IOException>(()=>fake.Check(new Part{Letter="Z"},false),"Stale partition reference");
        Reject<IOException>(()=>fake.Avoid(@"Z:\image.img"),"Same-device guard");
        byte[] pixels=b.Take(120*90*3).ToArray();
        var bitmap=BitmapSource.Create(120,90,96,96,PixelFormats.Bgr24,null,pixels,120*3);
        Func<BitmapEncoder,byte[]> encode=encoder=>{using(var ms=new MemoryStream()){encoder.Frames.Add(BitmapFrame.Create(bitmap));encoder.Save(ms);return ms.ToArray();}};
        var jpg=encode(new JpegBitmapEncoder());var png=encode(new PngBitmapEncoder());
        byte[] pdf=Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj\n<<>>\nendobj\n%%EOF");
        byte[] archive=File.ReadAllBytes(output);
        string testImage=Path.Combine(dir,"scan.img");
        using(var f=File.Create(testImage)){
            f.Position=Util.Block-2;f.Write(jpg,0,jpg.Length);
            f.Position=Util.Block*2-png.Length+4;f.Write(png,0,png.Length);
            f.Position=Util.Block*3-1;f.Write(archive,0,archive.Length);
            f.Write(pdf,0,pdf.Length);f.Write(png,0,80);
        }
        Recovery.ScanFile(testImage,dir,job);
        foreach(var pair in new[]{new{Ext="jpg",Data=jpg},new{Ext="png",Data=png},new{Ext="zip",Data=archive},new{Ext="pdf",Data=pdf}})
            Check(File.ReadAllBytes(Directory.GetFiles(job.Folder,"*."+pair.Ext).Single()).SequenceEqual(pair.Data),"Recovery "+pair.Ext+" exact bytes");
        Check(Directory.GetFiles(job.Folder).Length==4,"Skip partial candidate");
        var copied=new Job();
        Util.CopyTree(src,dir,copied,()=>{});
        Check(File.ReadAllBytes(Path.Combine(copied.Folder,@"iç\dosya 🐬.bin")).SequenceEqual(File.ReadAllBytes(name)),"Folder copy with verification");
        Reject<IOException>(()=>Util.CopyTree(src,src,copied,()=>{}),"Prevent recursive backup");
        Check(Util.SpeedFile(dir,8,job).Contains("8 MiB"),"Unbuffered test file");
        Reject<OperationCanceledException>(()=>Util.SpeedFile(dir,8,cancelled),"Speed-test cancellation");
        Check(Directory.GetFiles(dir,"*.tmp").Length==0,"Temporary speed file was removed");
        byte[] direct=new byte[Util.Block*2+4096];
        new Random(456).NextBytes(direct);
        using(var simulated=Native.Temporary(Path.Combine(dir,"device.tmp"),direct.Length)) {
            Reject<IOException>(()=>simulated.Write(direct,0,511),"Reject misaligned writes");
            Reject<IOException>(()=>simulated.Position=direct.Length+4096,"Reject seek past disk end");
            string digest=Util.Transfer(new MemoryStream(direct),null,direct.Length,job,"test");
            Check(Boot.WriteImage(new MemoryStream(direct),simulated,digest,job)==digest,"Direct image write/read to isolated test file");
            Reject<IOException>(()=>simulated.Write(direct,0,4096),"Block write beyond image");
            simulated.Position=0;
            string outImage=Path.Combine(dir,"direct-check.img");
            Recovery.SaveImage(simulated,direct.Length,outImage,false,job);
            Check(File.ReadAllBytes(outImage).SequenceEqual(direct),"Direct image export identical");
        }
        Diagnostics(dir);ExtraSafety();
        Console.WriteLine("PASSED "+count+" checks");
    }
}
}
#endif
