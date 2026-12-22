using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using System.Collections.Generic;

public sealed class Bundle {
    public int[] Ram;
    public Scene Lights;
    public Cooling Kraken;
    public CaseCurve[] Fans;
    public int Mask,ControllerId;
    public static Bundle Snapshot(int[] ram,Scene lights,Cooling kraken,CaseCurve[] fans,int mask){
        var b=new Bundle{Ram=ram==null?null:(int[])ram.Clone(),Lights=lights==null?null:lights.Copy(),
            Kraken=kraken==null?null:kraken.Copy(),Fans=fans==null?null:fans.Select(f=>f.Copy()).ToArray(),Mask=mask};
        b.Validate();return b;
    }
    public void Validate(){
        if(Ram==null&&Lights==null&&Kraken==null&&Fans==null)throw new InvalidDataException("Sync");
        if(Ram!=null)Rgb.Check(Ram);
        if(Lights!=null){Lights.Validate();if(Lights.Mask==0)throw new InvalidDataException("LED");}
        if(Kraken!=null)Kraken.Validate();
        if(Fans==null){if(Mask!=0)throw new InvalidDataException("PWM");}
        else{
            if(Mask<1||Mask>7||Fans.Length!=3||Fans.Any(c=>c==null))throw new InvalidDataException("PWM");
            foreach(var c in Fans)c.Validate();
        }
    }
    public string Summary(){
        return string.Join("  +  ",new[]{Ram!=null?"DDR":null,Lights!=null?"NZXT RGB":null,Kraken!=null?"Kraken PWM":null,
            Fans!=null?"NZXT PWM "+string.Join("/",Enumerable.Range(0,3).Where(i=>(Mask&(1<<i))!=0).Select(i=>i+1)):null}.Where(x=>x!=null));
    }
    internal void Require(Core core){
        Validate();
        if(Ram!=null&&!core.Kit)throw new IOException("DDR · ?");
        if(Kraken!=null&&!core.HasKraken)throw new IOException("Kraken X2 · ?");
        if(Fans!=null&&(!core.HasSmart||core.Controller!=(ControllerId==0?Nzxt.Smart:ControllerId)))throw new IOException("NZXT PWM · profile mismatch");
        if(Lights!=null)Lights.CheckHardware(core);
    }
}
partial class App {
    string syncName="",syncReport="";
    bool syncEdit;
    Bundle Capture(bool ram,bool nz,bool cooler,bool fans){
        Scene lights=null;
        if(nz){
            lights=nzDraft.Copy();lights.Bind(core);lights.Mask=PortMask()&nzSelection;
            if(lights.Mask==0||(core.HubRgb&&ports==null&&(nzSelection&12)!=0))
                throw new IOException(T("Выбери зоны в RGB → NZXT","Select zones in RGB → NZXT"));
        }
        InitCurves();
        var b=Bundle.Snapshot(ram?draft:null,lights,cooler?(drafts??cfg.Curves)[selectedCurve]:null,
            fans?(caseDraft??cfg.CaseFans).Skip(selectedCurve*3).Take(3).ToArray():null,fans?fanMask:0);
        if(fans)b.ControllerId=core.Controller;
        b.Require(core);
        return b;
    }
    void SyncPanel(){
        var names=cfg.Bundles.Keys.OrderBy(n=>n).ToArray();
        if(!cfg.Bundles.ContainsKey(syncName))syncName=names.FirstOrDefault()??"";
        var row=new WrapPanel();
        var pick=Select(names,Array.IndexOf(names,syncName),i=>{syncName=names[i];syncReport="";Draw();},160);
        var apply=Btn(T("Применить","Apply"),ApplyBundle,true);
        var remove=Btn(T("Удалить","Delete"),()=>{
            if(MessageBox.Show(T("Удалить общий профиль?","Delete this combined profile?"),syncName,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            cfg.Bundles.Remove(syncName);syncName=syncReport="";Save();Draw();
        });
        foreach(var b in new FrameworkElement[]{pick,apply,Btn(syncEdit?T("Свернуть","Close"):T("Сохранить текущие","Save current"),()=>{syncEdit=!syncEdit;Draw();}),remove}){
            b.Margin=new Thickness(0,0,6,6);row.Children.Add(b);
        }
        pick.IsEnabled=remove.IsEnabled=names.Length>0;apply.IsEnabled=names.Length>0&&!bench&&!busy;
        var panel=Stack(Text(T("Общие профили","Combined profiles"),17),Gap(8),row);
        if(syncName!="")panel.Children.Add(Text(cfg.Bundles[syncName].Summary(),13,accentInk));
        if(syncEdit){
            var checks=new WrapPanel();
            Func<string,bool,bool,CheckBox> option=(title,show,on)=>{
                var c=Switch(title,on&&show,b=>{});c.Margin=new Thickness(0,6,14,6);
                if(show)checks.Children.Add(c);return c;
            };
            var ram=option("DDR",core.Kit,true);
            var nz=option("NZXT RGB",core.PumpRgb||core.HubRgb,PortMask()!=0&&(!core.HubRgb||ports!=null));
            var kr=option("Kraken · "+presets[selectedCurve],core.HasKraken,false);
            var fans=option("NZXT · "+presets[selectedCurve],core.HasSmart&&fanMask!=0,false);
            var name=new TextBox{Width=175,MaxLength=40,ToolTip=T("Имя профиля","Profile name")};
            panel.Children.Add(Line());
            panel.Children.Add(Text(T("Снимок текущих настроек редакторов. DDR целиком, NZXT и PWM по выбранным каналам.","Snapshot of editor values. All DDR, selected NZXT and PWM channels."),13,M));
            panel.Children.Add(checks);
            panel.Children.Add(Row(name,Gap(8),Btn(T("Сохранить","Save"),()=>{
                string key=name.Text.Trim();
                if(!Settings.ValidName(key)){Notify(T("Введи имя профиля","Enter a name"));return;}
                if(new[]{ram,nz,kr,fans}.All(c=>c.IsChecked!=true)){Notify(T("Выбери компоненты","Choose devices"));return;}
                var b=Capture(ram.IsChecked==true,nz.IsChecked==true,kr.IsChecked==true,fans.IsChecked==true);
                Bundle old;cfg.Bundles.TryGetValue(key,out old);
                if(old==null&&names.Length>=60){Notify(T("Максимум 60 профилей","Up to 60 profiles"));return;}
                if(old!=null&&MessageBox.Show(T("Заменить профиль?","Overwrite?"),key,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                cfg.Bundles[key]=b;
                try{Save();}catch{if(old==null)cfg.Bundles.Remove(key);else cfg.Bundles[key]=old;throw;}
                syncName=key;syncEdit=false;syncReport="";Draw();
            })));
        }
        if(syncReport!="")panel.Children.Add(Text(syncReport,13,W));
        Add(Box(panel),Gap(14));
    }
    async void ApplyBundle(){
        if(!cfg.Sync||busy||scanning||pendingDiscovery||bench||looking||fanScan||!cfg.Bundles.ContainsKey(syncName))return;
        var b=cfg.Bundles[syncName];var sent=new List<string>();
        busy=true;win.IsEnabled=false;
        try{
            b.Require(core);
            if(b.Kraken!=null&&b.Kraken.Source!=0&&Cooling.Sensor(core.Current,b.Kraken.Source-1)<0)throw new IOException("Kraken · °C");
            if(b.Ram!=null&&(!access.Connected||Rgb.Conflict()))throw new IOException(T("Включи доступ к железу и закрой другие программы DDR","Enable hardware access and close other DDR apps"));
            if(b.Fans!=null&&guard!=null)throw new IOException(T("Сначала останови текущие кривые NZXT в Pulse","Stop NZXT fan control in Pulse first"));
            if(b.Kraken!=null||b.Fans!=null){
                string note=b.Summary()+Environment.NewLine+T("Применить кривые охлаждения? Старые кривые Kraken не читаются. Контроллер вентиляторов требует запущенной SYNORA и при остановке запрашивает 100%.","Apply cooling? Previous Kraken curves cannot be read. Fan control requires SYNORA and requests 100% on stop.");
                if(MessageBox.Show(note,syncName,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            }
            if(b.Fans!=null||b.Kraken!=null||b.Lights!=null)Cooling.Check();
            if(b.Lights!=null){
                if((b.Lights.Mask&12)!=0)ports=await Task.Run(()=>InspectPorts());
                if((PortMask()&b.Lights.Mask)!=b.Lights.Mask)throw new IOException("NZXT LED · ?");
                for(int i=0;i<4;i++)if((b.Lights.Mask&(1<<i))!=0)Nzxt.VerifyPixels(i,b.Lights.Zones[i],ports);
            }
            if(b.Kraken!=null)await Task.Run(()=>{using(var h=new Nzxt(Nzxt.Kraken,true))Cooling.Status(h.Status());});
            if(b.Fans!=null){
                var data=await Task.Run(()=>{using(var h=new Nzxt(core.Controller,true))return h.Fans(false);});
                for(int i=0;i<3;i++)if((b.Mask&(1<<i))!=0&&(!FanGuard.Ready(data,i)||b.Fans[i].Target(core.Current)<0))throw new IOException("Pulse · Fan "+(i+1)+" / °C");
            }
            if(b.Ram!=null){
                int rc=await Task.Run(()=>access.Command(b.Ram,15));
                if(rc!=0)throw new IOException("DDR · "+rc);
                sent.Add("DDR");cfg.Last=(int[])b.Ram.Clone();draft=(int[])b.Ram.Clone();profile="";Save();
            }
            if(b.Lights!=null){
                knownColors&=~b.Lights.Mask;
                await Task.Run(()=>b.Lights.Send(ports,core));sent.Add("NZXT RGB");Remember(b.Lights);
                for(int i=0;i<4;i++)if((b.Lights.Mask&(1<<i))!=0)nzDraft.Zones[i]=b.Lights.Zones[i].Copy();
                nzSelection=b.Lights.Mask;pixelZone=-1;dots.Clear();sceneName="";
            }
            if(b.Kraken!=null){chipRule=null;while(chipWriting)await Task.Delay(50);applied=-1;widgetError="";flowReport=syncName+" · "+await Task.Run(()=>Cooling.Run(b.Kraken,false,x=>{}));if(b.Kraken.Source!=0)chipRule=b.Kraken.Copy();Schedule();sent.Add("Kraken");}
            if(b.Fans!=null){
                LaunchGuard(b.Mask,b.Fans.Select(c=>c.Copy()).ToArray(),syncName);
                await Task.Delay(1800);
                if(guard==null||guard.HasExited)throw new IOException("NZXT PWM · "+caseInfo);
                sent.Add("NZXT PWM");
            }
            syncReport=T("Отправлено · ","Sent · ")+string.Join(", ",sent);
        }catch(Exception e){syncReport=(sent.Count>0?T("Успели отправить · ","Already sent · ")+string.Join(", ",sent)+"  |  ":"")+e.Message;}
        finally{busy=false;win.IsEnabled=true;Draw();Notify(syncReport);}
    }
}
