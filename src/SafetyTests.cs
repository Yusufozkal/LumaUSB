#if TEST
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Luma {
static partial class Tests {
    static void ExtraSafety(){
        const long MiB=1048576,GiB=1024*MiB;
        var disk=new Disk {Key="Fixture",Layout="Old",Sector=512,Size=8*GiB,Health="Healthy",Name="Mock",Parts=new Part[0]};
        var scan=new Surface{Key=disk.Key,Layout=disk.Layout,Size=disk.Size,Sector=disk.Sector,Finished=true,Checked=disk.Size,Bad=1};
        long bad=3*GiB/512;scan.BadAddresses.Add(bad);
        var plan=Isolation.Plan(disk,scan);
        Check(plan.Start==3*GiB+17*MiB && plan.Start+plan.Length==8*GiB-32*MiB,"Choose largest span after bad LBA with margins");
        Check(scan.CountIn(new Part{Offset=plan.Start,Size=plan.Length})==0,"Bad sectors outside new volume");
        Check(plan.Explain(disk).Contains("MiB"),"Show isolation cost before confirmation");
        scan.Quick=true;Reject<IOException>(()=>Isolation.Plan(disk,scan),"Reject sampling for isolation");scan.Quick=false;
        scan.Finished=false;Reject<IOException>(()=>Isolation.Plan(disk,scan),"Reject aborted scan");scan.Finished=true;
        scan.Checked-=512;Reject<IOException>(()=>Isolation.Plan(disk,scan),"Reject partial scan");scan.Checked=disk.Size;
        scan.Sector=4096;Reject<IOException>(()=>Isolation.Plan(disk,scan),"Reject changed sector geometry");scan.Sector=512;
        scan.Key="Swap";Reject<IOException>(()=>Isolation.Plan(disk,scan),"Reject hot-swapped disk");scan.Key=disk.Key;
        scan.Layout="Changed";Reject<IOException>(()=>Isolation.Plan(disk,scan),"Reject changed partition layout");scan.Layout=disk.Layout;
        scan.Bad=0;Reject<IOException>(()=>Isolation.Plan(disk,scan),"No isolation without confirmed errors");scan.Bad=1;
        scan.BadAddresses[0]=0;Reject<IOException>(()=>Isolation.Plan(disk,scan),"No GPT over metadata error");
        scan.BadAddresses[0]=disk.Size/disk.Sector-1;Reject<IOException>(()=>Isolation.Plan(disk,scan),"No GPT over backup metadata error");
        scan.BadAddresses[0]=-1;Reject<IOException>(()=>Isolation.Plan(disk,scan),"Invalid negative sector");
        scan.BadAddresses[0]=disk.Size/disk.Sector;Reject<IOException>(()=>Isolation.Plan(disk,scan),"Past end of disk");
        scan.BadAddresses[0]=bad;scan.BadAddresses.Add(bad);scan.Bad=2;
        Reject<IOException>(()=>Isolation.Plan(disk,scan),"Reject duplicate error addresses");
        scan.BadAddresses[0]=7*GiB/512;
        var center=Isolation.Plan(disk,scan);
        Check(center.Start==3*GiB+17*MiB && center.Start+center.Length==7*GiB-16*MiB,"Middle region and unsorted errors");
        scan.BadAddresses.Clear();
        for(long pos=128*MiB;pos<disk.Size-32*MiB;pos+=256*MiB)scan.BadAddresses.Add(pos/512);
        scan.Bad=scan.BadAddresses.Count;
        Reject<IOException>(()=>Isolation.Plan(disk,scan),"No large continuous span");
        var rng=new Random(2896);
        int matches=0;
        for(int i=0;i<250;i++) {
            disk.Sector=scan.Sector=i%2==0?512:4096;
            scan.BadAddresses.Clear();
            for(int k=0;k<i%11+1;k++){
                long n=rng.Next(32,8160)*MiB/disk.Sector+rng.Next((int)MiB/disk.Sector);
                if(!scan.BadAddresses.Contains(n))scan.BadAddresses.Add(n);
            }
            scan.Bad=scan.BadAddresses.Count;
            var p=Isolation.Plan(disk,scan);
            bool good=p.Start>=32*MiB&&p.Start+p.Length<=disk.Size-32*MiB && p.Start%MiB==0 && p.Length%MiB==0;
            foreach(long n in scan.BadAddresses)good&=p.Start>n*disk.Sector+16*MiB || p.Start+p.Length<=n*disk.Sector-16*MiB;
            if(good)matches++;
        }
        Check(matches==250,"250 randomized layouts preserve margins on 512 and 4096-byte disks");
        var h=new Health{Device=disk,S=new Sensors()};
        string ata=@"{""smart_status"":{""passed"":true},""temperature"":{""current"":32},""power_on_time"":{""hours"":321},""ata_smart_attributes"":{""table"":[{""id"":5,""name"":""Reallocated_Sector_Ct"",""raw"":{""value"":3}},{""id"":197,""name"":""Current_Pending_Sector"",""raw"":{""value"":1}}]}}";
        Check(Smart.Parse(h,ata) && h.Reallocated==3 && h.Pending==1 && h.Failure==false && h.S.Temperature==32 && h.S.Hours==321 && h.Alert,"ATA SMART parsed, pending sectors trigger alert");
        h.Failure=true;
        Check(Smart.Parse(h,ata)&&h.Failure==true,"Positive Windows failure prediction is retained");
        h=new Health{Device=disk,S=new Sensors()};
        Check(Smart.Parse(h,@"{""nvme_smart_health_information_log"":{""percentage_used"":23,""media_errors"":2}}")&&h.MediaErrors==2&&h.S.Wear==23&&h.Alert,"NVMe wear and errors");
        h=new Health{Device=disk,S=new Sensors()};
        Check(!Smart.Parse(h,@"{""user_capacity"":{""bytes"":1024},""temperature"":{""current"":38}}") && h.Count==0,"Reject unrelated SMART drive");
        Check(!Smart.Parse(h,@"{""temperature"":{""current"":255}}") && h.Count==0 && !h.Alert,"Never invent missing or out of range SMART");
        Check(!h.Report().Contains("Veri yok") && h.Report().Contains("Windows durumu"),"Unavailable sensors omitted with explanation");
        byte[] descriptor=new byte[48];descriptor[12]=1;descriptor[26]=43;
        Check(Native.Temperature(descriptor,48)==43,"Windows temperature descriptor");
        Check(Native.Temperature(descriptor,27)==null && Native.Temperature(descriptor,50)==null,"Reject truncated or oversized temperature result");
        descriptor[12]=0;Check(Native.Temperature(descriptor,48)==null,"No temperature entries");
        descriptor[12]=1;descriptor[26]=255;Check(Native.Temperature(descriptor,48)==null,"Temperature placeholder ignored");
        Check(DriveLock.Target(new Disk{Id=9},new Part{Number=2})==@"\Device\Harddisk9\Partition2","VeraCrypt exact device and partition");
        Reject<IOException>(()=>DriveLock.Target(disk,new Part{Number=0}),"No whole-disk VeraCrypt target");
        Check(new[]{true,false}.All(inspect=>Storage.Script(inspect).Length*8/3+128<32767 && !Storage.Script(inspect).Contains("#LUMA_OPERATIONS")),"Windows encoded command fits process limit");
        Check(Storage.Resource("Protect.ps1").Length*8/3+128<32767,"BitLocker fixed command fits process limit");
    }
}
}
#endif
