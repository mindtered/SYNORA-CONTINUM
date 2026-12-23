using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Threading.Tasks;
using System.Collections.Generic;

partial class App {
    int selectedCurve=1;
    Cooling[] drafts;
    string flowReport="";
    static readonly string[] presets={"Idle","Balanced","Gaming"};
    string BoardValues(Sample sample,string unit,bool all){
        var rows=sample.Where(p=>p.Key.StartsWith("board|")&&p.Key.Split('|')[3]==unit);
        if(!all)rows=rows.Where(p=>unit!="V"||p.Key.Contains("|Vcore|")||p.Key.Contains("|+3.3V|"));
        return string.Join("\n",rows.Select(p=>{
            string[] a=p.Key.Split('|');
            string label=a[2].Replace("Temperature #","T").Replace("Voltage #","VIN ").Replace("Fan #","Fan ");
            return label+"  "+p.Value.ToString(unit=="V"?"0.000":unit=="RPM"?"0":"0.#")+" "+unit+
                (unit=="°C"&&p.Value<10?"  ?":"");
        }));
    }
    void BoardSummary(StackPanel card){
        card.Children.Add(Live(s=>{
            var first=s.Keys.FirstOrDefault(k=>k.StartsWith("board|"));
            if(first==null)return access.Connected?T("Нет данных Super I/O","No Super I/O readings"):T("Включи доступ к железу","Enable hardware access");
            return first.Split('|')[1]+"\n"+string.Join("\n",new[]{"°C","RPM","V"}.Select(u=>BoardValues(s,u,false)).Where(x=>x!=""));
        },14));
    }
    FrameworkElement Chart(int[] axis,int[] a,string color,Func<Sample,double> sensor,bool liquid,int floor){
        var graph=new Canvas{Height=157,Background=B(P)};
        var note=Text("",13,accentInk,true);
        var cursor=new System.Windows.Shapes.Line{Stroke=B(M),StrokeDashArray=new DoubleCollection{3,4},Y1=7,Y2=132,IsHitTestVisible=false};
        int drag=-1;
        Func<double,double> x=t=>40+(graph.ActualWidth-62)*Math.Max(0,Math.Min(1,(t-axis[0])/(axis.Last()-axis[0])));
        Func<int,double> y=v=>132-1.25*v;
        Action plot=()=>{
            graph.Children.Clear();if(graph.ActualWidth<100)return;
            for(int i=0;i<=100;i+=25){
                graph.Children.Add(new System.Windows.Shapes.Line{X1=40,X2=graph.ActualWidth-22,Y1=y(i),Y2=y(i),Stroke=B(D)});
                var t=Text(i+"%",11,M,true);Canvas.SetTop(t,y(i)-7);graph.Children.Add(t);
            }
            foreach(int temp in axis){
                var t=Text(temp+"°",11,M,true);Canvas.SetLeft(t,x(temp)-9);Canvas.SetTop(t,138);graph.Children.Add(t);
            }
            graph.Children.Add(cursor);
            {
                var ink=B(color);
                var line=new System.Windows.Shapes.Polyline{Stroke=ink,StrokeThickness=2};
                for(int i=0;i<a.Length;i++)line.Points.Add(new Point(x(axis[i]),y(a[i])));
                if(liquid)line.Points.Add(new Point(x(axis.Last()),y(100)));
                graph.Children.Add(line);
                for(int i=0;i<a.Length;i++){
                    int k=i;bool fixedPoint=i==a.Length-1;
                    var dot=new System.Windows.Shapes.Ellipse{Width=12,Height=12,Fill=ink,Stroke=B(P),StrokeThickness=1.5,
                        Cursor=fixedPoint?System.Windows.Input.Cursors.Arrow:System.Windows.Input.Cursors.SizeNS,
                        ToolTip=axis[i]+" °C · "+a[i]+"%"};
                    Canvas.SetLeft(dot,x(axis[i])-6);Canvas.SetTop(dot,y(a[i])-6);
                    if(!fixedPoint)dot.MouseLeftButtonDown+=(o,e)=>{drag=k;graph.CaptureMouse();e.Handled=true;};
                    graph.Children.Add(dot);
                }
            }
        };
        Action<Sample> mark=s=>{
            double t=sensor(s);cursor.Visibility=t<0?Visibility.Hidden:Visibility.Visible;
            if(t>=0)cursor.X1=cursor.X2=x(t);
            if(drag<0)note.Text=(t<0?T("Нет данных","No reading"):t.ToString("0.#")+" °C")+(liquid?T("   ·   от 50 °C — 100%","   ·   100% from 50 °C"):"");
        };
        graph.MouseMove+=(o,e)=>{
            if(drag<0||!graph.IsMouseCaptured)return;
            int min=axis[drag]>=(liquid?45:80)?85:floor==40&&axis[drag]>=70?70:floor;
            if(drag>0)min=Math.Max(min,a[drag-1]);
            int v=Math.Max(min,Math.Min(a[drag+1],(int)Math.Round((132-e.GetPosition(graph).Y)/1.25)));
            if(a[drag]!=v){a[drag]=v;plot();}
            note.Text=axis[drag]+" °C · "+v+"%";
        };
        graph.MouseLeftButtonUp+=delegate{graph.ReleaseMouseCapture();};
        graph.LostMouseCapture+=delegate{drag=-1;mark(core.Current);};
        bindings.Add(mark);graph.SizeChanged+=delegate{plot();mark(core.Current);};
        return Stack(note,Gap(4),graph);
    }
    bool openKraken,openPump,openCase;
    Button krakenHeader,pumpHeader,caseHeader;
    Button CurveHeader(bool open,string label,TextBlock rpm,string sensor,Action toggle){
        var b=Btn("",toggle);
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        b.Background=B(selectedPanel);b.Padding=new Thickness(12,10,12,10);
        var icon=Text(open?"⌃":"⌄",16,accentInk);
        var src=Text(sensor,13,M);src.MinWidth=106;src.TextAlignment=TextAlignment.Right;
        b.Content=Pair(Row(icon,Gap(12),Text(label,15,W)),Row(rpm,Gap(16),src));
        return b;
    }
    void CoolingPanel(){
        InitCurves();int index=selectedCurve;
        var curve=drafts[index];var rule=caseDraft[index*3];
        var choose=Select(quickNames,index,i=>{selectedCurve=i;Draw();},125);
        var apply=Btn(T("Применить и сохранить","Apply and save"),()=>RunFlow(curve.Copy(),false,index,false),true);
        var save=Btn(T("Сохранить","Save"),()=>{SaveCooling(index);if(applied==index)applied=-1;flowReport=presets[index]+T(" · сохранено"," · saved");Draw();});
        var reset=Btn(T("Сбросить","Reset"),()=>{
            drafts[index]=Settings.Defaults()[index].Copy();
            var fresh=CaseCurve.Shared(CaseCurve.Defaults().Skip(index*3).Take(3).ToArray());
            for(int j=0;j<3;j++)caseDraft[index*3+j]=fresh;
            Draw();
        });
        var actions=new WrapPanel();
        foreach(var b in new FrameworkElement[]{choose,apply,save,reset}){b.Margin=new Thickness(0,0,8,6);actions.Children.Add(b);}
        actions.IsEnabled=!busy&&!bench;
        Add(actions,Gap(4));
        var sources=new[]{"CPU","GPU",T("Макс. CPU / GPU","Max CPU / GPU")};
        if(core.HasKraken){
            bool liquid=curve.Source==0;
            var options=new[]{T("Жидкость","Liquid")}.Concat(sources).ToArray();
            if(openKraken||openPump)
                Add(Pair(Text(T("Датчик Kraken · оба канала","Kraken sensor · both channels"),14,M),
                    Select(options,curve.Source,v=>{curve.Source=v;Draw();},165)),Gap(6));
            for(int channel=0;channel<2;channel++){
                bool pump=channel==1, expanded=pump?openPump:openKraken;
                string key=pump?"pump":"radiator";
                var header=CurveHeader(expanded,"Kraken X2 · "+(pump?T("Помпа","Pump"):T("Радиатор","Radiator")),
                    Live(s=>Value(s,key,"RPM","0"),13),options[curve.Source],()=>{
                        if(pump)openPump=!openPump;else openKraken=!openKraken;
                        Draw();
                    });
                if(pump)pumpHeader=header;else krakenHeader=header;
                Add(header,Gap(6));
                if(!expanded)continue;
                var points=pump?(liquid?curve.Pump:curve.ChipPump):(liquid?curve.Fan:curve.ChipFan);
                var chart=Chart(Cooling.Chip,points,pump?Warn:accentInk,
                    s=>liquid?s.Get("liquid")??-1:Cooling.Sensor(s,curve.Source-1),liquid,pump?60:35);
                var copy=Btn(pump?T("Копировать с радиатора","Copy from radiator"):T("Копировать с помпы","Copy from pump"),()=>{
                    curve.CopyChannel(pump);
                    flowReport=T("Кривая скопирована в черновик","Curve copied to draft");
                    Draw();
                });
                copy.IsEnabled=!busy;
                var hint=Text(pump?T("Минимум помпы 60%","Pump minimum 60%"):T("Минимум радиатора 35%","Radiator minimum 35%"),13,M);
                Add(Box(Stack(Pair(hint,copy),chart)),Gap(8));
            }
            if(openKraken||openPump){
            var test=Btn(T("Тест радиатора","Radiator test"),()=>{
                if(MessageBox.Show(win,T("Кратко поднять радиатор до 100% и оставить выбранную кривую Kraken?","Briefly boost to 100% and leave this Kraken curve applied?"),
                    "Kraken",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)RunFlow(curve.Copy(),true,index,false);
            });
            test.IsEnabled=!bench&&!busy;
            Add(Pair(Text(T("При 50 °C жидкости оба канала выходят на 100%.","Both channels reach 100% at 50 °C coolant."),12,M),test),Gap(10));
        }
        }
        if(core.HasSmart){
            if(!bench&&fanData==null&&!fanScan&&caseInfo=="")ReadFans(true);
            caseHeader=CurveHeader(openCase,T("Корпус","Case")+" · PWM",Live(s=>fanData==null?"—":
                string.Join(" / ",Enumerable.Range(0,3).Where(i=>FanGuard.Ready(fanData,i)).Select(i=>Nzxt.Rpm(fanData,i)))+" RPM",13),
                sources[rule.Source],()=>{openCase=!openCase;Draw();});
            Add(caseHeader,Gap(6));
            if(openCase){
            var source=Select(sources,rule.Source,v=>{rule.Source=v;Draw();},165);
            var chart=Chart(Cooling.Chip,rule.Points,accentInk,s=>Cooling.Sensor(s,rule.Source),false,40);
            var title=Pair(Text(T("Корпус","Case")+" · "+Catalog.Name(core.Controller),17),source);
            var status=Text(guard==null?T("Кривые SYNORA выключены","SYNORA curves inactive"):caseInfo,13,guard==null?M:accentInk);
            var stop=Btn(guard==null?T("Проверить RPM","Read RPM"):T("Стоп PWM · 100%","Stop PWM · 100%"),()=>{
                if(guard==null)ReadFans(true);else{StopFans();Draw();}
            });
            stop.IsEnabled=!bench&&!busy;
            Add(Box(Stack(title,chart,Gap(6),Columns(Enumerable.Range(0,3).Select(i=>Live(s=>"F"+(i+1)+" · "+FanLine(i),12)).ToArray()),
                Gap(8),Pair(status,stop))),Gap(8));
        }
        }
        if(flowReport!="")Add(Text(flowReport,13,accentInk),Gap(6));
        Add(Text(T("Одна кривая для всех рабочих PWM-каналов. Для CPU/GPU и корпуса оставь SYNORA в трее. При остановке PWM запрашивается 100%.",
            "One curve for all ready PWM channels. Keep SYNORA running for CPU/GPU and case control. Stopping PWM requests 100%."),13,M),Gap(12));
    }
    Cooling chipRule;
    bool chipWriting;
    bool Controlling{get{return guard!=null||chipRule!=null;}}
    async void FeedKraken(Sample s){
        var rule=chipRule;
        if(rule==null||chipWriting||bench||closed)return;
        chipWriting=true;
        try{
            int fan=rule.Demand(s,false),pump=rule.Demand(s,true);
            bool lost=Cooling.Sensor(s,rule.Source-1)<0||!(s.Get("liquid")>=10&&s.Get("liquid")<50);
            await Task.Run(()=>{
                Cooling.Check();
                using(var h=new Nzxt(Nzxt.Kraken,true))h.LiveDuty(fan,pump);
            });
            if(lost)throw new System.IO.IOException(T("Проверь датчики СЖО и источник температуры","Check coolant and source sensors"));
        }catch(Exception e){
            if(chipRule==rule&&!closed){
                chipRule=null;applied=-1;widgetError=flowReport=e.Message;Notify(flowReport);
                Schedule();FlowState();if(page==2)Draw();
            }
        }finally{chipWriting=false;}
    }
    void InitCurves(){
        if(drafts==null)drafts=cfg.Curves.Select(x=>x.Copy()).ToArray();
        if(caseDraft!=null)return;
        caseDraft=new CaseCurve[9];
        for(int i=0;i<3;i++){
            var c=CaseCurve.Shared(cfg.CaseFans.Skip(i*3).Take(3).ToArray());
            for(int j=0;j<3;j++)caseDraft[i*3+j]=c;
        }
    }
    void SaveCooling(int index){
        if(core.HasKraken)cfg.Curves[index]=drafts[index].Copy();
        if(core.HasSmart)for(int j=0;j<3;j++)cfg.CaseFans[index*3+j]=caseDraft[index*3].Copy();
        Save();
    }
    static int AvailableChannels(byte[] data){
        int mask=0;
        for(int i=0;i<3;i++)if(FanGuard.Ready(data,i))mask|=1<<i;
        return mask;
    }
    async void RunFlow(Cooling curve,bool test,int index,bool quick){
        if(bench||busy||scanning||looking||pendingDiscovery||closed||core==null)return;
        bool kraken=core.HasKraken,smart=core.HasSmart&&!test;
        if(!kraken&&!smart)return;
        string name=presets[index],done="";
        busy=true;win.IsEnabled=false;widgetError="";
        FlowState();RefreshTiles(core.Current);
        try{
            curve.Validate();
            var rules=quick?cfg.CaseFans:caseDraft;
            var shared=CaseCurve.Shared(rules.Skip(index*3).Take(3).ToArray());
            var trio=Enumerable.Range(0,3).Select(i=>shared.Copy()).ToArray();
            int mask=0;
            Cooling.Check();
            if(smart){
                while(fanScan)await Task.Delay(50);
                fanData=await Task.Run(()=>{using(var h=new Nzxt(core.Controller,true))return h.Fans(guard==null&&fanData==null);});
                lastFan=DateTime.UtcNow;
                mask=AvailableChannels(fanData);
                if(mask==0||guard!=null&&(guard.HasExited||activeMask!=mask))
                    throw new System.IO.IOException(T("Проверь PWM и RPM. При смене каналов останови старые кривые.","Check PWM and RPM. Stop old curves if channels changed."));
                if(shared.Target(core.Current)<0)throw new System.IO.IOException(T("Нет температуры для корпуса. Включи доступ к CPU или выбери GPU.","Missing case sensor. Enable CPU access or select GPU."));
            }
            if(kraken&&curve.Source!=0&&Cooling.Sensor(core.Current,curve.Source-1)<0)
                throw new System.IO.IOException(T("Недоступен датчик для СЖО","Cooling sensor unavailable"));
            if(pendingDiscovery)throw new System.IO.IOException("USB · "+T("повтори после поиска","retry after discovery"));
            applied=-1;
            if(kraken){
                chipRule=null;
                while(chipWriting)await Task.Delay(50);
                var result=await Task.Run(()=>Cooling.Run(curve,test,x=>{}));
                done="Kraken · "+result;
                if(curve.Source!=0)chipRule=curve;
            }
            if(smart){
                if(shared.Target(core.Current)<0||pendingDiscovery)throw new System.IO.IOException("PWM · °C / USB");
                if(guard==null)LaunchGuard(mask,trio,name);
                else{
                    activeRules=trio;caseInfo=name+" · PWM";
                    FeedFans(core.Current);
                }
                await Task.Delay(1800);
                if(guard==null||guard.HasExited)throw new System.IO.IOException("PWM · "+caseInfo);
                done+=(kraken?"  +  ":"")+"PWM";
            }
            if(kraken&&curve.Source!=0&&chipRule!=curve)throw new System.IO.IOException("Kraken · "+widgetError);
            if(!test){
                if(!quick)SaveCooling(index);
                applied=index;selectedCurve=index;
            }
            flowReport=name+" · "+done;
        }catch(Exception e){
            widgetError=flowReport=(done==""?"":done+" · ")+e.GetBaseException().Message;
        }finally{
            busy=false;win.IsEnabled=true;Schedule();
            if(!quick||page==2)Draw();else{FlowState();RefreshTiles(core.Current);}
            Notify(flowReport);
        }
    }
}
