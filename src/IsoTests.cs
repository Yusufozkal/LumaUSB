#if TEST
using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Runtime.InteropServices;
using System.Xml;
namespace Luma {
static partial class Tests {
    [DllImport("wimgapi.dll",ExactSpelling=true,CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool WIMSetTemporaryPath(IntPtr handle,string path);
    [DllImport("wimgapi.dll",ExactSpelling=true,SetLastError=true)]
    static extern IntPtr WIMLoadImage(IntPtr handle,uint index);
    [DllImport("wimgapi.dll",ExactSpelling=true,SetLastError=true)]
    static extern bool WIMExportImage(IntPtr image,IntPtr dest,uint flags);
    static void MakeWim(string temp,string dest) {
        string seven=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"7-Zip\7z.exe");
        string source=Path.Combine(temp,"mock.wim");
        File.WriteAllText(Path.Combine(temp,"fixture.txt"),"Simple read-only test content");
        var start=new System.Diagnostics.ProcessStartInfo(seven,"a -twim mock.wim fixture.txt"){WorkingDirectory=temp,UseShellExecute=false,CreateNoWindow=true};
        using(var proc=System.Diagnostics.Process.Start(start)){proc.WaitForExit();if(proc.ExitCode!=0)throw new IOException("7-Zip test fixture");}
        var read=WindowsEditions.WIMCreateFile(source,0x80000000u,3,0,0,IntPtr.Zero);
        if(read==IntPtr.Zero || read==new IntPtr(-1))throw new IOException("WIM source "+Marshal.GetLastWin32Error());
        try{
            if(!WIMSetTemporaryPath(read,temp))throw new IOException("WIM source temp "+Marshal.GetLastWin32Error());
            var img=WIMLoadImage(read,1);
            if(img==IntPtr.Zero||img==new IntPtr(-1))throw new IOException("WIM load "+Marshal.GetLastWin32Error());
            try {
                var target=WindowsEditions.WIMCreateFile(dest,0xC0000000u,1,0,0,IntPtr.Zero);
                if(target==IntPtr.Zero || target==new IntPtr(-1))throw new IOException("WIM target "+Marshal.GetLastWin32Error());
                try {
                    if(!WIMSetTemporaryPath(target,temp))throw new IOException("WIM temp "+Marshal.GetLastWin32Error());
                    for(int i=0;i<2;i++)if(!WIMExportImage(img,target,1))throw new IOException("WIM export "+Marshal.GetLastWin32Error());
                }finally{WindowsEditions.WIMCloseHandle(target);}
            }finally{WindowsEditions.WIMCloseHandle(img);}
        }finally{WindowsEditions.WIMCloseHandle(read);}
    }
    static void IsoTests(string parent,bool mount=false) {
        var prof=new WindowsProfile{Turkish=true,Local=true,Private=true,Computer="LUMA-TEST",Index=2};
        var xml=XDocument.Load(new MemoryStream(prof.Xml("amd64")));
        Check(xml.Descendants().Any(e=>e.Name.LocalName=="InputLocale"&&e.Value=="041f:0000041f"),"Turkish keyboard");
        Check(xml.Descendants().All(e=>e.Name.LocalName!="DiskConfiguration" && e.Name.LocalName!="InstallTo" && e.Name.LocalName!="Password"),"No unattended partitioning or passwords");
        Check(xml.Descendants().Any(e=>e.Name.LocalName=="Key"&&e.Value=="/IMAGE/INDEX"),"WIM edition index");
        var invalid=new WindowsProfile{Computer="illegal/name"};
        Reject<IOException>(()=>invalid.Xml("amd64"),"Reject invalid computer name");
        Directory.CreateDirectory(parent);
        var temp=Util.NewFolder(parent,"SyntheticISO");
        string root=Path.Combine(temp,"Windows")+"\\";
        foreach(var path in new[]{"setup.exe",@"efi\boot\bootx64.efi",@"sources\boot.wim",@"boot\etfsboot.com",@"efi\microsoft\boot\efisys.bin"}){
            string dst=Path.Combine(root,path);Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.WriteAllBytes(dst,new byte[path.EndsWith("bin")?1474560:4096]);
        }
        var table=WindowsEditions.Parse("<WIM><IMAGE INDEX='2'><NAME>Sample</NAME><DISPLAYNAME>Windows 11 Pro</DISPLAYNAME></IMAGE><IMAGE INDEX='1'><NAME>Windows Home</NAME></IMAGE></WIM>",2);
        Check(table[2]=="Windows 11 Pro" && table[1]=="Windows Home","Windows edition metadata");
        Reject<XmlException>(()=>WindowsEditions.Parse("<!DOCTYPE WIM><WIM/>",2),"Metadata DTD prohibited");
        Reject<IOException>(()=>WindowsEditions.Parse("<WIM/>",1000),"Unexpected edition count");
        string wim=Path.Combine(root,@"sources\install.wim");MakeWim(temp,wim);
        Check(WindowsEditions.Read(root).Count==2,"Two-image test WIM exported and queried");
        var wrong=prof.Copy();wrong.Index=3;
        Reject<IOException>(()=>wrong.CheckSource(root),"Reject absent edition before USB preparation");
        var sourceHash=new Job();Util.HashFile(wim,"",sourceHash);
        string dest=Path.Combine(temp,"new.iso");
        prof.Extra=Directory.CreateDirectory(Path.Combine(temp,"Ek")).FullName;
        File.WriteAllText(Path.Combine(prof.Extra,"deneme.txt"),"LUMA-EK");
        var job=new Job();
        if(mount) {
            string original=Path.Combine(temp,"original.iso");
            IsoWriter.Write(root,original,new WindowsProfile(),new Job());
            var checkpoint=new Job();Util.HashFile(original,"",checkpoint);
            var versions=new Job();WindowsEditions.Inspect(original,versions);
            Check(versions.Editions.Count==2,"Both versions detected in original ISO");
            Console.WriteLine(IsoWriter.FromIso(original,dest,prof,job));
            var ending=new Job();Util.HashFile(original,"",ending);
            Check(checkpoint.Digest==ending.Digest,"Original ISO unchanged after customization");
        } else Console.WriteLine(IsoWriter.Write(root,dest,prof,job));
        Check(job.Digest==Util.Hex(System.Security.Cryptography.SHA256.Create().ComputeHash(File.ReadAllBytes(dest))),"Independent ISO content digest");
        var after=new Job();Util.HashFile(wim,"",after);
        Check(sourceHash.Digest==after.Digest && !File.Exists(Path.Combine(root,"Autounattend.xml")),"Source tree and WIM remain intact");
        Reject<IOException>(()=>IsoWriter.Write(root,dest,prof,new Job()),"Existing ISO preserved");
        if(mount) {
            var r=Storage.Call("mount",path:dest);
            try {
                string letter=r.Value+@":\";
                Check(r.Own && new DriveInfo(letter).DriveType==DriveType.CDRom,"Temporary read-only generated ISO on virtual optical drive");
                Check(WindowsEditions.Read(letter).Count==2,"Virtual optical drive lists both editions");
                Check(File.ReadAllText(Path.Combine(letter,@"LumaEkler\deneme.txt"))=="LUMA-EK","Virtual optical drive contains extra files");
                Check(File.ReadAllBytes(Path.Combine(letter,"Autounattend.xml")).SequenceEqual(prof.Xml("amd64")),"Answer file byte-for-byte in mounted ISO");
                var secondary=Storage.Call("mount",path:dest);
                Check(!secondary.Own && secondary.Value==r.Value,"Reused read-only ISO is never owned by a second caller");
            }finally {if(r.Own)Storage.Call("unmount",path:dest);}
        }
        File.WriteAllText(Path.Combine(root,"Autounattend.xml"),"Keep");
        Reject<IOException>(()=>prof.CheckSource(root),"Answer conflict blocked");
        Console.WriteLine("PASSED "+count+" checks");
    }
}
}
#endif
