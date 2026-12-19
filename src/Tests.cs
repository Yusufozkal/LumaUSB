#if TEST
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Threading;

namespace Luma {
partial class Shell {
    internal void Capture(string dir,string state,int w=1120,int h=766) {
        root.Width=w;root.Height=h;
        Tests.Render(root,w,h,System.IO.Path.Combine(dir,state+".png"));
        Console.WriteLine(state+"  "+(int)scroll.ExtentHeight+" / "+(int)scroll.ViewportHeight);
    }
    internal void Design(string dir) {
        admin=false;
        Draw();Capture(dir,"home");
        var p=new Part{Letter="R",Label="ÖRNEK",Number=1,Size=32000000000,Capacity=31999000000,Free=12134810720,Fs="exFAT"};
        var d=new Disk{Bus="USB",Id=42,Size=32000000000,Key="TEST",Name="Örnek USB Bellek",Layout="TEST",Serial="ÖRNEK-0000",Sector=512,Style="GPT",Health="Healthy",Parts=new[]{p}};
        disks=new[]{d,new Disk{Bus="USB",Id=43,Size=64000000000,Name="Deneme Aygıtı",Serial="",Parts=new Part[0],Style="RAW"}};
        Draw(); Capture(dir,"select");PickDisk();Capture(dir,"choose");Dismiss();Select(d,p);Capture(dir,"drive");
        foreach(var pg in pages) {
            Nav(pg);
            Capture(dir,pg+"-small",860,570);
            if(pg!="home")Capture(dir,pg);
        }
        healthMode=1;Nav("health");Capture(dir,"surface");
        surface=new Surface();
        var testDevice=new Tests.DiagnosticStream{FailedOffset=4251*512,SlowRead=true};
        surface.Read(testDevice,testDevice.Length,512,false,new Job());
        surfaceMode=1;Nav("health");Capture(dir,"surface-result");
        reading=new Health{Device=d,Media="SSD",State="Çevrimiçi",S=new Sensors{Temperature=34,Maximum=67,Hours=58,ReadErrors=0,WriteErrors=0,Wear=4},Failure=false};
        healthMode=0;Nav("health");Capture(dir,"sensors");
        reading=new Health{Device=d,Media="USB",State="Çevrimiçi",S=new Sensors(),Issue="Access denied."};
        Nav("health");Capture(dir,"sensor-missing");
        MissionSheet();Capture(dir,"missions");Dismiss();
        profile=new WindowsProfile{Local=true,Computer="LUMA-TEST",Index=2,Turkish=true};
        editing=true;Nav("boot");Capture(dir,"studio");editing=false;
        healthMode=3;repairMode=2;
        var sample=surface;
        surface=new Surface{Size=d.Size,Checked=d.Size,Good=d.Size-1024,Key=d.Key,Layout=d.Layout,Sector=d.Sector,Finished=true,Bad=2};
        surface.BadAddresses.Add(4600000);surface.BadAddresses.Add(59800000);
        Nav("health");Capture(dir,"exclude");Capture(dir,"exclude-small",860,570);
        healthMode=0;Nav("health");Capture(dir,"sensor-with-map");
        surface=sample;
        vaultMode=3;for(int i=0;i<3;i++){cryptMethod=i;Nav("vault");Capture(dir,"lock"+i);}
        Addon(true);Capture(dir,"vera");Dismiss();ApplyStyle(1);Nav("home");Capture(dir,"purple");ApplyStyle(0);
        vaultMode=0;cryptMethod=SupportsBitLocker()?0:1;
        dark=true;
        healthMode=1;Nav("health");Capture(dir,"surface-night");
        healthMode=2;Nav("health");Capture(dir,"chkdsk");
        healthMode=3;repairMode=1;Nav("health");Capture(dir,"repair-dark");
        dark=false;Nav("health");Capture(dir,"repair");ConfirmRepair(true);Capture(dir,"repair-confirm");Dismiss();
        Nav("health");Capture(dir,"repair-small",860,570);
        dark=true;
        healthMode=0;
        Nav("home");Capture(dir,"night");
        reset=true;full=true;Nav("format");Capture(dir,"full");Confirm("Biçimlendirmeyi onayla","Tam biçimlendirme  ·  exFAT  ·  ÖRNEK",true,j=>""); Capture(dir,"popup");Dismiss();
        for(int i=0;i<3;i++){tool=i;Nav("tools");Capture(dir,"tool"+i,940,690);}
        for(int i=1;i<4;i++){vaultMode=i;Nav("vault");Capture(dir,"vault"+i,940,690);}
        bootMode=1;Nav("boot");Capture(dir,"raw",940,690);
        scanMode=1;Nav("recovery");Capture(dir,"recover",940,690);
        scanMode=2;Nav("recovery");Capture(dir,"rescue",940,690);
        dark=false;motion=true;Nav("home");Nav("settings");motion=false;
        DesignGuide(dir);
    }
}
static partial class Tests {
    internal static byte[] Render(FrameworkElement root,int w,int h,string path=null) {
        root.Width=w;root.Height=h;
        root.Measure(new Size(w,h));root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(new Action(()=>{}),DispatcherPriority.ApplicationIdle);
        RenderTargetBitmap bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        bmp.Render(root);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using(var m=new MemoryStream()) {
            png.Save(m);byte[] b=m.ToArray();
            if(path!=null) File.WriteAllBytes(path,b);
            return b;
        }
    }
    static void IconFile(string path) {
        int[] sizes={16,24,32,48,64,128,256};
        var bytes=sizes.Select(n=>Render((FrameworkElement)XamlReader.Parse(Storage.Resource("Logo.xaml")),n,n)).ToArray();
        using(var bw=new BinaryWriter(File.Create(path))) {
            bw.Write((short)0);bw.Write((short)1);bw.Write((short)sizes.Length);
            int offset=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++) {
                bw.Write((byte)sizes[i]);bw.Write((byte)sizes[i]);bw.Write((short)0);bw.Write((short)1);bw.Write((short)32);
                bw.Write(bytes[i].Length);bw.Write(offset);offset+=bytes[i].Length;
            }
            foreach(var b in bytes)bw.Write(b);
        }
    }
    [STAThread] public static int Main(string[] args) {
        try {
            if(args[0]=="inventory") {
                var all=Storage.Call("inventory");
                Console.WriteLine("Detected="+all.Disks.Length+" skipped="+all.Skipped);
                foreach(var d in all.Disks) {
                    Storage.Guard(d);
                    if(!d.Usb && (!d.Monitor || d.Writable)) throw new Exception("Unexpected permissions");
                    Console.WriteLine("MATCH "+d.TypeTitle+" monitoring="+d.Monitor+" system="+d.SystemDisk+" partial="+d.Partial);
                    if(d.Usb)Console.WriteLine("Volume metadata: "+d.Parts.Count(p=>p.Ready && p.Capacity>0 && !String.IsNullOrWhiteSpace(p.Fs))+" of "+d.Parts.Count(p=>p.Ready)+" assigned partitions");
                    if(d.Monitor){
                        var r=Storage.Call("health",d);
                        Console.WriteLine("Read-only counters available="+(r.Sensor!=null)+" match="+(r.Disk.Key==d.Key && r.Disk.Layout==d.Layout && r.Disk.Monitor));
                    }
                }
                return 0;
            }
            if(args[0]=="list" || args[0]=="sensors") {
                var reply=Storage.Call("list");
                Console.WriteLine("USB count="+reply.Disks.Length+" skipped="+reply.Skipped);
                foreach(var d in reply.Disks) {
                    Storage.Guard(d);
                    foreach(var p in d.Parts.Where(x=>x.Ready))Native.Match(d,p);
                    Console.WriteLine("READ ONLY "+d.Style+" partitions="+d.Parts.Length+" letters="+d.Parts.Count(x=>x.Ready)+" matched");
                    if(args[0]=="sensors") {
                        var result=Health.Read(d,new Job());
                        Console.WriteLine("Sensor call succeeded, SMART available="+result.Failure.HasValue+" measured="+result.Count+" Windows access issue="+(result.Issue!="")+" source="+result.Source+" guidance="+result.Diagnostic);
                    }
                }
                return 0;
            }
            string dir=Path.GetFullPath(args[1]);
            if(args[0]=="iso"||args[0]=="mountcheck"){IsoTests(dir,args[0]=="mountcheck");return 0;}
            if(args[0]=="core") {CoreChecks(dir);return 0;}
            var app=new Application();app.Resources=(ResourceDictionary)XamlReader.Parse(Storage.Resource("Styles.xaml"));
            if(args[0]=="icon"){IconFile(dir);return 0;}
            Directory.CreateDirectory(dir);
            var win=new Shell("home",true);
            if(args[0]=="interact"){
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                win.Interact(dir);
            } else win.Design(dir);
            return 0;
        } catch(Exception ex){Console.Error.WriteLine(ex.ToString());return 1;}
    }
    static partial void CoreChecks(string dir);
}
}
#endif
