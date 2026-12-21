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
    void Shot(string name){
        win.UpdateLayout();
        var e=(FrameworkElement)win.Content;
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
    async void Measure(){
        try{
            File.WriteAllText("measure.txt","FirstFrame="+startup.ElapsedMilliseconds+"ms · Process to first frame "+fullStartup+"ms\n");
            var time=Stopwatch.StartNew();
            while((core==null||history.Count<2)&&time.ElapsedMilliseconds<18000)await Task.Delay(100);
            if(core==null)throw new Exception("No core");
            Log("Ready with two samples "+time.ElapsedMilliseconds+"ms kit="+core.Kit+" sensors="+string.Join(",",core.Current.Keys)+" errors="+string.Join(",",core.Errors));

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
                var migrated=Settings.First();migrated.Curves[1].Fan[2]=63;migrated.Save("check05.json");
                if(Settings.Load("check05.json").Curves[1].Fan[2]!=63)throw new Exception("Profiles");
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








