using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

public sealed class CaseCurve {
    public int Source=2;
    public int[] Points;
    public static readonly int[] Temps={30,45,60,70,80};
    public static CaseCurve[] Defaults(){
        return Enumerable.Range(0,9).Select(i=>new CaseCurve{Points=i<3?new[]{40,45,55,75,100}:i<6?new[]{45,55,65,85,100}:new[]{55,65,80,95,100}}).ToArray();
    }
    public CaseCurve Copy(){return new CaseCurve{Points=(int[])Points.Clone(),Source=Source};}
    public void Validate(){
        if(Source<0||Source>2||Points==null||Points.Length!=5||Points[0]<40||Points[4]!=100||Points[3]<70||
            !Points.SequenceEqual(Points.OrderBy(x=>x)))throw new InvalidDataException("Smart PWM");
    }
    internal int Target(Sample s){
        Validate();
        double cpu=s.Get("cpuT")??-1,gpu=s.Get("gpuT")??-1;
        if((Source!=1&&!(cpu>=5&&cpu<=125))||(Source!=0&&!(gpu>=5&&gpu<=125)))return -1;
        double t=Source==0?cpu:Source==1?gpu:Math.Max(cpu,gpu);
        if(t<=30)return Points[0];
        for(int i=1;i<5;i++)if(t<=Temps[i])return Points[i-1]+(int)Math.Ceiling((Points[i]-Points[i-1])*(t-Temps[i-1])/(Temps[i]-Temps[i-1]));
        return 100;
    }
}
static class FanGuard {
    internal static int[] Decode(string line,int mask){
        if(line==null||mask<1||mask>7)throw new IOException();
        var a=line.Split(',').Select(int.Parse).ToArray();
        if(a.Length!=3)throw new IOException();
        for(int i=0;i<3;i++)if((mask&(1<<i))==0?a[i]!=0:(a[i]<40||a[i]>100))throw new IOException();
        return a;
    }
    internal static bool Ready(byte[] f,int i){return f[16+i]==2&&Nzxt.Rpm(f,i)>=150;}
    internal static int Run(int mask,int pid,bool simulate){
        if(mask<1||mask>7||!Console.IsInputRedirected)return 2;
        using(var owner=Process.GetProcessById(pid))
        using(var gate=new Mutex(false,@"Local\Synora.Smart06")){
            if(owner.Id==Process.GetCurrentProcess().Id||owner.SessionId!=Process.GetCurrentProcess().SessionId||
                !string.Equals(owner.MainModule.FileName,Rgb.Exe,StringComparison.OrdinalIgnoreCase)||!gate.WaitOne(0))return 3;
            try{
                if(Nzxt.Conflict()!=null)return 4;
                using(var device=simulate?null:new Nzxt(Nzxt.Smart,true)){
                    int touched=0;int[] last=new int[3];
                    var input=Console.In;
                    try{
                        while(!owner.HasExited){
                            var wait=Task.Run(()=>input.ReadLine());
                            if(!wait.Wait(6500))return 5;
                            string line=wait.Result;
                            if(line==null||line=="stop")return 0;
                            if(!simulate){
                                int cut=line.IndexOf('|');
                                if(cut<0||Math.Abs((DateTime.UtcNow.Ticks-long.Parse(line.Substring(0,cut)))/(double)TimeSpan.TicksPerSecond)>5)return 5;
                                line=line.Substring(cut+1);
                            }
                            var wanted=Decode(line,mask);
                            var status=simulate?new byte[64]:device.Fans(false);
                            if(simulate)for(int j=0;j<3;j++){status[16+j]=2;status[25+2*j]=4;}
                            if(Nzxt.Conflict()!=null||owner.HasExited)return 6;
                            for(int i=0;i<3;i++)if(wanted[i]!=0&&!Ready(status,i))return 7;
                            for(int i=0;i<3;i++)if(wanted[i]!=0){
                                int target=Math.Max(wanted[i],last[i]-4);
                                if(target!=last[i]||Math.Abs(status[40+i]-target)>2){
                                    touched|=1<<i;if(simulate)Console.WriteLine(i+"="+target);else device.SetFan(i,target);last[i]=target;
                                }
                            }
                        }
                    }finally{
                        for(int i=0;i<3;i++)if((touched&(1<<i))!=0)try{if(simulate)Console.WriteLine(i+"=100");else device.SetFan(i,100);}catch{}
                    }
                }
            }finally{gate.ReleaseMutex();}
        }
        return 0;
    }
}
partial class App {
    Process guard;
    int fanMask=7,activeMask,casePreset=1;
    CaseCurve[] activeRules,caseDraft;
    byte[] fanData;
    string caseInfo="";
    bool fanScan;
    DateTime lastFan;
    async void ReadFans(bool start){
        if(fanScan||closed||core==null||!core.HasSmart)return;
        fanScan=true;await Task.Yield();
        try{
            var data=await Task.Run(()=>{
                Cooling.Check();
                using(var d=new Nzxt(Nzxt.Smart,true))return d.Fans(start);
            });
            if(start&&guard==null)caseInfo="";fanData=data;lastFan=DateTime.UtcNow;
        }catch(Exception e){fanData=null;caseInfo=e.GetBaseException().Message;}
        finally{fanScan=false;if(!closed&&page==2&&advanced){if(start)Draw();else Update(core.Current);}}
    }
    void StopFans(){
        var p=guard;guard=null;
        if(p==null)return;
        try{p.StandardInput.Close();}catch{}p.Dispose();
        caseInfo=T("Управление остановлено. Запрошено 100%. Проверь RPM.","Control stopped. Requested 100%. Check RPM.");
        if(!closed)Schedule();
    }
    void FeedFans(Sample s){
        if(guard==null)return;
        try{
            if(guard.HasExited)throw new IOException("Smart Device V2 · "+guard.ExitCode);
            int[] targets=new int[3];
            for(int i=0;i<3;i++)if((activeMask&(1<<i))!=0){
                targets[i]=activeRules[i].Target(s);
                if(targets[i]<0)throw new IOException(T("Потерян датчик","Sensor lost"));
            }
            guard.StandardInput.WriteLine(DateTime.UtcNow.Ticks+"|"+string.Join(",",targets));guard.StandardInput.Flush();
        }catch(Exception e){
            StopFans();caseInfo=e.Message+" · "+caseInfo;Notify(caseInfo);if(page==2)Draw();
        }
    }
    void StartFans(){
        if(bench||busy||guard!=null||fanMask==0)return;
        Cooling.Check();
        if(fanData==null||(DateTime.UtcNow-lastFan).TotalSeconds>8){ReadFans(true);Notify(T("Дождись RPM и повтори","Wait for RPM and retry"));return;}
        var rules=caseDraft.Skip(casePreset*3).Take(3).Select(c=>c.Copy()).ToArray();
        for(int i=0;i<3;i++)if((fanMask&(1<<i))!=0&&(!FanGuard.Ready(fanData,i)||rules[i].Target(core.Current)<0)){
            Notify("Fan "+(i+1)+" · "+T("проверь PWM, обороты и источник температуры","check PWM, RPM and temperature source"));return;
        }
        if(MessageBox.Show(T("Запустить программные кривые? Оставь SYNORA в трее. При выходе или потере данных выбранные каналы получат команду 100%.","Start software curves? Keep SYNORA in the tray. On exit or lost data selected channels will request 100%."),presets[casePreset],MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        LaunchGuard(fanMask,rules,presets[casePreset]);
    }
    void LaunchGuard(int channels,CaseCurve[] rules,string label){
        activeMask=channels;activeRules=rules;
        guard=Process.Start(new ProcessStartInfo(Rgb.Exe,"--case-worker "+activeMask+" "+Process.GetCurrentProcess().Id){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true});
        caseInfo=label+" · "+string.Join(" + ",Enumerable.Range(0,3).Where(i=>(activeMask&(1<<i))!=0).Select(i=>"Fan "+(i+1)));
        Schedule();Draw();
    }
    string FanLine(int i){
        if(fanData==null)return fanScan?T("Опрос…","Reading…"):"—";
        return new[]{"—","DC","PWM"}[fanData[16+i]]+" · "+Nzxt.Rpm(fanData,i)+" RPM · "+fanData[40+i]+"%";
    }
    void CasePanel(){
        if(!bench&&fanData==null&&!fanScan&&caseInfo=="")ReadFans(false);
        if(caseDraft==null)caseDraft=cfg.CaseFans.Select(c=>c.Copy()).ToArray();
        var title=Pair(Text("Smart Device V2 · PWM",18),Select(presets,casePreset,i=>{casePreset=i;Draw();},140));
        var lanes=new StackPanel[3];
        for(int j=0;j<3;j++){
            int i=j;var c=caseDraft[casePreset*3+i];
            lanes[i]=Stack(Switch("Fan "+(i+1),(fanMask&(1<<i))!=0,v=>{fanMask^=1<<i;Draw();}),Gap(6),Live(s=>FanLine(i),13),Gap(8),
                Select(new[]{"CPU","GPU",T("Горячее из двух","Max CPU / GPU")},c.Source,v=>c.Source=v,155),Gap(8));
            for(int j2=0;j2<5;j2++){
                int k=j2;var val=Text(c.Points[k]+"%",12,W,true);val.Width=32;
                var label=Text(CaseCurve.Temps[k]+"°",12,M,true);label.Width=34;
                var bar=new Slider{Minimum=0,Maximum=100,Value=c.Points[k],IsEnabled=k<4,IsMoveToPointEnabled=true,IsSnapToTickEnabled=true,TickFrequency=1};
                bar.ValueChanged+=delegate{int n=Math.Min(k==4?100:c.Points[k+1],Math.Max(k==0?40:Math.Max(k==3?70:40,c.Points[k-1]),(int)bar.Value));c.Points[k]=n;val.Text=n+"%";bar.Value=n;};
                lanes[i].Children.Add(Track(label,bar,val));
            }
        }
        var copy=Btn(T("Уравнять выбранные","Link selected"),()=>{
            if(fanMask==0)return;int src=Enumerable.Range(0,3).First(i=>(fanMask&(1<<i))!=0);
            for(int i=0;i<3;i++)if((fanMask&(1<<i))!=0)caseDraft[casePreset*3+i]=caseDraft[casePreset*3+src].Copy();Draw();
        });
        copy.ToolTip=T("Скопировать кривую первого отмеченного канала на остальные","Copy the first selected curve to other selected channels");
        var settings=Stack(title,Gap(14),Columns(lanes),Gap(8),Row(copy,Gap(8),Btn(T("Сохранить","Save"),()=>{
            cfg.CaseFans=caseDraft.Select(c=>c.Copy()).ToArray();Save();Notify(T("Профили сохранены","Presets saved"));
        })));
        settings.IsEnabled=guard==null;
        var start=Btn(guard==null?T("Запустить выбранные","Start selected"):T("Остановить · 100%","Stop · 100%"),()=>{if(guard==null)StartFans();else{StopFans();Draw();}},true);
        start.IsEnabled=!bench;
        Add(Box(Stack(settings,Gap(10),Row(start,Gap(8),Btn(T("Проверить RPM","Read RPM"),()=>{if(guard==null)ReadFans(true);})),Gap(8),Text(caseInfo,14,cfg.Accent),
            Text(T("Кривые работают, пока SYNORA открыта или в трее. При остановке запрашивается 100%.","Curves require SYNORA running or in tray. Stopping requests 100%."),13,M))),Gap(12));
    }
}







