using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.Reflection;

partial class Ene {
    const string Lib=@"C:\Program Files\PawnIO\PawnIOLib.dll";
    [DllImport(Lib)] static extern int pawnio_open(out IntPtr h);
    [DllImport(Lib)] static extern int pawnio_load(IntPtr h,byte[] blob,long size);
    [DllImport(Lib)] static extern int pawnio_execute(IntPtr h,string name,long[] input,long size,[Out] long[] output,long count,out long used);
    [DllImport(Lib)] static extern int pawnio_close(IntPtr h);
    IntPtr handle;
    int address;
    static void Check(int hr,string op) {
        if(hr==unchecked((int)0x800701B1) && op.StartsWith(Transfer)) throw new Absent(op);
        if(hr<0) throw new IOException(op+" • "+hr.ToString("X8")+" "+Marshal.GetExceptionForHR(hr).Message);
    }
    class Absent:IOException {public Absent(string op):base("Нет ответа от контроллера подсветки по адресу 0x"+op.Substring(op.Length-2)){}}
    bool Present(int addr) {
        address=addr;
        try {Call(Transfer,address,1,0,1,0);}
        catch(Absent) {
            try {Call(Transfer,address,1,0,2,0);}
            catch(Absent){return false;}
        }
        for(int i=0;i<16;i++)
            if(Call(Transfer,address,1,0xa0+i,2,0)!=i)
                throw new IOException("Неизвестное устройство 0x"+addr.ToString("X2"));
        Verify();
        return true;
    }
    public int Found;
    const int Shared=0x77, First=0x70;
    void Assign(int slot,int target){
        if(slot<0 || slot>7 || target<First || target>=First+4)throw new ArgumentException();
        address=Shared;
        Select(0x80f8); Call(Transfer,Shared,0,1,2,slot);
        Select(0x80f9); Call(Transfer,Shared,0,1,2,target<<1);
        Thread.Sleep(15);
    }
    // ENE controllers share a boot address. Only advance after a verified reply.
    internal static void Prepare(Func<int,bool> present,Action<int,int> assign,int count=4){
        if(count<1||count>4)throw new ArgumentOutOfRangeException();
        int next=First;
        for(int addr=First;addr<First+count;addr++){
            if(!present(addr))continue;
            if(addr!=next)throw new IOException("Нарушен порядок адресов DIMM. Перезагрузи компьютер.");
            next++;
        }
        for(int slot=0;next<First+count && slot<8;slot++){
            if(!present(Shared))break;
            if(present(next))throw new IOException("Адрес DIMM уже занят.");
            assign(slot,next);
            if(present(next))next++;
        }
        if(next!=First+count)throw new IOException("DIMM "+(next-First)+" / "+count);
    }
    long Call(string op,params long[] args) {
        long[] result=new long[1]; long used;
        Check(pawnio_execute(handle,op,args,args.Length,result,1,out used),op+" "+address.ToString("X2"));
        if(used<1 && (op==Port || args[1]==1)) throw new IOException("Нет ответа SMBus");
        return result[0];
    }
    const string Port="ioctl_piix4_port_sel", Transfer="ioctl_smbus_xfer";
    void Select(int reg) { Call(Transfer,address,0,0,3,((reg&255)<<8)|(reg>>8)); }
    int Read(int reg) { Select(reg); return (int)Call(Transfer,address,1,129,2,0)&255; }
    void Write(int reg,int value) {
        int firstColor=trident?0x8010:0x8160;
        if(!((reg>=firstColor && reg<firstColor+15) || reg==0x8020 || reg==0x8021 || reg==0x8022 || (reg==0x80a0 && value==1))) throw new ArgumentException();
        Select(reg); Call(Transfer,address,0,1,2,value);
    }
    bool trident;
    const string ID="AUDA0-E6K5-0101";
    void Verify() {
        string expected=trident?"DIMM_LED-0102":ID;
        for(int i=0;i<expected.Length;i++)
            if(Read(0x1000+i)!=expected[i]) throw new IOException("Неизвестный контроллер 0x"+address.ToString("X"));
        if(Read(0x1c02)!=5) throw new IOException("Ожидалось 5 зон");
    }
    public static readonly int[] Modes={1,2,3,4,5,7,9,13,0};
    public static bool Colored(int m) {return m==1 || m==2 || m==3 || m==7 || m==9;}
    // Packed as mode, red, green, blue.
    public static void Validate(int code) {
        if(Array.IndexOf(Modes,code>>24)<0) throw new InvalidDataException("Ошибка режима");
    }
    public static void ProgramLed(int code,Action<int,int> put) {
        Validate(code);
        int mode=code>>24;
        put(0x8020,0);
        if(Colored(mode)) for(int i=0;i<5;i++){
            int reg=0x8160+3*i;
            put(reg,(code>>16)&255); put(reg+1,code&255); put(reg+2,(code>>8)&255);
        }
        put(0x8021,mode);
        if(mode>1) put(0x8022,2);
        put(0x80a0,1);
    }
    // The effect is shared by a DIMM. Only substitute bytes inside its existing RBG buffer.
    public static void ProgramZones(int[] codes,int dimm,Action<int,int> put){
        ProgramLed(codes[dimm*5],(reg,value)=>{
            int offset=reg-0x8160;
            if(offset>=0 && offset<15){
                int code=codes[dimm*5+offset/3];
                value=(code>>(offset%3==0?16:offset%3==1?0:8))&255;
            }
            put(reg,value);
        });
    }
    public void Run(int[] codes,int mask) {
        if(mask<1 || mask>15) throw new ArgumentException();
        if(codes!=null) foreach(int c in codes) Validate(c);
        if(Process.GetProcessesByName("OpenRGB").Length>0) throw new IOException("Сначала закрой OpenRGB, включая значок в трее.");
        WithBus(delegate{
            if(codes==null){
                Found=0;
                for(int i=0;i<4;i++)if(Present(112+i))Found|=1<<i;
                if(Present(119))Found|=16;
                return;
            }
            Prepare(Present,Assign);
            for(int i=0;i<4;i++)if((mask&(1<<i))!=0){address=First+i;Verify();}
            for(int i=0;i<4;i++)if((mask&(1<<i))!=0){
                address=First+i;
                ProgramZones(codes,i,Write);
                Thread.Sleep(25);
                if(Read(0x8021)!=(codes[i*5]>>24))throw new IOException("Не подтверждён режим планки "+(i+1));
            }
        });
    }
    void WithBus(Action work){
        using(var mutex=new Mutex(false,@"Global\Access_SMBUS.HTP.Method")){
            try {if(!mutex.WaitOne(2500)) throw new IOException("Шина SMBus занята");}
            catch(AbandonedMutexException) {}
            try {
                Check(pawnio_open(out handle),"PawnIO");
                using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("SmbusPIIX4.bin")){
                    var blob=new BinaryReader(stream).ReadBytes((int)stream.Length);
                    Check(pawnio_load(handle,blob,blob.Length),"PIIX4");
                }
                long old=Call(Port,0);
                try {
                    work();
                } finally {if(old>0 && old<=4) Call(Port,old);}
            } finally {if(handle!=IntPtr.Zero) pawnio_close(handle); mutex.ReleaseMutex();}
        }
    }
}
