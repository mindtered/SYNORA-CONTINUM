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
    void CoolingPanel(){
        if(drafts==null)drafts=cfg.Curves.Select(x=>x.Copy()).ToArray();
        var curve=drafts[selectedCurve];
        var choose=Select(presets,selectedCurve,i=>{selectedCurve=i;Draw();},140);
        var graph=new Canvas{Height=168,Margin=new Thickness(0,8,0,10)};
        var summary=Live(s=>Value(s,"liquid","°C")+"  ·  "+Value(s,"radiator","RPM","0")+"  /  "+Value(s,"pump","RPM","0"),14);
        var point=new System.Windows.Shapes.Line{Stroke=B(M),StrokeDashArray=new DoubleCollection{3,4},Y1=4,Y2=145};
        var sliders=new Slider[2,6];int drag=-1,channel=0;
        graph.Background=B(P);
        graph.MouseMove+=(sender,e)=>{
            if(drag<0||!graph.IsMouseCaptured)return;
            sliders[channel,drag].Value=Math.Max(0,Math.Min(100,Math.Round((145-e.GetPosition(graph).Y)/1.4)));
        };
        graph.MouseLeftButtonUp+=delegate{drag=-1;graph.ReleaseMouseCapture();};
        graph.LostMouseCapture+=delegate{drag=-1;};
        Action plot=()=>{
            graph.Children.Clear();double w=graph.ActualWidth-54;
            if(w<50)return;
            for(int j=0;j<=4;j++){
                double y=5+j*35;
                graph.Children.Add(new System.Windows.Shapes.Line{Stroke=B(D),X1=34,X2=w+34,Y1=y,Y2=y});
                var label=Text((100-j*25)+"",11,M,true);Canvas.SetTop(label,y-6);graph.Children.Add(label);
            }
            foreach(int t in Cooling.Degrees){
                var label=Text(t+"°",11,M,true);Canvas.SetLeft(label,25+w*(t-20)/30);Canvas.SetTop(label,148);graph.Children.Add(label);
            }
            foreach(var a in new[]{curve.Fan,curve.Pump}){
                var line=new System.Windows.Shapes.Polyline{Stroke=B(a==curve.Fan?cfg.Accent:"#E6B568"),StrokeThickness=2.5};
                for(int i=0;i<6;i++)line.Points.Add(new Point(34+w*(Cooling.Degrees[i]-20)/30,145-1.4*a[i]));
                graph.Children.Add(line);
                for(int n=0;n<5;n++){
                    int ix=n,ch=a==curve.Fan?0:1;
                    var dot=new System.Windows.Shapes.Ellipse{Width=12,Height=12,Fill=line.Stroke,Stroke=B(P),StrokeThickness=2,Cursor=System.Windows.Input.Cursors.SizeNS,ToolTip=Cooling.Degrees[ix]+"° · "+a[ix]+"%"};
                    Canvas.SetLeft(dot,line.Points[ix].X-6+(curve.Fan[ix]==curve.Pump[ix]?(ch==0?-5:5):0));Canvas.SetTop(dot,line.Points[ix].Y-6);
                    dot.MouseLeftButtonDown+=(sender,e)=>{drag=ix;channel=ch;graph.CaptureMouse();e.Handled=true;};
                    graph.Children.Add(dot);
                }
            }
            point.IsHitTestVisible=false;graph.Children.Add(point);
        };
        Action<Sample> mark=s=>{
            double t=s.Get("liquid")??-1;point.Visibility=t<20||t>50?Visibility.Hidden:Visibility.Visible;
            point.X1=point.X2=34+(graph.ActualWidth-54)*(t-20)/30;
        };
        bindings.Add(mark);graph.SizeChanged+=delegate{plot();mark(core.Current);};
        var table=Stack(Columns(Text("°C",13,M),Text(T("Радиатор","Radiator"),14,cfg.Accent),Text(T("Помпа","Pump"),14,"#E6B568")),Gap(6));
        Func<int[],int,UIElement> cell=(a,i)=>{
            var val=Text(a[i]+"%",12,W,true);val.Width=34;val.Margin=new Thickness(5,0,0,0);
            var slider=new Slider{Minimum=0,Maximum=100,Value=a[i],IsEnabled=i!=5,TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true};
            sliders[a==curve.Fan?0:1,i]=slider;
            slider.ValueChanged+=delegate{
                int n=Math.Max(i==5?100:i==4?85:a==curve.Fan?35:60,(int)slider.Value);
                n=Math.Max(i==0?0:a[i-1],Math.Min(n,i==5?100:a[i+1]));
                a[i]=n;val.Text=n+"%";slider.Value=n;plot();
            };
            return Pair(slider,val);
        };
        for(int i=0;i<6;i++)table.Children.Add(Columns(Text(Cooling.Degrees[i]+"°",13,M,true),cell(curve.Fan,i),cell(curve.Pump,i)));
        var title=Pair(Text(T("Kraken · по температуре жидкости","Kraken · liquid temperature"),18),choose);
        var group=new WrapPanel();
        foreach(var b in new[]{
            Btn(T("Применить обе кривые","Apply both curves"),()=>SendCurve(false),true),
            Btn(T("Сохранить","Save"),()=>{cfg.Curves[selectedCurve]=curve.Copy();Save();Notify(T("Кривые сохранены","Curves saved"));}),
            Btn(T("Сбросить","Reset"),()=>{drafts[selectedCurve]=Settings.Defaults()[selectedCurve];Draw();}),
            Btn(T("Тест радиатора","Radiator test"),()=>SendCurve(true))}){
            b.Margin=new Thickness(0,4,8,0);group.Children.Add(b);
        }
        group.IsEnabled=!bench&&!busy;
        Add(Box(Stack(title,Gap(8),Columns(Stack(summary,graph),table),Gap(8),group,Gap(10),
            Text(T("Сохранение меняет профиль на диске. Применение записывает кривые в Kraken. При 50 °C оба канала выходят на 100%.","Save updates the local preset. Apply writes to Kraken. Both channels reach 100% at 50 °C."),13,M),
            Text(flowReport,14,cfg.Accent))),Gap(12));
    }
    async void SendCurve(bool test){
        if(busy||bench||scanning||!core.HasKraken)return;
        var curve=drafts[selectedCurve].Copy();string name=presets[selectedCurve];
        string msg=(test?T("Вентиляторы кратко выйдут на 100%. Затем останется выбранная кривая.\n","Fans briefly reach 100%, then follow this curve.\n"):"")+
            T("Заменить кривые радиатора и помпы в Kraken? Старые настройки устройства прочитать нельзя.","Replace both Kraken curves? The previous settings cannot be read back.");
        if(MessageBox.Show(msg,name,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        busy=true;win.IsEnabled=false;
        try{
            var log=new List<string>();
            var result=await Task.Run(()=>Cooling.Run(curve,test,s=>{log.Add(s);win.Dispatcher.BeginInvoke(new Action(()=>Notify(name+" · "+s)));}));
            flowReport=name+" · "+log.First()+" → "+(test?log[5]+" → ":"")+result;
        }catch(Exception e){flowReport=T("Проверь охлаждение · ","Check cooling · ")+e.Message;}
        finally{busy=false;win.IsEnabled=true;Draw();Notify(flowReport);}
    }
}


