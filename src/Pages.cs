using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Text;
using Microsoft.Win32;

partial class App {
    TextBlock Live(Func<Sample,string> fn,int size=15,string color=null){
        var b=Text("",size,color,true);
        bindings.Add(s=>{string x=fn(s);if(b.Text!=x)b.Text=x;});return b;
    }
    string Value(Sample s,string key,string unit,string format="0.#"){
        var v=s.Get(key);return v.HasValue?v.Value.ToString(format)+" "+unit:NA;
    }
    string Uptime(Sample s){
        if(!s.ContainsKey("up"))return NA;
        var t=TimeSpan.FromSeconds(s["up"]);
        return t.Days+T(" д  "," d  ")+t.ToString(@"hh\:mm\:ss");
    }
    string Unique(string id){return string.Join(" / ",core.Devices.Where(d=>d.Type==id).Select(d=>d.Name).Distinct());}
    string Ram(){
        int n=core.Devices.Count(d=>d.Type=="DIMM");
        return n==0?NA:(core.Kit?"TOUGHRAM DDR4 · ":core.Memory==null?"":core.Memory.Name+" · ")+(core.InstalledBytes>>30)+" GiB · "+n+" DIMM · "+Unique("RAMspeed");
    }
    string Board(){return core.Name("Board");}
    string[] Labels(){return new[]{T("Система","OS"),T("Плата","Board"),T("Чипсет","Chipset"),"CPU","GPU","RAM",T("Накопители","Storage"),T("СЖО","Cooling")};}
    string[] Values(){return new[]{core.Name("OS"),Board(),core.Name("Chipset"),core.Name("CPU"),core.Name("GPU"),Ram(),core.Name("Disk"),core.Name("Cooling")};}
    void Copy(){
        var s=new StringBuilder("SYNORA CONTINUUM   /   "+Environment.MachineName+"\r\n");
        s.AppendLine(new string('─',46));var vals=Values();var keys=Labels();
        for(int i=0;i<keys.Length;i++)s.AppendLine(keys[i].PadRight(16)+(vals[i]==""?NA:vals[i]));
        foreach(var d in core.Devices.Where(d=>d.Type=="DIMM"))s.AppendLine("  "+d.Name);
        s.AppendLine(T("В работе","Uptime").PadRight(16)+Uptime(core.Current));
        Clipboard.SetText(s.ToString());Notify(T("Конфигурация скопирована","Configuration copied"));
    }
    Border Stat(string name,string key,string sub,string unit){
        var line=new System.Windows.Shapes.Polyline{Stroke=accent,StrokeThickness=1.5};
        var canvas=new Canvas{Height=48,ClipToBounds=true};canvas.Children.Add(line);
        Action<Sample> redraw=s=>{
            var pts=new PointCollection();int index=60;
            for(int i=history.Count-1;i>=0;i--){
                double v;if(!history[i].TryGetValue(key,out v))break;
                pts.Add(new Point(canvas.ActualWidth*index--/60,46-Math.Min(100,v)*.44));
            }line.Points=pts;
        };
        bindings.Add(redraw);canvas.SizeChanged+=delegate{redraw(core.Current);};
        return Box(Stack(Pair(Text(name,15,M),Live(s=>Value(s,sub,unit),13,M)),Gap(6),Live(s=>Value(s,key,"%","0"),28),canvas));
    }
    void Overview(){
        Add(Pair(Text(T("Обзор системы","System overview"),26),Btn(T("Копировать","Copy configuration"),Copy)),Gap(20));
        if(cfg.Sync)SyncPanel();
        var details=Stack(Text(Environment.MachineName,19,accentInk,true),Gap(10));
        var keys=Labels();var vals=Values();
        for(int i=0;i<keys.Length;i++)details.Children.Add(Fact(keys[i],Text(vals[i]==""?NA:vals[i],15,W,true)));
        details.Children.Add(Fact(T("В работе","Uptime"),Live(Uptime)));
        var mark=new System.Windows.Shapes.Path{Width=140,Height=124,Stretch=Stretch.Fill,VerticalAlignment=VerticalAlignment.Center,
            Data=Geometry.Parse("M32 4H160L128 44H0Z M0 54H128L160 94H32Z M32 104H160L128 144H0Z"),Fill=accent,Opacity=.85};
        var wrap=new DockPanel();var side=new Border{Child=mark,Margin=new Thickness(10,0,36,0)};wrap.Children.Add(side);wrap.Children.Add(details);
        wrap.SizeChanged+=delegate{side.Visibility=wrap.ActualWidth<730?Visibility.Collapsed:Visibility.Visible;};
        Add(Line(),wrap,Line(),Gap(10),Columns(Stat("CPU","cpu","cpuT","°C"),Stat("GPU","gpu","gpuT","°C"),Stat("RAM","ram","used","GiB")),Gap(16),
            Pair(Text(T("Последние 60 отсчётов","Last 60 samples"),13,M),Btn(T("Все показатели  →","All sensors  →"),()=>Navigate(2))));
    }
    DockPanel Fact(string label,UIElement value){
        var k=Text(label,14,M);k.Width=114;
        var row=new DockPanel{Margin=new Thickness(0,4,0,4)};row.Children.Add(k);row.Children.Add(value);return row;
    }
    StackPanel Card(string name,string caption){
        return Stack(Text(name,17),Gap(4),Text(caption==""?NA:caption,13,M),Line());
    }
    void Metric(StackPanel card,string name,string id,string unit){
        var row=Pair(Text(name,14,M),Live(s=>Value(s,id,unit)));row.Margin=new Thickness(0,4,0,4);card.Children.Add(row);
    }
    void Info(StackPanel card,string key,string v){
        var row=Pair(Text(key,14,M),Text(v==""?NA:v,14,W,true));row.Margin=new Thickness(0,4,0,4);card.Children.Add(row);
    }
    void Pulse(){
        Add(Pair(Text(T("Мониторинг","Monitoring"),26),Switch(T("Расширенный режим","Advanced"),advanced,v=>{advanced=v;Draw();})),Gap(18));
        string load=T("Загрузка","Load"),temp=T("Температура","Temperature"),clock=T("Частота","Clock"),power=T("Мощность","Power"),fan=T("Вентилятор","Fan"),volt=T("Напряжение","Voltage");
        var cpu=Card("CPU",core.Name("CPU"));if(access.Sensor)cpu.Children.Add(Text("Tctl/Tdie · PawnIO",12,accentInk));Metric(cpu,load,"cpu","%");Metric(cpu,temp,"cpuT","°C");Metric(cpu,clock+T(" · оценка"," · estimate"),"mhz","MHz");
        var gpu=Card("GPU",core.Name("GPU"));Metric(gpu,load,"gpu","%");Metric(gpu,temp,"gpuT","°C");Metric(gpu,clock,"gpuHz","MHz");
        var ram=Card("RAM",Ram());Metric(ram,load,"ram","%");Metric(ram,T("Занято","Used"),"used","GiB");Metric(ram,T("Доступно ОС","OS total"),"total","GiB");
        if(advanced){
            cpu.Children.Add(Pair(Text(volt,14,M),Live(s=>{
                if(s.ContainsKey("cpuV"))return Value(s,"cpuV","V","0.000");
                string v=s.Keys.FirstOrDefault(k=>k.StartsWith("board|")&&k.Contains("|Vcore|V|"));
                return v==null?NA:"Vcore · "+Value(s,v,"V","0.000");
            })));Metric(cpu,power,"cpuW","W");
            Metric(gpu,power,"gpuW","W");Metric(gpu,fan,"gpuFan","%");Metric(gpu,"VRAM","vram","GiB");Metric(gpu,volt,"gpuV","V");
            Info(ram,"XMP",NA);Info(ram,"SMBIOS",Unique("RAMvolt"));Info(ram,temp,NA);
        }
        var cooler=Card(T("Охлаждение","Cooling"),core.Name("Cooling"));Metric(cooler,T("Жидкость","Liquid"),"liquid","°C");if(!Catalog.X3(core.Cooler))Metric(cooler,T("Радиатор","Radiator"),"radiator","RPM");Metric(cooler,T("Помпа","Pump"),"pump","RPM");
        if(Catalog.Modern(core.Cooler)){
            Metric(cooler,"Pump PWM","pumpDuty","%");
            if(!Catalog.X3(core.Cooler))Metric(cooler,"Fan PWM","fanDuty","%");
        }
        var board=Card(T("Плата","Board"),Board());Info(board,T("Чипсет¹","Chipset¹"),core.Name("Chipset"));BoardSummary(board);
        var psu=Card(T("Блок питания","Power supply"),T("Цифровая телеметрия","Digital telemetry"));Info(psu,power,NA);Info(psu,temp,NA);Info(psu,fan,NA);
        var cards=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
        foreach(var card in new[]{cpu,gpu,ram,cooler,board,psu}){var b=Box(card);b.Margin=new Thickness(5);cards.Children.Add(b);}
        cards.SizeChanged+=delegate{int n=cards.ActualWidth<840?2:3;if(cards.Columns!=n)cards.Columns=n;};
        Add(cards,Gap(12),Text(T("¹ По модели платы. Частота CPU оценена по данным Windows. SMBIOS показывает конфигурацию, а не замер напряжения.","¹ From board model. CPU clock estimated from Windows counters. SMBIOS voltage is a firmware setting."),13,M));
        if(!advanced)return;
        Add(Gap(14));
        ExtraSensors();
        if(core.HasKraken||core.HasSmart)CoolingPanel();
        Add(Text(T("Датчики платы · каналы Super I/O","Board sensors · Super I/O channels"),18),Gap(8),Box(Columns(Live(s=>BoardValues(s,"°C",true),14),Live(s=>BoardValues(s,"RPM",true),14),Live(s=>BoardValues(s,"V",true),14))),Gap(6),Text(T("Номера каналов взяты из LibreHardwareMonitor. VIN требует сверки с BIOS. Знак ? отмечает температуру ниже 10 °C.","Channel numbers from LibreHardwareMonitor. Verify VIN against BIOS. ? marks values below 10 °C."),13,M));
        Add(Gap(20),Text(T("Источники и устройства","Sources and devices"),19),Line());
        foreach(var d in core.Devices.Where(x=>new[]{"USB","Controller","Sensors","DIMM","Disk","Cooling"}.Contains(x.Type)))Add(Fact(d.Type,Text(d.Name+"  ·  "+d.Features,14)));
        foreach(string err in core.Errors)Add(Text(err,13,Warn));
        Add(Live(s=>string.Join("\n",s.Where(x=>x.Key.StartsWith("wmi|")).Select(x=>x.Key.Substring(4).Replace("|","  ·  ")+"   "+x.Value.ToString("0.##"))),13));
    }
    int[] draft;
    bool verified,expanded=true;
    string profile="";
    static string Hex(int v){return "#"+(v&0xffffff).ToString("X6");}
    void Lighting(){
        Add(Pair(Text(T("Подсветка","Lighting"),26),Text(T("Только внутри корпуса","Internal hardware only"),14,M)),Gap(18));
        bool hasNz=core.PumpRgb||core.HubRgb,hasRam=core.Kit||core.Memory!=null;
        bool gpu=core.GpuRgb!=null;
        if(!gpu)gpuPage=false;
        if(gpu&&!hasNz&&!hasRam&&!core.BoardRgb)gpuPage=true;
        if(gpu||hasNz||core.Kit||core.BoardRgb||(core.Memory!=null&&core.Memory.Enabled))RgbNotice(hasNz);
        if(!core.BoardRgb)boardPage=false;
        if(!gpuPage&&!hasNz&&!hasRam&&core.BoardRgb)boardPage=true;
        if(gpuPage){nzPage=false;boardPage=false;}
        else if(!hasNz)nzPage=false;
        else if(!hasRam&&!boardPage)nzPage=true;
        if(gpu||hasNz||core.BoardRgb){
            var choices=Row();
            if(hasNz)choices.Children.Add(Btn("NZXT",()=>{gpuPage=false;nzPage=true;boardPage=false;Draw();},nzPage&&!boardPage));
            if(hasRam)choices.Children.Add(Btn("DDR",()=>{gpuPage=false;nzPage=false;boardPage=false;Draw();},!gpuPage&&!nzPage&&!boardPage));
            if(core.BoardRgb)choices.Children.Add(Btn(core.UsbRgb==null?T("Плата MSI","MSI board"):core.UsbRgb.Brand,()=>{gpuPage=false;nzPage=false;boardPage=true;Draw();},boardPage));
            if(gpu)choices.Children.Add(Btn("GPU",()=>{gpuPage=true;Draw();},gpuPage));
            foreach(FrameworkElement e in choices.Children)e.Margin=new Thickness(0,0,8,0);
            Add(choices,Gap(16));
            if(gpuPage){GpuPanel();return;}
            if(boardPage){BoardPanel();return;}
            if(nzPage){NzxtPage();return;}
        }
        if(core.Memory!=null){MemoryPanel(core.Memory);return;}
        if(!core.Kit){
            Add(Box(Text(T("Нет доступных зон RGB. Подробности в Настройки → Hardware Report.","No available RGB zones. See Settings → Hardware Report."))));
        }
        else {
            var top=Btn((expanded?"⌃    ":"⌄    ")+Ram(),()=>{expanded=!expanded;Draw();});
            top.HorizontalContentAlignment=HorizontalAlignment.Left;
            Add(Pair(top,Btn(verified?T("ENE проверен","ENE verified"):T("Проверить ENE","Verify ENE"),()=>Send(true))),Gap(10));
            if(expanded){
                string[] modes=cfg.Language=="ru"?new[]{"Постоянный","Дыхание","Мигание","Смена цветов","Радуга","Волна","Бегущий огонь","Мерцание","Выключено"}:
                    new[]{"Static","Breathing","Flashing","Spectrum cycle","Rainbow","Chase fade","Chase","Random flicker","Off"};
                DdrPanel(modes);
                Profiles();
            }
        }


    }
    void Pick(string start,Action<string> done){
        using(var d=new System.Windows.Forms.ColorDialog{FullOpen=true}){
            if(start.Length==7&&start.StartsWith("#"))d.Color=System.Drawing.ColorTranslator.FromHtml(start);
            if(d.ShowDialog()==System.Windows.Forms.DialogResult.OK)done(Hex(d.Color.ToArgb()));
        }
    }
    void Profiles(){
        var names=cfg.Profiles.Keys.OrderBy(x=>x).ToArray();
        var pick=Select(names,Array.IndexOf(names,profile),i=>{
            profile=names[i];draft=(int[])cfg.Profiles[profile].Clone();SelectDdr(AllDdr);
        },160);
        var name=new TextBox{Width=154,Text=profile,MaxLength=40,ToolTip=T("Имя профиля","Profile name")};
        var save=Btn(T("Сохранить","Save"),()=>{
            string n=name.Text.Trim();
            if(!cfg.Profiles.ContainsKey(n)&&cfg.Profiles.Count>=200){Notify(T("Максимум 200 профилей","Up to 200 profiles"));return;}
            if(!Settings.ValidName(n)){Notify(T("Введи имя профиля","Enter profile name"));return;}
            if(cfg.Profiles.ContainsKey(n)&&MessageBox.Show(T("Заменить профиль?","Overwrite profile?"),n,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            cfg.Profiles[n]=(int[])draft.Clone();profile=n;Save();Draw();Notify(T("Профиль сохранён","Profile saved"));
        });
        var del=Btn(T("Удалить","Delete"),()=>{
            if(profile==""||MessageBox.Show(T("Удалить профиль?","Delete profile?"),profile,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            cfg.Profiles.Remove(profile);if(cfg.Restore==profile)cfg.Restore="";profile="";Save();Draw();
        });del.IsEnabled=profile!="";
        var fields=new WrapPanel();
        foreach(var e in new FrameworkElement[]{pick,name,save,del}){e.Margin=new Thickness(0,0,8,4);fields.Children.Add(e);}
        Add(Text(T("Профили · все модули","Profiles · all modules"),15),Gap(8),fields);
    }
    async void Send(bool probe,int mask=15){
        if(busy||scanning)return;
        busy=true;win.IsEnabled=false;
        try{
            Notify(T("Проверяю контроллеры…","Checking controllers…"));
            if(!access.Connected){Notify(T("Включи «Доступ к железу» вверху окна","Enable Hardware access at the top"));return;}
            int result=await Task.Run(()=>access.Command(probe?null:draft,mask));
            if(probe&&(result==15||result==16)){
                verified=result==15;Draw();Notify(verified?T("Проверены четыре ENE","Four ENE controllers verified"):T("ENE на общем адресе. Проверка всех модулей при применении.","Shared ENE address. All modules checked on apply."));return;
            }
            if(probe||result!=0){verified=false;Draw();Notify(result==41?T("Закрой Nord RAM, OpenRGB и SignalRGB","Close Nord RAM, OpenRGB and SignalRGB"):T("Проверь комплект, доступ к PawnIO и SMBus. Код ","Check kit, PawnIO and SMBus access. Code ")+result);return;}
            verified=true;
            for(int i=0;i<20;i++)if((mask&(1<<(i/5)))!=0)cfg.Last[i]=draft[i];
            Save();Draw();Notify(T("Подсветка применена","Lighting applied"));
        }catch(Exception e){Notify(e.Message);}
        finally{busy=false;win.IsEnabled=true;}
    }

    void Setting(string name,FrameworkElement input){
        input.Width=230;Add(Pair(Text(name,15),input),Gap(12));
    }
    void Preferences(){
        Add(Text(T("Настройки","Settings"),26),Gap(18));
        Setting(T("Язык","Language"),Select(new[]{"Русский","English"},cfg.Language=="ru"?0:1,i=>{cfg.Language=i==0?"ru":"en";tray.ContextMenu.MenuItems[1].Text=T("Выход","Exit");Save();Draw();}));
        AppearanceSettings();
        Add(Line());WidgetSettings();
        Add(Line());
        int[] rates={1,2,5,10};
        Setting(T("Интервал опроса","Poll interval"),Select(rates.Select(i=>i+T(" с"," s")).ToArray(),Array.IndexOf(rates,cfg.Interval),i=>{cfg.Interval=rates[i];Save();Widgets();Schedule();}));
        Setting(T("Общие профили на вкладке Overview","Combined profiles in Overview"),Switch("Sync",cfg.Sync,v=>{cfg.Sync=v;Save();Draw();}));
        bool start=false,nord=false;
        try{start=Settings.Ours();nord=Settings.Enabled("NordRAM");}catch{Notify(T("Автозагрузка недоступна","Startup unavailable"));}
        Setting(T("Запрашивать доступ при запуске","Request access on launch"),Switch("CPU + Board + DDR · UAC",!cfg.SkipAccess,v=>{cfg.SkipAccess=!v;Save();}));
        Setting(T("Запуск вместе с Windows","Launch at sign-in"),Switch("Windows",start,v=>{try{Settings.Start(v);}finally{Draw();}}));
        if(!start&&(Settings.Enabled("SynoraContinuum")||Settings.Enabled("SynoraContinum")))Add(Text(T("Автозапуск указывает на другую версию. Включение заменит её в автозагрузке.","Another version starts at sign-in. Enabling this version replaces it."),13,Warn),Gap(8));
        NzxtRestoreSetting(start);
        var opts=new[]{T("Не применять","Do not apply")}.Concat(cfg.Profiles.Keys).ToArray();
        var restore=Select(opts,Math.Max(0,Array.IndexOf(opts,cfg.Restore)),i=>{cfg.Restore=i==0?"":opts[i];Save();Draw();});
        restore.IsEnabled=start&&!nord&&core!=null&&core.Kit;
        Setting(T("DDR при входе · UAC","DDR at sign-in · UAC"),restore);
        if(cfg.Restore!=""&&!HasWidgets)Add(Text(T("После восстановления приложение закроется, если трей отключён.","After restoring, the app exits unless the tray is enabled."),13,M),Gap(10));
        Setting(T("Сворачивать в трей","Minimize to tray"),Switch(T("В трей","Tray"),cfg.Tray,v=>{cfg.Tray=v;Save();}));
        Setting(T("При закрытии окна","When closing"),Select(new[]{T("Завершить","Exit"),T("Скрыть в трей","Hide in tray")},cfg.CloseTray?1:0,i=>{cfg.CloseTray=i==1;Save();}));
        Add(Line(),Pair(Text(T("Оборудование","Hardware"),15),Row(Btn(T("Найти устройства","Rescan devices"),Rescan),Gap(8),Btn("Hardware Report",ShowReport))),Gap(12));
        Add(Row(Btn(T("Экспорт","Export"),()=>{
            var d=new SaveFileDialog{FileName="Synora.json",Filter="JSON|*.json"};if(d.ShowDialog(win)==true)cfg.Save(d.FileName);
        }),Gap(8),Btn(T("Импорт","Import"),()=>{
            var d=new OpenFileDialog{Filter="JSON|*.json"};
            if(d.ShowDialog(win)!=true)return;
            var next=Settings.Load(d.FileName);
            if(MessageBox.Show(T("Заменить настройки и профили? Восстановление при входе потребуется включить заново.","Replace settings and profiles? Sign-in restore will be reset."),"SYNORA",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            next.Restore="";next.NzxtRestore="";next.NzxtLast=cfg.NzxtLast;next.SkipAccess=cfg.SkipAccess;next.Last=cfg.Last;next.Save();cfg=next;applied=-1;gpuProfile="";boardProfile="";memoryName="";syncName="";drafts=null;caseDraft=null;pixelZone=-1;dots.Clear();profile="";draft=(int[])cfg.Last.Clone();SelectDdr(AllDdr);Schedule();
        }),Gap(8),Btn(T("Выход","Exit"),()=>{exit=true;win.Close();})),Gap(18),Text("SYNORA CONTINUUM   /   0.9.10   ·   Windows x64",14,M,true));
    }
}
