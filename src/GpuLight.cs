using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Collections.Generic;

// NVIDIA nvapi.h, ClientIllumZones V1. Only the illumination API, no raw bus access.
sealed class GpuLight {
    const int Max=32,InfoHead=72,InfoStride=140,Head=76,Stride=200;
    internal readonly string Brand;
    internal readonly int[] Zones;
    internal readonly uint Device,Sub;
    readonly byte[] layout;
    readonly Dictionary<int,byte[]> saved=new Dictionary<int,byte[]>();
    internal static readonly string[][] Conflicts={
        new[]{"LightingService","LightingService32","Aura","GPU-Tweak-III"},
        new[]{"RGBFusion","RGBFusionService","GvLedService","AORUS"},
        new[]{"LEDKeeper","LEDKeeper2","LightKeeperService","MysticLight"},
        new[]{"ThunderMaster","ThPanel"}
    };
    internal readonly string[] Apps;
    static int Vendor(uint sub){
        switch(sub&65535){case 0x1043:return 0;case 0x1458:return 1;case 0x1462:return 2;case 0x1569:return 3;default:return -1;}
    }
    static int Num(byte[] b,int at){return BitConverter.ToInt32(b,at);}
    static void Check(bool ok){if(!ok)throw new InvalidDataException("NVAPI · illumination");}
    static byte[] Packet(bool info){
        var b=new byte[info?InfoHead+Max*InfoStride:Head+Max*Stride];
        BitConverter.GetBytes(0x10000|b.Length).CopyTo(b,0);return b;
    }
    GpuLight(uint device,uint sub,byte[] info,byte[] control){
        int v=Vendor(sub);
        Check(v>=0&&(device&65535)==0x10de);
        Brand=new[]{"ASUS","Gigabyte","MSI","Palit"}[v];
        Apps=Conflicts[v].Concat(new[]{"SignalRgb","OpenRGB"}).ToArray();
        Device=device;Sub=sub;layout=info;
        int n=Num(info,4);
        Check(n>=0&&n<=Max&&Num(control,8)==n&&Num(control,4)==0);
        var zones=new List<int>();
        for(int i=0;i<n;i++){
            int t=Num(info,InfoHead+i*InfoStride);
            Check(t==Num(control,Head+i*Stride));
            if(t==1||t==3)zones.Add(i);
        }
        Zones=zones.ToArray();
    }
    internal int Location(int i){return Num(layout,InfoHead+i*InfoStride+8);}
    internal bool White(int i){return Num(layout,InfoHead+i*InfoStride)==3;}
    internal bool CanUndo(int zone){return Targets(zone).All(saved.ContainsKey);}
    int[] Targets(int zone){
        Check(Zones.Length>0&&(zone==-1||Zones.Contains(zone)));
        return zone==-1?Zones:new[]{zone};
    }
    // Preserve all unselected zones, including fixed-color and single-color lights.
    byte[] Edit(byte[] state,int zone,int color,int level,int white,bool restore){
        Check(color>=0&&color<=0xffffff&&level>=0&&level<=100&&white>=0&&white<=255);
        var next=(byte[])state.Clone();
        foreach(int i in Targets(zone)){
            int p=Head+i*Stride;
            if(restore){Check(saved.ContainsKey(i));saved[i].CopyTo(next,p);continue;}
            Array.Clear(next,p+4,Stride-4);
            next[p+8]=(byte)(color>>16);next[p+9]=(byte)(color>>8);next[p+10]=(byte)color;
            if(White(i))next[p+11]=(byte)white;
            next[p+(White(i)?12:11)]=(byte)level;
        }
        return next;
    }
    [DllImport("nvapi64.dll",EntryPoint="nvapi_QueryInterface",ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern IntPtr Query(uint id);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Lifecycle();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Enumerate([Out]IntPtr[] handles,out int count);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Identity(IntPtr h,out uint dev,out uint sub,out uint rev,out uint ext);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int ZoneApi(IntPtr h,[In,Out]byte[] packet);
    static T Api<T>(uint id)where T:class{
        var ptr=Query(id);Check(ptr!=IntPtr.Zero);
        return (T)(object)Marshal.GetDelegateForFunctionPointer(ptr,typeof(T));
    }
    static void Session(Action<IntPtr,uint,uint> action){
        var end=Api<Lifecycle>(0xd22bdd7e);
        Check(Api<Lifecycle>(0x0150e828)()==0);
        try{
            int n;var list=new IntPtr[64];uint d,s,r,x;
            Check(Api<Enumerate>(0xe5ac921f)(list,out n)==0&&n==1&&list[0]!=IntPtr.Zero);
            Check(Api<Identity>(0x2ddfb66e)(list[0],out d,out s,out r,out x)==0);
            action(list[0],d,s);
        }finally{end();}
    }
    static byte[] Read(IntPtr h,bool info){
        var b=Packet(info);
        Check(Api<ZoneApi>(info?0x4b81241bu:0x3dbf5764u)(h,b)==0);
        Check(Num(b,0)==(0x10000|b.Length));
        return b;
    }
    internal static GpuLight Detect(out string report){
        GpuLight found=null;string model="";string note="driver unavailable or multiple GPUs";
        try{
            Session((h,d,s)=>{
                model=" / PCI SUBSYS "+s.ToString("X8");
                if(Vendor(s)<0){note="unsupported GPU vendor";return;}
                note="illumination unavailable";
                var info=Read(h,true);
                note="no RGB/RGBW zones";
                if(Num(info,4)==0)return;
                note="control unavailable";
                var candidate=new GpuLight(d,s,info,Read(h,false));
                if(candidate.Zones.Length==0){note="no RGB/RGBW zones";return;}
                Api<ZoneApi>(0x197d065e);
                note=candidate.Brand+" / NVAPI RGB zones: "+candidate.Zones.Length+" / experimental";
                found=candidate;
            });
        }catch(Exception){found=null;note="NVAPI illumination unavailable";}
        report="GPU RGB: "+note+model;
        return found;
    }
    internal void Apply(int zone,int color,int level,int white,bool restore){
        var running=RgbApps.Snapshot();
        if(running==null||Apps.Intersect(running,StringComparer.OrdinalIgnoreCase).Any())throw new IOException(Brand+" · RGB busy");
        Session((h,d,s)=>{
            Check(d==Device&&s==Sub&&layout.SequenceEqual(Read(h,true)));
            var current=Read(h,false);
            Check(new GpuLight(d,s,layout,current).Zones.SequenceEqual(Zones));
            var next=Edit(current,zone,color,level,white,restore);
            foreach(int i in Targets(zone))if(!saved.ContainsKey(i))saved[i]=current.Skip(Head+i*Stride).Take(Stride).ToArray();
            Check(Api<ZoneApi>(0x197d065e)(h,next)==0);
            var actual=Read(h,false);
            Check(Num(actual,8)==Num(current,8));
            foreach(int i in Targets(zone)){
                int p=Head+i*Stride;
                int length=Num(next,p+4)==0?(White(i)?13:12):Stride;
                Check(next.Skip(p).Take(length).SequenceEqual(actual.Skip(p).Take(length)));
            }
            if(restore)foreach(int i in Targets(zone))saved.Remove(i);
        });
    }
    internal static GpuLight Fixture(uint sub){
        var info=Packet(true);var state=Packet(false);
        info[4]=state[8]=3;
        for(int i=0;i<3;i++){
            info[InfoHead+i*InfoStride]=state[Head+i*Stride]=(byte)(i+1);
            info[InfoHead+i*InfoStride+8]=(byte)(i*6);
        }
        return new GpuLight(0x248410de,sub,info,state);
    }
    internal static void Test(){
        foreach(uint sub in new uint[]{0x1043,0x1458,0x1462,0x1569}){
            var gpu=Fixture(sub);
            Check(gpu.Zones.SequenceEqual(new[]{0,2})&&gpu.White(2)&&gpu.Location(2)==12);
            var b=Packet(false);b[8]=3;b[Head]=1;b[Head+Stride]=2;b[Head+2*Stride]=3;
            b[Head+Stride+8]=77;
            var a=gpu.Edit(b,-1,0xff006a,75,18,false);
            Check(a[Head+8]==255&&a[Head+10]==106&&a[Head+11]==75&&a[Head+Stride+8]==77);
            Check(a[Head+2*Stride+11]==18&&a[Head+2*Stride+12]==75);
            gpu.saved[2]=b.Skip(Head+2*Stride).Take(Stride).ToArray();
            Check(gpu.Edit(a,2,0,0,0,true).SequenceEqual(gpu.Edit(b,0,0xff006a,75,0,false)));
            Check(!gpu.CanUndo(-1)&&gpu.CanUndo(2));
            Check(RgbApps.Match(new[]{"OpenRGB"},false,false,false,false,null,gpu).Contains("GPU"));
            foreach(int invalid in new[]{1,-2,32}){
                try{gpu.Edit(b,invalid,0,0,0,false);throw new Exception("Invalid GPU zone");}catch(InvalidDataException){}
            }
            b[8]=33;
            try{new GpuLight(gpu.Device,sub,gpu.layout,b);throw new Exception("Invalid count");}catch(InvalidDataException){}
        }
        Check(Vendor(0xffff)<0);
    }
}
