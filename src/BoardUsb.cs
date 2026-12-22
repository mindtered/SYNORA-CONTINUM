using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

// Exact USB identities only. No polling, startup writes, firmware or flash commands.
sealed class BoardUsb {
    internal readonly string Brand,Name,Code;
    internal readonly string[] Apps;
    BoardUsb(string brand,string family,string id,params string[] apps){
        Brand=brand;Name=brand+" "+family;Code=id;
        Apps=new[]{"OpenRGB","SignalRgb"}.Concat(apps).ToArray();
    }
    static BoardUsb Aura(string pid){return new BoardUsb("ASUS","Aura","0B05:"+pid,"LightingService","LightingService32","Aura","liquidctl");}
    static BoardUsb Fusion(string pid){return new BoardUsb("Gigabyte","RGB Fusion","048D:"+pid,"RGBFusion","RGBFusionService","GvLedService");}
    internal static readonly BoardUsb[] Models={
        Aura("19AF"),Aura("1939"),Aura("18F3"),Fusion("8297"),Fusion("8950"),Fusion("5702"),Fusion("5711"),
        new BoardUsb("ASRock","Polychrome","26CE:01A2","AsrPolychromeRGB","ASRRGBLED","PolychromeSync")
    };
    internal static string Vendor(string maker){
        switch((maker??"").Trim().ToUpperInvariant()){
            case "ASUS":case "ASUSTEK COMPUTER INC.":return "ASUS";
            case "GIGABYTE":case "GIGABYTE TECHNOLOGY CO., LTD.":return "Gigabyte";
            case "ASROCK":case "ASROCK INC.":return "ASRock";
            default:return "";
        }
    }
    internal static BoardUsb Detect(string vendor,HardwareIds ids,Func<BoardUsb,bool> available,out string report){
        report="";
        if(vendor=="")return null;
        var found=Models.Where(m=>m.Brand==vendor&&ids.Count("USB "+m.Code)>0).ToArray();
        report="Board RGB: "+vendor+" / ";
        if(found.Length==0){report+="no supported USB controller";return null;}
        if(found.Length!=1||ids.Count("USB "+found[0].Code)!=1){report+="multiple controllers, disabled";return null;}
        var board=found[0];
        bool ok=available(board);
        report="Board RGB: "+board.Name+" "+board.Code+(ok?" / experimental USB":" / HID unavailable or ambiguous");
        return ok?board:null;
    }
    internal bool Compatible(ushort[] c){
        if(Brand=="Gigabyte")return c[0]==0xcc&&c[1]==0xff89&&c[4]==64;
        return c[1]>=0xff00&&c[3]==65&&(Brand=="ASUS"||c[2]==65);
    }
    bool ValidHandle(SafeFileHandle h){
        byte[] attr=new byte[12];attr[0]=12;
        IntPtr ptr;
        if(h.IsInvalid||!Nzxt.HidD_GetAttributes(h,attr)||
            BitConverter.ToUInt16(attr,4).ToString("X4")+":"+BitConverter.ToUInt16(attr,6).ToString("X4")!=Code||
            !Nzxt.HidD_GetPreparsedData(h,out ptr))return false;
        try{
            var caps=new ushort[64];
            return Nzxt.HidP_GetCaps(ptr,caps)==0x110000&&Compatible(caps);
        }finally{Nzxt.HidD_FreePreparsedData(ptr);}
    }
    string Find(){
        string prefix=@"\\?\HID#VID_"+Code.Replace(":","&PID_");
        return Nzxt.UniquePath(p=>{
            if(!p.StartsWith(prefix+"#",StringComparison.OrdinalIgnoreCase)&&!p.StartsWith(prefix+"&",StringComparison.OrdinalIgnoreCase))return false;
            using(var h=Nzxt.CreateFile(p,0,3,IntPtr.Zero,3,0,IntPtr.Zero))return ValidHandle(h);
        });
    }
    internal bool Available(){try{return Find()!=null;}catch{return false;}}
    static byte[] Frame(params byte[] bytes){
        var frame=new byte[65];bytes.CopyTo(frame,0);return frame;
    }
    internal List<byte[]> Frames(int effect,int color,int active=0,int swap=0){
        if(effect<0||effect>2||color<0||color>0xffffff)throw new InvalidDataException("Board RGB");
        if(effect==0)color=0;
        byte r=(byte)(color>>16),g=(byte)(color>>8),b=(byte)color,mode=(byte)effect;
        var frames=new List<byte[]>();
        if(Brand=="ASUS"){
            for(int i=0;i<4;i++){
                frames.Add(Frame(0xec,0x35,(byte)(i==0?0:1),0,0,mode));
                var rgb=Frame(0xec,0x36,0,(byte)(1<<i));
                int pos=5+i*3;
                rgb[pos]=r;rgb[pos+1]=g;rgb[pos+2]=b;
                frames.Add(rgb);frames.Add(Frame(0xec,0x3f,0x55));
            }
            frames.Add(Frame(0xec,0x35,0,0,1,5));frames.Add(Frame(0xec,0x3f,0x55));
        }else if(Brand=="Gigabyte"){
            var set=new byte[64];var apply=new byte[64];
            set[0]=apply[0]=0xcc;set[1]=0x20;apply[1]=0x28;
            set[2]=apply[2]=255;
            if(Code=="048D:5711")set[3]=apply[3]=7;
            set[11]=(byte)(mode==2?2:1);set[12]=255;
            set[14]=b;set[15]=g;set[16]=r;
            if(mode==2){set[22]=set[24]=0xe8;set[23]=set[25]=3;set[26]=200;}
            frames.Add(set);frames.Add(apply);
        }else{
            if(active<1||active>255||swap<0||swap>255)throw new InvalidDataException("Polychrome zones");
            for(byte i=0;i<8;i++){
                if((active&(1<<i))==0)continue;
                bool rgb=(swap&(1<<i))!=0;
                frames.Add(Frame(0,0x10,0,i,mode,rgb?r:g,rgb?g:r,b,0xe0,255));
            }
        }
        return frames;
    }
    [DllImport("hid.dll")] static extern bool HidD_SetFeature(SafeFileHandle h,byte[] buffer,int length);
    static byte[] Exchange(FileStream io,byte[] request,bool reply){
        var h=io.SafeFileHandle;
        if(reply&&!Nzxt.HidD_FlushQueue(h))throw new IOException("HID queue");
        if(!io.WriteAsync(request,0,request.Length).Wait(1200)){Nzxt.CancelIoEx(h,IntPtr.Zero);throw new TimeoutException("HID TX");}
        if(!reply)return null;
        var data=new byte[65];
        var read=io.ReadAsync(data,0,data.Length);
        if(!read.Wait(1200)){Nzxt.CancelIoEx(h,IntPtr.Zero);throw new TimeoutException("HID RX");}
        if(read.Result!=65||data[0]!=0)throw new IOException("Polychrome HID");
        return data;
    }
    internal static int Zones(int mask,byte[] sizes){
        if(sizes==null||sizes.Length!=65||mask<1||mask>255)throw new InvalidDataException("Polychrome");
        for(int i=0;i<8;i++)if(sizes[5+i]==0x1e)mask&=~(1<<i);
        return mask;
    }
    internal void Apply(int mode,int color){
        var running=RgbApps.Snapshot();
        if(running==null||Apps.Intersect(running,StringComparer.OrdinalIgnoreCase).Any())throw new IOException(Name+" · RGB busy");
        var path=Find();
        if(path==null)throw new IOException(Name+" · HID ?");
        using(var h=Nzxt.CreateFile(path,0xc0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero)){
            if(!ValidHandle(h))throw new IOException(Name+" · HID");
            if(Brand=="Gigabyte"){
                foreach(var f in Frames(mode,color))if(!HidD_SetFeature(h,f,f.Length))throw new IOException(Name+" · HID feature");
                return;
            }
            using(var io=new FileStream(h,FileAccess.ReadWrite,1,true)){
                bool poly=Brand=="ASRock";
                int mask=0,swap=0;
                if(poly){
                    var sizes=Exchange(io,Frame(0,0x14,0,2),true);
                    swap=Exchange(io,Frame(0,0x14,0,3),true)[5];
                    mask=Zones(Exchange(io,Frame(0,0x14,0,1),true)[5],sizes);
                }
                foreach(var f in Frames(mode,color,mask,swap))Exchange(io,f,poly);
            }
        }
    }
}
