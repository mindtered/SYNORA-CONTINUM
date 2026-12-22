using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;

// Keep only model codes. Never serialize the WMI inventory or exception messages.
sealed class HardwareIds {
    readonly SortedDictionary<string,int> models=new SortedDictionary<string,int>(StringComparer.Ordinal);
    public int Count(string key){int n;return models.TryGetValue(key,out n)?n:0;}
    public void Record(string path){
        if(string.IsNullOrEmpty(path))return;
        var id=path.ToUpperInvariant();
        bool usb=id.StartsWith(@"USB\",StringComparison.Ordinal);
        var match=Regex.Match(id,usb?@"\AUSB\\VID_([0-9A-F]{4})&PID_([0-9A-F]{4})\\"
                                    :@"\APCI\\VEN_([0-9A-F]{4})&DEV_([0-9A-F]{4})(?:&|\\)");
        if(!match.Success)return;
        string key=(usb?"USB ":"PCI ")+match.Groups[1].Value+":"+match.Groups[2].Value;
        models[key]=Count(key)+1;
    }
    internal IEnumerable<string> Snapshots(){
        foreach(var x in models)if(x.Value==1&&x.Key.StartsWith("USB ")&&SensorSnapshot.Length(x.Key.Substring(4))!=0)
            yield return x.Key.Substring(4);
    }
    internal int Single(bool hub){
        int result=0;
        foreach(var entry in models){
            int p=Catalog.Product(entry.Key);
            if(p==0||Catalog.Hub(p)!=hub)continue;
            if(entry.Value!=1||result!=0)return 0;
            result=p;
        }
        return result;
    }
    public string Format(bool kit,int cooler,int controller,int dimms,int errors,string[] modules,MemoryKit memory=null){
        var b=new StringBuilder();
        b.AppendLine("SYNORA CONTINUUM / Hardware Report");
        b.AppendLine("Version "+typeof(Core).Assembly.GetName().Version.ToString(3)+" / Windows x64");
        b.AppendLine("Discovery errors: "+errors);
        b.AppendLine("Telemetry: "+string.Join(", ",new[]{"WindowsSensors","Nvidia","Kraken","KrakenModern","SensorBridge"}.Where(modules.Contains)));
        b.AppendLine("Memory modules: "+dimms);
        b.AppendLine("DDR lighting: "+(kit?"TOUGHRAM, verification required":memory==null?"no verified match":memory.Name+" / "+(memory.Enabled?"controller check required":"inventory only")));
        b.AppendLine().AppendLine("Bus / vendor:product / count / detection");
        foreach(var entry in models){
            int p=Catalog.Product(entry.Key);
            string other=entry.Key.StartsWith("USB ")?Catalog.Other(entry.Key.Substring(4)):null;
            string label=other==null?"inventory":other+(entry.Value==1&&SensorSnapshot.Length(entry.Key.Substring(4))!=0?" / on-demand probe":" / inventory only");
            if(p!=0)label=Catalog.Name(p)+" / "+(Single(Catalog.Hub(p))==0?"multiple, control disabled":
                p!=cooler&&p!=controller?"unavailable":p==Nzxt.Kraken?"RGB + sensors + curves":
                Catalog.HubRgb(p)?"RGB + PWM":Catalog.Hub(p)?"PWM only":p==Catalog.M22?"RGB only":
                Catalog.X3(p)?"sensors + RGB":"sensors only");
            b.AppendLine(entry.Key+"  x"+entry.Value+"  "+label);
        }
        return b.ToString();
    }
}

partial class App {
    readonly DispatcherTimer settle=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
    bool pendingDiscovery;
    static bool HardwareEvent(int msg,int code){
        // WM_DEVICECHANGE (topology, arrival, removal), WM_POWERBROADCAST (resume).
        return (msg==0x219&&(code==7||code==0x8000||code==0x8004))||
               (msg==0x218&&(code==0x12||code==7));
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool IsWindowEnabled(IntPtr hwnd);
    void WatchHardware(){
        HwndSource.FromHwnd(new WindowInteropHelper(win).Handle).AddHook(OnHardwareMessage);
        settle.Tick+=delegate{
            settle.Stop();
            if(closed||!pendingDiscovery||guard!=null)return;
            if(scanning||busy||fanScan||looking||!win.IsEnabled||!IsWindowEnabled(new WindowInteropHelper(win).Handle)){QueueDiscovery();return;}
            Rescan();
        };
    }
    IntPtr OnHardwareMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
        if(HardwareEvent(msg,unchecked((int)wp.ToInt64())))QueueDiscovery();
        return IntPtr.Zero;
    }
    void QueueDiscovery(){
        if(closed)return;
        pendingDiscovery=true;
        settle.Stop();
        // StopFans wakes this queue. Never pause the control loop for discovery.
        if(guard==null)settle.Start();
    }
    string Report(){
        return core.ids.Format(core.Kit,core.Cooler,core.Controller,
            core.Devices.Count(d=>d.Type=="DIMM"),core.Errors.Count,core.ActiveModules,core.Memory)+(core.GpuReport==""?"":core.GpuReport+Environment.NewLine)+(core.UsbReport==""?"":core.UsbReport+Environment.NewLine)+(core.MsiRgb?"Board RGB: MSI MS-7B79 / NCT6795D check required"+Environment.NewLine:"");
    }
    void ShowReport(){
        if(core==null||scanning){Notify(T("Дождись завершения поиска","Wait for discovery to finish"));return;}
        string report=Report();
        var dialog=new Window{Title="Hardware Report",Owner=win,Width=630,Height=510,
            MinWidth=420,MinHeight=340,Background=B(Bg),Foreground=B(W),FontSize=14,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,Resources=win.Resources};
        var layout=new DockPanel{Margin=new Thickness(20)};
        var caption=Stack(Text("Hardware Report",22),Gap(8),
            Text(T("Снимок последнего поиска. Коды USB и PCI могут выдать состав ПК. Проверь текст перед публикацией. Отправки нет.",
                   "Last scan. USB and PCI codes can reveal your hardware. Review before sharing. Nothing is sent automatically."),14,M),Gap(12));
        DockPanel.SetDock(caption,Dock.Top);layout.Children.Add(caption);
        var note=Text(pendingDiscovery?T("Поиск отложен","Refresh pending"):"",13,M);
        Action<Action> run=action=>{try{action();}catch(Exception){note.Text=T("Ошибка. Повтори попытку.","Failed. Try again.");}};
        var actions=Stack(Gap(12),Pair(note,Row(
            Btn(T("Копировать","Copy"),()=>run(()=>{Clipboard.SetText(report);note.Text=T("Скопировано","Copied");})),Gap(8),
            Btn(T("Сохранить TXT","Save TXT"),()=>run(()=>{
                var save=new SaveFileDialog{FileName="Synora-Hardware.txt",Filter="Text|*.txt",DefaultExt=".txt"};
                if(save.ShowDialog(dialog)!=true)return;
                File.WriteAllText(save.FileName,report,new UTF8Encoding(false));note.Text=T("Сохранено","Saved");
            }),true))));
        DockPanel.SetDock(actions,Dock.Bottom);layout.Children.Add(actions);
        layout.Children.Add(new TextBox{Text=report,IsReadOnly=true,FontFamily=new System.Windows.Media.FontFamily("Consolas"),
            VerticalContentAlignment=VerticalAlignment.Top,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,TextWrapping=TextWrapping.Wrap});
        dialog.Content=layout;
        if(DiscoveryTest){
            dialog.WindowStartupLocation=WindowStartupLocation.Manual;dialog.Left=-20000;dialog.Top=-20000;
            dialog.ShowActivated=false;
            dialog.ContentRendered+=delegate{dialog.Close();};
        }
        dialog.ShowDialog();
    }
}
