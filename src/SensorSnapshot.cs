using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Controls;

// On-demand only. No handles survive the request. Never send fan, pump or LED settings.
static class SensorSnapshot {
    const string Pro="1B1C:0C10";
    internal static int Length(string code){
        switch(code){
            case Pro:return 17; // Windows includes the zero report ID.
            case "0C70:F00E":return 158;
            case "0C70:F011":return 327;
            case "0C70:F00D":return 220;
            case "0C70:F00A":case "0C70:F010":return 182;
            default:return 0;
        }
    }
    static int Word(byte[] b,int at){return b[at]*256+b[at+1];}
    static void Add(StringBuilder sb,string label,int raw,bool rpm){
        if(raw> (rpm?20000:12500))return;
        if(sb.Length>0)sb.Append("   ·   ");
        sb.Append(label+"  "+(rpm?raw+" RPM":(raw/100.0).ToString("0.##")+" °C"));
    }
    internal static string Aqua(string code,byte[] b){
        if(Length(code)==0||code==Pro||b==null||b.Length!=Length(code)||b[0]!=1)throw new InvalidDataException("Aqua HID");
        var sb=new StringBuilder();bool pump=code=="0C70:F00E";
        int temp=pump?87:code=="0C70:F011"?61:code=="0C70:F00D"?52:code=="0C70:F010"?50:47;
        for(int i=0;i<(pump?1:4);i++)Add(sb,pump?"Liquid":"T"+(i+1),Word(b,temp+2*i),false);
        if(pump){Add(sb,"Pump",Word(b,116),true);Add(sb,"Fan",Word(b,103),true);}
        int count=code=="0C70:F011"?8:code=="0C70:F00D"?4:0;
        for(int i=0;i<count;i++)Add(sb,"F"+(i+1),Word(b,(count==8?133:120)+13*i),true);
        return sb.ToString();
    }
    static byte[] Receive(FileStream io,int length,int timeout){
        var b=new byte[length];var t=io.ReadAsync(b,0,length);
        if(!t.Wait(timeout)){Nzxt.CancelIoEx(io.SafeFileHandle,IntPtr.Zero);throw new TimeoutException("HID");}
        if(t.Result!=length)throw new InvalidDataException("HID length");
        return b;
    }
    internal static byte[] Request(int op,int i){
        if(i<0||!((op==0x11&&i<4)||(op==0x21&&i<6)||((op==0x10||op==0x20)&&i==0)))throw new InvalidDataException();
        var request=new byte[65];request[1]=(byte)op;request[2]=(byte)i;return request;
    }
    static byte[] Ask(FileStream io,int op,int index){
        var packet=Request(op,index);
        Nzxt.HidD_FlushQueue(io.SafeFileHandle);
        var write=io.WriteAsync(packet,0,packet.Length);
        if(!write.Wait(450)){Nzxt.CancelIoEx(io.SafeFileHandle,IntPtr.Zero);throw new TimeoutException("HID");}
        var response=Receive(io,17,450);
        if(response[0]!=0||response[1]!=0)throw new InvalidDataException("Commander Pro");
        return response;
    }
    static string Commander(FileStream io){
        var sb=new StringBuilder();var timer=Stopwatch.StartNew();
        foreach(int group in new[]{0x10,0x20}){
            bool rpm=group==0x20;
            var config=Ask(io,group,0);
            for(int i=0;i<(rpm?6:4);i++){
                if(timer.ElapsedMilliseconds>3500)throw new TimeoutException();
                int state=config[i+2];
                if(state==1||(rpm&&state==2))Add(sb,(rpm?"F":"T")+(i+1),Word(Ask(io,group+1,i),2),rpm);
            }
        }
        return sb.ToString();
    }
    internal static string Read(string code){
        if(Length(code)==0)throw new InvalidDataException();
        bool pro=code==Pro;
        if(pro)foreach(string name in new[]{"iCUE","Corsair.Service","liquidctl","SignalRgb","OpenRGB"}){
            var list=Process.GetProcessesByName(name);foreach(var proc in list)proc.Dispose();
            if(list.Length>0)throw new IOException(name);
        }
        string prefix=@"\\?\HID#VID_"+code.Substring(0,4)+"&PID_"+code.Substring(5);
        var path=Nzxt.UniquePath(p=>p.StartsWith(prefix+"#",StringComparison.OrdinalIgnoreCase)||
            p.StartsWith(prefix+"&MI_00#",StringComparison.OrdinalIgnoreCase));
        if(path==null)throw new IOException("HID");
        using(var h=Nzxt.CreateFile(path,pro?0xc0000000u:0x80000000u,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero)){
            byte[] id=new byte[12];id[0]=12;IntPtr ptr;
            if(h.IsInvalid||!Nzxt.HidD_GetAttributes(h,id)||
                BitConverter.ToUInt16(id,4).ToString("X4")+":"+BitConverter.ToUInt16(id,6).ToString("X4")!=code||
                !Nzxt.HidD_GetPreparsedData(h,out ptr))throw new IOException("USB");
            try{
                var caps=new ushort[64];
                if(Nzxt.HidP_GetCaps(ptr,caps)!=0x110000||caps[2]!=Length(code)||(pro&&caps[3]!=65))
                    throw new InvalidDataException("HID descriptor");
            }finally{Nzxt.HidD_FreePreparsedData(ptr);}
            using(var io=new FileStream(h,pro?FileAccess.ReadWrite:FileAccess.Read,1,true)){
                if(pro)return Commander(io);
                Nzxt.HidD_FlushQueue(h);
                return Aqua(code,Receive(io,Length(code),2200));
            }
        }
    }
}
partial class App {
    void ExtraSensors(){
        foreach(string id in core.ids.Snapshots()){
            string code=id;
            var output=Text(T("По запросу","On demand"),14,M);
            var button=Btn(T("Считать","Read"),()=>ReadExtra(code,output));
            Add(Box(Stack(Pair(Text(Catalog.Other(code),16),button),Gap(8),output)),Gap(10));
        }
    }
    async void ReadExtra(string code,TextBlock output){
        if(scanning||busy||pendingDiscovery||closed)return;
        busy=true;win.IsEnabled=false;output.Text=T("Опрос…","Reading…");
        try{
            string value=await Task.Run(()=>SensorSnapshot.Read(code));
            output.Text=value==""?NA:DateTime.Now.ToString("HH:mm:ss")+"   "+value;
        }catch(Exception e){output.Text=NA+" · "+e.GetBaseException().Message;}
        finally{busy=false;win.IsEnabled=true;}
    }
}
