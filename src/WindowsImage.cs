using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Com=System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Luma {
public sealed class WindowsProfile {
    internal bool Turkish,Local,Private;
    internal string Computer="",Extra="";
    internal int Index;
    internal bool Enabled {get{return Answer || Extra!="";}}
    internal bool Answer {get{return Turkish||Local||Private||Computer!=""||Index>0;}}
    internal string Summary {get{
        var a=new List<string>();
        if(Turkish)a.Add("Türkiye · Türkçe Q");
        if(Local)a.Add("Yerel kurulum");
        if(Private)a.Add("Hızlı ayarlar kapalı");
        if(Computer!="")a.Add(Computer);
        if(Index>0)a.Add("İmaj "+Index);
        if(Extra!="")a.Add("Ek dosyalar");
        return a.Count>0?String.Join("  /  ",a):"Standart kurulum";
    }}
    internal WindowsProfile Copy(){return (WindowsProfile)MemberwiseClone();}
    internal void Validate(){
        if(Computer!="" && (!Regex.IsMatch(Computer,@"^[a-zA-Z0-9]([a-zA-Z0-9\-]{0,13}[a-zA-Z0-9])?$") || Computer.All(Char.IsDigit)))
            throw new IOException("Bilgisayar adı en fazla 15 karakter olmalı. A–Z, rakam ve arada tire kullanın. Yalnızca sayı girmeyin.");
        if(Index<0 || Index>99)throw new IOException("Kurulum kalıbı dizini 1–99 arasında olmalı.");
        if(Extra!=""){Util.Local(Extra);if(!Directory.Exists(Extra))throw new IOException("Ek dosya klasörüne erişilemiyor.");}
    }
    static readonly XNamespace N="urn:schemas-microsoft-com:unattend",W="http://schemas.microsoft.com/WMIConfig/2002/State";
    internal byte[] Xml(string arch) {
        Validate();
        if(arch!="amd64" && arch!="arm64" && arch!="x86")throw new IOException("Mimari tanınmıyor.");
        if(!Answer)throw new IOException("En az bir Windows ayarı seçin.");
        var doc=new XElement(N+"unattend",new XAttribute(XNamespace.Xmlns+"wcm",W.NamespaceName));
        Func<string,XElement> pass=p=>{var a=new XElement(N+"settings",new XAttribute("pass",p));doc.Add(a);return a;};
        Func<string,XElement> component=c=>new XElement(N+"component",new XAttribute("name","Microsoft-Windows-"+c),
            new XAttribute("processorArchitecture",arch),new XAttribute("publicKeyToken","31bf3856ad364e35"),new XAttribute("language","neutral"),new XAttribute("versionScope","nonSxS"));
        if(Index>0){
            var setup=component("Setup");
            setup.Add(new XElement(N+"ImageInstall",new XElement(N+"OSImage",
                new XElement(N+"InstallFrom",new XElement(N+"MetaData",new XAttribute(W+"action","add"),new XElement(N+"Key","/IMAGE/INDEX"),new XElement(N+"Value",Index))),
                new XElement(N+"WillShowUI","Always"))));
            pass("windowsPE").Add(setup);
        }
        if(Turkish || Computer!="") {
            var shell=component("Shell-Setup");
            if(Turkish)shell.Add(new XElement(N+"TimeZone","Turkey Standard Time"));
            if(Computer!="")shell.Add(new XElement(N+"ComputerName",Computer));
            pass("specialize").Add(shell);
        }
        if(Turkish||Local||Private) {
            var oobe=pass("oobeSystem");
            if(Turkish){
                var intl=component("International-Core");
                intl.Add(new XElement(N+"InputLocale","041f:0000041f"),new XElement(N+"SystemLocale","tr-TR"),new XElement(N+"UserLocale","tr-TR"));oobe.Add(intl);
            }
            if(Local||Private) {
                var shell=component("Shell-Setup");var o=new XElement(N+"OOBE");
                if(Local)o.Add(new XElement(N+"HideOnlineAccountScreens",true),new XElement(N+"HideWirelessSetupInOOBE",true));
                if(Private)o.Add(new XElement(N+"ProtectYourPC",3));
                shell.Add(o);oobe.Add(shell);
            }
        }
        using(var output=new MemoryStream()){new XDocument(doc).Save(output);return output.ToArray();}
    }
    internal string Architecture(string root) {
        if(File.Exists(Path.Combine(root,@"efi\boot\bootx64.efi")))return "amd64";
        if(File.Exists(Path.Combine(root,@"efi\boot\bootaa64.efi")))return "arm64";
        if(File.Exists(Path.Combine(root,@"efi\boot\bootia32.efi")))return "x86";
        throw new IOException("Desteklenen bir Windows UEFI ISO’su seçin.");
    }
    internal List<FileInfo> CheckSource(string root,Disk target=null) {
        Validate();
        if(Index>0 && !WindowsEditions.Read(root).ContainsKey(Index))throw new IOException("Seçilen sürüm bu ISO’da bulunmuyor. Sürümleri gör düğmesinden tekrar seçin. Hedefe yazılmadı.");
        if(Answer && (File.Exists(Path.Combine(root,"Autounattend.xml")) || File.Exists(Path.Combine(root,"Unattend.xml"))))
            throw new IOException("Bu ISO’da bir yanıt dosyası var. Üzerine yazılmadı. Temiz bir ISO seçin.");
        var files=new List<FileInfo>();
        if(Extra!=""){
            if(Directory.Exists(Path.Combine(root,"LumaEkler")))throw new IOException("ISO’da LumaEkler klasörü zaten var.");
            if(target!=null)Native.Other(target,Extra);
            files=Util.Tree(Extra).Select(x=>new FileInfo(x)).ToList();
            if(files.Count==0)throw new IOException("Ek dosya klasörü boş.");
            if(target!=null && files.Any(f=>f.Length>UInt32.MaxValue))throw new IOException("Ek dosyalardan biri FAT32 sınırını aşıyor.");
        }
        return files;
    }
    internal void ApplyUsb(Disk d,Part p,byte[] answer,List<FileInfo> extra,Job j) {
        Native.Match(d,p);
        if(answer!=null)Util.NewFile(Path.Combine(p.Root,"Autounattend.xml"),f=>f.Write(answer,0,answer.Length));
        foreach(var file in extra){
            Native.Match(d,p);
            string destination=Path.Combine(p.Root,"LumaEkler",file.FullName.Substring(Extra.TrimEnd('\\').Length+1));
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            using(var source=file.OpenRead())Util.NewFile(destination,f=>{
                string digest=Util.Transfer(source,f,source.Length,j,"Ekleniyor  ·  "+file.Name,.96,.02);
                f.Flush(true);f.Position=0;
                if(Util.Transfer(f,null,f.Length,j,"Ek dosya doğrulanıyor",.98,.02)!=digest)throw new IOException("Ek dosya farklı okundu.");
            });
        }
    }
}
static class IsoWriter {
    [DllImport("shlwapi.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
    static extern void SHCreateStreamOnFileEx(string file,uint mode,uint attr,[MarshalAs(UnmanagedType.Bool)]bool create,IntPtr template,out Com.IStream stream);
    [DllImport("shlwapi.dll")]
    static extern IntPtr SHCreateMemStream(byte[] data,uint length);
    static object Load(string file,List<object> owned){
        Com.IStream stream;
        SHCreateStreamOnFileEx(file,32,0,false,IntPtr.Zero,out stream);
        owned.Add(stream);return stream;
    }
    static object Memory(byte[] data,List<object> owned) {
        var ptr=SHCreateMemStream(data,(uint)data.Length);
        if(ptr==IntPtr.Zero)throw new OutOfMemoryException();
        try {object obj=Marshal.GetObjectForIUnknown(ptr);owned.Add(obj);return obj;}
        finally {Marshal.Release(ptr);}
    }
    internal static string FromIso(string path,string dest,WindowsProfile settings,Job j){
        if(String.IsNullOrEmpty(path)||!File.Exists(path)||!path.EndsWith(".iso",StringComparison.OrdinalIgnoreCase))throw new IOException("Bir Windows ISO dosyası seçin.");
        Util.Local(path);Util.Local(dest);
        if(settings.Extra!="" && dest.StartsWith(settings.Extra.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("Yeni ISO’yu ek dosya klasörünün dışına kaydedin.");
        j.Report(-1,"ISO salt okunur bağlanıyor",true);
        var mount=Storage.Call("mount",path:path);
        try {
            string root=mount.Value+@":\";
            if(new DriveInfo(root).DriveType!=DriveType.CDRom)throw new IOException("ISO sürücüsü doğrulanamadı.");
            return Write(root,dest,settings,j);
        } finally {if(mount.Own)try{Storage.Call("unmount",path:path);}catch{j.Notice="ISO’yu Dosya Gezgini’nden çıkarın";}}
    }
    internal static string Write(string root,string dest,WindowsProfile settings,Job j){
        string efi=Path.Combine(root,@"efi\microsoft\boot\efisys.bin"),bios=Path.Combine(root,@"boot\etfsboot.com");
        if(!File.Exists(efi))efi=Path.Combine(root,@"efi\microsoft\boot\efisys_noprompt.bin");
        if(!File.Exists(efi))throw new IOException("ISO’da UEFI için efisys.bin bulunmadı. USB hazırlama seçeneğini deneyin.");
        var extras=settings.CheckSource(root);
        var files=Boot.WindowsFiles(root,long.MaxValue,false);
        long estimate=files.Sum(x=>x.Length)+extras.Sum(x=>x.Length)+64L*Util.Block;
        Util.Free(dest,estimate);
        var owned=new List<object>();
        Func<string,object> make=name=>{var obj=Activator.CreateInstance(Type.GetTypeFromProgID("IMAPI2FS."+name,true));owned.Add(obj);return obj;};
        try {
            j.Report(-1,"Önyükleme kataloğu hazırlanıyor",true);
            dynamic iso=make("MsftFileSystemImage");
            iso.FileSystemsToCreate=4;
            iso.UDFRevision=0x102;
            iso.FreeMediaBlocks=(int)Math.Min(1073741823L,estimate/2048+32768);
            iso.VolumeName="LUMA_WINDOWS";
            var boots=new List<object>();
            foreach(string name in new[]{bios,efi}.Where(File.Exists)) {
                dynamic bo=make("BootOptions");bo.Manufacturer="Microsoft";bo.PlatformId=name==bios?0:239;bo.Emulation=0;
                bo.AssignBootImage(Load(name,owned));boots.Add(bo);
            }
            iso.BootImageOptionsArray=boots.ToArray();
            dynamic directory=iso.Root;owned.Add(directory);
            directory.AddTree(root,false);
            if(settings.Answer)directory.AddFile("Autounattend.xml",Memory(settings.Xml(settings.Architecture(root)),owned));
            if(extras.Count>0) {
                directory.AddDirectory("LumaEkler");
                dynamic addition=directory.Item["LumaEkler"];owned.Add(addition);addition.AddTree(settings.Extra,false);
            }
            j.Stop.ThrowIfCancellationRequested();
            dynamic result=iso.CreateResultImage();owned.Add(result);
            var source=(Com.IStream)result.ImageStream;owned.Add(source);
            long length=(long)result.TotalBlocks*2048L;
            Util.NewFile(dest,f=>{
                var b=new byte[Util.Block];IntPtr bytes=Marshal.AllocHGlobal(4);
                try{
                    long pos=0;
                    while(pos<length){
                        j.Stop.ThrowIfCancellationRequested();
                        int n=(int)Math.Min(length-pos,b.Length);
                        source.Read(b,n,bytes);int read=Marshal.ReadInt32(bytes);
                        if(read<=0 || read>n)throw new IOException("Eksik ISO akışı.");
                        f.Write(b,0,read);pos+=read;j.Report(.8*pos/length,"ISO kaydediliyor  ·  "+Util.Bytes(pos));
                    }
                } finally {Marshal.FreeHGlobal(bytes);}
                f.Flush(true);f.Position=0;CheckBoot(f);
                f.Position=0;j.Digest=Util.Transfer(f,null,f.Length,j,"ISO özeti hesaplanıyor",.8,.2);
            });
            j.Folder=Path.GetDirectoryName(dest);
            return "Windows ISO hazır. Kaynak korundu.\n"+settings.Summary+"\n\n"+dest+"\n\nSHA-256\n"+j.Digest;
        } finally { for(int i=owned.Count-1;i>=0;i--)try{Marshal.ReleaseComObject(owned[i]);}catch{} }
    }
    internal static void CheckBoot(Stream f) {
        const int block=2048;var data=new byte[block];
        for(int i=16;i<32;i++){
            f.Position=i*block;Util.Exact(f,data,block);
            if(data[0]!=0 || Encoding.ASCII.GetString(data,1,5)!="CD001" || Encoding.ASCII.GetString(data,7,23)!="EL TORITO SPECIFICATION")continue;
            f.Position=(long)BitConverter.ToUInt32(data,71)*block;Util.Exact(f,data,block);
            if(data[30]!=85 || data[31]!=170)break;
            if(data[1]==239 && data[32]==136)return;
            for(int n=64;n<block-32;n+=32)if((data[n]==144 || data[n]==145)&&data[n+1]==239 && data[n+32]==136)return;
        }
        throw new IOException("Yeni ISO’da UEFI önyükleme kataloğu doğrulanamadı.");
    }
}
}
