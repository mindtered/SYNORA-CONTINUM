using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

// The UI takes one snapshot on entry. Device writers still check live processes independently.
static class RgbApps {
    internal static readonly string[] Usb=new[]{"NZXT CAM","cam_helper","OpenRGB","SignalRgb","liquidctl"};
    internal static readonly string[] Memory=new[]{"OpenRGB","SignalRgb","NordRAM","iCUE","Corsair.Service","FURYCTRL","FuryController","LightingService","LightingService32","TridentZ","GSkill.TridentZ.Lighting","MysticLight","LEDKeeper2","RGBFusion"};
    internal static readonly string[] Board=new[]{"MSIRGB","MSIRGB.ScriptService","OpenRGB","SignalRgb","MysticLight","LEDKeeper","LEDKeeper2","LightKeeperService"};
    internal static readonly string[] Ram=new[]{"OpenRGB","NordRAM","SignalRgb"};
    static string Product(string name){
        switch(name){
            case "cam_helper":return "NZXT CAM";
            case "SignalRgb":return "SignalRGB";
            case "NordRAM":return "Nord RAM";
            case "iCUE":case "Corsair.Service":return "Corsair iCUE";
            case "FURYCTRL":case "FuryController":return "Kingston FURY CTRL";
            case "LightingService":case "LightingService32":return "ASUS Aura";
            case "TridentZ":case "GSkill.TridentZ.Lighting":return "G.Skill Trident Z";
            case "MysticLight":case "LEDKeeper":case "LEDKeeper2":case "LightKeeperService":return "MSI Mystic Light";
            case "MSIRGB.ScriptService":return "MSIRGB";
            case "RGBFusion":return "RGB Fusion";
            default:return name;
        }
    }
    internal static string Match(IEnumerable<string> names,bool usb,bool ram,bool memory,bool board,BoardUsb usbBoard=null,GpuLight gpu=null){
        var running=new HashSet<string>(names,StringComparer.OrdinalIgnoreCase);
        var lines=new List<string>();
        Action<string,string[]> add=(label,group)=>{
            string apps=string.Join(", ",group.Where(running.Contains).Select(Product).Distinct());
            if(apps.Length>0)lines.Add(label+" · "+apps);
        };
        if(usb)add("NZXT",Usb);
        if(memory)add("DDR",Memory);
        else if(ram)add("DDR",Ram);
        if(board)add("MSI",Board);
        if(gpu!=null)add("GPU · "+gpu.Brand,gpu.Apps);
        if(usbBoard!=null)add(usbBoard.Brand,usbBoard.Apps);
        return string.Join(Environment.NewLine,lines);
    }
    internal static List<string> Snapshot(){
        var found=new List<string>();
        try{
            var known=new HashSet<string>(Usb.Concat(Ram).Concat(Memory).Concat(Board).Concat(GpuLight.Conflicts.SelectMany(g=>g)).Concat(BoardUsb.Models.SelectMany(b=>b.Apps)),StringComparer.OrdinalIgnoreCase);
            foreach(var p in Process.GetProcesses())using(p){
                try{string name=p.ProcessName;if(known.Contains(name))found.Add(name);}
                catch(InvalidOperationException){}
                catch(System.ComponentModel.Win32Exception){}
            }
        }catch(InvalidOperationException){return null;}
        catch(System.ComponentModel.Win32Exception){return null;}
        return found;
    }
}

partial class App {
    List<string> rgbApps;
    void RgbNotice(bool usb){
        string matches=rgbApps==null?null:RgbApps.Match(rgbApps,usb,core.Kit,core.Memory!=null&&core.Memory.Enabled,core.MsiRgb,core.UsbRgb,core.GpuRgb);
        if(matches=="")return;
        var retry=Btn(T("Проверить снова","Recheck"),()=>{
            rgbApps=RgbApps.Snapshot();
            if(usb&&ports==null)portError=null;
            Draw();
        });
        retry.VerticalAlignment=System.Windows.VerticalAlignment.Center;
        System.Windows.UIElement message=matches==null?(System.Windows.UIElement)Text(T("Не удалось проверить RGB-программы","Could not check RGB apps"),14,Warn):
            Stack(Text(T("Возможен конфликт подсветки","Possible lighting conflict"),14,Warn),
                  Text(matches,13),Text(T("Закрой эти программы перед применением.","Close these apps before applying changes."),13,M));
        Add(Box(Pair(message,retry),P,12),Gap(12));
    }
}
