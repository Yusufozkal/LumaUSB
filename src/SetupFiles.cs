#if INSTALLER
using System;
using System.Text;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32;
#if SETUPTEST
using Registry=Luma.TestRegistry;
#endif

namespace Luma {
internal sealed class SetupFiles {
    internal const string App="LumaUSB.exe",Guide="LumaUSB-Kilavuz.html",Uninstaller="Kaldir.exe",Record="LumaUSB.files";
    static readonly string[] Names={App,Guide,Uninstaller};
    internal readonly string Folder,Desktop,Menu;
    internal string Exe {get{return Path.Combine(Folder,App);}}
    internal string RemoveExe {get{return Path.Combine(Folder,Uninstaller);}}
    internal string Manual {get{return Path.Combine(Folder,Guide);}}
    internal string Manifest {get{return Path.Combine(Folder,Record);}}
    internal bool Installed {get{return File.Exists(Manifest);}}
    internal static string Self {get{return Assembly.GetExecutingAssembly().Location;}}
    internal static byte[] Resource(string name) {
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) {
            if(s==null)throw new InvalidDataException("Paket eksik. "+name);
            using(var m=new MemoryStream()){s.CopyTo(m);return m.ToArray();}
        }
    }
    internal long Size { get { return new FileInfo(Self).Length+Resource(App).Length+Resource(Guide).Length; } }
    static string Special(Environment.SpecialFolder id) {
        var path=Environment.GetFolderPath(id);
        if(String.IsNullOrWhiteSpace(path)||!Path.IsPathRooted(path))throw new IOException("Windows kullanıcı klasörü bulunamadı.");
        return path;
    }
    internal SetupFiles() {
        Folder=Path.Combine(Special(Environment.SpecialFolder.LocalApplicationData),"Programs","Luma USB");
        Desktop=Path.Combine(Special(Environment.SpecialFolder.DesktopDirectory),"Luma USB.lnk");
        Menu=Path.Combine(Special(Environment.SpecialFolder.Programs),"Luma USB.lnk");
    }
#if SETUPTEST
    internal SetupFiles(string dir) {
        Folder=Path.Combine(dir,"Luma USB");Desktop=Path.Combine(dir,"Desktop.lnk");Menu=Path.Combine(dir,"Menu.lnk");
    }
#endif
    internal static bool Same(string a,string b) {
        return !String.IsNullOrWhiteSpace(a)&&!String.IsNullOrWhiteSpace(b)&&String.Equals(Path.GetFullPath(a),Path.GetFullPath(b),StringComparison.OrdinalIgnoreCase);
    }
    internal static string Hash(byte[] bytes) {
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
    }
    static void CheckPath(string path) {
        var p=Path.GetFullPath(path);
        while(!String.IsNullOrEmpty(p)){
            if(File.Exists(p)||Directory.Exists(p)){
                if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("Yönlendirilmiş kurulum yolu kullanılamaz.\n"+p);
            }
            p=Path.GetDirectoryName(p);
        }
    }
    internal static byte[] Bytes(string file) {
        if(!File.Exists(file))return null;
        if(new FileInfo(file).Length>32*1024*1024)throw new IOException("Beklenmeyen dosya boyutu.\n"+file);
        return File.ReadAllBytes(file);
    }
    Dictionary<string,byte[]> Inspect(bool uninstall) {
        CheckPath(Folder);
        var before=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach(var name in Names.Concat(new[]{Record})){
            var path=Path.Combine(Folder,name);CheckPath(path);
            if(Directory.Exists(path))throw new IOException("Aynı adlı klasör var.\n"+path);
            before.Add(path,Bytes(path));
        }
        if(before[Manifest]==null){
            if(uninstall)throw new IOException("Kaldırılabilecek bir Luma USB kurulumu bulunamadı.");
            if(before.Values.Any(v=>v!=null))throw new IOException("Hedefte başka dosyalar var. Bu dosyalar korunuyor.\n"+Folder);
        } else {
            string[] lines=Encoding.UTF8.GetString(before[Manifest]).Split('\n');
            if(lines.Length!=4 || lines[0]!="LUMA USB / 2")throw new IOException("Kurulum kaydı tanınmadı. Dosyalara dokunulmadı.");
            for(int i=0;i<Names.Length;i++){
                var path=Path.Combine(Folder,Names[i]);
                if(before[path]!=null && Hash(before[path])!=lines[i+1])throw new IOException("Kurulumdan sonra değişmiş bir dosya var. Güvenlik için dosya korundu.\n"+path);
            }
        }
        if(before[Exe]!=null) {
            try{using(var f=File.Open(Exe,FileMode.Open,FileAccess.Read,FileShare.None)){}}
            catch(IOException){throw new IOException("Luma USB’yi kapatıp yeniden deneyin.");}
        }
        return before;
    }
    // Only shortcuts pointing to this installation belong to the installer.
    string Link(string path,bool create) {
        object shell=null,link=null;
        try {
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            link=shell.GetType().InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{path});
            Type t=link.GetType();
            if(create) {
                Action<string,string> set=(name,value)=>t.InvokeMember(name,BindingFlags.SetProperty,null,link,new object[]{value});
                set("TargetPath",Exe);set("WorkingDirectory",Folder);set("IconLocation",Exe+",0");set("Description","Luma USB");
                t.InvokeMember("Save",BindingFlags.InvokeMethod,null,link,null);
            }
            return Convert.ToString(t.InvokeMember("TargetPath",BindingFlags.GetProperty,null,link,null));
        } finally {
            if(link!=null && Marshal.IsComObject(link))Marshal.FinalReleaseComObject(link);
            if(shell!=null && Marshal.IsComObject(shell))Marshal.FinalReleaseComObject(shell);
        }
    }
    internal bool OwnLink(string path) {return File.Exists(path) && Same(Link(path,false),Exe);}
    static void Write(string path,byte[] data) {
        if(data==null){if(File.Exists(path))File.Delete(path);return;}
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var stage=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        using(var f=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
            f.Write(data,0,data.Length);f.Flush(true);
        }
        try {
            if(Hash(File.ReadAllBytes(stage))!=Hash(data))throw new IOException("Dosya doğrulanamadı.\n"+path);
            if(File.Exists(path))File.Replace(stage,path,null);else File.Move(stage,path);
        } finally {if(File.Exists(stage))File.Delete(stage);}
    }
    static void RemoveEmpty(string dir){
        try {if(Directory.Exists(dir)&&!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir,false);}catch{}
    }
    const string Key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\LumaUSB.User";
    void Register(bool remove) {
        using(var existing=Registry.CurrentUser.OpenSubKey(Key)){
            if(existing!=null && (!String.Equals(existing.GetValue("InstallLocation") as string,Folder,StringComparison.OrdinalIgnoreCase) || existing.SubKeyCount!=0))
                throw new IOException("Windows’ta farklı bir kurulum kaydı var. Değiştirilmedi.");
            if(remove && existing==null)return;
        }
        if(remove){Registry.CurrentUser.DeleteSubKey(Key,false);return;}
        using(var k=Registry.CurrentUser.CreateSubKey(Key)){
            bool newKey=k.ValueCount==0;
            var prior=k.GetValueNames().ToDictionary(n=>n,n=>k.GetValue(n,null,RegistryValueOptions.DoNotExpandEnvironmentNames));
            var kinds=prior.Keys.ToDictionary(n=>n,n=>k.GetValueKind(n));
            try {
                k.SetValue("InstallLocation",Folder);k.SetValue("DisplayName","Luma USB");
                k.SetValue("DisplayVersion","2.0.0");k.SetValue("DisplayIcon","\""+Exe+"\",0");
                k.SetValue("UninstallString","\""+RemoveExe+"\" /remove");
                k.SetValue("NoModify",1);k.SetValue("NoRepair",1);k.SetValue("EstimatedSize",(int)((Size+1023)/1024));
            } catch {
                foreach(string n in k.GetValueNames())if(!prior.ContainsKey(n))k.DeleteValue(n,false);
                foreach(var item in prior)k.SetValue(item.Key,item.Value,kinds[item.Key]);
                if(newKey){k.Close();Registry.CurrentUser.DeleteSubKey(Key,false);}
                throw;
            }
        }
    }
    internal void Apply(bool remove,bool desktop,bool menu,Action<int,string> progress) {
        progress(6,"Kurulum konumu kontrol ediliyor");
        var before=Inspect(remove);
        var plan=new Dictionary<string,byte[]>();
        string[] shortcuts={Desktop,Menu};bool[] desired={!remove&&desktop,!remove&&menu};
        for(int i=0;i<2;i++){
            var path=shortcuts[i];
            if(!desired[i] && !File.Exists(path))continue;
            if(Directory.Exists(path))throw new IOException("Kısayol adı bir klasöre ait.\n"+path);
            if(File.Exists(path) && !OwnLink(path)) {
                if(desired[i])throw new IOException("Bu adla başka bir kısayol var. Kısayolu kapatıp tekrar deneyin.\n"+path);
                continue;
            }
            if(File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Kısayol yolu değişmiş.\n"+path);
            before[path]=Bytes(path);
        }
        progress(19,remove?"Uygulama dosyaları denetleniyor":"Paket doğrulanıyor");
        if(remove)foreach(var path in before.Keys)plan[path]=null;
        else{
            plan[Exe]=Resource(App);plan[Manual]=Resource(Guide);plan[RemoveExe]=Bytes(Self);
            plan[Manifest]=Encoding.UTF8.GetBytes("LUMA USB / 2\n"+String.Join("\n",Names.Select(n=>Hash(plan[Path.Combine(Folder,n)]))));
        }
        bool existed=Directory.Exists(Folder);
        var done=new Stack<string>();
        try{
            Action<string,byte[]> put=(path,data)=>{
                var original=before[path];var current=Bytes(path);
                if((original==null)!=(current==null) || original!=null && Hash(current)!=Hash(original))throw new IOException("Dosya işlem sırasında değişti.\n"+path);
                Write(path,data);done.Push(path);
            };
            progress(34,remove?"Uygulama kaldırılıyor":"Luma USB yerleştiriliyor");
            foreach(string n in Names.Concat(new[]{Record})){
                string path=Path.Combine(Folder,n);put(path,plan[path]);
            }
            progress(65,remove?"Kısayollar kaldırılıyor":"Kısayollar düzenleniyor");
            for(int i=0;i<2;i++){
                var path=shortcuts[i];if(!before.ContainsKey(path))continue;
                if(!desired[i]){put(path,null);continue;}
                var stage=Path.Combine(Folder,Guid.NewGuid().ToString("N")+".lnk");
                try {
                    if(!Same(Link(stage,true),Exe)||!OwnLink(stage))throw new IOException("Kısayol doğrulanamadı.");
                    put(path,Bytes(stage));
                }finally{if(File.Exists(stage))File.Delete(stage);}
            }
            progress(88,remove?"Windows kaydı kaldırılıyor":"Windows kaydı oluşturuluyor");
            Register(remove);
        } catch(Exception problem){
            bool complete=true;
            while(done.Count>0){var path=done.Pop();try{Write(path,before[path]);}catch{complete=false;}}
            if(!existed)RemoveEmpty(Folder);
            if(!complete)throw new IOException(problem.Message+"\nBazı dosyalar geri alınamadı. Klasörü kontrol edin.\n"+Folder);
            throw;
        }
        if(remove)RemoveEmpty(Folder);
        progress(100,remove?"Luma USB kaldırıldı":"Kurulum tamamlandı");
    }
}
}
#endif
