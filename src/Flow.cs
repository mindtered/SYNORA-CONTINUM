using System;
using System.IO;
using System.Linq;
using System.Threading;

public sealed class Cooling {
    public static readonly int[] Degrees={20,30,35,40,45,50};
    public int[] Fan={40,50,60,70,90,100},Pump={65,70,80,90,100,100};
    public Cooling Copy(){return new Cooling{Fan=(int[])Fan.Clone(),Pump=(int[])Pump.Clone()};}
    public void Validate(){
        foreach(var a in new[]{Fan,Pump}){
            if(a==null||a.Length!=6||a[5]!=100)throw new InvalidDataException("Curve");
            for(int i=0;i<6;i++)if(a[i]>(100)||a[i]<(a==Fan?35:60)||(i>0&&a[i]<a[i-1])||(i==4&&a[i]<85))
                throw new InvalidDataException("PWM");
        }
    }
    public static int At(int[] a,double t){
        if(t<=20)return a[0];
        for(int i=1;i<6;i++)if(t<=Degrees[i])return a[i-1]+(int)Math.Round((a[i]-a[i-1])*(t-Degrees[i-1])/(Degrees[i]-Degrees[i-1]));
        return 100;
    }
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
    internal void Boost(){Duty(0,0,100);}
}


