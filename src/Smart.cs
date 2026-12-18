using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
namespace Luma {
static class Smart {
    // Resolve only the privileged installation directory, never the currently selected USB or PATH.
    internal static string PathName {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"smartmontools\bin\smartctl.exe");}}
    internal static bool Installed {get{return File.Exists(PathName);}}
    static object Field(object node,string key) {
        var map=node as Dictionary<string,object>;object value;
        return map!=null && map.TryGetValue(key,out value)?value:null;
    }
    static long? Number(object x,string key) {
        long n;return Int64.TryParse(Convert.ToString(Field(x,key)),out n) && n>=0?(long?)n:null;
    }
    public static bool Parse(Health h,string raw) {
        var root=new JavaScriptSerializer().DeserializeObject(raw);
        var size=Number(Field(root,"user_capacity"),"bytes");
        if(size!=null && size!=h.Device.Size)return false;
        object good=Field(Field(root,"smart_status"),"passed");
        bool useful=false;
        if(good is bool) {h.Failure=h.Failure==true || !((bool)good);useful=true;}
        var temp=Number(Field(root,"temperature"),"current");
        if(temp>0 && temp<151){h.S.Temperature=(int)temp.Value;useful=true;}
        var hours=Number(Field(root,"power_on_time"),"hours");
        if(hours.HasValue){h.S.Hours=hours;useful=true;}
        var nvme=Field(root,"nvme_smart_health_information_log");
        var wear=Number(nvme,"percentage_used");
        if(wear.HasValue && wear<=100){h.S.Wear=(int)wear;useful=true;}
        h.MediaErrors=Number(nvme,"media_errors");
        var table=Field(Field(root,"ata_smart_attributes"),"table") as object[];
        if(table!=null)foreach(var item in table){
            long? n=Number(Field(item,"raw"),"value");
            string name=Convert.ToString(Field(item,"name"));
            if(Number(item,"id")==5 && name.StartsWith("Reallocated_Sector"))h.Reallocated=n;
            if(Number(item,"id")==197 && name.StartsWith("Current_Pending_Sector"))h.Pending=n;
        }
        return useful||h.MediaErrors!=null||h.Pending!=null||h.Reallocated!=null;
    }
    internal static void Supplement(Health h) {
        if(!Storage.Admin || !Installed) return;
        try {
            Util.Local(PathName);
            var psi=new ProcessStartInfo(PathName,"-a -j /dev/pd"+h.Device.Id){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=System.Environment.SystemDirectory};
            using(var p=Process.Start(psi)){
                var o=p.StandardOutput.ReadToEndAsync();var e=p.StandardError.ReadToEndAsync();
                if(!p.WaitForExit(30000)){try{p.Kill();}catch{}return;}
                e.Wait();
                if(Parse(h,o.Result))h.Source+="  ·  smartctl";
            }
        }catch(Exception){h.ExtraFailed=true;}
    }
}
}
