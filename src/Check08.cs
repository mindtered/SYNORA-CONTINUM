using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
partial class App {

    internal static void CheckPlans(){
        for(int i=0;i<8;i++){
            var plan=Core.Plan((i&1)!=0,(i&2)!=0,(i&4)!=0?"mock":null).ToArray();
            Assert06(plan.Count(a=>a is WindowsSensors)==1&&plan.Any(a=>a is Nvidia)==((i&1)!=0)&&plan.Any(a=>a is Kraken)==((i&2)!=0)&&plan.Any(a=>a is SensorBridge)==((i&4)!=0),"discovery");
        }
        var config=new Settings();Assert06(!config.Sync&&config.Bundles.Count==0,"default");
        new Bundle{Ram=config.Last}.Require(true,false,false);
        try{new Bundle{Kraken=new Cooling()}.Require(true,false,false);throw new Exception("absent");}catch(IOException){}
        try{new Bundle{Fans=config.CaseFans.Take(3).ToArray(),Mask=8}.Validate();throw new Exception("mask");}catch(InvalidDataException){}
        try{new Bundle().Validate();throw new Exception("empty");}catch(InvalidDataException){}
    }
}
