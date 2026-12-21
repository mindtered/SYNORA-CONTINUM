using System;
using System.Collections.Generic;
using LibreHardwareMonitor.Hardware;

sealed class BoardReader:IDisposable {
    Computer pc;
    public string Error="";
    public BoardReader(){
        try{
            pc=new Computer{IsMotherboardEnabled=true};
            pc.Open();
        }catch(Exception e){Error=e.GetBaseException().Message;Dispose();}
    }
    void Collect(IHardware hw,Dictionary<string,double> values){
        if(hw.HardwareType==HardwareType.SuperIO||hw.HardwareType==HardwareType.EmbeddedController){
            hw.Update();
            foreach(var s in hw.Sensors){
                if(!s.Value.HasValue)continue;
                double n=s.Value.Value;string unit;
                switch(s.SensorType){
                    case SensorType.Temperature:if(n<=0||n>125)continue;unit="°C";break;
                    case SensorType.Voltage:if(n<=0||n>16)continue;unit="V";break;
                    case SensorType.Fan:if(n<=0||n>20000)continue;unit="RPM";break;
                    default:continue;
                }
                if(double.IsNaN(n))continue;
                values["board|"+hw.Name+"|"+s.Name+"|"+unit+"|"+s.Index]=n;
            }
        }
        foreach(var sub in hw.SubHardware)Collect(sub,values);
    }
    public Dictionary<string,double> Read(){
        var values=new Dictionary<string,double>();
        try{if(pc!=null)foreach(var hw in pc.Hardware)Collect(hw,values);}
        catch(Exception e){Error=e.GetBaseException().Message;values.Clear();}
        return values;
    }
    public void Dispose(){try{if(pc!=null)pc.Close();}catch{}pc=null;}
}
