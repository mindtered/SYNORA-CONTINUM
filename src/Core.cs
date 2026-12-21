using System;
using System.IO;
using System.Linq;
using System.Management;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

class Device {
    public string Type,Name,Features;
    public Device(string key,string name,string features){Type=key;Name=name;Features=features;}
}
class Sample:Dictionary<string,double>{
    public double? Get(string name){double v;return TryGetValue(name,out v)?v:(double?)null;}
}
interface ITelemetry {
    event Action<Sample> Updated;
    Sample Current {get;}
}
interface IAdapter {
    void Discover(Core c);
    void Read(Sample s);
}
class Core:ITelemetry,IDisposable {
    public List<Device> Devices=new List<Device>();
    public List<string> Errors=new List<string>();
    public bool Kit,HasKraken,HasSmart;
    public long InstalledBytes;
    public Sample Current{get;private set;}
    public event Action<Sample> Updated;
    List<IAdapter> adapters=new List<IAdapter>();
    public string[] ActiveModules{get{return adapters.Select(a=>a.GetType().Name).ToArray();}}
    internal static IEnumerable<IAdapter> Plan(bool nvidia,bool kraken,string scope){
        yield return new WindowsSensors();
        if(nvidia)yield return new Nvidia();
        if(kraken)yield return new Kraken();
        if(scope!=null)yield return new SensorBridge(scope);
    }
    public static bool Ryzen(string name){return name.Trim()=="AMD Ryzen 7 5700X 8-Core Processor";}
    public static bool HasBoard(string name){return !string.IsNullOrWhiteSpace(name)&&name!="Default string"&&name!="To be filled by O.E.M.";}
    public bool CanAccess;
    public static bool Detect(string query,string key,Func<string,bool> match){
        bool found=false;try{Query(query,row=>found|=match(V(row,key)));}catch{}return found;
    }
    public string Name(string key){return string.Join(" · ",Devices.Where(d=>d.Type==key).Select(d=>d.Name));}
    public void Add(string type,string name,string features="info"){if(!string.IsNullOrWhiteSpace(name))Devices.Add(new Device(type,name,features));}
    public static void Query(string query,Action<ManagementObject> visit,string scope=@"root\cimv2"){
        using(var search=new ManagementObjectSearcher(scope,query)){
            search.Options.Timeout=TimeSpan.FromSeconds(4);
            using(var rows=search.Get())foreach(ManagementObject row in rows)using(row)visit(row);
        }
    }
    static string V(ManagementObject row,string field){return Convert.ToString(row[field]).Trim();}
    void Scan(string fields,Action<ManagementObject> visit){
        try{Query("SELECT "+fields,visit);}catch(Exception e){Errors.Add(fields.Split(' ').Last()+" "+e.GetType().Name);}
    }
    public static bool Compatible(string board,List<string> parts,bool smbus){
        return board=="X470 GAMING PRO MAX (MS-7B79)" && smbus && parts.Count==4 && parts.All(v=>v=="R009D408GX2-3600C18B");
    }
    public static bool MatchKit(){
        string board="";var parts=new List<string>();bool bus=false;
        Query("SELECT Product FROM Win32_BaseBoard",r=>board=V(r,"Product"));
        Query("SELECT PartNumber FROM Win32_PhysicalMemory",r=>parts.Add(V(r,"PartNumber")));
        Query("SELECT PNPDeviceID FROM Win32_PnPEntity WHERE PNPClass='System'",r=>bus|=V(r,"PNPDeviceID").StartsWith(@"PCI\VEN_1022&DEV_790B&SUBSYS_7B791462"));
        return Compatible(board,parts,bus);
    }
    public Core(){
        Current=new Sample();
        Add("Host",Environment.MachineName);
        string board="";bool bus=false;var parts=new List<string>();
        Scan("Caption,Version FROM Win32_OperatingSystem",r=>Add("OS",V(r,"Caption")+" · "+V(r,"Version")));
        Scan("Product FROM Win32_BaseBoard",r=>{
            board=V(r,"Product");Add("Board",board);
            var match=Regex.Match(board,@"\b[ABXZH][0-9]{3}[E]?\b");
            if(match.Success)Add("Chipset",match.Value,"model");
        });
        Scan("Name,NumberOfCores,NumberOfLogicalProcessors FROM Win32_Processor",r=>Add("CPU",V(r,"Name")+" · "+r["NumberOfCores"]+"C / "+r["NumberOfLogicalProcessors"]+"T","load"));
        bool nvidia=false;
        Scan("Name,PNPDeviceID FROM Win32_VideoController",r=>{Add("GPU",V(r,"Name"));nvidia|=V(r,"PNPDeviceID").StartsWith(@"PCI\VEN_10DE&",StringComparison.OrdinalIgnoreCase);});
        Scan("PartNumber,DeviceLocator,Capacity,ConfiguredClockSpeed,ConfiguredVoltage FROM Win32_PhysicalMemory",r=>{
            string part=V(r,"PartNumber");parts.Add(part);InstalledBytes+=Convert.ToInt64(r["Capacity"]);
            Add("DIMM",V(r,"DeviceLocator")+" · "+part+" · "+(Convert.ToInt64(r["Capacity"])>>30)+" GiB");
            int speed=Convert.ToInt32(r["ConfiguredClockSpeed"]),volt=Convert.ToInt32(r["ConfiguredVoltage"]);
            if(speed>0)Add("RAMspeed",speed+" MT/s","SMBIOS");
            if(volt>0)Add("RAMvolt",(volt/1000.0).ToString("0.###")+" V","SMBIOS");
        });
        Scan("Model,Size FROM Win32_DiskDrive",r=>Add("Disk",V(r,"Model")+" · "+Math.Round(Convert.ToDouble(r["Size"])/1e9)+" GB"));
        Scan("Name,PNPDeviceID FROM Win32_PnPEntity WHERE PNPClass='System' OR PNPDeviceID LIKE 'USB%'",r=>{
            string id=V(r,"PNPDeviceID").ToUpperInvariant();
            if(id.StartsWith(@"PCI\VEN_1022&DEV_790B&SUBSYS_7B791462"))bus=true;
            var match=Regex.Match(id,@"^USB\\VID_([0-9A-F]{4})&PID_([0-9A-F]{4})\\");
            if(!match.Success)return;
            string code=match.Groups[1].Value+":"+match.Groups[2].Value;
            if(code=="1E71:170E")Add("Cooling","NZXT Kraken X2","USB HID");
            else if(code=="1E71:2006")Add("Controller","NZXT Smart Device V2","info");
            else Add("USB",(code.StartsWith("1E71")?"NZXT":V(r,"Name"))+" · "+code);
        });
        Kit=Compatible(board,parts,bus);
        if(Kit)Add("RGB","TOUGHRAM DDR4 · ENE","verify");
        HasKraken=Name("Cooling")!=""&&Nzxt.Supported(Nzxt.Kraken);
        HasSmart=Name("Controller")!=""&&Nzxt.Supported(Nzxt.Smart);
        if(HasKraken)Add("NZXT","Kraken X2","USB RGB");
        if(HasSmart)Add("NZXT","Smart Device V2","USB RGB");
        CanAccess=HasBoard(board)||Kit||Name("CPU").Contains("Ryzen 7 5700X");
        string scope=null;try{scope=SensorBridge.Find();}catch{}
        foreach(var a in Plan(nvidia&&Nvidia.Available,HasKraken,scope)){
            try{a.Discover(this);adapters.Add(a);}
            catch(Exception e){var d=a as IDisposable;if(d!=null)d.Dispose();Errors.Add(a.GetType().Name+" "+e.GetType().Name);}
        }
    }
    public Sample Read(){
        var s=new Sample();foreach(var a in adapters)try{a.Read(s);}catch{}return s;
    }
    public void Publish(Sample s){Current=s;if(Updated!=null)Updated(s);}
    public void Dispose(){foreach(var a in adapters.OfType<IDisposable>())a.Dispose();}
}
class WindowsSensors:IAdapter {
    [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx([In,Out]long[] mem);
    [DllImport("kernel32")] static extern long GetTickCount64();
    [DllImport("powrprof.dll")] static extern int CallNtPowerInformation(int level,IntPtr input,int bytes,[Out]int[] output,int size);
    long prev,total;
    int[] freq=new int[Environment.ProcessorCount*6];
    public void Discover(Core c){Read(new Sample());c.Add("RAM","Windows","load");}
    public void Read(Sample s){
        long i,k,u;
        if(GetSystemTimes(out i,out k,out u)){
            long dt=k+u-total;
            if(total>0&&dt>0)s["cpu"]=Math.Min(100,Math.Max(0,100.0*(dt-i+prev)/dt));
            total=k+u;prev=i;
        }
        var mem=new long[8];mem[0]=64;
        if(GlobalMemoryStatusEx(mem)&&mem[1]>0){
            s["ram"]=100.0*(mem[1]-mem[2])/mem[1];s["used"]=(mem[1]-mem[2])/1073741824.0;s["total"]=mem[1]/1073741824.0;
        }
        s["up"]=GetTickCount64()/1000;
        if(CallNtPowerInformation(11,IntPtr.Zero,0,freq,freq.Length*4)==0&&freq[2]>0)s["mhz"]=freq[2];
    }
}
class Nvidia:IAdapter,IDisposable {
    const string Lib=@"C:\Windows\System32\nvml.dll";
    internal static bool Available{get{return File.Exists(Lib);}}
    [DllImport(Lib)] static extern int nvmlInit_v2();
    [DllImport(Lib)] static extern int nvmlShutdown();
    [DllImport(Lib)] static extern int nvmlDeviceGetHandleByIndex_v2(int index,out IntPtr dev);
    [DllImport(Lib)] static extern int nvmlDeviceGetTemperature(IntPtr dev,int index,out uint v);
    [DllImport(Lib)] static extern int nvmlDeviceGetUtilizationRates(IntPtr dev,out ulong v);
    [DllImport(Lib)] static extern int nvmlDeviceGetClockInfo(IntPtr dev,int index,out uint v);
    [DllImport(Lib)] static extern int nvmlDeviceGetPowerUsage(IntPtr dev,out uint v);
    [DllImport(Lib)] static extern int nvmlDeviceGetFanSpeed(IntPtr dev,out uint v);
    [DllImport(Lib)] static extern int nvmlDeviceGetMemoryInfo(IntPtr dev,[Out]ulong[] v);
    IntPtr dev;bool started;
    public void Discover(Core c){
        if(!Available||nvmlInit_v2()!=0)throw new IOException("NVML");
        started=true;
        if(nvmlDeviceGetHandleByIndex_v2(0,out dev)!=0)throw new IOException("NVML");
        c.Add("Sensors","NVIDIA GPU 0","NVML");
    }
    public void Read(Sample s){
        if(dev==IntPtr.Zero)return;
        uint v;ulong usage;
        if(nvmlDeviceGetUtilizationRates(dev,out usage)==0)s["gpu"]=(uint)usage;
        if(nvmlDeviceGetTemperature(dev,0,out v)==0)s["gpuT"]=v;
        if(nvmlDeviceGetClockInfo(dev,0,out v)==0)s["gpuHz"]=v;
        if(nvmlDeviceGetPowerUsage(dev,out v)==0)s["gpuW"]=v/1000.0;
        if(nvmlDeviceGetFanSpeed(dev,out v)==0)s["gpuFan"]=v;
        var mem=new ulong[3];if(nvmlDeviceGetMemoryInfo(dev,mem)==0)s["vram"]=mem[2]/1073741824.0;
    }
    public void Dispose(){if(started)nvmlShutdown();}
}

class Kraken:IAdapter,IDisposable {
    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_Device_Interface_List_SizeW(out int n,ref Guid guid,string id,int flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_Device_Interface_ListW(ref Guid guid,string id,[Out]char[] list,int n,int flags);
    [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFile(string path,uint access,int share,IntPtr security,int mode,int flags,IntPtr template);
    [DllImport("hid.dll")] static extern bool HidD_FlushQueue(SafeFileHandle h);
    FileStream stream;string path;byte[] data=new byte[128];
    public void Discover(Core c){
        if(!c.Name("Cooling").Contains("Kraken"))return;
        Guid g;int n;HidD_GetHidGuid(out g);
        if(CM_Get_Device_Interface_List_SizeW(out n,ref g,null,0)!=0)return;
        var list=new char[n];
        if(CM_Get_Device_Interface_ListW(ref g,null,list,n,0)!=0)return;
        path=new string(list).Split('\0').FirstOrDefault(p=>p.ToUpperInvariant().Contains(@"HID#VID_1E71&PID_170E#"));
    }
    public void Read(Sample s){
        if(path==null)return;
        if(stream==null){
            var h=CreateFile(path,0x80000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);
            if(h.IsInvalid){path=null;h.Dispose();return;}
            stream=new FileStream(h,FileAccess.Read,1,true);
        }
        HidD_FlushQueue(stream.SafeFileHandle);
        var task=stream.ReadAsync(data,0,data.Length);
        if(!task.Wait(850)){Dispose();path=null;return;}
        int n=task.Result;
        int offset=n==65&&data[0]==0?1:0;
        if(n<offset+7 || data[offset+2]>9)return;
        double temp=data[offset+1]+data[offset+2]*.1;
        int fan=data[offset+3]*256+data[offset+4],pump=data[offset+5]*256+data[offset+6];
        if(temp<=0||temp>100||fan>15000||pump>15000)return;
        s["liquid"]=temp;s["radiator"]=fan;s["pump"]=pump;
    }
    public void Dispose(){if(stream!=null)stream.Dispose();stream=null;}
}
class SensorBridge:IAdapter {
    readonly string scope;
    internal SensorBridge(string value){scope=value;}
    internal static string Find(){
        string scope=null;
        Core.Query("SELECT Name FROM __NAMESPACE",row=>{
            string name=(string)row["Name"];
            if(name=="LibreHardwareMonitor"||name=="OpenHardwareMonitor")scope=@"root\"+name;
        },"root");
        return scope;
    }
    public void Discover(Core c){
        c.Add("Sensors",scope,"WMI");
    }
    public void Read(Sample s){
        if(scope==null)return;
        Core.Query("SELECT Name,Identifier,SensorType,Value FROM Sensor",r=>{
            if(r["Value"]==null)return;
            string type=(string)r["SensorType"],id=(string)r["Identifier"],name=(string)r["Name"];
            if(!new[]{"Voltage","Temperature","Power","Fan","Clock","Load"}.Contains(type))return;
            double v=Convert.ToDouble(r["Value"]);
            if(double.IsNaN(v)||double.IsInfinity(v))return;
            if(id.Contains("cpu")&&type=="Temperature"&&(name.Contains("Package")||name.Contains("Tctl")||name.Contains("Tdie")))s["cpuT"]=v;
            if(id.Contains("gpu")&&type=="Load"&&name=="GPU Core"&&!s.ContainsKey("gpu"))s["gpu"]=v;
            if(id.Contains("gpu")&&type=="Temperature"&&name=="GPU Core"&&!s.ContainsKey("gpuT"))s["gpuT"]=v;
            if(id.Contains("cpu")&&type=="Power"&&name=="CPU Package")s["cpuW"]=v;
            if(id.Contains("cpu")&&type=="Voltage"&&name=="CPU Core")s["cpuV"]=v;
            if(id.Contains("gpu")&&type=="Voltage"&&name=="GPU Core")s["gpuV"]=v;
            s["wmi|"+type+"|"+name+"|"+id]=v;
        },scope);
    }
}




