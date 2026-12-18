using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

namespace Luma {
// Aligned synchronous I/O for physical sectors and the unbuffered temporary speed-test file.
public sealed class DirectIO : Stream {
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool ReadFile(SafeFileHandle file,IntPtr data,int count,out int done,IntPtr overlapped);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool WriteFile(SafeFileHandle file,IntPtr data,int count,out int done,IntPtr overlapped);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetFilePointerEx(SafeFileHandle file,long distance,out long position,int origin);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool FlushFileBuffers(SafeFileHandle file);
    sealed class Buffer : SafeHandleZeroOrMinusOneIsInvalid {
        internal Buffer():base(true){SetHandle(Marshal.AllocHGlobal(Util.Block+65536));}
        protected override bool ReleaseHandle(){Marshal.FreeHGlobal(handle);return true;}
    }
    readonly Buffer storage=new Buffer();
    readonly IntPtr aligned;
    readonly int sector;
    readonly long size;
    readonly bool writable;
    internal readonly SafeFileHandle Handle;
    long here;
    internal DirectIO(SafeFileHandle handle,int sectorSize,long length,bool write) {
        aligned=new IntPtr((storage.DangerousGetHandle().ToInt64()+65535L)&~65535L);
        Handle=handle;sector=sectorSize;size=length;writable=write;
    }
    static IOException Fault() {
        var error=new Win32Exception(Marshal.GetLastWin32Error());
        return new IOException("Aygıt G/Ç hatası ("+error.NativeErrorCode+"). "+error.Message,error);
    }
    public override bool CanRead {get{return !Handle.IsClosed;}}
    public override bool CanSeek {get{return !Handle.IsClosed;}}
    public override bool CanWrite {get{return !Handle.IsClosed && writable;}}
    public override long Length {get{return size;}}
    public override long Position { get{return here;} set{Seek(value,SeekOrigin.Begin);} }
    public override void SetLength(long length){throw new NotSupportedException();}
    public override long Seek(long off,SeekOrigin origin) {
        long dest=checked(off+(origin==SeekOrigin.Begin?0:origin==SeekOrigin.Current?here:size));
        if(dest<0 || dest>size || dest%sector!=0)throw new IOException("Hatalı sektör konumu.");
        if(!SetFilePointerEx(Handle,dest,out here,0))throw Fault();
        return here;
    }
    public override void Flush() {if(writable && !FlushFileBuffers(Handle))throw Fault();}
    public override int Read(byte[] b,int offset,int count){return Transfer(b,offset,count,false);}
    public override void Write(byte[] b,int offset,int count){Transfer(b,offset,count,true);}
    int Transfer(byte[] data,int offset,int count,bool write) {
        if(Handle.IsClosed)throw new ObjectDisposedException("DirectIO");
        if(write && !writable)throw new NotSupportedException("Salt okunur kaynak");
        if(count<0 || offset<0 || offset>data.Length-count || count%sector!=0 || count>size-here)
            throw new IOException("İstek disk sınırına veya sektör boyutuna uygun değil.");
        int pos=0;
        while(pos<count) {
            int n=Math.Min(Util.Block,count-pos), actual;
            if(write) {
                Marshal.Copy(data,offset+pos,aligned,n);
                if(!WriteFile(Handle,aligned,n,out actual,IntPtr.Zero))throw Fault();
            } else {
                if(!ReadFile(Handle,aligned,n,out actual,IntPtr.Zero))throw Fault();
                if(actual==n)Marshal.Copy(aligned,data,offset+pos,n);
            }
            if(actual!=n)throw new IOException("Aygıt eksik veri aktardı.");
            here+=n;pos+=n;
        }
        GC.KeepAlive(storage);
        return pos;
    }
    protected override void Dispose(bool disposing) {
        if(disposing) {Handle.Dispose();storage.Dispose();}
        base.Dispose(disposing);
    }
}
}
