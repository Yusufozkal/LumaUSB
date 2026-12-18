using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Luma {
public static class Vault {
    // .NET Framework's ZIP writer queries Position even for a forward-only output.
    sealed class ForwardStream : Stream {
        readonly Stream dest;
        long offset;
        public ForwardStream(Stream output) {dest=output;}
        public override bool CanRead {get{return false;}}
        public override bool CanSeek {get{return false;}}
        public override bool CanWrite {get{return true;}}
        public override long Length {get{return offset;}}
        public override long Position {get{return offset;}set{throw new NotSupportedException();}}
        public override void Flush(){dest.Flush();}
        public override void Write(byte[] b,int start,int length){dest.Write(b,start,length);offset+=length;}
        public override int Read(byte[] b,int start,int length){throw new NotSupportedException();}
        public override long Seek(long position,SeekOrigin origin){throw new NotSupportedException();}
        public override void SetLength(long length){throw new NotSupportedException();}
    }
    static readonly byte[] Magic=Encoding.ASCII.GetBytes("LUMA0001");
    [DllImport("bcrypt.dll",CharSet=CharSet.Unicode)]
    static extern int BCryptOpenAlgorithmProvider(out IntPtr alg,string name,string source,uint flags);
    [DllImport("bcrypt.dll")]
    static extern int BCryptCloseAlgorithmProvider(IntPtr alg,uint flags);
    [DllImport("bcrypt.dll")]
    static extern int BCryptDeriveKeyPBKDF2(IntPtr alg,byte[] pass,int passSize,byte[] salt,int saltSize,ulong rounds,byte[] derived,int length,uint flags);
    internal static byte[] Keys(string password,byte[] salt) {
        IntPtr alg;
        if(BCryptOpenAlgorithmProvider(out alg,"SHA256",null,8)!=0) throw new CryptographicException("Windows CNG kullanılamıyor.");
        var p=Encoding.UTF8.GetBytes(password);
        try {
            var result=new byte[64];
            if(BCryptDeriveKeyPBKDF2(alg,p,p.Length,salt,salt.Length,600000,result,64,0)!=0) throw new CryptographicException("Anahtar üretilemedi.");
            return result;
        } finally { Array.Clear(p,0,p.Length); BCryptCloseAlgorithmProvider(alg,0); }
    }
    static void UsingKeys(string pass,byte[] salt,byte[] iv,Action<Aes,HMACSHA256> work) {
        byte[] material=Keys(pass,salt), key=material.Take(32).ToArray(), auth=material.Skip(32).ToArray();
        try {
            using(var aes=Aes.Create())
            using(var mac=new HMACSHA256(auth)) {
                aes.Key=key; aes.IV=iv; aes.Mode=CipherMode.CBC; aes.Padding=PaddingMode.PKCS7;
                work(aes,mac);
            }
        } finally { Array.Clear(material,0,64); Array.Clear(key,0,32); Array.Clear(auth,0,32); }
    }
    static byte[] Tag(HMACSHA256 mac,Stream f,long count,Job job,double start,double span) {
        f.Position=0;
        var buffer=new byte[Util.Block];
        long n=0;
        while(n<count) {
            int r=(int)Math.Min(count-n,buffer.Length);
            Util.Exact(f,buffer,r); mac.TransformBlock(buffer,0,r,null,0);
            n+=r; job.Report(start+span*n/count,"Bütünlük denetleniyor");
        }
        mac.TransformFinalBlock(buffer,0,0);
        return mac.Hash;
    }
    public static string Seal(string input,string output,string pass,Job job) {
        if(pass==null || pass.Trim().Length<12) throw new IOException("En az 12 karakterlik uzun ve benzersiz bir parola seçin.");
        Util.Local(input); Util.Local(output);
        bool folder=Directory.Exists(input);
        if(folder && output.StartsWith(input.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)) throw new IOException("Kasayı kaynak klasörün dışına kaydedin.");
        string root=folder ? input.TrimEnd('\\')+"\\" : Path.GetDirectoryName(input).TrimEnd('\\')+"\\";
        job.Report(-1,"İçerik hazırlanıyor",true);
        var files=(folder?Util.Tree(input,Path.GetPathRoot(input)==input):new[]{input}).Select(x=>{job.Stop.ThrowIfCancellationRequested();return new FileInfo(x);}).ToList();
        if(files.Count==0) throw new IOException("Klasör boş.");
        long size=files.Sum(f=>f.Length), pos=0;
        Util.Free(output,size+files.Count*256L+512);
        byte[] salt=new byte[16],iv=new byte[16];
        using(var rng=RandomNumberGenerator.Create()) {rng.GetBytes(salt);rng.GetBytes(iv);}
        Util.NewFile(output,f=>{
            f.Write(Magic,0,8); f.Write(salt,0,16); f.Write(iv,0,16);
            UsingKeys(pass,salt,iv,(aes,mac)=>{
                using(var enc=new CryptoStream(f,aes.CreateEncryptor(),CryptoStreamMode.Write,true)) {
                    using(var zip=new ZipArchive(new ForwardStream(enc),ZipArchiveMode.Create,true,Encoding.UTF8)) {
                        foreach(var file in files) {
                            job.Stop.ThrowIfCancellationRequested();
                            var entry=zip.CreateEntry(file.FullName.Substring(root.Length).Replace('\\','/'),CompressionLevel.Fastest);
                            if(file.LastWriteTime.Year>=1980 && file.LastWriteTime.Year<=2107) entry.LastWriteTime=file.LastWriteTime;
                            using(var src=file.OpenRead())
                            using(var z=entry.Open()) {
                                if(src.Length!=file.Length) throw new IOException("Dosya işlem sırasında değişti.");
                                Util.Transfer(src,z,src.Length,job,"Şifreleniyor  ·  "+file.Name,.75*pos/Math.Max(size,1),.75*file.Length/Math.Max(size,1),false);
                            }
                            pos+=file.Length;
                        }
                    }
                    enc.FlushFinalBlock();
                }
                long length=f.Length;
                byte[] tag=Tag(mac,f,length,job,.75,.25);
                f.Write(tag,0,tag.Length);
            });
        });
        job.Folder=Path.GetDirectoryName(output);
        return files.Count+" dosya şifreli kasaya kaydedildi. Kaynak dosyalar korunuyor.\n\n"+output;
    }
    public static string Open(string input,string output,string pass,Job job) {
        Util.Local(input); Util.Local(output);
        if(String.IsNullOrEmpty(pass)) throw new IOException("Kasa parolasını girin.");
        using(var f=File.Open(input,FileMode.Open,FileAccess.Read,FileShare.Read)) {
            byte[] magic=new byte[8], salt=new byte[16],iv=new byte[16],tag=new byte[32];
            long n=f.Length-72;
            if(n<16 || n%16!=0) throw new IOException("Kasa dosyası eksik veya desteklenmiyor.");
            Util.Exact(f,magic,8); Util.Exact(f,salt,16); Util.Exact(f,iv,16);
            if(!Util.Equal(magic,Magic)) throw new IOException("Luma kasası seçin.");
            job.Report(-1,"Parola ve kasa doğrulanıyor",true);
            UsingKeys(pass,salt,iv,(aes,mac)=>{
                byte[] expected=Tag(mac,f,f.Length-32,job,0,.5);
                Util.Exact(f,tag,32);
                if(!Util.Equal(expected,tag)) throw new CryptographicException("Parola hatalı veya kasanın içeriği değişmiş.");
                f.Position=40; Util.Free(output,n);
                Util.NewFile(output,dst=>{
                    using(var dec=new CryptoStream(dst,aes.CreateDecryptor(),CryptoStreamMode.Write,true)) {
                        Util.Transfer(f,dec,n,job,"ZIP dosyası oluşturuluyor",.5,.5,false);
                        dec.FlushFinalBlock();
                    }
                    dst.Position=0;
                    using(var zip=new ZipArchive(dst,ZipArchiveMode.Read,true,Encoding.UTF8))
                        if(zip.Entries.Count==0) throw new IOException("Kasa boş.");
                });
            });
        }
        job.Folder=Path.GetDirectoryName(output);
        return "Şifresi çözülmüş ZIP hazır. İçeriği Dosya Gezgini’nde ayıklayabilirsiniz.\n\n"+output;
    }
}
}
