using System;
using System.IO;
using System.Linq;
using System.Threading;

public sealed class Cooling {
    static readonly int[] old={30,33,36,40,45,50};
    static readonly int[] preview={30,32,33,35,36,38,40,42,45,48,50};
    public static readonly int[] Degrees={30,35,40,45,50};
    internal static readonly int[] Chip={30,35,40,45,50,55,60,65,70,75,80,85,90,95};
    public int Source; // 0 coolant, 1 CPU, 2 GPU, 3 hotter
    public int[] Fan={40,50,60,70,90,100},Pump={65,70,80,90,100,100};
    public int[] ChipFan,ChipPump;
    internal void CopyChannel(bool toPump){
        Validate();
        var fan=Source==0?Fan:ChipFan;
        var pump=Source==0?Pump:ChipPump;
        if(toPump){
            for(int i=0;i<fan.Length;i++)pump[i]=Math.Max(60,fan[i]);
        }else Array.Copy(pump,fan,pump.Length);
    }
    public Cooling Copy(){
        Validate();
        return new Cooling{Source=Source,Fan=Fan.ToArray(),Pump=Pump.ToArray(),ChipFan=ChipFan.ToArray(),ChipPump=ChipPump.ToArray()};
    }
    internal static void Verify(int[] a,int n,int minimum,int hot){
        if(a==null||a.Length!=n||a[0]<minimum||a[n-1]!=100||a[hot]<85)throw new InvalidDataException("PWM");
        for(int i=1;i<n;i++)if(a[i]<a[i-1])throw new InvalidDataException("PWM");
    }
    static int[] Expand(int[] a,int minimum){
        if(a!=null&&(a.Length==6||a.Length==11)){
            Verify(a,a.Length,minimum,a.Length==6?4:8);
            return Degrees.Select(t=>At(a,t)).ToArray();
        }
        Verify(a,Degrees.Length,minimum,3);return a;
    }
    public void Validate(){
        if(Source<0||Source>3)throw new InvalidDataException("Temperature source");
        Fan=Expand(Fan,35);Pump=Expand(Pump,60);
        if(ChipFan==null&&ChipPump==null&&Source==0){
            ChipFan=Chip.Select(t=>At(Fan,30+(t-30)*20.0/65)).ToArray();
            ChipPump=Chip.Select(t=>At(Pump,30+(t-30)*20.0/65)).ToArray();
        }
        if(ChipFan!=null&&ChipPump!=null&&ChipFan.Length==12&&ChipPump.Length==12){
            Verify(ChipFan,12,35,10);Verify(ChipPump,12,60,10);
            ChipFan=ChipFan.Concat(new[]{100,100}).ToArray();ChipPump=ChipPump.Concat(new[]{100,100}).ToArray();
        }
        Verify(ChipFan,Chip.Length,35,10);Verify(ChipPump,Chip.Length,60,10);
    }
    internal static int Interpolate(int[] axis,int[] a,double t){
        if(t<=axis[0])return a[0];
        for(int i=1;i<axis.Length;i++)if(t<=axis[i])
            return a[i-1]+(int)Math.Ceiling((a[i]-a[i-1])*(t-axis[i-1])/(axis[i]-axis[i-1]));
        return 100;
    }
    public static int At(int[] a,double t){return Interpolate(a.Length==6?old:a.Length==11?preview:Degrees,a,t);}
    internal static double Sensor(Sample s,int source){
        double cpu=s.Get("cpuT")??-1,gpu=s.Get("gpuT")??-1;
        if((source!=1&&!(cpu>=5&&cpu<=125))||(source!=0&&!(gpu>=5&&gpu<=125)))return -1;
        return source==0?cpu:source==1?gpu:Math.Max(cpu,gpu);
    }
    internal int Demand(Sample s,bool pump){
        double liquid=s.Get("liquid")??-1,t=Sensor(s,Source-1);
        if(Source==0||t<0||!(liquid>=10&&liquid<50))return 100;
        int floor=liquid<=35?(pump?60:35):liquid<=45?
            (int)Math.Ceiling((pump?60:35)+(liquid-35)*(pump?2.5:5)):85+(int)Math.Ceiling((liquid-45)*3);
        return Math.Max(floor,Interpolate(Chip,pump?ChipPump:ChipFan,t));
    }
    // The device still needs the entire 36-entry table, including coolant below the editor range.
    public static int Temp(int i){return i<30?20+i:50+2*(i-30);}
    public static string Status(byte[] r){
        int f=r[3]*256+r[4],p=r[5]*256+r[6];
        double t=r[1]+r[2]*.1;
        if(r[0]!=4||r[11]<3||r[11]>6||r[2]>9||t<10||t>=50||f<150||p<600||p>5000||f>6000)
            throw new IOException("Kraken · check firmware, temperature & RPM");
        return t+" °C · "+f+" / "+p+" RPM";
    }
    public static void Check(){
        var other=Nzxt.Conflict();if(other!=null)throw new IOException("USB · "+other);
    }
    public static string Run(Cooling profile,bool boost,Action<string> progress){
        profile.Validate();Check();
        using(var mutex=new Mutex(false,@"Local\Synora.KrakenFlow")){
            try{if(!mutex.WaitOne(0))throw new IOException("Kraken busy");}catch(AbandonedMutexException){}
            try{
                using(var h=new Nzxt(Nzxt.Kraken,true)){
                    var raw=h.Status();
                    progress(Status(raw));
                    if(boost&&raw[1]>=42)throw new IOException("Test < 42 °C");
                    Check();
                    try{
                        h.SetCurve(profile);
                        Thread.Sleep(2600);
                        var baseline=h.Status();
                        progress(Status(baseline));
                        if(boost){
                            try{
                                h.Boost();
                                for(int i=0;i<4;i++){Thread.Sleep(900);progress(Status(h.Status()));}
                            }finally{h.SetCurve(profile);}
                            int rpm=baseline[3]*256+baseline[4];
                            for(int i=0;i<18;i++){
                                Thread.Sleep(2000);
                                var current=h.Status();progress(Status(current));
                                if(i>=2&&current[3]*256+current[4]<=rpm*1.12+50)return Status(current);
                            }
                            throw new IOException("RPM · check fan response");
                        }
                        return Status(h.Status());
                    }catch(Exception e){
                        try{h.SetCurve(new Cooling());}catch{throw new IOException("USB · check cooling immediately",e);}
                        throw new IOException("Balanced · "+e.Message,e);
                    }
                }
            }finally{mutex.ReleaseMutex();}
        }
    }
}
partial class Nzxt {
    void Duty(int index,int temp,int duty){
        if(product!=Kraken||!Compatible||duty<35||duty>100)throw new IOException("PWM");
        var p=new byte[65];p[0]=2;p[1]=0x4d;p[2]=(byte)index;p[3]=(byte)temp;p[4]=(byte)duty;
        WriteReport(p);
    }
    internal void SetCurve(Cooling curve){
        curve.Validate();
        for(int ch=0;ch<2;ch++)for(int i=0;i<36;i++){
            int t=Cooling.Temp(i);
            Duty((ch==0?128:192)+i,t,Cooling.At(ch==0?curve.Fan:curve.Pump,t));
        }
    }
    internal void LiveDuty(int fan,int pump){
        if(fan<35||pump<60||fan>100||pump>100)throw new IOException("PWM");
        Duty(0,0,fan);Duty(64,0,pump);
    }
    internal void Boost(){Duty(0,0,100);}
}
