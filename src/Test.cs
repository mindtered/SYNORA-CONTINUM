using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
partial class App {
    [System.Runtime.InteropServices.DllImport("psapi.dll")]
    static extern bool QueryWorkingSet(IntPtr process,[System.Runtime.InteropServices.Out] long[] pages,int bytes);
    static double PrivateWs(Process p){
        var pages=new long[131072];
        if(!QueryWorkingSet(p.Handle,pages,pages.Length*8))return -1;
        long count=0;for(int i=1;i<=pages[0];i++)if((pages[i]&256)==0)count++;
        return count*Environment.SystemPageSize/1048576.0;
    }
    void Log(string s){File.AppendAllText("measure.txt",s+Environment.NewLine);}
    void Shot(string name,Window source=null){
        var target=source??win;
        target.UpdateLayout();
        var e=(FrameworkElement)target.Content;
        var bmp=new RenderTargetBitmap((int)e.ActualWidth,(int)e.ActualHeight,96,96,PixelFormats.Pbgra32);
        bmp.Render(e);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create(name+".png"))enc.Save(f);
    }
    async Task SampleFor(string name){
        await Task.Delay(1800);
        using(var p=Process.GetCurrentProcess()){
            var start=p.TotalProcessorTime;var t=Stopwatch.StartNew();
            double ws=0,priv=0;
            for(int i=0;i<15;i++){await Task.Delay(1000);p.Refresh();ws+=p.WorkingSet64;priv+=p.PrivateMemorySize64;}
            Log(string.Format("{0} WS={1:F2} MiB PrivateBytes={2:F2} MiB CPU={3:F3}% seconds={4:F2} PrivateWS={5:F2} MiB",name,ws/15/1048576,priv/15/1048576,(p.TotalProcessorTime-start).TotalSeconds*100/t.Elapsed.TotalSeconds/Environment.ProcessorCount,t.Elapsed.TotalSeconds,PrivateWs(p)));
        }
    }
    bool DiscoveryTest{get{return bench&&Environment.GetEnvironmentVariable("SYNORA_DISCOVERY_TEST")=="1";}}
    async void Measure(){
        try{
            File.WriteAllText("measure.txt","FirstFrame="+startup.ElapsedMilliseconds+"ms · Process to first frame "+fullStartup+"ms\n");
            var time=Stopwatch.StartNew();
            while((core==null||history.Count<2)&&time.ElapsedMilliseconds<18000)await Task.Delay(100);
            if(core==null)throw new Exception("No core");
            Log("Ready with two samples "+time.ElapsedMilliseconds+"ms kit="+core.Kit+" sensors="+string.Join(",",core.Current.Keys)+" errors="+string.Join(",",core.Errors));

            if(DiscoveryTest&&Environment.GetEnvironmentVariable("SYNORA_SCALE_UI")=="1"){
                for(int sample=0;sample<6;sample++){
                    await Task.Delay(1050);
                    Log("MHz "+core.Current.Get("mhz")+" / "+core.Current.Get("gpuHz"));
                }
                var s=core.Current;
                Log("Liquid "+s.Get("liquid")+" radiator "+s.Get("radiator")+" pump "+s.Get("pump"));
                if(core.HasSmart)try{
                    Cooling.Check();
                    using(var device=new Nzxt(core.Controller,true))fanData=await Task.Run(()=>device.Fans(false));
                    for(int i=0;i<3;i++)Log("Fan "+(i+1)+" type="+fanData[16+i]+" rpm="+Nzxt.Rpm(fanData,i)+" duty="+fanData[40+i]);
                }catch(Exception e){Log(e.GetBaseException().Message);}
                win.Width=990;win.Height=1050;
                advanced=true;Navigate(2);
                InitCurves();drafts[1].Source=3;
                if(core.HasKraken&&core.HasSmart){
                    krakenHeader.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                    caseHeader.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                    Assert06(openKraken&&openCase,"curve expand");
                    caseHeader.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                    Assert06(!openCase&&openKraken,"curve collapse");
                    pumpHeader.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                    Assert06(openPump&&openKraken&&!openCase,"pump independent");
                    krakenHeader.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                    Assert06(openPump&&!openKraken,"pump only");
                    openKraken=true;
                }
                body.Children.Clear();bindings.Clear();
                s["cpuT"]=38;s["gpuT"]=46;
                CoolingPanel();Update(s);
                await Task.Delay(250);Shot("Scales");
                cfg.LightTheme=true;cfg.Language="en";Draw();body.Children.Clear();bindings.Clear();openCase=false;
                drafts[1].Source=0;CoolingPanel();Update(s);await Task.Delay(180);Shot("Liquid");
                Log("OK");return;
            }
            if(DiscoveryTest&&Environment.GetEnvironmentVariable("SYNORA_WIDGET_UI")=="1"){
                Navigate(3);Assert06(!HasWidgets&&!Active,"widgets default");
                win.Width=940;win.Height=770;
                cfg.Desktop.Pulse=true;WidgetsChanged();
                Assert06(pulseTile!=null&&flowTile==null&&poll.IsEnabled,"Pulse only");
                cfg.Desktop.Flow=true;simulateFlow=true;WidgetsChanged();
                var input=new Sample{{"cpu",23},{"cpuT",48},{"mhz",4650},{"gpu",31},{"gpuT",52},{"gpuHz",1850},
                    {"used",12.3},{"total",32},{"ram",38},{"liquid",31.5},{"radiator",850},{"pump",2100}};
                foreach(bool light in new[]{false,true}){
                    cfg.LightTheme=light;cfg.Accent=light?"#FF006A":"#65DDEB";
                    Draw();await Task.Delay(150);
                    Assert06(HasWidgets&&flowTile.Buttons.Length==3,"Flow controls");
                    if(core.HasKraken)foreach(int i in new[]{0,2,1}){
                        var b=flowTile.Buttons[i];
                        Assert06(b.IsEnabled,"Flow availability");
                        b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                        Assert06(applied==i,"Flow preset");
                    }
                    string key=light?"Light":"Dark";
                    RefreshTiles(input);Shot("Pulse"+key,pulseTile.Host);Shot("Flow"+key,flowTile.Host);Shot("Settings"+key);
                }
                win.Hide();Schedule();var old=core.Current;
                await Task.Delay(2400);
                Assert06(!win.IsVisible&&poll.IsEnabled&&old!=core.Current,"tray update");
                Shot("LivePulse",pulseTile.Host);Shot("LiveFlow",flowTile.Host);
                if(core.HasKraken){QuickFlow(0);Assert06(applied==0,"hidden main window");}
                if(Environment.GetEnvironmentVariable("SYNORA_WIDGET_SAMPLE")=="1")await SampleFor("Widgets");
                cfg.Desktop.Pulse=false;WidgetsChanged();
                Assert06(flowTile!=null&&pulseTile==null,"Flow only");
                cfg.Desktop.Flow=false;WidgetsChanged();
                Assert06(!HasWidgets&&!Active&&!poll.IsEnabled&&Application.Current.Windows.Count==1,"tray idle");
                Log("Pulse and Flow independent, both themes, background sample and idle shutdown OK");Log("OK");return;
            }
            if(DiscoveryTest&&Environment.GetEnvironmentVariable("SYNORA_THEME_UI")=="1"){
                var checkTime=Stopwatch.StartNew();
                var snapshot=RgbApps.Snapshot();
                Assert06(snapshot!=null,"RGB snapshot");
                Log("RGB snapshot "+checkTime.ElapsedMilliseconds+"ms");
                win.Width=940;win.Height=710;cfg.Language="ru";
                ports=new[]{new byte[]{12},new byte[]{4}};
                foreach(bool light in new[]{false,true}){
                    string key=light?"Light":"Dark";cfg.LightTheme=light;
                    cfg.Accent=light?"#FF006A":"#65DDEB";
                    Navigate(3);await Task.Delay(150);Shot("Settings"+key);
                    Assert06(scroll.ScrollableHeight>0,"scroll height");
                    scroll.ScrollToEnd();await Task.Delay(100);Shot("Bottom"+key);
                    Assert06(scroll.VerticalOffset>0,"scroll");
                    ShowReport();
                    for(int i=0;i<3;i++){
                        if(i==1){boardPage=false;nzPage=false;}
                        Navigate(i);await Task.Delay(130);Shot(key+i);
                    }
                    boardPage=true;Navigate(1);Shot("Board"+key);boardPage=false;nzPage=true;
                    Navigate(1);Shot("Nzxt"+key);rgbApps=new System.Collections.Generic.List<string>{"cam_helper","OpenRGB"};Draw();await Task.Delay(100);Shot("Notice"+key);
                    advanced=true;Navigate(2);Shot("Pulse"+key);advanced=false;
                }
                cfg.Language="en";win.Width=800;win.Height=600;
                cfg.Accent="#ffffff";Navigate(3);await Task.Delay(130);Shot("Narrow");
                var actual=core;
                try{
                    foreach(var model in BoardUsb.Models.GroupBy(m=>m.Brand).Select(g=>g.First())){
                        core=new Core(0,0){UsbRgb=model};
                        foreach(bool light in new[]{true,false}){
                            cfg.LightTheme=light;cfg.Language=light?"en":"ru";
                            Navigate(1);
                            Assert06(boardPage&&inputA!=null&&ReadColors(),"USB board UI");
                            await Task.Delay(100);Shot(model.Brand+(light?"Light":"Dark"));
                        }
                    }
                    Log(actual.GpuReport.Split('/')[0]+" editor="+(actual.GpuRgb!=null));
                    win.Width=940;win.Height=740;
                    foreach(bool light in new[]{true,false}){
                        cfg.Language=light?"en":"ru";cfg.Accent=light?"#FF006A":"#65DDEB";cfg.LightTheme=light;
                        core=new Core(0,0){GpuRgb=GpuLight.Fixture(light?0x1458u:0x1043u)};
                        Navigate(1);Assert06(gpuPage&&shownGpu==core.GpuRgb,"GPU panel");
                        await Task.Delay(130);Shot(light?"GpuLight":"GpuDark");
                        gpuZone=0;Draw();Assert06(gpuZone==0,"GPU zone");
                    }
                    core=new Core(0,0);Navigate(1);Assert06(!gpuPage,"absent GPU");
                }finally{core=actual;}
                Log("USB board UI in RU/EN OK");
                Log("Both themes, screens and scrolling OK");Log("OK");return;
            }
            if(DiscoveryTest&&Environment.GetEnvironmentVariable("SYNORA_BOARD_UI")=="1"){
                Assert06(core.MsiRgb&&Report().Contains("MS-7B79"),"real MSI inventory");
                boardPage=true;nzPage=false;boardMode=3;win.Width=800;win.Height=710;cfg.Language="ru";
                Navigate(1);await Task.Delay(250);Shot("BoardDuo");
                Assert06(ReadColors()&&boardA==0xff006a&&boardB==0x00e9ff,"duo inputs");
                cfg.Language="en";win.Width=1100;
                for(int m=0;m<4;m++){boardMode=m;Draw();await Task.Delay(75);Assert06(ReadColors(),"board UI");}
                Shot("BoardEnglish");Log("MSI detected, report + RU/EN board editor OK");
                Navigate(3);Assert06(inputA==null&&inputB==null,"release editor");await SampleFor("Settings");Hide();await SampleFor("Tray");Log("OK");return;
            }
            if(DiscoveryTest&&Environment.GetEnvironmentVariable("SYNORA_DIMM_UI")=="1"){
                Navigate(3);var real=core;
                try{
                    int family=0;
                    foreach(var part in new[]{"KF432C16BBAK2/32","F4-3200C16D-16GTZR","CMR16GX4M2C3200C16"}){
                        family++;int count=family==2?4:2;
                        core=new Core(0,0){CanAccess=true};
                        core.Memory=MemoryKit.Identify(Enumerable.Repeat(part,count).ToList(),Enumerable.Repeat(26,count).ToList(),true);
                        cfg.Language=family==2?"ru":"en";
                        win.Width=family==2?800:980;win.Height=710;
                        Navigate(1);memoryMask=1;MemoryColor(0x00e9ff);
                        Assert06(memoryColors[0]==0x00e9ff&&memoryColors[1]==0xff006a,"single DIMM");
                        Assert06(Report().Contains(core.Memory.Name)&&!Report().Contains(part),"report privacy");
                        await Task.Delay(150);Shot("Memory"+family);
                        memoryMask=core.Memory.All;MemoryColor(0);
                        Assert06(memoryColors.Take(count).All(c=>c==0),"all DIMMs");
                    }
                    Log("Synthetic DDR4 panels, masks and report OK");
                }finally{core=real;}
                Log("OK");return;
            }
            if(DiscoveryTest){
                Navigate(3);var old=core;var report=Report();
                if(!report.StartsWith("SYNORA CONTINUUM"))throw new Exception("report");
                bool handled=false;
                for(int n=0;n<10;n++)OnHardwareMessage(IntPtr.Zero,0x219,new IntPtr(7),IntPtr.Zero,ref handled);
                for(int n=0;n<200&&old==core;n++)await Task.Delay(100);
                if(core==old||pendingDiscovery||settle.IsEnabled||scanning)throw new Exception("refresh");
                Log("Discovery OK, errors="+core.Errors.Count+", USB models="+Report().Split('\n').Count(l=>l.StartsWith("USB ")));
                foreach(string language in new[]{"ru","en"}){
                    cfg.Language=language;Draw();ShowReport();
                }
                Log("Report preview RU/EN OK");
                await SampleFor("Settings");Hide();await SampleFor("Tray");
                Log("OK");return;
            }
            if(DdrTest){await Test07();return;}
            if(OfflineTest){await Test06();return;}
            if(Environment.GetEnvironmentVariable("SYNORA_BOARD_TEST")=="1"){
                foreach(var c in Settings.Defaults()){
                    c.Validate();
                    for(int i=0;i<36;i++){
                        int t=Cooling.Temp(i);
                        if(t<20||t>60||Cooling.At(c.Fan,t)<35||Cooling.At(c.Pump,t)<60||
                           (t>=50&&(Cooling.At(c.Fan,t)!=100||Cooling.At(c.Pump,t)!=100)))throw new Exception("Limits");
                    }
                }
                var invalid=new Cooling();invalid.Fan[3]=0;
                try{invalid.Validate();throw new Exception("Invalid curve accepted");}catch(InvalidDataException){}
                var migrated=Settings.First();migrated.Curves[1].Validate();migrated.Curves[1].Fan[2]=71;migrated.Save("check05.json");
                if(Settings.Load("check05.json").Curves[1].Fan[2]!=71)throw new Exception("Profiles");
                await Task.Run(()=>access.Open());
                Navigate(2);advanced=true;Draw();
                for(int i=0;i<70&&!core.Current.Keys.Any(k=>k.StartsWith("board|"));i++)await Task.Delay(150);
                Log("Sensors "+string.Join(",",core.Current.Keys));Shot("Board");
                scroll.ScrollToVerticalOffset(630);await Task.Delay(500);Shot("Flow");
                if(!core.Current.Keys.Any(k=>k.StartsWith("board|")))throw new Exception("Board offline");
                Log("OK");return;
            }
            await SampleFor("Overview");Navigate(2);advanced=true;Draw();await SampleFor("Pulse advanced");
            Navigate(1);await SampleFor("RGB");
            win.WindowState=WindowState.Minimized;await SampleFor("Minimized");
            win.WindowState=WindowState.Normal;
            Navigate(0);Shot("Overview");Navigate(1);Shot("RGB");
            Log("NZXT mask="+PortMask()+" "+PortLabel(0)+" / "+PortLabel(1)+" "+portError);
            var pink=new Light();
            if(!Nzxt.Frame(Nzxt.Kraken,1,pink).Take(11).SequenceEqual(new byte[]{2,76,1,0,2,0,255,106,255,0,106})||
               !Nzxt.Frame(Nzxt.Smart,2,pink).Take(13).SequenceEqual(new byte[]{40,3,2,0,0,2,0,0,1,0,0,255,106}))throw new Exception("Pink HID");
            if(PortMask()==15){
                nzSelection=5;Alter(z=>z.Color=0x102030,false);
                if(!nzDraft.Zones.Select(z=>z.Color).SequenceEqual(new[]{0x102030,0xff006a,0x102030,0xff006a}))throw new Exception("NZXT selection");
            }
            var scene=nzDraft.Copy();scene.Mask=5;cfg.Scenes["Test"]=scene;cfg.NzxtRestore="Test";
            cfg.Save("nzxt-test.json");var back=Settings.Load("nzxt-test.json");
            if(back.NzxtRestore!="Test"||back.Scenes["Test"].Mask!=5||!back.Scenes["Test"].Zones[0].Same(scene.Zones[0]))throw new Exception("NZXT settings");
            cfg.Scenes.Clear();cfg.NzxtRestore="";nzDraft=new Scene();nzSelection=15;
            nzPage=false;Draw();Shot("DDR");nzPage=true;
            Navigate(2);Shot("Pulse");Navigate(3);Shot("Settings");
            cfg.Language="en";cfg.Collapsed=true;win.Width=810;win.Height=600;
            for(int i=0;i<4;i++){Navigate(i);Shot("en"+i);}
            var x=Rgb.Parse("33489002,33489002,33489002,33489002");
            if(x.Length!=20)throw new Exception("profile");
            x[1]=0x01123456;
            var bytes=new Dictionary<int,int>();Ene.ProgramZones(x,0,(r,v)=>bytes.Add(r,v));
            if(bytes[0x8163]!=18||bytes[0x8164]!=86||bytes[0x8165]!=52||bytes[0x8160]!=255)throw new Exception("zones");
            cfg.Profiles["Test"]=x;cfg.Save("roundtrip.json");
            if(!Settings.Load("roundtrip.json").Profiles["Test"].SequenceEqual(x))throw new Exception("settings");
            Navigate(1);
            nzPage=false;Draw();SelectDdr((1<<2)|(1<<12));Edit(0x102030,null);
            if(Hex(draft[2])!="#102030"||Hex(draft[12])!="#102030"||Hex(draft[7])=="#102030"||Hex(draft[3])=="#102030")throw new Exception("selection");
            SelectDdr(AllDdr);Edit(null,0);
            if(draft.Any(v=>(v>>24)!=0))throw new Exception("off");
            var first=Settings.First();Log("Imported "+first.Profiles.Count+" Nord profiles");
            if(first.Profiles.Count>0)first.Validate();
            Navigate(0);Hide();if(!tray.Visible||win.IsVisible||poll.IsEnabled)throw new Exception("tray");
            Show();if(!win.IsVisible||tray.Visible)throw new Exception("show");
            Log("OK");
        }catch(Exception e){Log(e.ToString());}
        finally{exit=true;win.Close();}
    }
}
