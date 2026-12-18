using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Xml;
using System.Xml.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Luma {
static class WindowsEditions {
    [DllImport("wimgapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
    internal static extern IntPtr WIMCreateFile(string file,uint access,uint mode,uint flags,uint compression,IntPtr result);
    [DllImport("wimgapi.dll",ExactSpelling=true)]
    internal static extern bool WIMCloseHandle(IntPtr h);
    [DllImport("wimgapi.dll",ExactSpelling=true,SetLastError=true)]
    static extern uint WIMGetImageCount(IntPtr h);
    [DllImport("wimgapi.dll",ExactSpelling=true,SetLastError=true)]
    static extern bool WIMGetImageInformation(IntPtr h,out IntPtr data,out uint bytes);
    [DllImport("kernel32.dll")]static extern IntPtr LocalFree(IntPtr p);

    internal static SortedDictionary<int,string> Parse(string xml,int count) {
        if(count<1 || count>99)throw new IOException("ISO’da desteklenen sayıda sürüm yok.");
        var editions=new SortedDictionary<int,string>();
        for(int i=1;i<=count;i++)editions.Add(i,"Windows  ·  İmaj "+i);
        var options=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=4194304};
        using(var str=new StringReader(xml.Trim('\uFEFF','\0','\n','\r',' ')))
        using(var reader=XmlReader.Create(str,options)){
            var data=XDocument.Load(reader);
            foreach(var item in data.Descendants("IMAGE")){
                int number;
                if(!Int32.TryParse((string)item.Attribute("INDEX"),out number)||!editions.ContainsKey(number))continue;
                string title=(string)item.Element("DISPLAYNAME")??(string)item.Element("NAME")??"";
                title=new string(title.Where(c=>!Char.IsControl(c) && !(c>=0x202A&&c<=0x202E)).Take(96).ToArray()).Trim();
                if(title!="")editions[number]=title;
            }
        }
        return editions;
    }
    internal static SortedDictionary<int,string> Read(string root) {
        string src=new[]{"install.wim","install.esd","install.swm"}.Select(n=>Path.Combine(root,"sources",n)).FirstOrDefault(File.Exists);
        if(src==null)throw new IOException("Windows kurulumu için install.wim, install.esd veya install.swm gerekli.");
        Util.Regular(src);
        IntPtr handle=WIMCreateFile(src,0x80000000,3,0,0,IntPtr.Zero);
        if(handle==IntPtr.Zero || handle==new IntPtr(-1))throw new IOException("Windows sürüm bilgileri açılamadı. Kod "+Marshal.GetLastWin32Error()+". İmaj dizinini boş bırakarak Windows Kurulumu’nda seçim yapabilirsiniz.");
        IntPtr data=IntPtr.Zero;
        try {
            int count=(int)WIMGetImageCount(handle);uint bytes;
            if(count<=0 || count>99)throw new IOException("Windows imaj sayısı doğrulanamadı.");
            if(WIMGetImageInformation(handle,out data,out bytes) && data!=IntPtr.Zero && bytes>=2 && bytes<=8388608 && bytes%2==0) {
                try{return Parse(Marshal.PtrToStringUni(data,(int)bytes/2),count);}catch(XmlException){}
            }
            return Parse("<WIM/>",count);
        }finally{if(data!=IntPtr.Zero)LocalFree(data);WIMCloseHandle(handle);}
    }
    internal static string Inspect(string path,Job job){
        Util.Local(path);
        job.Report(-1,"Windows sürümleri okunuyor",true);
        var mount=Storage.Call("mount",path:path);
        try {
            string root=mount.Value+@":\";
            if(new DriveInfo(root).DriveType!=DriveType.CDRom)throw new IOException("ISO birimi doğrulanamadı.");
            job.Editions=Read(root);
            return job.Editions.Count+" sürüm bulundu.";
        } finally {
            if(mount.Own)try{Storage.Call("unmount",path:path);}catch{job.Notice="ISO’yu Dosya Gezgini’nden çıkarın.";}
        }
    }
}
partial class Shell {
    void EditionSheet(SortedDictionary<int,string> editions,string message) {
        var list=Stack(T("Lisansınıza uygun sürümü seçin. Bilgisayarınızdaki Windows değişmez.",14,"muted",false,true));
        if(!String.IsNullOrEmpty(message))list.Children.Add(Margin(Note(message,"orange","warn"),0,12));
        Action<int> select=n=>{profile.Index=n;Dismiss();Draw(false);};
        foreach(var value in editions){
            int number=value.Key;
            bool chosen=number==profile.Index;
            var label=T(number+"    "+value.Value,14,chosen?"blue":"ink",true,true);
            var item=Clickable(SplitGrid(Margin(label,0,0,8),Icon(chosen?"check":"right",chosen?"blue":"muted",16)),()=>select(number),value.Value,chosen?"tint":"soft",12,14);
            item.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            list.Children.Add(Margin(item,0,9));
        }
        list.Children.Add(Margin(Btn("Windows Kurulumu’nda seç",()=>select(0),"refresh","soft"),0,15));
        ShowSheet("ISO’daki sürümler",list,"boot","blue",535);
    }
}
}
