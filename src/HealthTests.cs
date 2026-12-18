#if TEST
using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;

namespace Luma {
static partial class Tests {
    // Deliberately has no write operation. A device error can be injected at a known byte.
    internal sealed class DiagnosticStream:Stream {
        public int Code=23;
        public long FailedOffset=-1;
        public long FailedLength=1;
        public bool Once,SlowRead;
        public long ReadBytes;
        public int Calls;
        public long Limit=16*Util.Block;
        public override long Length{get{return Limit;}}
        public override long Position{get;set;}
        public override bool CanWrite{get{return false;}}
        public override bool CanRead{get{return true;}}
        public override bool CanSeek{get{return true;}}
        public override int Read(byte[] buffer,int offset,int count){
            Calls++;
            if(Position<0 || Position+count>Length)throw new Exception("Invalid boundary");
            if(SlowRead && Calls==2)Thread.Sleep(280);
            if(Position<FailedOffset+FailedLength && Position+count>FailedOffset) {
                if(Once) FailedOffset=-1;
                throw new IOException("Synthetic read failure",new Win32Exception(Code));
            }
            Position+=count; ReadBytes+=count;return count;
        }
        public override void Write(byte[] b,int i,int n){throw new Exception("WRITE FORBIDDEN");}
        public override void SetLength(long size){throw new NotSupportedException();}
        public override void Flush(){}
        public override long Seek(long pos,SeekOrigin origin){throw new NotSupportedException();}
    }
    static void Diagnostics(string dir) {
        var device=new Disk{Id=7,Size=16*Util.Block,Name="Test",Style="GPT",Sector=512,Health="Healthy",
            Parts=new[]{new Part{Letter="R",Offset=1024*1024,Size=13*Util.Block},new Part{Letter="S",Offset=14*Util.Block,Size=Util.Block}}};
        var job=new Job();
        var part=new Part{Letter="R",Fs="exFAT",Guid=@"\\?\Volume{7c71672c-182d-421b-821c-912adae881c2}\"};
        Check(Repair.Arguments(part,true)==part.Guid.TrimEnd('\\')+" /r","Repair uses exact GUID, recovery, no force dismount");
        Check(Repair.Arguments(part,false)==part.Guid.TrimEnd('\\')+" /f","Logical repair uses exact GUID and /f");
        part.Fs="RAW";
        Reject<IOException>(()=>Repair.Arguments(part,true),"Repair rejects RAW volume");
        part.Fs="NTFS";part.Guid=@"R:\";
        Reject<IOException>(()=>Repair.Arguments(part,false),"Repair refuses drive-letter-only identity");
        part.Guid=@"\\?\Volume{7c71672c-182d-421b-821c-912adae881c2} /x";
        Reject<IOException>(()=>Repair.Arguments(part,true),"Unexpected repair options rejected");
        Check(Repair.Outcome(1).Contains("düzelttiğini") && Repair.Outcome(3).Contains("doğrulanamadı"),"Interpret CHKDSK exit codes");
        int updates=0;
        job.OnSurface=x=>updates++;
        var regular=new DiagnosticStream{Limit=128*Util.Block+512};
        var scan=new Surface();scan.Read(regular,regular.Length,512,false,job);
        Check(scan.Finished && !scan.Warning && scan.Good==regular.Length && regular.ReadBytes==regular.Length && scan.Map.All(x=>x==1) && updates>=2,"Complete read-only surface coverage");
        var sample=new DiagnosticStream{Limit=1024L*1024*1024*512};
        scan=new Surface();scan.Read(sample,sample.Length,4096,true,job);
        Check(sample.Calls==256 && scan.Finished && scan.Good==256L*Util.Block && sample.Position==sample.Length,"Quick scan 512 GiB first and last regions");
        var failure=new DiagnosticStream{FailedOffset=512L*15001};
        scan=new Surface();scan.Read(failure,failure.Length,512,false,job);
        Check(scan.Finished && scan.Bad==1 && scan.Good==failure.Length-512 && scan.Map.Count(x=>x==4)==1,"Identify single faulty 512-byte sector");
        Check(scan.Report(device).Contains("OKUNAMADI    LBA 15001–15001") && scan.FirstBad==15001,"Exact logical sector address in report and summary");
        Check(scan.CountIn(device.Parts[0])==1 && scan.CountIn(device.Parts[1])==0 && scan.Locations(device).Contains("R:"),"Assign failing LBA only to its partition");
        var tail=new DiagnosticStream{FailedOffset=16L*Util.Block-4096,Code=1117};
        scan=new Surface();scan.Read(tail,tail.Length,4096,false,job);
        Check(scan.Finished && scan.Bad==1 && scan.Map[255]==4 && scan.Good==tail.Length-4096,"4 KiB disk final bad sector");
        var adjacent=new DiagnosticStream{FailedOffset=0,FailedLength=512*3,Code=27};
        scan=new Surface();scan.Read(adjacent,adjacent.Length,512,false,job);
        Check(scan.Finished && scan.Bad==3 && scan.Map[0]==4,"Adjacent bad sectors counted separately");
        Check(scan.Locations(device).Contains("Bölüm dışında"),"Unpartitioned area not assigned to a drive letter");
        var transport=new DiagnosticStream{FailedOffset=4096,Code=1167};
        scan=new Surface();scan.Read(transport,transport.Length,512,false,job);
        Check(!scan.Finished && scan.Warning && scan.Bad==0 && scan.Reason.Length>0,"Disconnected device not classified as bad sectors");
        var flaky=new DiagnosticStream{FailedOffset=2048,Once=true};
        scan=new Surface();scan.Read(flaky,flaky.Length,512,false,job);
        Check(scan.Finished && scan.Warning && scan.Retry>0 && scan.Bad==0 && scan.Map[0]==3,"Transient error retried without false bad sectors");
        var damage=new DiagnosticStream{FailedOffset=0,FailedLength=1000000};
        scan=new Surface();scan.Read(damage,damage.Length,512,false,job);
        Check(!scan.Finished && scan.Bad==8 && scan.Checked==4096 && scan.Reason.Length>0,"Stop at 8 consecutive unreadable sectors");
        var delay=new DiagnosticStream{SlowRead=true};
        scan=new Surface();scan.Read(delay,delay.Length,512,false,job);
        Check(scan.Finished && scan.Bad==0 && scan.Slow==1 && scan.Map[1]==2 && scan.MaxDelay>=250,"Slow blocks shown separately");
        scan=new Surface();scan.Read(delay,delay.Length,512,false,new Job{Stop=new CancellationToken(true)});
        Check(!scan.Finished && scan.Checked==0 && scan.Reason.Contains("durdurdu"),"Partial cancelled surface report");
        var metrics=new Health{Device=device,S=new Sensors()};
        Check(!metrics.Alert && metrics.Smart==Health.Unknown && metrics.Values.Skip(1).All(x=>x==Health.Unknown),"Missing SMART data remains unknown");
        metrics.S.Temperature=60;metrics.S.Maximum=55;
        Check(metrics.Alert,"Manufacturer temperature limit");
        metrics.S.Temperature=35;metrics.S.Wear=100;
        Check(metrics.Alert,"Reported wear limit");
        metrics.S.Wear=null;metrics.S.ReadErrors=2;
        Check(metrics.Alert,"Reported uncorrected errors");
        metrics.S.ReadErrors=0;metrics.Failure=true;
        Check(metrics.Alert && metrics.Report().Contains("Arıza uyarısı"),"SMART prediction alert");
        metrics.Failure=false;metrics.S.Wear=255;metrics.S.Temperature=0;
        Check(!metrics.Alert && metrics.Values[2]==Health.Unknown && metrics.Values[3]==Health.Unknown,"Unknown sensor placeholders");
        using(var sim=Native.Temporary(Path.Combine(dir,"temp-surface.tmp"),8*Util.Block)) {
            sim.Write(new byte[8*Util.Block],0,8*Util.Block);sim.Position=0;
            scan=new Surface();scan.Read(sim,sim.Length,512,false,job);
            Check(scan.Finished && scan.Bad==0 && scan.Good==sim.Length,"Unbuffered file full surface scan");
        }
    }
}
}
#endif
