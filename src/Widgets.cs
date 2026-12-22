using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Collections.Generic;

public sealed class DesktopOptions {
    public bool Pulse,Flow,Locked,Top;
    public int Fill=85;
    public double[] PulseAt,FlowAt;
    internal void Validate(){
        if(Fill<0||Fill>100)throw new System.IO.InvalidDataException("Widget background");
        foreach(var p in new[]{PulseAt,FlowAt})if(p!=null&&(p.Length!=2||p.Any(x=>double.IsNaN(x)||Math.Abs(x)>100000)))
            throw new System.IO.InvalidDataException("Widget position");
    }
}
partial class App {
    sealed class Tile {
        internal Window Host;
        internal Action<Sample> Refresh;
        internal Button[] Buttons;
        internal TextBlock State;
    }
    Tile pulseTile,flowTile;
    string widgetKey;
    int applied=-1;
    string widgetError="";
    bool HasWidgets{get{return pulseTile!=null||flowTile!=null;}}
    static readonly string[] quickNames={"Idle","Balance","Game"};
    static string Reading(Sample s,string key,string format,string suffix,double scale=1){
        double v;
        return s!=null&&s.TryGetValue(key,out v)&&!double.IsNaN(v)&&!double.IsInfinity(v)?
            (v*scale).ToString(format,System.Globalization.CultureInfo.InvariantCulture)+suffix:"—";
    }
    TextBlock Mono(string value,string color,int width=0){
        var t=Text(value,13,color,true);t.TextWrapping=TextWrapping.NoWrap;
        if(width>0){t.Width=width;t.TextAlignment=TextAlignment.Right;}
        return t;
    }
    void PulseContent(Tile tile,StackPanel body){
        var updates=new List<Action<Sample>>();
        foreach(var id in new[]{"cpu","gpu","ram"}){
            string key=id;
            var name=Mono(id.ToUpperInvariant(),W);name.Width=34;
            var percent=Mono("",W,42);var temp=Mono("",M,64);var extra=Mono("",M,88);
            var fill=new Border{Background=accent,HorizontalAlignment=HorizontalAlignment.Left};
            var track=new Border{Width=64,Height=3,Background=B(cfg.LightTheme?"#CCD5DF":"#36404C"),Child=fill};
            body.Children.Add(Gap(10));body.Children.Add(Row(name,track,percent,temp,extra));
            updates.Add(s=>{
                double? v=s==null?null:s.Get(key);
                fill.Width=v.HasValue&&!double.IsNaN(v.Value)?64*Math.Max(0,Math.Min(100,v.Value))/100:0;
                percent.Text=Reading(s,key,"0","%");
                temp.Text=key=="ram"?Reading(s,"used","0.0",""):Reading(s,key+"T","0"," °C");
                extra.Text=key=="ram"?"/ "+Reading(s,"total","0.#"," GiB"):Reading(s,key=="cpu"?"mhz":"gpuHz","0.00"," GHz",.001);
            });
        }
        tile.Refresh=s=>{foreach(var fn in updates)fn(s);};
    }
    void FlowContent(Tile tile,StackPanel body){
        var liquid=Mono("",W);var fan=Mono("",W);var pump=Mono("",W);
        var metrics=Columns(Stack(Mono("LIQUID",M),Gap(3),liquid),Stack(Mono("FAN",M),Gap(3),fan),Stack(Mono("PUMP",M),Gap(3),pump));
        tile.Buttons=new Button[3];
        for(int i=0;i<3;i++){
            int index=i;
            var b=Btn(quickNames[i],()=>QuickFlow(index));
            b.FontFamily=new FontFamily("Consolas");b.FontSize=13;b.Padding=new Thickness(0,5,0,5);
            b.ToolTip=presets[i]+T(" · охлаждение"," · cooling");
            tile.Buttons[i]=b;
        }
        body.Children.Add(Gap(11));body.Children.Add(metrics);body.Children.Add(Gap(12));body.Children.Add(Columns(tile.Buttons));
        tile.Refresh=s=>{
            liquid.Text=Reading(s,"liquid","0.0"," °C");fan.Text=Reading(s,"radiator","0"," RPM");pump.Text=Reading(s,"pump","0"," RPM");
            bool ok=core!=null&&core.HasKraken&&!busy&&!scanning&&!pendingDiscovery&&!looking&&(!bench||simulateFlow)&&win.IsEnabled;
            foreach(var b in tile.Buttons)b.IsEnabled=ok;
        };
    }
    Tile MakeTile(bool flow){
        var tile=new Tile();
        tile.State=Mono("",M);
        var title=Mono(flow?"FLOW":"PULSE",accentInk);title.FontWeight=FontWeights.Bold;
        var line=new Border{Height=1,Background=B(D),Margin=new Thickness(10,0,10,0)};
        var content=Stack(Track(title,line,tile.State));
        if(flow)FlowContent(tile,content);else PulseContent(tile,content);
        var host=tile.Host=new Window{
            WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,
            ShowActivated=false,ShowInTaskbar=false,Background=Brushes.Transparent,Width=324,
            SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.Manual,
            Title="SYNORA · "+title.Text,UseLayoutRounding=true,Content=Box(content,P,16)};
        host.Resources.MergedDictionaries.Add(win.Resources);
        TextOptions.SetTextFormattingMode(host,TextFormattingMode.Display);
        Position(tile,flow);
        host.MouseLeftButtonDown+=(o,e)=>{
            if(bench||cfg.Desktop.Locked||e.LeftButton!=MouseButtonState.Pressed)return;
            Guard(()=>{
                host.DragMove();
                var point=new[]{host.Left,host.Top};
                if(flow)cfg.Desktop.FlowAt=point;else cfg.Desktop.PulseAt=point;
                Save();
            });
        };
        host.Closing+=(o,e)=>{
            if(closed||tile!=pulseTile&&tile!=flowTile)return;
            e.Cancel=true;
            host.Dispatcher.BeginInvoke(new Action(()=>{
                if(closed||tile!=pulseTile&&tile!=flowTile)return;
                if(flow)cfg.Desktop.Flow=false;else cfg.Desktop.Pulse=false;
                Guard(WidgetsChanged);
            }));
        };
        host.Show();
        return tile;
    }
    void Position(Tile tile,bool flow){
        var h=tile.Host;var d=cfg.Desktop;
        var p=flow?d.FlowAt:d.PulseAt;
        var area=SystemParameters.WorkArea;
        h.Left=area.Right-h.Width-24;h.Top=area.Top+28+(flow&&d.Pulse?148:0);
        if(p!=null&&p[0]>=SystemParameters.VirtualScreenLeft&&p[0]+h.Width<=SystemParameters.VirtualScreenLeft+SystemParameters.VirtualScreenWidth&&
            p[1]>=SystemParameters.VirtualScreenTop&&p[1]+132<=SystemParameters.VirtualScreenTop+SystemParameters.VirtualScreenHeight){
            h.Left=p[0];h.Top=p[1];
        }
        if(bench)h.Left=h.Top=-20000;
    }
    void StyleTile(Tile tile){
        if(tile==null)return;
        tile.Host.Topmost=cfg.Desktop.Top&&!bench;
        var color=(Color)ColorConverter.ConvertFromString(P);
        color.A=(byte)Math.Max(1,cfg.Desktop.Fill*255/100);
        ((Border)tile.Host.Content).Background=new SolidColorBrush(color);
    }
    static void Drop(ref Tile target){
        var old=target;target=null;
        if(old!=null)old.Host.Close();
    }
    void Widgets(){
        if(closed)return;
        var d=cfg.Desktop;
        string key=paletteKey+cfg.Language;
        if(!d.Pulse||widgetKey!=key)Drop(ref pulseTile);
        if(!d.Flow||widgetKey!=key)Drop(ref flowTile);
        widgetKey=key;
        if(d.Pulse&&pulseTile==null){
            pulseTile=MakeTile(false);
            if(flowTile!=null&&d.FlowAt==null)Position(flowTile,true);
        }
        if(d.Flow&&flowTile==null)flowTile=MakeTile(true);
        StyleTile(pulseTile);StyleTile(flowTile);
        if(pulseTile!=null)pulseTile.State.Text=(Controlling?1:cfg.Interval)+"s";
        FlowState();
        RefreshTiles(core==null?null:core.Current);
    }
    void RefreshTiles(Sample sample){
        if(pulseTile!=null)pulseTile.Refresh(sample);
        if(flowTile!=null)flowTile.Refresh(sample);
    }
    void FlowState(){
        if(flowTile==null)return;
        var label=flowTile.State;
        bool supported=core!=null&&core.HasKraken;
        label.Text=core==null?"…":!supported?T("Kraken недоступен","Kraken unavailable"):
            widgetError!=""?T("Проверь Pulse","Check Pulse"):busy?"…":core.HasSmart?"Kraken + PWM":"Kraken";
        label.ToolTip=widgetError==""?null:widgetError;
        label.Foreground=B(widgetError==""?M:Warn);
        for(int i=0;i<3;i++){
            var b=flowTile.Buttons[i];
            b.Background=i==applied?accent:B(selectedPanel);
            b.Foreground=B(i==applied?onAccent:W);
        }
    }
    bool simulateFlow;
    void QuickFlow(int index){
        if(closed||busy||scanning||pendingDiscovery||looking||core==null||!core.HasKraken||
            !win.IsEnabled||!IsWindowEnabled(new System.Windows.Interop.WindowInteropHelper(win).Handle))return;
        var chosen=cfg.Curves[index].Copy();
        chosen.Validate();
        if(bench){
            if(simulateFlow){applied=index;FlowState();}
            return;
        }
        RunFlow(chosen,false,index,true);
    }
    void WidgetsChanged(){Draw();Schedule();Save();}
    void WidgetSettings(){
        var d=cfg.Desktop;
        Setting(T("Виджеты рабочего стола","Desktop widgets"),Row(
            Switch("Pulse",d.Pulse,v=>{d.Pulse=v;WidgetsChanged();}),Gap(18),
            Switch("Flow",d.Flow,v=>{d.Flow=v;WidgetsChanged();})));
        if(!d.Pulse&&!d.Flow)return;
        if(d.Flow)Add(Text(core!=null&&core.HasKraken?
            T("Flow · один клик применяет сохранённые кривые Kraken и корпуса.","Flow · one click applies saved Kraken and case fan curves."):
            T("Для управления Flow нужен Kraken X2 с доступными кривыми.","Flow controls require a Kraken X2 with curve support."),13,M),Gap(12));
        var opacity=new Slider{Minimum=0,Maximum=100,Value=d.Fill,TickFrequency=5,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true};
        var percent=Text(d.Fill+"%",13,M,true);percent.Width=44;percent.TextAlignment=TextAlignment.Right;
        opacity.ValueChanged+=delegate{d.Fill=(int)opacity.Value;percent.Text=d.Fill+"%";StyleTile(pulseTile);StyleTile(flowTile);};
        opacity.PreviewMouseLeftButtonUp+=delegate{Guard(Save);};opacity.KeyUp+=delegate{Guard(Save);};
        Setting(T("Непрозрачность фона","Background opacity"),Pair(opacity,percent));
        Setting(T("Расположение","Placement"),Row(Switch(T("Замок","Lock"),d.Locked,v=>{d.Locked=v;Save();}),
            Gap(12),Switch(T("Поверх","On top"),d.Top,v=>{d.Top=v;StyleTile(pulseTile);StyleTile(flowTile);Save();})));
        Setting(T("Перетаскивай за заголовок","Drag by the heading"),Btn(T("Сбросить позиции","Reset positions"),()=>{
            d.PulseAt=d.FlowAt=null;
            if(pulseTile!=null)Position(pulseTile,false);
            if(flowTile!=null)Position(flowTile,true);
            Save();
        }));
    }
}
