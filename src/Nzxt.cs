using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

sealed partial class Nzxt : IDisposable {
    internal const int Kraken=0x170e, Smart=0x2006;
    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_Device_Interface_List_SizeW(out int n,ref Guid guid,string id,int flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_Device_Interface_ListW(ref Guid guid,string id,[Out]char[] list,int n,int flags);
    [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)] internal static extern SafeFileHandle CreateFile(string path,uint access,int share,IntPtr security,int mode,int flags,IntPtr template);
    [DllImport("hid.dll")] internal static extern bool HidD_GetPreparsedData(SafeFileHandle h,out IntPtr ptr);
    [DllImport("hid.dll")] internal static extern bool HidD_FreePreparsedData(IntPtr ptr);
    [DllImport("hid.dll")] internal static extern int HidP_GetCaps(IntPtr ptr,[Out]ushort[] caps);
    [DllImport("hid.dll")] internal static extern bool HidD_GetAttributes(SafeFileHandle h,[In,Out]byte[] attr);
    [DllImport("kernel32.dll")] internal static extern bool CancelIoEx(SafeFileHandle h,IntPtr overlapped);
    readonly int product;
    readonly FileStream io;
    internal int Input,Output;
    internal static string Find(int pid){
        if(Catalog.Name(pid)=="")throw new ArgumentException();
        return UniquePath(p=>Matches(p,pid));
    }
    internal static string UniquePath(Func<string,bool> accepts){
        Guid g;int n;HidD_GetHidGuid(out g);
        if(CM_Get_Device_Interface_List_SizeW(out n,ref g,null,0)!=0)return null;
        var list=new char[n];
        if(CM_Get_Device_Interface_ListW(ref g,null,list,n,0)!=0)return null;
        var match=new string(list).Split('\0').Where(accepts).ToArray();
        return match.Length==1?match[0]:null;
    }
    internal static bool Matches(string path,int pid){
        if(Catalog.Name(pid)=="")return false;
        string prefix=@"\\?\HID#VID_1E71&PID_"+pid.ToString("X4");
        return path.StartsWith(prefix+"#",StringComparison.OrdinalIgnoreCase)||
            Catalog.Modern(pid)&&System.Text.RegularExpressions.Regex.IsMatch(path,
                "^"+System.Text.RegularExpressions.Regex.Escape(prefix)+"&MI_[0-9A-F]{2}#",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }
    internal Nzxt(int pid,bool rw){
        product=pid;
        string path=Find(pid);if(path==null)throw new IOException("NZXT · USB ?");
        var h=CreateFile(path,rw?0xc0000000:0,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);
        if(h.IsInvalid){int err=Marshal.GetLastWin32Error();h.Dispose();throw new System.ComponentModel.Win32Exception(err);}
        try{
            byte[] attr=new byte[12];attr[0]=12;
            if(!HidD_GetAttributes(h,attr)||BitConverter.ToUInt16(attr,4)!=0x1e71||BitConverter.ToUInt16(attr,6)!=pid)throw new InvalidDataException();
            IntPtr ptr;
            if(!HidD_GetPreparsedData(h,out ptr))throw new IOException("HID descriptor");
            try{
                var caps=new ushort[64];if(HidP_GetCaps(ptr,caps)!=0x110000)throw new IOException("HID caps");
                Input=caps[2];Output=caps[3];
            }finally{HidD_FreePreparsedData(ptr);}
            if(!Compatible)throw new InvalidDataException("NZXT HID descriptor");
            if(rw)io=new FileStream(h,FileAccess.ReadWrite,1,true);else h.Dispose();
        }catch{h.Dispose();throw;}
    }
    public void Dispose(){if(io!=null)io.Dispose();}

    internal static bool Supported(int pid){
        try{using(var h=new Nzxt(pid,false))return h.Compatible;}catch{return false;}
    }
    internal static string Conflict(){
        foreach(string name in RgbApps.Usb){
            var procs=Process.GetProcessesByName(name);
            foreach(var p in procs)p.Dispose();
            if(procs.Length!=0)return name;
        }
        return null;
    }
    void Write(byte[] data){
        if(!Compatible||data.Length!=Output||
            (Catalog.Legacy(product) ? data[0]!=2||data[1]!=0x4c||data[2]>2 :
              Catalog.X3(product)?data[0]!=0x2a||data[1]!=4||data[2]!=data[3]||(data[2]!=2&&data[2]!=4):
              !Catalog.HubRgb(product)||!((data[0]==0x10&&data[1]==1)||((data[0]==0x20||data[0]==0x28)&&data[1]==3))))throw new InvalidDataException("NZXT HID");
        WriteReport(data);
    }
    void WriteReport(byte[] data){
        var task=io.WriteAsync(data,0,data.Length);
        if(!task.Wait(1400)){CancelIoEx(io.SafeFileHandle,IntPtr.Zero);throw new TimeoutException("NZXT HID");}
        task.GetAwaiter().GetResult();
    }
    internal bool Compatible{get{return Descriptor(product,Input,Output);}}
    [DllImport("hid.dll")] internal static extern bool HidD_FlushQueue(SafeFileHandle h);
    internal byte[] Status(){
        if(product!=Kraken||!Compatible)throw new IOException("Kraken HID");
        HidD_FlushQueue(io.SafeFileHandle);
        var data=new byte[64];var t=io.ReadAsync(data,0,64);
        if(!t.Wait(2000)){CancelIoEx(io.SafeFileHandle,IntPtr.Zero);throw new TimeoutException("Kraken");}
        if(t.Result!=64)throw new IOException("Kraken report");
        return data;
    }
    internal byte[][] Ports(){
        if(!Catalog.HubRgb(product))throw new InvalidOperationException();
        HidD_FlushQueue(io.SafeFileHandle);var request=new byte[64];request[0]=0x20;request[1]=3;
        Thread.Sleep(180);var fw=new byte[64];fw[0]=0x10;fw[1]=1;Write(fw);Thread.Sleep(120);Write(request);var data=new byte[64];var watch=Stopwatch.StartNew();
        for(int i=0;i<64&&watch.ElapsedMilliseconds<6000;i++){
            var task=io.ReadAsync(data,0,data.Length);
            
            if(!task.Wait(6000)){CancelIoEx(io.SafeFileHandle,IntPtr.Zero);break;}
            if(task.Result!=64||data[0]!=0x21||data[1]!=3)continue;
            if(data[14]!=2)throw new InvalidDataException("NZXT LED count "+data[14]);
            return new[]{data.Skip(15).Take(6).TakeWhile(v=>v!=0).ToArray(),data.Skip(21).Take(6).TakeWhile(v=>v!=0).ToArray()};
        }
        throw new TimeoutException("NZXT LED 0x21/03");
    }
    internal static byte[] Frame(int pid,int channel,Light a){
        a.Validate();
        if((!Catalog.HubRgb(pid)&&!Catalog.PumpRgb(pid))||channel<1||channel>2)throw new InvalidDataException();
        if(Catalog.X3(pid))return X3Frame(channel,a);
        var data=new byte[Catalog.Legacy(pid)?65:64];
        int scale=a.Mode==0||a.Mode==4?0:a.Level;
        byte r=(byte)(((a.Color>>16)*scale+50)/100),g=(byte)((((a.Color>>8)&255)*scale+50)/100),b=(byte)(((a.Color&255)*scale+50)/100);
        int speed=a.Mode<2?2:a.Speed;
        if(Catalog.Legacy(pid)){
            data[0]=2;data[1]=0x4c;data[2]=(byte)channel;
            data[3]=new byte[]{0,0,6,7,2,1}[a.Mode];data[4]=(byte)speed;
            data[5]=g;data[6]=r;data[7]=b;
            for(int i=8;i<32;i+=3){data[i]=r;data[i+1]=g;data[i+2]=b;}
            if(channel==2&&a.Mapped){
                if(a.Pixels.Length!=8)throw new InvalidDataException();
                for(int i=0;i<8;i++)Pixel(data,8+i*3,a.Pixels[i],a.Level,false);
            }
        }else{
            data[0]=0x28;data[1]=3;data[2]=(byte)channel;
            data[4]=new byte[]{0,0,7,6,2,1}[a.Mode];data[5]=(byte)speed;
            data[8]=(byte)(a.Mode==5?2:1);data[10]=g;data[11]=r;data[12]=b;
        }
        return data;
    }
    internal static void Apply(int pid,int mask,Light[] values,bool discover=true){
        if(mask<1||mask>3||values.Length!=2)throw new InvalidDataException();
        foreach(var v in values)v.Validate();
        string other=Conflict();if(other!=null)throw new IOException("RGB · "+other);
        using(var h=new Nzxt(pid,true)){
            if(Catalog.HubRgb(pid)&&discover){
                var ports=h.Ports();
                for(int i=0;i<2;i++)if((mask&(1<<i))!=0&&ports[i].Length==0)throw new IOException("NZXT LED "+(i+1)+" · 0");
            }
            if(Catalog.Legacy(pid)&&values[0].Mode!=5&&mask==3&&values[0].Mode==values[1].Mode&&values[0].Speed==values[1].Speed&&
                (values[0].Mode<=2||values[0].Same(values[1]))){
                var packet=Frame(pid,1,values[0]);packet[2]=0;
                Array.Copy(Frame(pid,2,values[1]),8,packet,8,24);
                h.Write(packet);Thread.Sleep(60);
            }else{
                for(int i=0;i<2;i++)if((mask&(1<<i))!=0){
                    if(Catalog.HubRgb(pid)&&values[i].Mapped){
                        foreach(var frame in PixelFrames(i+1,values[i]))h.WriteReport(frame);
                    }else if(Catalog.Legacy(pid)&&values[i].Mode==5){
                        var first=Frame(pid,i+1,values[i]);h.Write(first);
                        first[4]|=32;Array.Clear(first,5,27);h.Write(first);
                    }else h.Write(Frame(pid,i+1,values[i]));
                    Thread.Sleep(80);
                }
            }
        }
    }
}
public class Light{
    public int Color=0xff006a,Mode=1,Level=100,Speed=2;
    public void Validate(){
        if(Color<0||Color>0xffffff||Mode<0||Mode>5||Level<0||Level>100||Speed<0||Speed>4)throw new InvalidDataException("RGB");
        if(Pixels!=null&&(Pixels.Length==0||Pixels.Length>40||Pixels.Any(x=>x<0||x>0xffffff)||string.IsNullOrEmpty(Layout)||Layout.Length>24))throw new InvalidDataException("LED");
    }
    public int[] Pixels;
    public string Layout;
    public bool Mapped{get{return Pixels!=null&&(Mode==1||Mode==2);}}
    public bool Same(Light b){return Color==b.Color&&Mode==b.Mode&&Level==b.Level&&Speed==b.Speed;}
    public Light Copy(){var x=(Light)MemberwiseClone();if(Pixels!=null)x.Pixels=(int[])Pixels.Clone();return x;}
}








public class Scene{
    public int Mask;
    public Light[] Zones={new Light(),new Light(),new Light(),new Light()};
    public void Validate(){
        if(Mask<0||Mask>15||Zones==null||Zones.Length!=4)throw new InvalidDataException("NZXT");
        foreach(var z in Zones){if(z==null)throw new InvalidDataException("NZXT");z.Validate();}
    }
    public Scene Copy(){return new Scene{Mask=Mask,PumpId=PumpId,HubId=HubId,Zones=Zones.Select(z=>z.Copy()).ToArray()};}
    public int PumpId,HubId;
    internal void Bind(Core c){PumpId=c.Cooler;HubId=c.Controller;}
    internal void CheckHardware(Core c){
        if((Mask&3)!=0&&(!c.PumpRgb||(PumpId==0?Nzxt.Kraken:PumpId)!=c.Cooler))throw new IOException("NZXT Kraken · profile mismatch");
        if((Mask&12)!=0&&(!c.HubRgb||(HubId==0?Nzxt.Smart:HubId)!=c.Controller))throw new IOException("NZXT RGB · profile mismatch");
        if(Catalog.X3(c.Cooler)&&(Mask&2)!=0&&Zones[1].Mapped)throw new IOException("Kraken X3 · zone RGB only");
    }
    internal void Send(byte[][] ports,Core c){
        CheckHardware(c);
        Validate();
        if(Mask==0)throw new InvalidDataException("NZXT");
        if((Mask&12)!=0){
            if(ports==null||ports.Length!=2)throw new IOException("NZXT · LED ?");
            for(int i=0;i<2;i++)if((Mask&(4<<i))!=0&&ports[i].Length==0)throw new IOException("NZXT · LED "+(i+1)+" · 0");
        }
        for(int i=0;i<4;i++)if((Mask&(1<<i))!=0)Nzxt.VerifyPixels(i,Zones[i],ports);
        if((Mask&3)!=0)Nzxt.Apply(c.Cooler,Mask&3,Zones.Take(2).ToArray());
        if((Mask&12)!=0)lock(Nzxt.SmartLock)Nzxt.Apply(c.Controller,Mask>>2,Zones.Skip(2).ToArray(),false);
    }
}
