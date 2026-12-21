using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;

partial class Nzxt {
    internal static readonly object SmartLock=new object();
    internal byte[] Fans(bool start){
        if(product!=Smart||!Compatible)throw new IOException("Smart Device V2");
        HidD_FlushQueue(io.SafeFileHandle);
        if(start){
            var setup=new byte[64];new byte[]{96,2,1,232,1,1,232,1}.CopyTo(setup,0);WriteReport(setup);
            var poll=new byte[64];poll[0]=96;poll[1]=3;WriteReport(poll);
        }
        int timeout=start?7000:1700;var watch=Stopwatch.StartNew();var data=new byte[64];
        while(watch.ElapsedMilliseconds<timeout){
            var task=io.ReadAsync(data,0,64);
            if(!task.Wait(timeout)){CancelIoEx(io.SafeFileHandle,IntPtr.Zero);break;}
            if(task.Result!=64||data[0]!=103||data[1]!=2)continue;
            for(int i=0;i<3;i++)if(data[16+i]>2||data[40+i]>100||Rpm(data,i)>15000)throw new InvalidDataException("Smart RPM");
            return data;
        }
        throw new TimeoutException("Smart Device V2 · RPM");
    }
    internal static int Rpm(byte[] data,int i){return data[24+2*i]+256*data[25+2*i];}
    internal static byte[] Pwm(int i,int duty){
        if(i<0||i>2||duty<30||duty>100)throw new InvalidDataException("PWM");
        var data=new byte[64];data[0]=98;data[1]=1;data[2]=(byte)(1<<i);data[3+i]=(byte)duty;return data;
    }
    internal void SetFan(int i,int duty){
        if(product!=Smart||!Compatible)throw new IOException("Smart Device V2");
        WriteReport(Pwm(i,duty));
    }
}



