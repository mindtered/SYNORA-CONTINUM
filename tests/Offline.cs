using System;
using System.IO;
using System.Linq;
using System.Reflection;
class Offline {
    static void Check(bool ok){if(!ok)throw new Exception("Test failed");}
    static void Main(){
        var tests=typeof(Settings).Assembly.GetType("App").GetMethod("CheckPlans",BindingFlags.NonPublic|BindingFlags.Static);
        tests.Invoke(null,null);
        Console.WriteLine("8 adapter plans, defaults and absent-device checks passed");
        var cfg=new Settings();
        var nz=new Scene{Mask=15};
        nz.Zones[1].Layout="ring";nz.Zones[1].Pixels=Enumerable.Repeat(0x001122,8).ToArray();
        for(int i=1;i<16;i++){
            var bundle=Bundle.Snapshot((i&1)!=0?cfg.Last:null,(i&2)!=0?nz:null,(i&4)!=0?cfg.Curves[0]:null,
                (i&8)!=0?cfg.CaseFans.Take(3).ToArray():null,(i&8)!=0?5:0);
            cfg.Bundles.Add("Test "+i,bundle);
        }
        cfg.Last[0]=0x01000000;nz.Zones[1].Pixels[0]=0;cfg.Curves[0].Fan[0]=39;cfg.CaseFans[0].Points[0]=41;
        cfg.Sync=true;cfg.Save("synthetic.json");
        var saved=Settings.Load("synthetic.json");
        Check(saved.Sync&&saved.Bundles.Count==15);
        var all=saved.Bundles["Test 15"];
        Check(all.Ram[0]==0x01ff006a&&all.Lights.Zones[1].Pixels[0]==0x001122&&all.Kraken.Fan[0]==35&&all.Fans[0].Points[0]==40&&all.Mask==5);
        saved.Sync=false;saved.Save("disabled.json");
        var disabled=Settings.Load("disabled.json");Check(!disabled.Sync&&disabled.Bundles.Count==15);
        Console.WriteLine("15 combined profiles, independent snapshots and opt-out passed");
    }
}

