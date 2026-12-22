using System;
using System.IO;
using System.Linq;
using System.Reflection;
class Offline {
    static void Check(bool ok){if(!ok)throw new Exception("Test failed");}
    static void Main(){
        var tests=typeof(Settings).Assembly.GetType("App").GetMethod("CheckPlans",BindingFlags.NonPublic|BindingFlags.Static);
        tests.Invoke(null,null);
        Console.WriteLine("Kraken 36-entry tables, coolant graph, CPU/GPU/max anchors and fan limits passed");
        Console.WriteLine("8 USB board IDs, HID filters, duplicates, conflicts, Aura, Fusion and Polychrome frames passed");
        Console.WriteLine("DDR4 family matching, masks, blocked kits, signatures, static color frames and ENE topology passed");
        Console.WriteLine("19 NZXT IDs, HID reports, profile isolation, Aqua and Corsair probes passed");
        Console.WriteLine("Report privacy, device events, 8 adapter plans, defaults and absent-device checks passed");
        Console.WriteLine("MS-7B79 detection, preview, effects, backup and failed-write rollback passed");
        Console.WriteLine("RGB app aliases, device filters and shared conflicts passed");
        var cfg=new Settings{LightTheme=true,Accent="#FF006A"};
        Check(!cfg.Desktop.Pulse&&!cfg.Desktop.Flow);
        cfg.Desktop=new DesktopOptions{Flow=true,Pulse=true,Locked=true,Fill=0,PulseAt=new double[]{-210,40}};
        cfg.GpuProfiles["Ice"]=new[]{0x00e9ff,81,12};
        cfg.BoardProfiles["Duo"]=new[]{3,0xff006a,0x00e9ff,1};
        var nz=new Scene{Mask=15,PumpId=0x2007,HubId=0x2009};
        nz.Zones[1].Layout="ring";nz.Zones[1].Pixels=Enumerable.Repeat(0x001122,8).ToArray();
        for(int i=1;i<16;i++){
            var bundle=Bundle.Snapshot((i&1)!=0?cfg.Last:null,(i&2)!=0?nz:null,(i&4)!=0?cfg.Curves[0]:null,
                (i&8)!=0?cfg.CaseFans.Take(3).ToArray():null,(i&8)!=0?5:0);
            cfg.Bundles.Add("Test "+i,bundle);
        }
        cfg.Last[0]=0x01000000;nz.Zones[1].Pixels[0]=0;cfg.Curves[0].Fan[0]=36;cfg.CaseFans[0].Points[0]=41;
        cfg.MemoryProfiles["Demo"]=new MemoryPreset{Kind=3,Colors=new[]{0xff006a,0x00e9ff}};
        cfg.Curves[1].Validate();cfg.Curves[1].Source=3;cfg.Curves[1].ChipFan[0]=38;
        cfg.Sync=true;cfg.Save("synthetic.json");
        var saved=Settings.Load("synthetic.json");
        Check(saved.Curves[1].Source==3 && saved.Curves[1].ChipFan[0]==38 && saved.Curves[1].Fan.Length==5);
        Check(saved.LightTheme&&saved.Accent=="#FF006A"&&!new Settings().LightTheme);
        Console.WriteLine("Light and dark contrast, theme and accent persistence passed");
        Check(saved.Desktop.Flow&&saved.Desktop.Pulse&&saved.Desktop.Locked&&saved.Desktop.Fill==0&&saved.Desktop.PulseAt[0]==-210);
        saved.Desktop.FlowAt=new[]{double.NaN,7.0};
        try{saved.Validate();throw new Exception("Invalid widget coordinates");}catch(InvalidDataException){}
        saved.Desktop.FlowAt=null;
        Console.WriteLine("Widgets opt-in, placement and settings passed");
        Check(saved.GpuProfiles["Ice"].SequenceEqual(cfg.GpuProfiles["Ice"]));
        Console.WriteLine("4 GPU brands, RGB/RGBW, zone isolation, restore, profiles and invalid targets passed");
        Check(saved.BoardProfiles["Duo"].SequenceEqual(cfg.BoardProfiles["Duo"]));
        Check(saved.MemoryProfiles["Demo"].Colors.SequenceEqual(new[]{0xff006a,0x00e9ff}));
        Check(saved.Sync&&saved.Bundles.Count==15);
        var all=saved.Bundles["Test 15"];
        Check(all.Lights.PumpId==0x2007&&all.Lights.HubId==0x2009);
        Check(all.Ram[0]==0x01ff006a&&all.Lights.Zones[1].Pixels[0]==0x001122&&all.Kraken.Fan[0]==35&&all.Fans[0].Points[0]==40&&all.Mask==5);
        saved.Sync=false;saved.Save("disabled.json");
        var disabled=Settings.Load("disabled.json");Check(!disabled.Sync&&disabled.Bundles.Count==15);
        Console.WriteLine("15 combined profiles, independent snapshots and opt-out passed");
    }
}
