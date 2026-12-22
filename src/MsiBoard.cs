using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;

// MS-7B79 v4.0 only. No raw register, port or bank is supplied by the UI.
sealed class MsiBoard {
    internal const int Probe=-1,Restore=-2;
    internal static bool Matches(string maker,string model,string revision){
        return maker=="Micro-Star International Co., Ltd."&&
            model=="X470 GAMING PRO MAX (MS-7B79)"&&revision=="4.0";
    }
    static bool ConfirmBoard(){
        int rows=0;bool ok=false;
        Core.Query("SELECT Manufacturer, Product, Version FROM Win32_BaseBoard",r=>{
            rows++;
            ok=Matches(Convert.ToString(r["Manufacturer"]).Trim(),Convert.ToString(r["Product"]).Trim(),Convert.ToString(r["Version"]).Trim());
        });
        return rows==1&&ok;
    }
    internal static bool Valid(int mode,int a,int b,int rate){
        return mode>=Restore&&mode<=3&&a>=0&&a<=0xffffff&&b>=0&&b<=0xffffff&&rate>=0&&rate<=2;
    }
    internal static int Color(int rgb){
        int result=0;
        for(int shift=0;shift<=16;shift+=8)result|=((((rgb>>shift)&255)+8)/17*17)<<shift;
        return result;
    }
    // Snapshot order: channel enables, effect, 12 frame bytes, timing, flags, routing.
    static readonly byte[] Registers={0xe0,0xe4,0xf0,0xf1,0xf2,0xf3,0xf4,0xf5,0xf6,0xf7,0xf8,0xf9,0xfa,0xfb,0xfe,0xff,0x2c};
    internal static byte[] Encode(byte[] before,int mode,int a,int b,int rate){
        if(!Valid(mode,a,b,rate)||mode<0||before.Length!=17)throw new InvalidDataException();
        var next=(byte[])before.Clone();
        next[1]=(byte)((next[1]&0xf0)|(mode==2?8:mode==0?1:0));
        if(mode==0)return next;
        next[0]|=0xe0;
        next[16]=(byte)((before[16]&0xf7)|0x10);
        next[15]=0xe2;
        next[14]=(byte)(mode==3?new[]{75,35,15}[rate]:25);
        for(int frame=0;frame<8;frame++){
            int rgb=mode==3?App.Blend(a,b,Math.Min(frame,8-frame),4):a;
            for(int ch=0;ch<3;ch++){
                int level=(((rgb>>(16-8*ch))&255)+8)/17;
                int index=2+ch*4+frame/2;
                if(frame%2==0)next[index]=(byte)level;
                else next[index]|=(byte)(level<<4);
            }
        }
        return next;
    }
    internal sealed class Backup {
        byte[] initial;
        internal int Change(int mode,int a,int b,int rate,Func<byte[]> read,Action<int,byte> put){
            if(!Valid(mode,a,b,rate))return 40;
            var old=read();
            if(old.Length!=17||old.All(v=>v==255))return 43;
            if(mode==Probe)return 0;
            if(mode==Restore&&initial==null)return 44;
            var target=mode==Restore?(byte[])initial.Clone():Encode(old,mode,a,b,rate);
            // Preserve all unrelated bits even if another tool changed them since capture.
            target[0]=(byte)((old[0]&31)|(target[0]&224));
            target[1]=(byte)((old[1]&240)|(target[1]&15));
            target[16]=(byte)((old[16]&0xe7)|(target[16]&0x18));
            if(initial==null)initial=(byte[])old.Clone();
            try{
                for(int i=0;i<17;i++)if(old[i]!=target[i])put(i,target[i]);
                if(!target.SequenceEqual(read()))throw new IOException();
                if(mode==Restore)initial=null;
                return 0;
            }catch{
                bool ok=true;
                for(int i=16;i>=0;i--)if(old[i]!=target[i])try{put(i,old[i]);}catch{ok=false;}
                try{return ok&&old.SequenceEqual(read())?45:46;}catch{return 46;}
            }
        }
    }
    const string Lib=@"C:\Program Files\PawnIO\PawnIOLib.dll";
    [DllImport(Lib)] static extern int pawnio_open(out IntPtr h);
    [DllImport(Lib)] static extern int pawnio_load(IntPtr h,byte[] blob,long size);
    [DllImport(Lib)] static extern int pawnio_execute(IntPtr h,string name,long[] input,long size,[Out] long[] output,long count,out long used);
    [DllImport(Lib)] static extern int pawnio_close(IntPtr h);
    IntPtr h;
    readonly Backup backup=new Backup();
    static void Check(int hr){if(hr<0)throw new IOException("PawnIO");}
    int Call(string fn,int length,params long[] args){
        long n;var result=new long[1];
        Check(pawnio_execute(h,fn,args,args.Length,result,length,out n));
        if(length==1&&n!=1)throw new IOException();
        return (int)result[0];
    }
    int Read(int reg){return Call("ioctl_superio_inb",1,reg);}
    void Select(int bank){
        Call("ioctl_superio_outb",0,7,bank);
        if(Read(7)!=bank)throw new IOException();
    }
    byte[] Snapshot(){
        var v=new byte[17];
        Select(0x12);
        for(int i=0;i<16;i++)v[i]=(byte)Read(Registers[i]);
        Select(9);v[16]=(byte)Read(Registers[16]);
        return v;
    }
    void Put(int i,byte value){
        Select(i==16?9:0x12);
        Call("ioctl_superio_outb",0,Registers[i],value);
    }
    internal int Execute(int mode,int a,int b,int rate){
        if(!Valid(mode,a,b,rate)||!ConfirmBoard())return 40;
        foreach(string name in RgbApps.Board){
            var procs=Process.GetProcessesByName(name);
            foreach(var proc in procs)proc.Dispose();
            if(procs.Length!=0)return 41;
        }
        using(var mutex=new Mutex(false,@"Global\Access_ISABUS.HTP.Method")){
            try{if(!mutex.WaitOne(1200))return 41;}catch(AbandonedMutexException){}
            try{
                Check(pawnio_open(out h));
                using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("LpcIO.bin")){
                    var blob=new BinaryReader(stream).ReadBytes((int)stream.Length);
                    Check(pawnio_load(h,blob,blob.Length));
                }
                Call("ioctl_select_slot",0,1);
                try{
                    Call("ioctl_pio_outb",0,0x4e,0x87);
                    Call("ioctl_pio_outb",0,0x4e,0x87);
                    if(Read(0x20)!=0xd3||Read(0x21)!=0x52)return 43;
                    int saved=Read(7);
                    try{return backup.Change(mode,a,b,rate,Snapshot,Put);}
                    finally{Call("ioctl_superio_outb",0,7,saved);}
                }finally{Call("ioctl_pio_outb",0,0x4e,0xaa);}
            }finally{
                if(h!=IntPtr.Zero){pawnio_close(h);h=IntPtr.Zero;}
                mutex.ReleaseMutex();
            }
        }
    }
}
