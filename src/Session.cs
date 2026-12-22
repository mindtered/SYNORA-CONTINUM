using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.Reflection;
using Microsoft.Win32.SafeHandles;

sealed class RyzenSensor:IDisposable {
    const string Lib=@"C:\Program Files\PawnIO\PawnIOLib.dll";
    [DllImport(Lib)] static extern int pawnio_open(out IntPtr h);
    [DllImport(Lib)] static extern int pawnio_load(IntPtr h,byte[] blob,long size);
    [DllImport(Lib)] static extern int pawnio_execute(IntPtr h,string name,long[] input,long size,[Out] long[] output,long count,out long used);
    [DllImport(Lib)] static extern int pawnio_close(IntPtr h);
    IntPtr handle;
    Mutex pci;
    public bool Ready { get {return handle!=IntPtr.Zero && pci!=null;} }
    public RyzenSensor(){
        try{
            bool matched=false;
            Core.Query("SELECT Name FROM Win32_Processor",r=>matched=Convert.ToString(r["Name"]).Trim()=="AMD Ryzen 7 5700X 8-Core Processor");
            if(!matched||pawnio_open(out handle)<0)return;
            using(var f=Assembly.GetExecutingAssembly().GetManifestResourceStream("AMDFamily17.bin")){
                var bytes=new BinaryReader(f).ReadBytes((int)f.Length);
                if(pawnio_load(handle,bytes,bytes.Length)<0)return;
            }
            pci=new Mutex(false,@"Global\Access_PCI");
        }catch{Dispose();}
    }
    // AMD Zen package Tctl/Tdie in eighths of a degree. Negative signifies unavailable.
    internal static int Decode(uint raw){
        int value=(int)(raw>>21);
        if((raw&0x80000)!=0||(raw&0x30000)==0x30000)value-=49*8;
        return value>0&&value<=125*8?value:-1;
    }
    public int Read(){
        if(!Ready)return -1;
        try{if(!pci.WaitOne(15))return -1;}catch(AbandonedMutexException){}
        try{
            long n;var result=new long[1];
            if(pawnio_execute(handle,"ioctl_read_smn",new long[]{0x59800},1,result,1,out n)<0||n!=1)return -1;
            return Decode((uint)result[0]);
        }finally{pci.ReleaseMutex();}
    }
    public void Dispose(){
        if(pci!=null){pci.Dispose();pci=null;}
        if(handle!=IntPtr.Zero){pawnio_close(handle);handle=IntPtr.Zero;}
    }
}

// One pipe per launch. Only the exact shell/helper pair may exchange fixed-size commands.
sealed class AccessSession:IDisposable {
    [DllImport("kernel32.dll")] static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe,out int pid);
    [DllImport("kernel32.dll")] static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe,out int pid);
    const int Temp=1,Probe=2,Apply=3,Board=4,Memory=5,BoardLed=6,Hello=0x53594e31;
    const string Prefix="Synora.Local.";
    readonly object gate=new object();
    NamedPipeServerStream pipe;
    BinaryReader reader;
    BinaryWriter writer;
    Process helper;
    public bool Connected{get{return pipe!=null&&pipe.IsConnected;}}
    public bool Sensor{get;private set;}
    public void Open(){
        lock(gate){
            if(Connected)return;
            Dispose();
            try{
                string name=Prefix+Guid.NewGuid().ToString("N");
                var security=new PipeSecurity();
                security.SetAccessRuleProtection(true,false);
                security.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
                security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
                pipe=new NamedPipeServerStream(name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,4096,4096,security);
                string args="--hardware "+name+" "+Process.GetCurrentProcess().Id;
                helper=Process.Start(new ProcessStartInfo(Rgb.Exe,args){UseShellExecute=true,Verb="runas"});
                var pending=pipe.BeginWaitForConnection(null,null);
                if(!pending.AsyncWaitHandle.WaitOne(10000))throw new TimeoutException();
                pipe.EndWaitForConnection(pending);
                int client;
                if(!GetNamedPipeClientProcessId(pipe.SafePipeHandle,out client)||helper.Id!=client||helper.HasExited)throw new UnauthorizedAccessException();
                reader=new BinaryReader(pipe);writer=new BinaryWriter(pipe);
                if(Receive()!=Hello)throw new InvalidDataException();
                Sensor=Receive()==1;
            }catch{Dispose();throw;}
        }
    }
    int Receive(){
        var data=new byte[4];int pos=0;
        while(pos<4){
            var t=pipe.ReadAsync(data,pos,4-pos);
            if(!t.Wait(15000))throw new TimeoutException();
            if(t.Result==0)throw new EndOfStreamException();
            pos+=t.Result;
        }
        return BitConverter.ToInt32(data,0);
    }
    int Ask(int kind,int[] values,int mask){
        lock(gate){
            if(!Connected)throw new IOException("SYNORA · Session offline");
            try{
                writer.Write(kind);
                if(kind==Apply){
                    Rgb.Check(values);writer.Write(mask);
                    foreach(var x in values)writer.Write(x);
                }
                writer.Flush();return Receive();
            }catch{Dispose();throw;}
        }
    }
    public bool CanRestoreBoard{get;private set;}
    internal int SetBoard(int mode,int a,int b,int rate){
        if(!MsiBoard.Valid(mode,a,b,rate))return 40;
        lock(gate){
            if(!Connected)return 42;
            try{
                writer.Write(BoardLed);writer.Write(mode);writer.Write(a);writer.Write(b);writer.Write(rate);
                writer.Flush();int rc=Receive();
                if(rc==0&&mode!=MsiBoard.Probe)CanRestoreBoard=mode!=MsiBoard.Restore;
                if(rc==46)CanRestoreBoard=true;
                return rc;
            }catch{Dispose();throw;}
        }
    }
    internal int SetMemory(int kind,int count,int mask,int[] colors){
        if(!MemoryKit.Valid(kind,count,mask,colors))throw new InvalidDataException();
        lock(gate){
            if(!Connected)throw new IOException("SYNORA · Session offline");
            try{
                writer.Write(Memory);writer.Write(kind);writer.Write(count);writer.Write(mask);
                foreach(var color in colors)writer.Write(color);
                writer.Flush();return Receive();
            }catch{Dispose();throw;}
        }
    }
    public int Command(int[] values,int mask){return Ask(values==null?Probe:Apply,values,mask);}
    public void Read(Sample s){
        lock(gate){
            if(!Connected)return;
            try{
                int count=Ask(Board,null,0);
                if(count<0||count>256)throw new IOException();
                for(int i=0;i<count;i++){
                    string key=reader.ReadString();double v=reader.ReadDouble();
                    if(key.StartsWith("board|"))s[key]=v;
                }
            }catch{Dispose();return;}
        }
        if(!Sensor||!Connected)return;
        try{int v=Ask(Temp,null,0);if(v>0&&v<=1000)s["cpuT"]=v/8.0;}catch{}
    }
    public void Dispose(){
        lock(gate){
            Sensor=false;CanRestoreBoard=false;
            if(pipe!=null){pipe.Dispose();pipe=null;}
            if(helper!=null){helper.Dispose();helper=null;}
        }
    }
    public static int Serve(string name,int pid){
        Guid suffix;
        if(!name.StartsWith(Prefix,StringComparison.Ordinal)||!Guid.TryParseExact(name.Substring(Prefix.Length),"N",out suffix))return 44;
        if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))return 45;
        using(var shell=Process.GetProcessById(pid))
        using(var client=new NamedPipeClientStream(".",name,PipeDirection.InOut,PipeOptions.None,TokenImpersonationLevel.Identification)){
            if(shell.SessionId!=Process.GetCurrentProcess().SessionId||
                !string.Equals(shell.MainModule.FileName,Rgb.Exe,StringComparison.OrdinalIgnoreCase))return 46;
            client.Connect(5000);
            int server;
            if(!GetNamedPipeServerProcessId(client.SafePipeHandle,out server)||server!=pid||shell.HasExited)return 47;
            using(var sensor=Core.Detect("SELECT Name FROM Win32_Processor","Name",Core.Ryzen)?new RyzenSensor():null)
            using(var board=Core.Detect("SELECT Product FROM Win32_BaseBoard","Product",Core.HasBoard)?new BoardReader():null)
            using(var input=new BinaryReader(client))
            using(var output=new BinaryWriter(client)){
                MsiBoard rgb=null;
                output.Write(Hello);output.Write(sensor!=null&&sensor.Ready?1:0);output.Flush();
                try{
                    while(!shell.HasExited){
                        int cmd=input.ReadInt32(),rc;
                        if(cmd==Board){
                            if(board==null){output.Write(0);output.Flush();continue;}
                            var map=board.Read();
                            output.Write(map.Count);
                            foreach(var x in map){output.Write(x.Key);output.Write(x.Value);}
                            output.Flush();continue;
                        }
                        if(cmd==Temp)rc=sensor==null?-1:sensor.Read();
                        else if(cmd==BoardLed){
                            int mode=input.ReadInt32(),a=input.ReadInt32(),b=input.ReadInt32(),rate=input.ReadInt32();
                            if(rgb==null)rgb=new MsiBoard();
                            try{rc=rgb.Execute(mode,a,b,rate);}catch{rc=42;}
                        }
                        else if(cmd==Memory){
                            int family=input.ReadInt32(),count=input.ReadInt32(),bits=input.ReadInt32();
                            int[] colors=new int[4];for(int i=0;i<4;i++)colors[i]=input.ReadInt32();
                            try{rc=MemoryKit.Execute(family,count,bits,colors);}
                            catch(InvalidDataException){rc=43;}catch{rc=42;}
                        }
                        else if(cmd==Probe||cmd==Apply){
                            int mask=15;int[] values=null;
                            if(cmd==Apply){
                                mask=input.ReadInt32();if(mask<1||mask>15)return 48;
                                values=new int[20];for(int i=0;i<20;i++)values[i]=input.ReadInt32();
                                Rgb.Check(values);
                            }
                            try{rc=Rgb.Execute(values,mask);}catch{rc=42;}
                        }else return 49;
                        output.Write(rc);output.Flush();
                    }
                }catch(IOException){}
            }
        }
        return 0;
    }
}
