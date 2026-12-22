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
    static readonly int[] cpuTemps={35,45,60,70,80},gpuTemps={40,50,60,70,80};
    internal int[] Temps{get{return Points.Length==Cooling.Chip.Length?Cooling.Chip:Source==1?gpuTemps:cpuTemps;}}
    internal static CaseCurve Shared(CaseCurve[] group){
        foreach(var c in group)c.Validate();
        var rule=new CaseCurve{Source=group.All(c=>c.Source==group[0].Source)?group[0].Source:2,
            Points=Cooling.Chip.Select(t=>group.Max(c=>Cooling.Interpolate(c.Temps,c.Points,t))).ToArray()};
        rule.Validate();return rule;
    }
    public static CaseCurve[] Defaults(){
        return Enumerable.Range(0,9).Select(i=>new CaseCurve{Points=i<3?new[]{40,45,55,75,100}:i<6?new[]{45,55,65,85,100}:new[]{55,65,80,95,100}}).ToArray();
    }
    public CaseCurve Copy(){return new CaseCurve{Points=(int[])Points.Clone(),Source=Source};}
    public void Validate(){
        if(Points!=null&&Points.Length==12&&Points[10]==100&&Points[11]==100)Points=Points.Concat(new[]{100,100}).ToArray();
        if(Source<0||Source>2||Points==null||(Points.Length!=5&&Points.Length!=Cooling.Chip.Length)||Points[0]<40||
            Points.Last()!=100||Points[Points.Length==5?3:8]<70||(Points.Length==Cooling.Chip.Length&&Points[10]<85)||
            !Points.SequenceEqual(Points.OrderBy(x=>x)))throw new InvalidDataException("Smart PWM");
    }
    internal int Target(Sample s){
        Validate();
        double t=Cooling.Sensor(s,Source);
        return t<0?-1:Cooling.Interpolate(Temps,Points,t);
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
    internal static int Run(int mask,int pid,bool simulate,int controller){
        if(!Catalog.Hub(controller))return 2;
        if(mask<1||mask>7||!Console.IsInputRedirected)return 2;
        using(var owner=Process.GetProcessById(pid))
        using(var gate=new Mutex(false,@"Local\Synora.Smart06")){
            if(owner.Id==Process.GetCurrentProcess().Id||owner.SessionId!=Process.GetCurrentProcess().SessionId||
                !string.Equals(owner.MainModule.FileName,Rgb.Exe,StringComparison.OrdinalIgnoreCase)||!gate.WaitOne(0))return 3;
            try{
                if(Nzxt.Conflict()!=null)return 4;
                using(var device=simulate?null:new Nzxt(controller,true)){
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
    int fanMask=7,activeMask;
    CaseCurve[] activeRules,caseDraft;
    byte[] fanData;
    string caseInfo="";
    bool fanScan;
    DateTime lastFan;
    async void ReadFans(bool start){
        if(scanning||fanScan||closed||core==null||!core.HasSmart)return;
        fanScan=true;await Task.Yield();
        try{
            var data=await Task.Run(()=>{
                Cooling.Check();
                using(var d=new Nzxt(core.Controller,true))return d.Fans(start);
            });
            if(start&&guard==null)caseInfo="";fanData=data;lastFan=DateTime.UtcNow;
        }catch(Exception e){fanData=null;caseInfo=e.GetBaseException().Message;}
        finally{fanScan=false;if(!closed&&page==2&&advanced){if(start)Draw();else Update(core.Current);}}
    }
    void StopFans(){
        var p=guard;guard=null;
        if(p==null)return;
        applied=-1;
        try{p.StandardInput.Close();}catch{}p.Dispose();
        caseInfo=T("Управление остановлено. Запрошено 100%. Проверь RPM.","Control stopped. Requested 100%. Check RPM.");
        if(!closed){Schedule();if(pendingDiscovery)QueueDiscovery();}
    }
    void FeedFans(Sample s){
        if(guard==null)return;
        try{
            if(guard.HasExited)throw new IOException(Catalog.Name(core.Controller)+" · "+guard.ExitCode);
            int[] targets=new int[3];
            for(int i=0;i<3;i++)if((activeMask&(1<<i))!=0){
                targets[i]=activeRules[i].Target(s);
                if(targets[i]<0)throw new IOException(T("Потерян датчик","Sensor lost"));
            }
            guard.StandardInput.WriteLine(DateTime.UtcNow.Ticks+"|"+string.Join(",",targets));guard.StandardInput.Flush();
        }catch(Exception e){
            StopFans();widgetError=e.Message;FlowState();caseInfo=e.Message+" · "+caseInfo;Notify(caseInfo);if(page==2)Draw();
        }
    }
    void LaunchGuard(int channels,CaseCurve[] rules,string label){
        activeMask=channels;activeRules=rules;
        guard=Process.Start(new ProcessStartInfo(Rgb.Exe,"--case-worker "+activeMask+" "+Process.GetCurrentProcess().Id+" "+core.Controller){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true});
        caseInfo=label+" · "+string.Join(" + ",Enumerable.Range(0,3).Where(i=>(activeMask&(1<<i))!=0).Select(i=>"Fan "+(i+1)));
        Schedule();Draw();
    }
    string FanLine(int i){
        if(fanData==null)return fanScan?T("Опрос…","Reading…"):"—";
        return new[]{"—","DC","PWM"}[fanData[16+i]]+" · "+Nzxt.Rpm(fanData,i)+" RPM · "+fanData[40+i]+"%";
    }
}
