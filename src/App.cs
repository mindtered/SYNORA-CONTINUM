using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Reflection;
using System.Windows.Markup;
using Forms=System.Windows.Forms;
[assembly:AssemblyVersion("0.9.10.0")]
[assembly:AssemblyProduct("SYNORA CONTINUUM")]

partial class App {
    Settings cfg;
    readonly AccessSession access=new AccessSession();
    CheckBox accessButton;
    Window win;
    Core core;
    bool closed,reading,scanning,busy,exit,advanced,bench;
    StackPanel menu,body;ScrollViewer scroll;TextBlock status,head;
    Forms.NotifyIcon tray;
    int page;
    long fullStartup;
    Stopwatch startup=Stopwatch.StartNew();
    DispatcherTimer poll=new DispatcherTimer(),message=new DispatcherTimer();
    List<Sample> history=new List<Sample>();
    List<Action<Sample>> bindings=new List<Action<Sample>>();
    static Brush B(string hex){var b=(Brush)new BrushConverter().ConvertFromString(hex);b.Freeze();return b;}
    Brush accent;
    string P{get{return cfg.LightTheme?"#FFFFFF":"#101318";}}
    string M{get{return cfg.LightTheme?"#536172":"#A2ADBA";}}
    string W{get{return cfg.LightTheme?"#17212D":"#E6E9ED";}}
    string D{get{return cfg.LightTheme?"#D6DEE7":"#252B33";}}
    string Bg{get{return cfg.LightTheme?"#F4F6F9":"#090B0E";}}
    string Warn{get{return cfg.LightTheme?"#914B06":"#E6B568";}}
    string T(string ru,string en){return cfg.Language=="ru"?ru:en;}
    string NA{get{return T("Нет данных","Unavailable");}}
    string[] Tabs{get{return new[]{"Overview","RGB","Pulse",T("Настройки","Settings")};}}
    TextBlock Text(string text,double size=14,string c=null,bool mono=false){
        return new TextBlock{Text=text,FontSize=size,Foreground=B(c??W),FontFamily=new FontFamily(mono?"Consolas":"Segoe UI"),TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
    }
    static StackPanel Stack(params UIElement[] items){var s=new StackPanel();foreach(var x in items)s.Children.Add(x);return s;}
    static StackPanel Row(params UIElement[] items){var s=Stack(items);s.Orientation=Orientation.Horizontal;return s;}
    Border Box(UIElement child,string color=null,double pad=16){return new Border{Child=child,Padding=new Thickness(pad),Background=B(color??P),CornerRadius=new CornerRadius(5)};}
    static Border Gap(double h=16){return new Border{Height=h,Width=h};}
    static DockPanel Pair(UIElement left,UIElement right){
        var d=new DockPanel();DockPanel.SetDock(right,Dock.Right);d.Children.Add(right);d.Children.Add(left);return d;
    }
    static DockPanel Track(UIElement left,UIElement bar,UIElement right){
        var row=new DockPanel();DockPanel.SetDock(right,Dock.Right);row.Children.Add(left);row.Children.Add(right);row.Children.Add(bar);return row;
    }
    static Grid Columns(params UIElement[] items){
        var grid=new Grid();
        for(int i=0;i<items.Length;i++){
            grid.ColumnDefinitions.Add(new ColumnDefinition());var b=new Border{Child=items[i],Margin=new Thickness(i==0?0:6,0,i==items.Length-1?0:6,0)};
            Grid.SetColumn(b,i);grid.Children.Add(b);
        }return grid;
    }
    Border Line(){return new Border{Height=1,Background=B(D),Margin=new Thickness(0,12,0,12)};}
    void Add(params UIElement[] items){foreach(var x in items)body.Children.Add(x);}
    void Guard(Action fn){try{fn();}catch(Exception e){Notify(e.Message);}}
    Button Btn(string name,Action fn,bool primary=false){
        var b=new Button{Content=name,HorizontalContentAlignment=HorizontalAlignment.Center};
        if(primary){b.Background=accent;b.Foreground=B(onAccent);b.FontWeight=FontWeights.SemiBold;}
        b.Click+=delegate{Guard(fn);};return b;
    }
    CheckBox Switch(string label,bool value,Action<bool> fn){
        var b=new CheckBox{Content=label,IsChecked=value,VerticalAlignment=VerticalAlignment.Center};
        b.Click+=delegate{Guard(()=>fn(b.IsChecked==true));};return b;
    }
    ComboBox Select(string[] items,int selected,Action<int> fn,double width=200){
        var b=new ComboBox{ItemsSource=items,SelectedIndex=selected,Width=width,Height=37,HorizontalAlignment=HorizontalAlignment.Left};
        b.SelectionChanged+=delegate{if(b.SelectedIndex>=0)Guard(()=>fn(b.SelectedIndex));};return b;
    }
    void Notify(string msg){
        status.Text=msg;status.ToolTip=msg;message.Stop();message.Start();
    }
    void Save(){if(!bench)cfg.Save();}
    void Navigate(int n){if(n==1)rgbApps=RgbApps.Snapshot();page=n;scroll.ScrollToTop();Draw();Schedule();}
    void Draw(){
        ApplyAppearance();Widgets();
        inputA=inputB=null;
        menu.Children.Clear();body.Children.Clear();bindings.Clear();
        head.Text=Tabs[page];
        accessButton.Content=T("Доступ к железу","Hardware access");
        accessButton.ToolTip=T("CPU, плата и DDR до полного выхода · UAC","CPU, board and DDR until exit · UAC");
        accessButton.IsChecked=access.Connected;accessButton.IsEnabled=access.Connected||(core!=null&&core.CanAccess);
        menu.Width=cfg.Collapsed?64:174;
        string[] paths={"M1 1H8V8H1Z M12 1H19V8H12Z M1 12H8V19H1Z M12 12H19V19H12Z","M10 1L19 6V15L10 20 1 15V6Z M1 6L10 11 19 6 M10 11V20","M0 10H5L8 2 12 18 15 10H20","M1 5H6 M10 5H19 M1 15H11 M15 15H19 M6 2H10V8H6Z M11 12H15V18H11Z"};
        menu.Children.Add(Gap(20));
        for(int i=0;i<4;i++){
            int j=i;var b=Btn("",()=>Navigate(j));b.ToolTip=Tabs[i];
            b.Background=B(i==page?selectedPanel:P);
            var icon=new System.Windows.Shapes.Path{Data=Geometry.Parse(paths[i]),Stroke=i==page?accent:B(M),StrokeThickness=1.5,Width=22,Height=22};
            var row=Row(icon);if(!cfg.Collapsed)row.Children.Add(Row(Gap(12),Text(Tabs[i],15,i==page?accentInk:M)));
            b.Content=row;b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Margin=new Thickness(6,3,6,3);menu.Children.Add(b);
        }
        var toggle=Btn(cfg.Collapsed?"»":"«   "+T("Свернуть","Collapse"),()=>{cfg.Collapsed=!cfg.Collapsed;Draw();Save();});
        toggle.Background=B(P);toggle.Foreground=B(M);menu.Children.Add(toggle);
        if(core==null&&page!=3){Add(Text(T("Определяю оборудование…","Detecting hardware…"),18));return;}
        if(page==0)Overview();if(page==1)Lighting();if(page==2)Pulse();if(page==3)Preferences();
        if(core!=null)Update(core.Current);
    }
    bool LivePage{get{return win.IsVisible&&win.WindowState!=WindowState.Minimized&&(page==0||page==2);}}
    void Update(Sample s){RefreshTiles(s);if(win.IsVisible&&win.WindowState!=WindowState.Minimized)foreach(var fn in bindings)fn(s);}
    bool Active{get{return Controlling||LivePage||pulseTile!=null||flowTile!=null&&core!=null&&core.HasKraken;}}
    async void Tick(){
        if(closed||core==null||reading||scanning||!Active)return;
        reading=true;
        try{
            var c=core;var s=await Task.Run(()=>{var sample=c.Read();access.Read(sample);return sample;});
            if(!closed&&core==c&&Active){
                if(!access.Connected)foreach(string key in s.Keys.Where(k=>k.StartsWith("board|")).ToArray())s.Remove(key);
                FeedFans(s);FeedKraken(s);
                if(LivePage&&page==2&&advanced&&core.HasSmart&&!fanScan&&fanData!=null&&(DateTime.UtcNow-lastFan).TotalSeconds>1.5)ReadFans(false);
                history.Add(s);if(history.Count>60)history.RemoveAt(0);c.Publish(s);
            }
        }finally{reading=false;}
    }
    void Schedule(){
        if(pulseTile!=null)pulseTile.State.Text=(Controlling?1:cfg.Interval)+"s";
        poll.Stop();poll.Interval=TimeSpan.FromSeconds(Controlling?1:cfg.Interval);
        if(Active&&!closed){poll.Start();Tick();}
    }
    async void Rescan(){
        if(closed||scanning)return;
        if(busy||guard!=null||looking||fanScan||chipWriting){
            QueueDiscovery();
            Notify(T("Поиск отложен до завершения управления или операции","Scan queued until control or current operation ends"));
            return;
        }
        pendingDiscovery=false;settle.Stop();
        scanning=true;Notify(T("Определяю оборудование…","Detecting hardware…"));
        try{
            while(reading||fanScan||looking)await Task.Delay(50);
            if(closed)return;
            var next=await Task.Run(()=>new Core());
            if(closed){next.Dispose();return;}
            if(core!=null)core.Dispose();
            chipRule=null;applied=-1;widgetError="";
            knownColors=0;pixelZone=-1;dots.Clear();fanData=null;caseInfo="";ports=null;portError=null;core=next;history.Clear();core.Updated+=Update;verified=false;
            Draw();Notify(core.Errors.Count==0?T("Конфигурация обновлена","Hardware detected"):string.Join(" · ",core.Errors));
        }catch(Exception e){Notify(e.Message);}
        finally{scanning=false;Schedule();if(!closed&&page==1&&nzPage&&!busy&&core!=null)Draw();}
    }
    void Show(){win.Show();win.WindowState=WindowState.Normal;win.Activate();tray.Visible=false;Schedule();}
    void Hide(){tray.Visible=true;win.Hide();Schedule();}
    void Start(bool auto){
        cfg=bench?new Settings():File.Exists(Settings.FileName)?Settings.Load(Settings.FileName):Settings.First();
        nzDraft=cfg.NzxtLast.Copy();
        draft=(int[])cfg.Last.Clone();
        profile=cfg.Profiles.Where(p=>p.Value.SequenceEqual(draft)).Select(p=>p.Key).FirstOrDefault()??"";
        win=new Window{Title="SYNORA CONTINUUM  0.9.10",Background=B(Bg),Foreground=B(W),FontFamily=new FontFamily("Segoe UI"),FontSize=14,
            Width=Math.Min(1180,SystemParameters.WorkArea.Width),Height=Math.Min(810,SystemParameters.WorkArea.Height),
            MinWidth=800,MinHeight=480,WindowStartupLocation=WindowStartupLocation.CenterScreen,UseLayoutRounding=true};
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml"))win.Resources=(ResourceDictionary)XamlReader.Load(s);
        TextOptions.SetTextFormattingMode(win,TextFormattingMode.Display);
        var root=new DockPanel{Background=B(Bg)};win.Content=root;head=Text("",15,M);
        var logo=new System.Windows.Shapes.Path{Data=Geometry.Parse("M5 0H27L22 6H0Z M0 9H22L27 15H5Z M5 18H27L22 24H0Z")};
        logo.SetResourceReference(System.Windows.Shapes.Path.FillProperty,"Accent");
        accessButton=Switch(T("Доступ к железу","Hardware access"),false,v=>Access(v,false));
        accessButton.ToolTip=T("CPU, плата и DDR до полного выхода · UAC","CPU, board and DDR until exit · UAC");
        var top=Box(Pair(Row(logo,Gap(14),HeaderText("SYNORA",17,false),Gap(8),HeaderText("CONTINUUM",15,true),Gap(28),head),Row(accessButton,Gap(20),HeaderText("LOCAL   /   0.9.10",13,true))),P,16);
        top.SetResourceReference(Border.BackgroundProperty,"Panel");
        head.SetResourceReference(TextBlock.ForegroundProperty,"Muted");
        DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        status=Text("",13,M);status.Margin=new Thickness(18,6,18,6);status.TextTrimming=TextTrimming.CharacterEllipsis;status.TextWrapping=TextWrapping.NoWrap;status.Height=20;
        DockPanel.SetDock(status,Dock.Bottom);root.Children.Add(status);
        menu=Stack();menu.Background=B(P);DockPanel.SetDock(menu,Dock.Left);root.Children.Add(menu);
        body=Stack();body.Margin=new Thickness(26,22,26,18);
        scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};root.Children.Add(scroll);
        tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Rgb.Exe),Text="SYNORA CONTINUUM"};
        tray.DoubleClick+=delegate{Show();};
        tray.ContextMenu=new Forms.ContextMenu(new[]{new Forms.MenuItem("SYNORA CONTINUUM",delegate{Show();}),new Forms.MenuItem(T("Выход","Exit"),delegate{exit=true;win.Close();})});
        message.Interval=TimeSpan.FromSeconds(7);message.Tick+=delegate{status.Text="";status.ToolTip=null;message.Stop();};
        poll.Tick+=delegate{Tick();};
        win.StateChanged+=delegate{if(win.WindowState==WindowState.Minimized&&cfg.Tray&&!bench)Hide();else Schedule();};
        win.Closing+=(o,e)=>{if(busy){e.Cancel=true;return;}if(cfg.CloseTray&&!exit&&!bench){e.Cancel=true;Hide();}};
        win.SourceInitialized+=delegate{WatchHardware();};
        win.Closed+=delegate{closed=true;Drop(ref pulseTile);Drop(ref flowTile);settle.Stop();StopFans();access.Dispose();tray.Dispose();poll.Stop();if(!reading&&core!=null)core.Dispose();};
        win.ContentRendered+=delegate{if(startup.IsRunning){startup.Stop();fullStartup=(long)(DateTime.Now-Process.GetCurrentProcess().StartTime).TotalMilliseconds;Rescan();if(bench)Measure();else BeginSession(auto);}};
        if(OfflineTest||DdrTest||DiscoveryTest){win.ShowActivated=false;win.ShowInTaskbar=false;win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-20000;win.Top=-20000;}
        Application.Current.MainWindow=win;Draw();win.Show();

    }
    [STAThread] static int Main(string[] args){
        try{
            if((args.Length==4&&args[0]=="--case-worker")||(args.Length==3&&args[0]=="--case-dry")){try{return FanGuard.Run(int.Parse(args[1]),int.Parse(args[2]),args[0]=="--case-dry",args.Length==4?int.Parse(args[3]):Nzxt.Smart);}catch{return 8;}}
            if(args.Length==3&&args[0]=="--hardware")return AccessSession.Serve(args[1],int.Parse(args[2]));
            if(args.Length==1&&args[0]=="--check-session")return SessionTest();
            if(args.Length==1&&args[0]=="--verify")return Rgb.Execute(null,15);
            if(args.Length==3&&args[0]=="--apply")return Rgb.Execute(Rgb.Parse(args[2]),int.Parse(args[1]));
            bool bench=args.SequenceEqual(new[]{"--bench"}),auto=args.SequenceEqual(new[]{"--startup"});
            using(var mutex=new Mutex(true,bench?"Local\\Synora03Bench":"Local\\Synora03",out created)){
                if(!created)return 0;
                System.Windows.Media.RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
                var a=new App{bench=bench};var app=new Application();
                a.Start(auto);return app.Run();
            }
        }catch(Exception e){
            if(args.Contains("--bench"))File.WriteAllText("bench-error.txt",e.ToString());
            else if(args.Contains("--hardware")||args.Contains("--apply")||args.Contains("--verify"))return 42;
            else MessageBox.Show(e.Message,"SYNORA CONTINUUM");
            return 43;
        }
    }
    static bool created;
}
