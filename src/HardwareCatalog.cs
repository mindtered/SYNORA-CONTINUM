using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;

// Each role has a separate allowlist. Recognition alone never authorizes HID output.
static class Catalog {
    internal const int M22=0x1715;
    internal static bool X3(int p){return p==0x2007||p==0x2014;}
    internal static bool Modern(int p){return X3(p)||p==0x3008||p==0x300c||p==0x300e||p==0x3012||p==0x3014;}
    internal static bool Legacy(int p){return p==Nzxt.Kraken||p==M22;}
    internal static bool PumpRgb(int p){return Legacy(p)||X3(p);}
    internal static bool HubRgb(int p){return p==Nzxt.Smart||p==0x200d||p==0x200f||p==0x2009||p==0x200e||p==0x2010;}
    internal static bool Hub(int p){return HubRgb(p)||p==0x2011||p==0x2019||p==0x201f||p==0x2020;}
    internal static string Name(int p){
        switch(p){
            case Nzxt.Kraken:return "Kraken X2";
            case M22:return "Kraken M22";
            case 0x2007:case 0x2014:return "Kraken X3";
            case 0x3008:return "Kraken Z3";
            case 0x300c:return "Kraken Elite 2023";
            case 0x300e:return "Kraken 2023";
            case 0x3012:return "Kraken Elite RGB 2024";
            case 0x3014:return "Kraken Plus";
            case Nzxt.Smart:case 0x200d:case 0x200f:return "Smart Device V2";
            default:return Hub(p)?"RGB & Fan Controller "+(HubRgb(p)?"3+2":"3+6"):"";
        }
    }
    internal static int Product(string id){
        int p;
        return id!=null&&id.Length==13&&id.StartsWith("USB 1E71:",StringComparison.Ordinal)&&
            int.TryParse(id.Substring(9),System.Globalization.NumberStyles.AllowHexSpecifier,null,out p)&&Name(p)!=""?p:0;
    }
    internal static string Other(string code){
        switch(code){
            case "1B1C:0C10":return "Corsair Commander Pro";
            case "1B1C:0C0B":return "Corsair Lighting Node Pro";
            case "1B1C:0C1A":return "Corsair Lighting Node Core";
            case "1B1C:0C1C":return "Corsair Commander Core";
            case "1B1C:0C2A":return "Corsair Commander Core XT";
            case "1B1C:0C32":return "Corsair Commander ST";
            case "0C70:F00E":return "Aquacomputer D5 Next";
            case "0C70:F00A":return "Aquacomputer Farbwerk";
            case "0C70:F010":return "Aquacomputer Farbwerk 360";
            case "0C70:F011":return "Aquacomputer Octo";
            case "0C70:F00D":return "Aquacomputer Quadro";
            default:return null;
        }
    }
}
partial class Nzxt {
    internal static bool Descriptor(int p,int input,int output){
        return input==64&&(Catalog.Legacy(p)?output==65:(Catalog.Hub(p)||Catalog.Modern(p))&&output==64);
    }
    internal static byte[] X3Frame(int zone,Light light){
        light.Validate();
        if(zone<1||zone>2||light.Mapped)throw new InvalidDataException("Kraken X3 RGB");
        var data=new byte[64];byte target=(byte)(zone==1?4:2);
        data[0]=0x2a;data[1]=4;data[2]=data[3]=target;
        int mode=light.Mode,speed=light.Speed;
        data[4]=new byte[]{0,0,7,6,2,1}[mode];
        int delay=mode==2?new[]{40,30,20,10,4}[speed]:
            mode==3?new[]{25,20,15,7,4}[speed]:
            mode==4?new[]{350,300,250,150,80}[speed]:
            mode==5?new[]{80,60,40,20,10}[speed]:50;
        data[5]=(byte)delay;data[6]=(byte)(delay>>8);
        Pixel(data,7,light.Color,mode==0||mode==4?0:light.Level,true);
        data[56]=(byte)(mode==5?2:1);
        data[57]=(byte)(mode==2||mode==3||mode==5?8:0);
        data[58]=(byte)(zone==1?1:8);data[59]=3;
        return data;
    }
    internal static bool DecodeModern(int p,byte[] row,Sample s){
        if(!Catalog.Modern(p)||row==null||row.Length!=64||row[0]!=0x75||
           row[15]<1||row[15]>85||row[16]>9||row[19]>100)return false;
        int pump=row[17]+256*row[18],fan=row[23]+256*row[24];
        if(pump>15000||(!Catalog.X3(p)&&(fan>15000||row[25]>100)))return false;
        s["liquid"]=row[15]+row[16]*0.1;s["pump"]=pump;s["pumpDuty"]=row[19];
        if(!Catalog.X3(p)){s["radiator"]=fan;s["fanDuty"]=row[25];}
        return true;
    }
    internal void ReadModern(Sample s,bool init){
        if(!Compatible||!Catalog.Modern(product))throw new InvalidDataException();
        HidD_FlushQueue(io.SafeFileHandle);
        if(init&&Catalog.X3(product)){
            var interval=new byte[64];new byte[]{0x70,2,1,0xb8,1}.CopyTo(interval,0);WriteReport(interval);
            var begin=new byte[64];begin[0]=0x70;begin[1]=1;WriteReport(begin);
        }
        if(!Catalog.X3(product)){
            var query=new byte[64];query[0]=0x74;query[1]=1;WriteReport(query);
        }
        var watch=Stopwatch.StartNew();var row=new byte[64];
        for(int i=0;i<8;i++){
            int left=900-(int)watch.ElapsedMilliseconds;if(left<=0)break;
            var read=io.ReadAsync(row,0,row.Length);
            if(!read.Wait(left)){CancelIoEx(io.SafeFileHandle,IntPtr.Zero);break;}
            if(read.Result==64&&DecodeModern(product,row,s))return;
        }
        throw new TimeoutException("NZXT status");
    }
}
sealed class KrakenModern:IAdapter,IDisposable {
    readonly int pid;
    Nzxt handle;
    DateTime retry;
    internal KrakenModern(int pid){this.pid=pid;}
    public void Discover(Core c){c.Add("Sensors",Catalog.Name(pid),"USB HID");}
    public void Read(Sample s){
        if(DateTime.UtcNow<retry)return;
        try{
            if(Nzxt.Conflict()!=null){Dispose();retry=DateTime.UtcNow.AddSeconds(5);return;}
            bool init=handle==null;
            if(init)handle=new Nzxt(pid,true);
            handle.ReadModern(s,init);
        }catch{Dispose();retry=DateTime.UtcNow.AddSeconds(5);}
    }
    public void Dispose(){if(handle!=null)handle.Dispose();handle=null;}
}
