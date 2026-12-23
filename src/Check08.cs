using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
partial class App {

    static void RejectHardware(Action action){
        try{action();}catch(InvalidDataException){return;}catch(IOException){return;}
        throw new Exception("Unsupported operation accepted");
    }
    static void CheckHardwareFamilies(){
        var pumps=new[]{0x170e,0x1715,0x2007,0x2014,0x3008,0x300c,0x300e,0x3012,0x3014};
        var hubs=new[]{0x2006,0x200d,0x200f,0x2009,0x200e,0x2010,0x2011,0x2019,0x201f,0x2020};
        var light=new Light{Color=0x123456};
        foreach(int p in pumps.Concat(hubs)){
            var ids=new HardwareIds();
            string path=@"USB\VID_1E71&PID_"+p.ToString("X4");
            ids.Record(path+@"\X");
            bool hub=hubs.Contains(p);
            Assert06(ids.Single(hub)==p&&ids.Single(!hub)==0,"role");
            Assert06(Nzxt.Matches(@"\\?\hid#vid_1e71&pid_"+p.ToString("x4")+"#x",p),"HID path");
            Assert06(Nzxt.Descriptor(p,64,p==0x170e||p==0x1715?65:64)&&!Nzxt.Descriptor(p,63,64),"descriptor");
            ids.Record(path+@"\Y");Assert06(ids.Single(hub)==0,"duplicate");
            if(p==0x170e||p==0x1715)Assert06(Nzxt.Frame(p,2,light).Length==65,"legacy");
            else if(p==0x2007||p==0x2014){
                var frame=Nzxt.Frame(p,1,light);
                Assert06(frame.Take(10).SequenceEqual(new byte[]{42,4,4,4,0,50,0,52,18,86})&&frame[58]==1,"logo");
                Assert06(Nzxt.Frame(p,2,light)[58]==8,"ring");
            }else if(hubs.Take(6).Contains(p))Assert06(Nzxt.Frame(p,1,light)[0]==40,"hub");
            else RejectHardware(()=>Nzxt.Frame(p,1,light));
            var status=new byte[64];status[0]=0x75;status[15]=31;status[16]=5;
            status[17]=0xd0;status[18]=7;status[23]=0xe8;status[24]=3;
            var sample=new Sample();
            bool modern=pumps.Skip(2).Contains(p);
            Assert06(Nzxt.DecodeModern(p,status,sample)==modern,"status role");
            if(modern)Assert06(sample["liquid"]==31.5&&sample["pump"]==2000&&
                (Catalog.X3(p)?!sample.ContainsKey("radiator"):sample["radiator"]==1000),"RPM");
            status[16]=255;Assert06(!Nzxt.DecodeModern(p,status,new Sample()),"sensor fault");
            status[16]=0;status[0]=0x11;Assert06(!Nzxt.DecodeModern(p,status,new Sample()),"firmware packet");
        }
        var many=new HardwareIds();
        foreach(int p in hubs.Concat(pumps))many.Record(@"USB\VID_1E71&PID_"+p.ToString("X4")+@"\Y");
        Assert06(many.Single(true)==0&&many.Single(false)==0&&!Nzxt.Descriptor(0x9999,64,64),"ambiguous family");
        var x3=new Core(0x2007,0x2009);
        var scene=new Scene{Mask=15};
        scene.CheckHardware(new Core(0x170e,0x2006));
        RejectHardware(()=>scene.CheckHardware(x3));
        scene.Bind(x3);scene.Copy().CheckHardware(x3);
        RejectHardware(()=>scene.CheckHardware(new Core(0x2007,0x2011)));
        RejectHardware(()=>new Bundle{Kraken=new Cooling()}.Require(x3));
        var fans=new Bundle{Fans=CaseCurve.Defaults().Take(3).ToArray(),Mask=1,ControllerId=0x2009};
        fans.Require(x3);RejectHardware(()=>fans.Require(new Core(0,0x2006)));
        foreach(string code in new[]{"0C70:F00A","0C70:F010","0C70:F00E","0C70:F011","0C70:F00D"}){
            var record=new byte[SensorSnapshot.Length(code)];
            RejectHardware(()=>SensorSnapshot.Aqua(code,record));
            record[0]=1;Assert06(SensorSnapshot.Aqua(code,record).Contains("°C"),"temperature");
        }
        var aqua=new byte[220];aqua[0]=1;aqua[52]=10;aqua[53]=40;aqua[54]=127;aqua[55]=255;aqua[120]=4;aqua[121]=176;
        string decoded=SensorSnapshot.Aqua("0C70:F00D",aqua);
        Assert06(decoded.Contains("26 °C")&&decoded.Contains("1200 RPM")&&!decoded.Contains("T2"),"Quadro");
        RejectHardware(()=>SensorSnapshot.Aqua("0C70:F011",aqua));
        RejectHardware(()=>SensorSnapshot.Request(0x23,0));
        RejectHardware(()=>SensorSnapshot.Request(0x21,6));
        Assert06(SensorSnapshot.Request(0x21,5).Take(3).SequenceEqual(new byte[]{0,33,5}),"Commander request");
    }
    internal static void CheckMemoryKits(){
        var models=new[]{"KF432C16BBAK2/32","F4-3200C16D-16GTZR","CMR16GX4M2C3200C16"};
        for(int p=0;p<models.Length;p++){
            for(int n=1;n<=4;n++){
                var parts=Enumerable.Repeat(models[p],n).ToList();
                var types=Enumerable.Repeat(26,n).ToList();
                var kit=MemoryKit.Identify(parts,types,true);
                Assert06(kit.Enabled&&kit.Kind==p+1&&kit.Count==n,"DDR4 family");
                Assert06(!MemoryKit.Identify(parts,types,false).Enabled,"no bus");
                types[0]=34;Assert06(!MemoryKit.Identify(parts,types,true).Enabled,"wrong generation");
                for(int mask=0;mask<=16;mask++)
                    Assert06(MemoryKit.Valid(p+1,n,mask,new int[4])==(mask>0&&mask<(1<<n)),"DDR4 mask");
            }
        }
        foreach(string model in new[]{"KF560C36BBEAK2-32","F5-6000J3038F16GX2-TZ5NR","CMW16GX4M2C3200C16","CMH32GX5M2B6000C30","KF432C16BBK2/32","F4-3200C16D-16GTZ","CMK16GX4M2B3200C16"}){
            var kit=MemoryKit.Identify(new[]{model}.ToList(),new[]{26}.ToList(),true);
            Assert06(kit==null||!kit.Enabled,"inventory only");
        }
        Assert06(MemoryKit.Identify(new[]{"KF560C36BBEAK2-32"}.ToList(),new[]{34}.ToList(),true).Name=="Kingston FURY","Kingston DDR5 inventory");
        Assert06(!MemoryKit.Identify(models.ToList(),new[]{26,26,26}.ToList(),true).Enabled,"mixed");
        Assert06(!MemoryKit.Valid(1,2,1,new[]{-1,0,0,0})&&!MemoryKit.Valid(4,4,1,new int[4]),"invalid DDR payload");
        Assert06(MemoryKit.Signature(1,i=>i==6?0x23:(int)"FURY"[i-1])&&!MemoryKit.Signature(1,i=>i==6?0x10:(int)"FURY"[i-1]),"FURY signature");
        Assert06(MemoryKit.Signature(3,i=>0xba)&&!MemoryKit.Signature(3,i=>i==0xa7?0xff:0xba),"CMR signature");
        var pairs=new System.Collections.Generic.List<int>();
        Action<int,int> put=(reg,v)=>pairs.Add((reg<<8)|v);
        MemoryKit.Static(1,0x123456,2,put);
        Assert06(pairs.First()==0x853&&pairs.Last()==0x844&&pairs.Contains(0x3112)&&pairs.Contains(0x3234)&&pairs.Contains(0x3356),"Fury static");
        pairs.Clear();
        RejectHardware(()=>MemoryKit.Static(1,1,1,(r,v)=>{if(r==9)throw new IOException();put(r,v);}));
        Assert06(pairs.Last()==0x844,"Fury cleanup");
        pairs.Clear();MemoryKit.Static(2,0x123456,2,put);
        Assert06(pairs.Count==18&&pairs[1]==0x801012&&pairs[2]==0x801156&&pairs[3]==0x801234&&pairs.Last()==0x80a001,"Trident static");
        pairs.Clear();MemoryKit.Static(3,0x123456,2,put);
        Assert06(pairs.SequenceEqual(new[]{0xa400,0xb012,0xb134,0xb256,0xa701,0xa600}),"Vengeance static");
        var occupied=new System.Collections.Generic.HashSet<int>{0x77};
        Ene.Prepare(occupied.Contains,(slot,target)=>occupied.Add(target),2);
        Assert06(occupied.SetEquals(new[]{0x70,0x71,0x77}),"two module ENE");
        RejectHardware(()=>Ene.Prepare(a=>a==0x71,(s,t)=>{throw new Exception("gap");},2));
        RejectHardware(()=>new MemoryPreset{Kind=1,Colors=new[]{0x1000000}}.Check());
    }
    internal static void CheckBoardLighting(){
        const string vendor="Micro-Star International Co., Ltd.",product="X470 GAMING PRO MAX (MS-7B79)";
        Assert06(MsiBoard.Matches(vendor,product,"4.0")&&!MsiBoard.Matches(vendor,product,"3.0")&&
            !MsiBoard.Matches(vendor,"X470 GAMING PLUS (MS-7B79)","4.0")&&!MsiBoard.Matches("Other",product,"4.0"),"MSI allowlist");
        int value;
        Assert06(ParseBoardColor("#FF006A",out value)&&MsiBoard.Color(value)==0xff0066&&!ParseBoardColor("#123",out value),"board color");
        var original=Enumerable.Range(1,17).Select(i=>(byte)(i*11)).ToArray();
        var state=(byte[])original.Clone();var backup=new MsiBoard.Backup();
        Func<byte[]> read=()=>(byte[])state.Clone();int writes=0;
        Action<int,byte> put=(i,v)=>{writes++;state[i]=v;};
        Assert06(backup.Change(-1,0,0,1,read,put)==0&&backup.Change(-2,0,0,1,read,put)==44&&writes==0,"probe");
        Assert06(backup.Change(4,0,0,1,read,put)==40&&backup.Change(1,-1,0,1,read,put)==40&&writes==0,"invalid command");
        Assert06(backup.Change(1,0xff006a,0,1,read,put)==0&&state[2]==255&&state[6]==0&&state[10]==102,"static");
        Assert06(backup.Change(2,0x00ffff,0,1,read,put)==0&&(state[1]&15)==8,"breathing");
        Assert06(backup.Change(3,0xff0000,0x00ff00,2,read,put)==0&&(state[2]&15)==15&&(state[8]&15)==15&&state[14]==15,"dual");
        Assert06(backup.Change(0,0,0,1,read,put)==0&&(state[1]&15)==1,"off");
        Assert06(backup.Change(-2,0,0,0,read,put)==0&&state.SequenceEqual(original),"restore");
        bool fail=true;
        Assert06(backup.Change(1,0xff0000,0,0,read,(i,v)=>{
            if(i==6&&fail){fail=false;throw new IOException();}
            put(i,v);
        })==45&&state.SequenceEqual(original),"rollback");
        Assert06(backup.Change(1,0,0,0,read,(i,v)=>{throw new IOException();})==46,"rollback failure");
    }
    static void CheckUsbBoards(){
        Assert06(BoardUsb.Vendor("ASUSTeK COMPUTER INC.")=="ASUS"&&BoardUsb.Vendor("Gigabyte Technology Co., Ltd.")=="Gigabyte"&&
            BoardUsb.Vendor("ASRock")=="ASRock"&&BoardUsb.Vendor("ASUS clone")=="","vendor");
        foreach(var m in BoardUsb.Models){
            string report;
            var ids=new HardwareIds();
            string path=@"USB\VID_"+m.Code.Replace(":","&PID_")+@"\PRIVATE";
            ids.Record(path);
            Assert06(BoardUsb.Detect(m.Brand,ids,b=>b==m,out report)==m&&!report.Contains("PRIVATE"),"board report");
            Assert06(BoardUsb.Detect("other",ids,b=>true,out report)==null&&BoardUsb.Detect(m.Brand,ids,b=>false,out report)==null,"descriptor gate");
            ids.Record(path+"2");
            Assert06(BoardUsb.Detect(m.Brand,ids,b=>true,out report)==null,"duplicate board");
            Assert06(!m.Compatible(new ushort[5])&&!m.Compatible(new ushort[]{6,1,65,65,64}),"unrelated HID");
            Assert06(RgbApps.Match(new[]{"OpenRGB"},false,false,false,false,m)==m.Brand+" · OpenRGB","board conflict");
            RejectHardware(()=>m.Frames(3,0));
            RejectHardware(()=>m.Frames(1,0x1000000));
            var packets=m.Frames(2,0x123456,5,4);
            var off=m.Frames(0,0x123456,1);
            Assert06(off.SelectMany(f=>f).All(v=>v!=0x56),"off");
            if(m.Brand=="Gigabyte"){
                Assert06(m.Compatible(new ushort[]{0xcc,0xff89,0,0,64})&&packets.Count==2&&packets.All(f=>f.Length==64&&f[0]==0xcc&&
                    f[2]==255&&f[3]==(m.Code=="048D:5711"?7:0))&&packets[1][1]==0x28&&packets[0][11]==2&&
                    packets[0].Skip(14).Take(3).SequenceEqual(new byte[]{0x56,0x34,0x12}),"Fusion frames");
            }else if(m.Brand=="ASUS"){
                Assert06(m.Compatible(new ushort[]{1,0xff72,65,65,0})&&packets.Count==14&&packets.All(f=>f.Length==65&&f[0]==0xec)
                    &&packets[0][5]==2&&packets[10][3]==8&&packets[10][14]==0x12&&packets[13][1]==0x3f,"Aura frames");
            }else{
                var sizes=new byte[65];sizes[6]=0x1e;
                Assert06(m.Compatible(new ushort[]{1,0xff00,65,65,0})&&BoardUsb.Zones(7,sizes)==5&&packets.Count==2&&
                    packets.All(f=>f.Length==65&&f[1]==0x10)&&packets[0][5]==0x34&&packets[1][3]==2&&packets[1][5]==0x12,"Polychrome zones");
                RejectHardware(()=>m.Frames(1,0,0));
            }
        }
    }
    static void CheckScales(){
        foreach(var c in CaseCurve.Defaults())for(int src=0;src<3;src++){
            c.Source=src;
            var expected=src==1?new[]{40,50,60,70,80}:new[]{35,45,60,70,80};
            Assert06(c.Temps.SequenceEqual(expected),"case scale");
            int last=0;
            for(int t=10;t<=100;t++){
                var s=new Sample{{"cpuT",src==1?100:t},{"gpuT",src==0?100:t}};
                int duty=c.Target(s);
                Assert06(duty>=last&&duty<=100&&(t>expected[0]||duty==c.Points[0])&&(t<80||duty==100),"fan bounds");
                int ix=Array.IndexOf(expected,t);if(ix>=0)Assert06(duty==c.Points[ix],"fan anchor");
                last=duty;
            }
            Assert06(c.Target(new Sample())==-1,"missing sensors");
            if(src==2)Assert06(c.Target(new Sample{{"cpuT",36},{"gpuT",80}})==100,"hotter");
        }
        foreach(var c in Settings.Defaults().Select(v=>v.Copy()))foreach(var a in new[]{c.Fan,c.Pump}){
            int last=0;
            for(int i=0;i<36;i++){
                int t=Cooling.Temp(i),duty=Cooling.At(a,t);
                Assert06(t==(i<30?20+i:50+2*(i-30))&&duty>=last&&duty<=100&&(t>30||duty==a[0])&&(t<50||duty==100),"Kraken table");
                last=duty;
            }
            for(int i=0;i<Cooling.Degrees.Length;i++)Assert06(Cooling.At(a,Cooling.Degrees[i])==a[i],"liquid anchor");
        }
        foreach(var axis in new[]{Cooling.Degrees,Cooling.Chip})
            for(int i=0;i<axis.Length;i++)Assert06(axis[i]==30+i*5,"five degree spacing");
        foreach(int source in new[]{0,1,2,3}){
            var c=Settings.Defaults()[0].Copy();c.Source=source;
            var fan=source==0?c.Fan:c.ChipFan;
            var pump=source==0?c.Pump:c.ChipPump;
            var other=(source==0?c.ChipPump:c.Pump).ToArray();
            c.CopyChannel(true);c.Validate();
            Assert06(pump.SequenceEqual(fan.Select(v=>Math.Max(60,v)))&&fan[0]==35,"pump floor");
            c.CopyChannel(false);c.Validate();
            Assert06(fan.SequenceEqual(pump)&&!ReferenceEquals(fan,pump)&&other.SequenceEqual(source==0?c.ChipPump:c.Pump),"independent curves");
        }
        var rule=CaseCurve.Shared(CaseCurve.Defaults().Take(3).ToArray());
        Assert06(rule.Points.Length==14&&rule.Points[10]==100&&rule.Points[11]==100,"shared PWM");
        rule.Points[10]=90;rule.Points[11]=92;rule.Points[12]=96;
        Assert06(rule.Target(new Sample{{"cpuT",90},{"gpuT",40}})==96 && rule.Target(new Sample{{"cpuT",95},{"gpuT",40}})==100,"extended fan curve");
        var data=new Sample{{"cpuT",38},{"gpuT",45},{"liquid",33}};
        foreach(var c in Settings.Defaults()){
            c.Validate();c.Source=3;
            Assert06(c.ChipFan.Length==14&&c.Demand(data,false)==c.ChipFan[3],"hotter chip");
            Assert06(c.Demand(new Sample(),true)==100,"sensor loss");
            data["liquid"]=50;Assert06(c.Demand(data,false)==100,"liquid guard");data["liquid"]=33;
            for(int j=0;j<14;j++)Assert06(Cooling.Interpolate(Cooling.Chip,c.ChipPump,30+5*j)==c.ChipPump[j],"chip anchors");
        }
    }
    internal static void CheckPlans(){
        Assert06(WindowsSensors.Estimate(3400,125)==4250&&WindowsSensors.Estimate(3400,50)==1700,"CPU boost");
        CheckScales();
        GpuLight.Test();CheckUsbBoards();
        for(int i=0;i<8;i++){
            var plan=Core.Plan((i&1)!=0,(i&2)!=0,(i&4)!=0?"mock":null).ToArray();
            Assert06(plan.Count(a=>a is WindowsSensors)==1&&plan.Any(a=>a is Nvidia)==((i&1)!=0)&&plan.Any(a=>a is Kraken)==((i&2)!=0)&&plan.Any(a=>a is SensorBridge)==((i&4)!=0),"discovery");
        }
        foreach(bool light in new[]{true,false})foreach(string hex in PresetColors.Concat(new[]{"#FFFFFF","#000000","#999999","#FFFF00"})){
            int adjusted=Readable(Convert.ToInt32(hex.Substring(1),16),light);
            Assert06(Ratio(adjusted,light?0xdfe7ef:0x242e38)>=4.5,"theme contrast");
        }
        CheckHardwareFamilies();CheckMemoryKits();CheckBoardLighting();
        var apps=new[]{"CAM_HELPER","NZXT CAM","LEDKeeper2","iCUE","Corsair.Service","OpenRGBHelper"};
        Assert06(RgbApps.Match(apps,true,false,false,false)=="NZXT · NZXT CAM","CAM aliases");
        Assert06(RgbApps.Match(apps,false,true,false,false)=="","unrelated apps");
        Assert06(RgbApps.Match(apps,false,false,true,false)=="DDR · Corsair iCUE, MSI Mystic Light","memory apps");
        Assert06(RgbApps.Match(apps,false,false,false,true)=="MSI · MSI Mystic Light","board apps");
        Assert06(RgbApps.Match(new[]{"openrgb"},true,true,false,true).Split('\n').Length==3,"shared RGB app");
        var ids=new HardwareIds();
        ids.Record(@"usb\vid_1e71&pid_170e\PRIVATE");
        ids.Record(@"USB\VID_1E71&PID_170E&MI_00\PRIVATE");
        ids.Record(@"PCI\VEN_10DE&DEV_1A20&SUBSYS_PRIVATE");
        ids.Record(@"USB\VID_BAD!&PID_170E\PRIVATE");
        ids.Record(@"USB\VID_1E71&PID_2006\PRIVATE1");
        ids.Record(@"USB\VID_1E71&PID_2006\PRIVATE2");
        string report=ids.Format(false,Nzxt.Kraken,0,2,1,new[]{"WindowsSensors","PRIVATE"});
        Assert06(ids.Count("USB 1E71:170E")==1&&report.Contains("PCI 10DE:1A20")&&report.Contains("multiple, control disabled")&&!report.Contains("PRIVATE")&&!report.Contains("BAD!"),"report filtering");
        Assert06(HardwareEvent(0x219,7)&&HardwareEvent(0x218,18)&&HardwareEvent(0x219,0x8004)&&!HardwareEvent(0x218,4)&&!HardwareEvent(0,7),"events");
        var config=new Settings();Assert06(!config.Sync&&config.Bundles.Count==0,"default");
        new Bundle{Ram=config.Last}.Require(new Core(0,0){Kit=true});
        try{new Bundle{Kraken=new Cooling()}.Require(new Core(0,0){Kit=true});throw new Exception("absent");}catch(IOException){}
        try{new Bundle{Fans=config.CaseFans.Take(3).ToArray(),Mask=8}.Validate();throw new Exception("mask");}catch(InvalidDataException){}
        try{new Bundle().Validate();throw new Exception("empty");}catch(InvalidDataException){}
    }
}
