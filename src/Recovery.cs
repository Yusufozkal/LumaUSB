using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Luma {
public static class Recovery {
    public static string Image(Disk disk,string target,bool rescue,Job job) {
        Native.Other(disk,target);
        Util.Free(target,disk.Size);
        using(var src=Native.Physical(disk,false)) {
            return SaveImage(src,disk.Size,target,rescue,job);
        }
    }
    internal static string SaveImage(Stream source,long size,string target,bool rescue,Job job) {
        string hash=null;
        long bad=0;
        string map=target+".hata.txt";
        string partial=Path.ChangeExtension(target,"eksik.img");
        if(rescue && (File.Exists(partial) || target.Equals(partial,StringComparison.OrdinalIgnoreCase)))throw new IOException("Kısmi kopya için farklı bir ad gerekli. Lütfen yeni bir imaj adı seçin.");
        if(rescue && File.Exists(map)) throw new IOException("Hata günlüğü zaten var. Başka bir hedef adı seçin.");
        if(rescue)job.Folder=Path.GetDirectoryName(target);
        Util.NewFile(target,output=>{
            if(!rescue) hash=Util.Transfer(source,output,size,job,"Disk okunuyor",0,.75);
            else {
                var b=new byte[Util.Block]; long pos=0,consecutive=0;
                StreamWriter log=null;
                try {
                    using(var sha=SHA256.Create()){
                        while(pos<size){
                            job.Stop.ThrowIfCancellationRequested();
                            int n=(int)Math.Min(size-pos,b.Length);
                            try { Util.Exact(source,b,n); consecutive=0; }
                            catch(IOException) {
                                for(int off=0;off<n;off+=65536) {
                                    int part=Math.Min(n-off,65536);
                                    job.Stop.ThrowIfCancellationRequested();
                                    try {
                                        source.Position=pos+off;
                                        var chunk=new byte[part];
                                        Util.Exact(source,chunk,part);
                                        Buffer.BlockCopy(chunk,0,b,off,part);
                                        consecutive=0;
                                    } catch(IOException) {
                                        if(log==null) {
                                            log=new StreamWriter(new FileStream(map,FileMode.CreateNew,FileAccess.Write,FileShare.Read),Encoding.UTF8);
                                            log.WriteLine("Sıfırla doldurulan aralıklar (başlangıç baytı, uzunluk)");
                                        }
                                        log.WriteLine((pos+off)+", "+part);
                                        Array.Clear(b,off,part); bad+=part; consecutive+=part;
                                        if(consecutive>=8L*Util.Block) throw new IOException("Art arda 8 MiB okunamadı. Bağlantıyı kontrol edin. Daha fazla zorlamamak için işlem durdu.");
                                    }
                                }
                                source.Position=pos+n;
                            }
                            output.Write(b,0,n);sha.TransformBlock(b,0,n,null,0);pos+=n;
                            job.Report(.75*pos/size,"Kurtarma kopyası  ·  "+Util.Bytes(pos)+"  ·  Eksik "+Util.Bytes(bad));
                        }
                        sha.TransformFinalBlock(b,0,0);hash=Util.Hex(sha.Hash);
                    }
                } finally { if(log!=null) log.Dispose(); }
            }
            output.Flush(true); output.Position=0;
            if(output.Length!=size || Util.Transfer(output,null,size,job,"Kopya doğrulanıyor",.75,.25)!=hash) throw new IOException("Kopyanın verisi eşleşmedi.");
        },rescue?partial:null);
        job.Digest=hash; job.Folder=Path.GetDirectoryName(target);
        if(bad>0)job.Notice="Eksik kurtarma imajı";
        return (bad>0?"Dikkat, kopya eksik. "+Util.Bytes(bad)+" okunamadı ve sıfırla dolduruldu. Konumlar .hata.txt dosyasına yazıldı.":"İmaj kaydedildi ve SHA-256 ile doğrulandı.")+"\n\n"+target+"\n\n"+hash;
    }
    public static string ScanDisk(Disk disk,string parent,Job job) {
        Native.Other(disk,parent);
        using(var input=Native.Physical(disk,false)) return Scan(input,disk.Size,parent,job);
    }
    public static string ScanFile(string image,string parent,Job job) {
        Util.Local(image); Util.Local(parent);
        using(var input=File.OpenRead(image)) return Scan(input,input.Length,parent,job);
    }

    // Keep a small lookahead between aligned reads so signatures may cross block boundaries.
    static readonly byte[] png={137,80,78,71,13,10,26,10}, endPng={0,0,0,0,73,69,78,68,174,66,96,130};
    static readonly byte[] pdf=Encoding.ASCII.GetBytes("%PDF-"), endPdf=Encoding.ASCII.GetBytes("%%EOF");
    static readonly byte[] zip={80,75,3,4},endZip={80,75,5,6};
    static bool At(byte[] data,int i,byte[] key,int end) {
        if(i+key.Length>end) return false;
        for(int j=0;j<key.Length;j++) if(data[i+j]!=key[j]) return false;
        return true;
    }
    static string Header(byte[] b,int i,int end) {
        switch(b[i]) {
            case 255: if(i+4<=end && b[i+1]==216 && b[i+2]==255 && b[i+3]>=192 && b[i+3]<255) return "jpg"; break;
            case 137: if(At(b,i,png,end)) return "png"; break;
            case 37: if(At(b,i,pdf,end)) return "pdf"; break;
            case 80: if(At(b,i,zip,end)) return "zip"; break;
        }
        return null;
    }
    static string Scan(Stream input,long length,string parent,Job job) {
        if(length==0) throw new IOException("Kaynak boş.");
        string dir=job.Folder=Util.NewFolder(parent,"Luma Kurtarılanlar");
        int count=0,partial=0,carry=0;
        long total=0, pos=0, start=0, skip=0, finish=0;
        var b=new byte[Util.Block+64];
        string ext=null, tmp=null;
        FileStream file=null;
        try {
            while(pos<length) {
                job.Stop.ThrowIfCancellationRequested();
                int n=(int)Math.Min(Util.Block,length-pos);
                int read=0;
                while(read<n) {
                    int amount=input.Read(b,carry+read,n-read);
                    if(amount==0) throw new EndOfStreamException("Kaynak bağlantısı kesildi.");
                    read+=amount;
                }
                long origin=pos-carry; pos+=n;
                int end=n+carry,limit=pos==length?end:end-64;
                int from=0;
                for(int i=0;i<limit;i++) {
                    long at=origin+i;
                    if(ext==null) {
                        if(b[i]!=255 && b[i]!=137 && b[i]!=37 && b[i]!=80) continue;
                        ext=Header(b,i,end);
                        if(ext==null) continue;
                        start=at; from=i; finish=0; skip=at+2;
                        tmp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".part");
                        file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                        continue;
                    }
                    if(finish==0 && at>=skip) {
                        if(ext=="jpg" && b[i]==255 && i+1<end) {
                            int marker=b[i+1];
                            if(marker==217) finish=at+2;
                            else if((marker>=224 && marker<=239 || marker==254) && i+3<end)
                                skip=at+2+b[i+2]*256+b[i+3]; // ignore EXIF thumbnails
                        } else if(ext=="png" && b[i]==0 && At(b,i,endPng,end)) finish=at+12;
                        else if(ext=="pdf" && b[i]==37 && At(b,i,endPdf,end)) finish=at+5;
                        else if(ext=="zip" && b[i]==80 && At(b,i,endZip,end) && i+22<=end) finish=at+22+b[i+20]+256*b[i+21];
                    }
                    if(finish>0 && at+1==finish) {
                        file.Write(b,from,i-from+1); file.Dispose();file=null;
                        string name="Dosya_"+(count+1).ToString("D5")+"_"+start.ToString("X")+"."+ext;
                        File.Move(tmp,Path.Combine(dir,name));tmp=null;
                        count++; total+=finish-start; ext=null;
                        if(count>=50000) throw new IOException("50.000 dosya sınırına ulaşıldı. Bulunanlar klasöre kaydedildi.");
                    } else if(at-start>512L*Util.Block || (finish==0 && at>=skip && ext!="zip" && (b[i]==255||b[i]==137||b[i]==37) && Header(b,i,end)==ext)) {
                        file.Dispose();file=null; File.Delete(tmp);tmp=null;ext=null;partial++;i--;
                    }
                }
                if(file!=null && limit>from) file.Write(b,from,limit-from);
                carry=end-limit;
                if(carry>0) Buffer.BlockCopy(b,limit,b,0,carry);
                job.Report((double)pos/length,"Taranan "+Util.Bytes(pos)+"  ·  "+count+" dosya bulundu");
            }
            if(file!=null) partial++;
        } finally {
            if(file!=null) file.Dispose();
            if(tmp!=null && File.Exists(tmp)) File.Delete(tmp);
        }
        return count+" dosya adayı çıkarıldı  ·  "+Util.Bytes(total)+"\n"+partial+" eksik aday atlandı. Dosyalar bozuk veya hâlâ mevcut olabilir.\n\n"+dir;
    }
}
}
