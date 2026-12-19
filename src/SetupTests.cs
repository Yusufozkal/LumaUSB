#if SETUPTEST
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Collections.Generic;
namespace Luma {
// Exercise the same registration path without changing the real user hive.
static class TestRegistry {
    internal sealed class Hive {
        internal Values Current;
        const string uninstall=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\LumaUSB.User";
        void Scope(string key){if(key!=uninstall)throw new Exception("Wrong key "+key);}
        public Values OpenSubKey(string key){Scope(key);return Current;}
        public Values CreateSubKey(string key){Scope(key);return Current??(Current=new Values());}
        public void DeleteSubKey(string key,bool fail){Scope(key);Current=null;}
    }
    internal sealed class Values : IDisposable {
        internal Dictionary<string,object> table=new Dictionary<string,object>();
        internal string FailOnce;
        public int SubKeyCount{get{return 0;}}
        public int ValueCount{get{return table.Count;}}
        public string[] GetValueNames(){return table.Keys.ToArray();}
        public object GetValue(string key,object fallback=null,Microsoft.Win32.RegistryValueOptions options=Microsoft.Win32.RegistryValueOptions.None){
            object v;return table.TryGetValue(key,out v)?v:fallback;
        }
        public Microsoft.Win32.RegistryValueKind GetValueKind(string name){return table[name] is int ? Microsoft.Win32.RegistryValueKind.DWord:Microsoft.Win32.RegistryValueKind.String;}
        public void SetValue(string key,object value,Microsoft.Win32.RegistryValueKind kind=Microsoft.Win32.RegistryValueKind.Unknown){
            if(key==FailOnce){FailOnce=null;throw new IOException("Simulated registry access error");}
            table[key]=value;
        }
        public void DeleteValue(string key,bool fail){table.Remove(key);}
        public void Close(){}
        public void Dispose(){}
    }
    internal static readonly Hive CurrentUser=new Hive();
}
partial class Shell {
    void CaptureSetup(string dir,string name) {
        root.Measure(new Size(W,H));root.Arrange(new Rect(0,0,W,H));root.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(new Action(()=>{}),DispatcherPriority.ApplicationIdle);
        var bitmap=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);bitmap.Render(root);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using(var f=File.Create(Path.Combine(dir,"setup-"+name+".png")))png.Save(f);
    }
    static System.Collections.Generic.IEnumerable<Button> Controls(DependencyObject parent){
        if(parent is Button)yield return (Button)parent;
        for(int n=0;n<VisualTreeHelper.GetChildrenCount(parent);n++)foreach(var child in Controls(VisualTreeHelper.GetChild(parent,n)))yield return child;
    }
    void ClickControl(string name){
        root.Measure(new Size(W,H));root.Arrange(new Rect(0,0,W,H));root.UpdateLayout();
        var b=Controls(root).FirstOrDefault(x=>AutomationProperties.GetName(x)==name);
        if(b==null||!b.IsEnabled)throw new Exception("Installer button "+name);
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));
    }
    internal void PreviewSetup(string dir) {
        if(remove){CaptureSetup(dir,"remove");return;}
        ShowStep(0);CaptureSetup(dir,"intro");
        ClickControl("Orkide");ClickControl("Koyu");
        SetupTests.Check(palette==1 && dark && Appearance==13,"Dark orchid preview");
        CaptureSetup(dir,"dark");
        ClickControl("Görevler ve XP");ClickControl("Nane");ClickControl("Açık");ClickControl("Devam et");
        SetupTests.Check(!quests && palette==2 && !dark && stage==1 && !files.Installed,"No automatic install on step change");
        SetupTests.Check(startMode==0,"Guided mode by default");
        ClickControl("Detaylı");SetupTests.Check(startMode==1 && !busy && !files.Installed,"Select detailed mode without installing");
        ClickControl("Masaüstü kısayolu oluştur");ClickControl("Başlat menüsüne ekle");ClickControl("Geri");
        SetupTests.Check(stage==0 && desktop && !menu && !quests,"Appearance and shortcuts retained when navigating");
        ClickControl("Görevler ve XP");ClickControl("Devam et");ClickControl("Başlat menüsüne ekle");
        SetupTests.Check(menu && desktop && quests && !busy,"Confirmation page choices");
        SetupTests.Check(startMode==1,"Startup mode retained when navigating");
        ClickControl("Tam otomatik");CaptureSetup(dir,"install");
        ShowStep(2);status.Text="Luma USB yerleştiriliyor";bar.Width=140;value.Text="34%";CaptureSetup(dir,"busy");
        ShowStep(3);CaptureSetup(dir,"ready");
    }
}
static class SetupTests {
    static int count;
    internal static void Check(bool ok,string message){if(!ok)throw new Exception("FAIL "+message);count++;Console.WriteLine("PASS "+message);}
    static void Denied(Action job,string message){try{job();}catch(IOException){Check(true,message);return;}throw new Exception("Allowed "+message);}
    static void Progress(int n,string message){}
    [STAThread] public static int Main(string[] args){
        try{
            var dir=Path.Combine(Path.GetFullPath(args[0]),"setup-test-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var ui=Path.GetFullPath(args[1]);Directory.CreateDirectory(ui);
            var app=new Application();app.Resources=(ResourceDictionary)XamlReader.Parse(Storage.Resource("Styles.xaml"));
            var package=new SetupFiles(dir);
            new Shell(package,false,true).PreviewSetup(ui);
            new Shell(package,true,true).PreviewSetup(ui);
            Denied(()=>package.Apply(true,false,false,Progress),"No untracked uninstall");
            package.Apply(false,true,true,Progress);
            Check(package.Installed && File.Exists(package.Exe) && File.Exists(package.Manual),"Payload installed in isolated test folder");
            Check(File.ReadAllBytes(package.Exe).SequenceEqual(SetupFiles.Resource(SetupFiles.App)),"Exact executable");
            Check(File.ReadAllBytes(package.Manual).SequenceEqual(SetupFiles.Resource(SetupFiles.Guide)),"Exact guide");
            Check(File.ReadAllBytes(package.RemoveExe).SequenceEqual(File.ReadAllBytes(SetupFiles.Self)),"Uninstaller present");
            Check(package.OwnLink(package.Desktop)&&package.OwnLink(package.Menu),"Shortcut targets verified");
            var key=TestRegistry.CurrentUser.Current;
            Check((string)key.GetValue("DisplayName")=="Luma USB" && (string)key.GetValue("DisplayVersion")=="3.0.0","Per-user app registration");
            Check((string)key.GetValue("UninstallString")=="\""+package.RemoveExe+"\" /remove" && (string)key.GetValue("InstallLocation")==package.Folder,"Quoted registered uninstaller and location");
            key.SetValue("DisplayVersion","OLD");key.FailOnce="DisplayIcon";
            Denied(()=>package.Apply(false,false,false,Progress),"Registration failure stops update");
            Check((string)key.GetValue("DisplayVersion")=="OLD" && package.OwnLink(package.Menu) && package.OwnLink(package.Desktop),"Registry and shortcut rollback");
            key.SetValue("InstallLocation","UNRELATED");
            Denied(()=>package.Apply(true,false,false,Progress),"Skip foreign registration");
            Check(File.Exists(package.Exe) && File.Exists(package.Manual) && (string)key.GetValue("InstallLocation")=="UNRELATED","Foreign uninstall registration and payload preserved");
            key.SetValue("InstallLocation",package.Folder);
            package.Apply(false,false,true,Progress);
            Check(!File.Exists(package.Desktop)&&package.OwnLink(package.Menu),"Update shortcut selection");
            string personal=Path.Combine(package.Folder,"MyBackup.luma");
            File.WriteAllText(personal,"Keep");
            Denied(()=>package.Apply(true,true,true,(n,m)=>{if(n>=88)throw new IOException("Simulated failure");}),"Simulated interrupted removal");
            Check(package.Installed && File.Exists(package.Manual) && File.Exists(package.Exe) && package.OwnLink(package.Menu),"Rollback retained installed files and link");
            File.AppendAllText(package.Manual,"Modified");
            Denied(()=>package.Apply(false,false,false,Progress),"No overwrite on modified files");
            Denied(()=>package.Apply(true,false,false,Progress),"No removal of modified files");
            File.WriteAllBytes(package.Manual,SetupFiles.Resource(SetupFiles.Guide));
            package.Apply(true,false,false,Progress);
            Check(TestRegistry.CurrentUser.Current==null,"Installation removed from virtual user hive");
            Check(!package.Installed&&!File.Exists(package.Menu)&&!File.Exists(package.Exe)&&!File.Exists(package.RemoveExe),"Remove owned files");
            Check(File.ReadAllText(personal)=="Keep" && Directory.GetFiles(package.Folder).Length==1,"User file preserved");
            File.WriteAllText(package.Exe,"Not Luma");
            Denied(()=>package.Apply(false,false,false,Progress),"Name collision rejected");
            Check(File.ReadAllText(package.Exe)=="Not Luma","Name collision unchanged");
            var clean=new SetupFiles(Path.Combine(dir,"second"));
            Denied(()=>clean.Apply(false,false,false,(n,m)=>{if(n>=65)throw new IOException("Simulated failure");}),"Interrupted setup");
            Check(!Directory.Exists(clean.Folder),"Install rollback removes created files");
            clean.Apply(false,false,false,Progress);
            clean.Apply(true,false,false,Progress);
            Check(!Directory.Exists(clean.Folder),"Remove empty owned directory");
            Console.WriteLine(count+" installer tests passed, real registration disabled.");
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
}
#endif
