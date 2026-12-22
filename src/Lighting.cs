using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using System.Windows.Media;

partial class App {
    bool nzPage=true,looking;
    int nzSelection=15;
    Scene nzDraft;
    byte[][] ports;
    string portError,sceneName="";
    int PortMask(){
        int m=core.PumpRgb?3:0;
        if(core.HubRgb&&ports!=null)for(int i=0;i<2;i++)if(ports[i].Length>0)m|=4<<i;
        return m;
    }
    byte[][] InspectPorts(){
        string other=Nzxt.Conflict();if(other!=null)throw new IOException("RGB · "+other);
        lock(Nzxt.SmartLock)using(var controller=new Nzxt(core.Controller,true))return controller.Ports();
    }
    async void FindPorts(){
        if(looking||ports!=null||busy||scanning||closed||core==null||!core.HubRgb)return;
        looking=true;portError=null;
        var source=core;
        try{
            await Task.Yield();var found=await Task.Run(()=>InspectPorts());
            if(core==source)ports=found;
        }catch(Exception e){if(core==source)portError=e.GetBaseException().Message;}
        finally{
            looking=false;
            if(!closed&&page==1&&nzPage)Draw();
        }
    }
    async void BeginSession(bool auto){
        bool nzBoot=auto&&cfg.NzxtRestore!="";
        if(nzBoot){
            busy=true;win.IsEnabled=false;
            try{
                while(scanning)await Task.Delay(60);
                if(core==null)throw new IOException("USB");
                var scene=cfg.Scenes[cfg.NzxtRestore].Copy();scene.CheckHardware(core);
                if((scene.Mask&12)!=0&&core.HubRgb)ports=await Task.Run(()=>InspectPorts());
                if((scene.Mask&PortMask())!=scene.Mask)throw new IOException(T("Проверь подключение NZXT","Check NZXT connection"));
                await Task.Run(()=>scene.Send(ports,core));
                Remember(scene);nzDraft=cfg.NzxtLast.Copy();sceneName=cfg.NzxtRestore;
                Notify(T("Профиль NZXT отправлен","NZXT profile sent"));
            }catch(Exception e){Notify(T("NZXT не восстановлен · ","NZXT restore failed · ")+e.GetBaseException().Message);auto=false;}
            finally{busy=false;win.IsEnabled=true;}
        }
        while(scanning)await Task.Delay(60);
        if(closed)return;
        bool ramBoot=auto&&core!=null&&core.Kit&&cfg.Restore!=""&&!Settings.Enabled("NordRAM");
        if(nzBoot&&auto&&!cfg.Tray&&!HasWidgets&&!ramBoot){exit=true;win.Close();return;}
        if((!cfg.SkipAccess&&core!=null&&core.CanAccess)||ramBoot)Access(true,auto);
        else if(auto&&(cfg.Tray||HasWidgets))Hide();
    }
    void Remember(Scene scene){
        for(int i=0;i<4;i++)if((scene.Mask&(1<<i))!=0)cfg.NzxtLast.Zones[i]=scene.Zones[i].Copy();
        cfg.NzxtLast.Mask|=scene.Mask;
        cfg.NzxtLast.Bind(core);knownColors|=scene.Mask;
        Save();
    }
    async void ApplyNzxt(){
        if(busy||scanning||looking||pendingDiscovery)return;
        var scene=nzDraft.Copy();scene.Mask=PortMask()&nzSelection;scene.Bind(core);
        if(scene.Mask==0)return;
        busy=true;win.IsEnabled=false;
        try{
            knownColors&=~scene.Mask;
            var actual=((scene.Mask&12)!=0&&scene.Zones.Skip(2).Any(v=>v.Mapped))?await Task.Run(()=>InspectPorts()):ports;
            await Task.Run(()=>scene.Send(actual,core));
            Remember(scene);
            Notify(T("NZXT · команды подсветки отправлены","NZXT · lighting commands sent"));
        }catch(Exception e){Notify(T("Проверь подсветку · ","Check lighting · ")+e.GetBaseException().Message);}
        finally{busy=false;win.IsEnabled=true;Draw();}
    }
    string PortLabel(int n){
        if(ports==null)return portError==null?T("Поиск…","Scanning…"):T("Нет ответа","Unavailable");
        if(ports[n].Length==0)return T("Не подключено","Empty");
        return string.Join(" + ",ports[n].GroupBy(x=>x).Select(g=>{
            string name;
            switch(g.Key){
                case 4:name="HUE 2 · 300 mm";break;
                case 5:name="HUE 2 · 250 mm";break;
                case 6:name="HUE 2 · 200 mm";break;
                case 12:name="AER RGB 2 · 140 mm";break;
                default:name="LED 0x"+g.Key.ToString("X2");break;
            }
            return (g.Count()>1?g.Count()+" × ":"")+name;
        }));
    }
    void Alter(Action<Light> action,bool repaint=true){
        int m=nzSelection&PortMask();
        for(int i=0;i<4;i++)if((m&(1<<i))!=0)action(nzDraft.Zones[i]);
        if(repaint)Draw();
    }
    void NzxtRestoreSetting(bool start){
        string[] names=new[]{T("Не применять","Do not apply")}.Concat(cfg.Scenes.Keys.OrderBy(n=>n)).ToArray();
        int ix=Array.IndexOf(names,cfg.NzxtRestore,1);
        var select=Select(names,Math.Max(0,ix),i=>{cfg.NzxtRestore=i==0?"":names[i];Save();Draw();});
        select.IsEnabled=start;Setting(T("NZXT при входе · USB","NZXT at sign-in · USB"),select);
    }
    void NzxtProfiles(){
        var names=cfg.Scenes.Keys.OrderBy(n=>n).ToArray();
        var pick=Select(names,Array.IndexOf(names,sceneName),i=>{
            var saved=cfg.Scenes[names[i]];
            saved.CheckHardware(core);sceneName=names[i];
            pixelZone=-1;dots.Clear();nzSelection=saved.Mask;
            for(int j=0;j<4;j++)if((saved.Mask&(1<<j))!=0)nzDraft.Zones[j]=saved.Zones[j].Copy();
            Draw();
        },160);
        var name=new TextBox{Width=154,Text=sceneName,MaxLength=40,ToolTip=T("Имя профиля","Profile name")};
        var save=Btn(T("Сохранить","Save"),()=>{
            string key=name.Text.Trim();
            if(!Settings.ValidName(key)){Notify(T("Введи имя профиля","Enter a profile name"));return;}
            if(!cfg.Scenes.ContainsKey(key)&&cfg.Scenes.Count>=80){Notify(T("Максимум 80 профилей","Up to 80 profiles"));return;}
            if(cfg.Scenes.ContainsKey(key)&&MessageBox.Show(T("Заменить профиль?","Overwrite profile?"),key,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            Scene scene=nzDraft.Copy();scene.Mask=nzSelection&PortMask();scene.Bind(core);
            if(scene.Mask==0)return;
            cfg.Scenes[key]=scene;sceneName=key;Save();Draw();Notify(T("Профиль NZXT сохранён","NZXT profile saved"));
        });
        save.IsEnabled=(nzSelection&PortMask())!=0&&!looking;
        var remove=Btn(T("Удалить","Delete"),()=>{
            if(sceneName==""||MessageBox.Show(T("Удалить профиль?","Delete profile?"),sceneName,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            cfg.Scenes.Remove(sceneName);if(cfg.NzxtRestore==sceneName)cfg.NzxtRestore="";
            sceneName="";Save();Draw();
        });remove.IsEnabled=sceneName!="";
        var row=new WrapPanel();
        foreach(var e in new FrameworkElement[]{pick,name,save,remove}){e.Margin=new Thickness(0,0,8,4);row.Children.Add(e);}
        Add(Text(T("Профиль NZXT · выбранные зоны","NZXT profile · selected zones"),15),Gap(8),row);
    }
    void NzxtPage(){
        if(core.HubRgb&&ports==null&&portError==null&&!looking&&!busy&&!scanning)FindPorts();
        var modes=cfg.Language=="ru"?new[]{"Выключено","Постоянный","Дыхание","Пульс","Спектр","Затухание"}:new[]{"Off","Static","Breathing","Pulse","Spectrum","Fade"};
        int available=PortMask(),sel=available&nzSelection;
        var all=Switch(T("Все","All"),sel!=0&&sel==available,v=>{Zone(v?15:0);});
        var left=Stack(Pair(Text(T("Зоны подсветки","Lighting zones"),17),all),Gap(8));
        string[] titles={T("Логотип","Logo"),T("Кольцо","Ring"),"LED 1","LED 2"};
        for(int i=0;i<4;i++){
            if(i<2?!core.PumpRgb:!core.HubRgb)continue;
            if(i%2==0){
                left.Children.Add(Line());left.Children.Add(Text(Catalog.Name(i==0?core.Cooler:core.Controller),14,accentInk,true));
            }
            int bit=1<<i;var value=nzDraft.Zones[i];bool enabled=(available&bit)!=0;
            var check=Switch("",(sel&bit)!=0,v=>Zone(nzSelection^bit));
            var title=Btn(titles[i],()=>Zone(bit));title.IsEnabled=enabled;title.Padding=new Thickness(5,3,5,3);
            check.IsEnabled=enabled;
            var badge=Btn(enabled?modes[value.Mode]:"—",()=>{Zone(bit);});
            badge.IsEnabled=enabled;badge.ToolTip=T("Выбрать только эту зону","Select this zone only");
            var swatch=Box(null,!enabled||value.Mode==0?D:value.Mode==4?"#65DDEB":Hex(value.Color),0);
            swatch.Width=17;swatch.Height=17;swatch.VerticalAlignment=VerticalAlignment.Center;
            if(value.Mode!=4)swatch.Opacity=Math.Max(.08,value.Level/100.0);
            left.Children.Add(Gap(7));left.Children.Add(Pair(Row(check,title),Row(swatch,Gap(8),badge)));
            if(i>=2)left.Children.Add(Text(PortLabel(i-2),12,M));
        }
        if(pixelZone>0&&(sel!=(1<<pixelZone)||nzDraft.Zones[pixelZone].Pixels==null)){pixelZone=-1;dots.Clear();}
        if((sel==2&&!Catalog.X3(core.Cooler))||sel==4||sel==8)Map(left,sel==2?1:sel==4?2:3);
        else if(sel==2)left.Children.Add(Text(T("X3 · цвет всего кольца","X3 · whole ring color"),13,M));
        else if(sel!=1)left.Children.Add(Text(T("Нажми на название зоны для выбора диодов","Click a zone name to edit LEDs"),13,M));
        var editor=Stack(Text(T("Эффект","Effect"),15,M),Gap(8));
        var selected=nzDraft.Zones.Where((v,i)=>(sel&(1<<i))!=0).ToArray();
        if(selected.Length==0)editor.Children.Add(Text(T("Выбери зоны слева","Select zones on the left")));
        else{
            var first=selected[0];
            bool mixed=selected.Any(z=>z.Mode!=first.Mode);
            editor.Children.Add(Select(modes,mixed?-1:first.Mode,i=>{dots.Clear();pixelZone=-1;Alter(v=>v.Mode=i);}));
            if(mixed)editor.Children.Add(Text(T("Разные эффекты","Mixed effects"),13,M));
            if(!mixed&&first.Mode>0&&first.Mode!=4){
                int color=pixelZone>0&&dots.Count>0?first.Pixels[dots.Min()]:first.Color;
                var choices=new WrapPanel();
                foreach(string hex in new[]{"#FF006A","#ED5267","#E6B568","#61ED98","#65DDEB","#586AFF","#B05BFF","#FFFFFF"}){
                    var b=Btn("",()=>ColorEdit(Convert.ToInt32(hex.Substring(1),16)));b.Background=B(hex);
                    b.Padding=new Thickness(0);b.Width=25;b.Height=25;b.Margin=new Thickness(0,12,6,12);b.ToolTip=hex;choices.Children.Add(b);
                }
                editor.Children.Add(choices);
                var input=new TextBox{Width=96,MaxLength=7,Text=selected.All(z=>z.Color==first.Color)?Hex(color):"",ToolTip="#RRGGBB"};
                Action commit=()=>{
                    string h=input.Text.TrimStart('#');
                    if(!System.Text.RegularExpressions.Regex.IsMatch(h,"^[0-9a-fA-F]{6}$")){Notify("#RRGGBB");return;}
                    ColorEdit(Convert.ToInt32(h,16));
                };
                input.KeyDown+=(o,e)=>{if(e.Key==System.Windows.Input.Key.Enter)commit();};
                editor.Children.Add(Row(input,Gap(6),Btn("HEX ↵",commit),Gap(6),Btn("RGB…",()=>Pick(Hex(color),v=>ColorEdit(Convert.ToInt32(v.Substring(1),16))))));
                editor.Children.Add(Gap(8));RgbSliders(editor,color,input);editor.Children.Add(Gap(8));
                var label=Text(selected.All(z=>z.Level==first.Level)?first.Level+" %":"—",14,W,true);
                var slider=new Slider{Minimum=0,Maximum=100,Value=first.Level,TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true};
                slider.ValueChanged+=delegate{label.Text=slider.Value+" %";Alter(z=>z.Level=(int)slider.Value,false);};
                editor.Children.Add(Pair(Text(T("Яркость цвета","Color brightness"),14,M),label));editor.Children.Add(slider);
            }
            if(!mixed&&first.Mode==2&&selected.Any(v=>v.Mapped)&&(sel&12)!=0)editor.Children.Add(Text(T("NZXT · скорость адресного дыхания задана контроллером","NZXT · per-LED breathing uses a fixed speed"),12,M));
            else if(!mixed&&first.Mode>=2){
                editor.Children.Add(Gap(8));editor.Children.Add(Text(T("Скорость","Speed"),14,M));editor.Children.Add(Gap(6));
                editor.Children.Add(Select(new[]{"1","2","3","4","5"},selected.All(z=>z.Speed==first.Speed)?first.Speed:-1,i=>Alter(z=>z.Speed=i)));
            }
        }
        left.IsEnabled=editor.IsEnabled=!looking;Add(Columns(Box(left),Box(editor)),Gap(12));
        if(portError!=null)Add(Text(portError,13,Warn),Gap(6));
        var send=Btn(T("Применить","Apply"),ApplyNzxt,true);send.IsEnabled=sel!=0&&!looking;
        var buttons=new WrapPanel();
        var mark=Btn(T("Тест диодов · 4 с","LED test · 4s"),MarkPixels);
        int testMask=sel&(Catalog.X3(core.Cooler)?12:14);
        mark.IsEnabled=!bench&&!looking&&testMask!=0&&(testMask&knownColors)==testMask;
        mark.ToolTip=T("Сначала примени цвет для возврата","Apply the return color first");
        editor.Children.Add(Gap(14));editor.Children.Add(Row(send,Gap(8),mark));
        foreach(var b in new[]{Btn(T("Выключить всё NZXT","All NZXT off"),()=>{dots.Clear();pixelZone=-1;nzSelection=15;Alter(z=>z.Mode=0);}),
            Btn(T("Отменить","Undo"),()=>{nzDraft=cfg.NzxtLast.Copy();sceneName="";Zone(nzSelection);}),
            Btn(T("Найти зоны","Scan zones"),()=>{knownColors=0;portError=null;ports=null;Zone(nzSelection);})}){
            b.Margin=new Thickness(0,0,8,4);buttons.Children.Add(b);
        }
        if(looking)buttons.IsEnabled=false;
        Add(buttons,Gap(6),Text(looking?T("Определяю аксессуары NZXT…","Detecting NZXT accessories…"):
            T("Предпросмотр · HEX подтверди Enter. «Применить» меняет только подсветку выбранных зон.","Preview · Confirm HEX with Enter. Apply changes lighting on selected zones only."),13,M),Line());
        NzxtProfiles();
    }
}
