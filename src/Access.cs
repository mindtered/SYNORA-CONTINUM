using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.ComponentModel;

partial class App {
    async void Access(bool enable,bool auto){
        if(busy||bench||scanning){accessButton.IsChecked=access.Connected;return;}
        busy=true;win.IsEnabled=false;
        bool end=false,hide=false;
        try{
            if(!enable){
                await Task.Run(()=>access.Dispose());
                if(core!=null){core.Current.Remove("cpuT");foreach(var k in new System.Collections.Generic.List<string>(core.Current.Keys))if(k.StartsWith("board|"))core.Current.Remove(k);}
                verified=false;
                Notify(T("Доступ отключён","Hardware access disabled"));return;
            }
            await Task.Run(()=>access.Open());
            Notify(access.Sensor?T("Доступ включён · CPU, плата и DDR","Hardware access enabled · CPU, board and DDR"):
                T("Доступ включён · датчик CPU недоступен","Hardware access enabled · CPU sensor unavailable"));
            if(auto&&core!=null&&core.Kit&&cfg.Restore!=""&&!Settings.Enabled("NordRAM")){
                int result=await Task.Run(()=>access.Command(cfg.Profiles[cfg.Restore],15));
                if(result!=0){Notify(T("Профиль не применён · код ","Restore failed · code ")+result);return;}
                cfg.Last=(int[])cfg.Profiles[cfg.Restore].Clone();draft=(int[])cfg.Last.Clone();profile=cfg.Restore;
                Save();end=!cfg.Tray&&!HasWidgets;
            }
            hide=auto&&(cfg.Tray||HasWidgets);
        }catch(Win32Exception e){
            Notify(e.NativeErrorCode==1223?T("Отмена · обычный мониторинг","Cancelled · standard monitoring"):e.Message);
        }catch(Exception e){Notify(e.Message);}
        finally{
            busy=false;win.IsEnabled=true;Draw();
            if(end){exit=true;win.Close();}
            else if(hide)Hide();else Schedule();
        }
    }
    static int SessionTest(){
        try{
            var old=Settings.Load(Settings.FileName);
            Console.WriteLine("Settings valid, profiles: "+old.Profiles.Count);
        }catch(Exception e){Console.WriteLine("Settings: "+e.Message);}
        using(var session=new AccessSession()){
            try{
                session.Open();
                Console.WriteLine("Connected="+session.Connected+"  CPU="+session.Sensor);
                for(int i=0;i<4;i++){
                    var s=new Sample();session.Read(s);
                    Console.WriteLine("Tctl/Tdie="+s.Get("cpuT"));
                    foreach(var x in s)if(x.Key.StartsWith("board|"))Console.WriteLine(x);
                    Thread.Sleep(500);
                }
                session.Dispose();
                Console.WriteLine("Closed="+!session.Connected);
                return 0;
            }catch(Exception e){Console.WriteLine(e.ToString());return 1;}
        }
    }
}
