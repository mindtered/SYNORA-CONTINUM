using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;

public sealed class MemoryPreset {
    public int Kind;
    public int[] Colors;
    public void Check(){
        if(Kind<1||Kind>3||Colors==null||Colors.Length<1||Colors.Length>4||
           Colors.Any(c=>c<0||c>0xffffff))throw new InvalidDataException("DDR profile");
    }
}
sealed class MemoryKit {
    internal const int Fury=1,Trident=2,Vengeance=3;
    internal int Kind,Count;
    internal string Name;
    internal bool Enabled;
    internal int All{get{return (1<<Count)-1;}}
    const string Amd=@"PCI\VEN_1022&DEV_790B&";
    internal static MemoryKit Identify(List<string> parts,List<int> kinds,bool amd){
        if(parts.Count==0||parts.Count!=kinds.Count)return null;
        var models=parts.Select(p=>(p??"").Trim().ToUpperInvariant()).Distinct().ToArray();
        if(models.Length!=1){
            if(models.Any(p=>Identify(new List<string>{p},new List<int>{0},false)!=null))
                return new MemoryKit{Name="Mixed DIMM",Count=parts.Count};
            return null;
        }
        var kit=new MemoryKit{Count=parts.Count};string part=models[0];
        if(Regex.IsMatch(part,@"^KF4\d{2}C\d{2}B[BW]\d?A(?:K[24])?/\d{1,3}$|^KF\d{4}C\d{2}D4/\d{1,3}GX$")){
            kit.Kind=Fury;kit.Name="Kingston FURY Beast DDR4";
        }else if(Regex.IsMatch(part,@"^F4-\d{4}C\d{2}[DSQ]?-\d{1,3}GTZRX?$")){
            kit.Kind=Trident;kit.Name="G.SKILL Trident Z RGB DDR4";
        }else if(Regex.IsMatch(part,@"^CMR\d{1,3}GX4M[1248][A-Z]\d{4}C\d{2}W?$")){
            kit.Kind=Vengeance;kit.Name="Corsair Vengeance RGB DDR4";
        }else if(Regex.IsMatch(part,@"^KF[45][0-9A-Z/-]+$"))kit.Name="Kingston FURY";
        else if(Regex.IsMatch(part,@"^F[45]-[A-Z0-9-]+(?:GTZ|GTRG|GTRS|TZ5)[A-Z0-9]*$"))kit.Name="G.SKILL Trident Z";
        else if(Regex.IsMatch(part,@"^(CMW|CMH|CMN)\d+GX[45]M[0-9A-Z]+$"))kit.Name="Corsair Vengeance RGB";
        else return null;
        kit.Enabled=kit.Kind!=0&&amd&&kit.Count<=4&&kinds.All(n=>n==26);
        return kit;
    }
    static bool Conflict(){
        foreach(string name in RgbApps.Memory){
            var list=Process.GetProcessesByName(name);
            foreach(var proc in list)proc.Dispose();
            if(list.Length!=0)return true;
        }
        return false;
    }
    internal static bool Valid(int kind,int count,int mask,int[] colors){
        return kind>=1&&kind<=3&&count>=1&&count<=4&&mask>0&&mask<(1<<count)&&
            colors!=null&&colors.Length==4&&colors.All(c=>c>=0&&c<=0xffffff);
    }
    // Called only inside the elevated helper. Rebuild the allowlist from the current inventory.
    internal static int Execute(int kind,int count,int mask,int[] colors){
        if(!Valid(kind,count,mask,colors))return 40;
        var parts=new List<string>();var types=new List<int>();int buses=0;
        Core.Query("SELECT PartNumber,SMBIOSMemoryType FROM Win32_PhysicalMemory",r=>{
            parts.Add(Convert.ToString(r["PartNumber"]));types.Add(Convert.ToInt32(r["SMBIOSMemoryType"]));
        });
        Core.Query("SELECT PNPDeviceID FROM Win32_PnPEntity WHERE Present=True AND PNPClass='System'",r=>{
            if(Convert.ToString(r["PNPDeviceID"]).StartsWith(Amd,StringComparison.OrdinalIgnoreCase))buses++;
        });
        var match=Identify(parts,types,buses==1);
        if(match==null||!match.Enabled||match.Kind!=kind||match.Count!=count)return 40;
        if(Conflict())return 41;
        new Ene().ApplyKit(match,mask,colors);
        return 0;
    }
    internal static bool Signature(int kind,Func<int,int> get){
        if(kind==Vengeance)return get(0xa6)==0xba&&get(0xa7)==0xba;
        if(kind!=Fury)return false;
        for(int j=0;j<4;j++)if(get(1+j)!="FURY"[j])return false;
        int model=get(6);return model==0x21||model==0x23;
    }
    internal static void Static(int kind,int rgb,int count,Action<int,int> put){
        if(rgb<0||rgb>0xffffff||count<1||count>4)throw new InvalidDataException();
        int r=rgb>>16,g=(rgb>>8)&255,b=rgb&255;
        switch(kind){
            case Fury:
                put(8,0x53);
                try{
                    put(9,0);put(12,1);put(13,0);put(14,0);
                    put(0x30,1);put(0x31,r);put(0x32,g);put(0x33,b);
                    put(0x20,100);put(0x27,count);
                }finally{put(8,0x44);}
                break;
            case Vengeance:
                put(0xa4,0);put(0xb0,r);put(0xb1,g);put(0xb2,b);
                put(0xa7,1);put(0xa6,0);
                break;
            case Trident:
                put(0x8020,0);
                for(int i=0;i<5;i++){
                    int reg=0x8010+3*i;put(reg,r);put(reg+1,b);put(reg+2,g);
                }
                put(0x8021,1);put(0x80a0,1);
                break;
            default:throw new InvalidDataException();
        }
    }
}
partial class Ene {
    int ByteAt(int reg){return (int)Call(Transfer,address,1,reg,2,0)&255;}
    int FuryAt(int reg){
        int value=(int)Call(Transfer,address,1,reg,3,0);
        Thread.Sleep(10);return (value>>8)&255;
    }
    // Read only the DDR4 header on the current page. Never switch SPD pages or write SPD.
    int[] Slots(int count){
        var slots=new List<int>();
        for(int i=0;i<8;i++){
            address=0x50+i;
            try{if(ByteAt(2)!=12||(ByteAt(3)&15)!=2)throw new InvalidDataException("DDR4 UDIMM");}
            catch(Absent){continue;}
            slots.Add(i);
        }
        if(slots.Count!=count)throw new InvalidDataException("DDR4 count");
        return slots.ToArray();
    }
    internal void ApplyKit(MemoryKit kit,int mask,int[] colors){
        if(!kit.Enabled||!MemoryKit.Valid(kit.Kind,kit.Count,mask,colors))throw new InvalidDataException();
        trident=kit.Kind==MemoryKit.Trident;
        WithBus(delegate{
            int[] slots=Slots(kit.Count);
            if(trident){
                Prepare(Present,Assign,kit.Count);
                for(int i=0;i<kit.Count;i++){address=First+i;Verify();}
            }else{
                // Require a passive signature from every module before any lighting transaction.
                foreach(int slot in slots){
                    address=0x58+slot;
                    if(!MemoryKit.Signature(kit.Kind,kit.Kind==MemoryKit.Fury?(Func<int,int>)FuryAt:ByteAt))
                        throw new InvalidDataException("DDR signature");
                }
            }
            for(int i=0;i<kit.Count;i++){
                if((mask&(1<<i))==0)continue;
                address=trident?First+i:0x58+slots[i];
                MemoryKit.Static(kit.Kind,colors[i],kit.Count,(reg,value)=>{
                    if(trident)Write(reg,value);
                    else{
                        Call(Transfer,address,0,reg,2,value);
                        if(kit.Kind==MemoryKit.Fury)Thread.Sleep(10);
                    }
                });
                if(trident){
                    Thread.Sleep(25);
                    if(Read(0x8021)!=1)throw new IOException("DDR mode");
                }
            }
        });
    }
}
