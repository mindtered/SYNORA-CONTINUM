using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

partial class App {
    bool OfflineTest{get{return bench&&Environment.GetEnvironmentVariable("SYNORA_CHECK06")=="1";}}
    static void Assert06(bool v,string label){if(!v)throw new Exception(label);}
    async Task Test06(){
        using(var mock=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Rgb.Exe,"--case-dry 5 "+System.Diagnostics.Process.GetCurrentProcess().Id){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true})){
            mock.StandardInput.WriteLine("55,0,70");mock.StandardInput.Flush();
            await Task.Run(()=>{if(!mock.WaitForExit(9500))throw new Exception("watchdog timeout");});
            string output=mock.StandardOutput.ReadToEnd().Trim().Replace("\r","").Replace("\n"," ");
            Log("Timeout "+mock.ExitCode+" · "+output);
            Assert06(mock.ExitCode==5&&output=="0=55 2=70 0=100 2=100","watchdog");
        }
        var rules=CaseCurve.Defaults();
        foreach(var c in rules){
            c.Validate();var data=new Sample();Assert06(c.Target(data)==-1,"no temperature");
            data["gpuT"]=75;Assert06(c.Target(data)==-1,"cpu missing");data["cpuT"]=85;
            Assert06(c.Target(data)==100,"cpu critical");data["cpuT"]=40;data["gpuT"]=81;
            Assert06(c.Target(data)==100,"gpu critical");
            for(int t=0;t<=100;t++){
                data["cpuT"]=data["gpuT"]=t;
                int percent=c.Target(data);Assert06(t<5?percent==-1:percent>=40&&percent<=100,"range");
            }
        }
        for(int i=0;i<3;i++){
            var p=Nzxt.Pwm(i,75);Assert06(p[2]==1<<i&&p[3+i]==75&&p.Skip(3).Sum(x=>(int)x)==75,"pwm mask");
        }
        try{FanGuard.Decode("50,0,50",1);throw new Exception("extra channel");}catch(IOException){}
        var migrated=Settings.First();migrated.Validate();Log("Profiles validated");
        Navigate(1);
        for(int i=0;looking&&i<150;i++)await Task.Delay(100);
        if(ports==null)throw new Exception(portError??"no ports");
        Log("LED "+string.Join(" / ",ports.Select(p=>Nzxt.Layout(p))));
        for(int i=1;i<4;i++){
            var a=nzDraft.Zones[i];
            a.Layout=i==1?"ring":Nzxt.Layout(ports[i-2]);
            int n=i==1?8:ports[i-2].Sum(id=>Nzxt.Count(id));
            a.Pixels=Enumerable.Range(0,n).Select(k=>new[]{0xff0044,0x8233ff,0x12eac8,0xffbb33}[(k/2)%4]).ToArray();
            Nzxt.VerifyPixels(i,a,ports);
            Zone(1<<i);pixelZone=i;dots.Add(1);dots.Add(2);ColorEdit(0x123456);
            Assert06(a.Pixels[1]==0x123456&&a.Pixels[2]==0x123456&&a.Pixels[0]==0xff0044,"multi-select");
            await Task.Delay(200);Shot("LED"+i);
            if(i==1){
                var p=Nzxt.Frame(Nzxt.Kraken,2,a);
                Assert06(p[11]==18&&p[12]==52&&p[13]==86,"ring");
            }else{
                var frames=Nzxt.PixelFrames(i-1,a);
                Assert06(frames.Length==3&&frames[2][1]==160,"commit");
                for(int k=0;k<40;k++){
                    var packet=frames[k/20];int offset=4+3*(k%20);
                    int rgb=packet[offset+1]*65536+packet[offset]*256+packet[offset+2];
                    Assert06(rgb==(k<n?a.Pixels[k]:0),"LED "+k);
                }
            }
        }
        try{Nzxt.VerifyPixels(2,nzDraft.Zones[2],new[]{new byte[]{12},new byte[]{12}});throw new Exception("changed topology");}catch(InvalidDataException){}
        var scene=nzDraft.Copy();scene.Mask=15;cfg.Scenes["Demo"]=scene;cfg.Save("demo.json");
        var back=Settings.Load("demo.json");Assert06(back.Scenes["Demo"].Zones[2].Pixels.SequenceEqual(scene.Zones[2].Pixels),"map");
        Navigate(2);advanced=true;Draw();ReadFans(false);
        for(int i=0;fanScan&&i<40;i++)await Task.Delay(100);
        Log("Fan reports "+string.Join(" / ",Enumerable.Range(0,3).Select(i=>FanLine(i))));
        win.UpdateLayout();scroll.ScrollToVerticalOffset(530);await Task.Delay(300);Shot("Flow06");
        scroll.ScrollToVerticalOffset(980);await Task.Delay(250);Shot("Case06");
        Log("OK");
    }
}

