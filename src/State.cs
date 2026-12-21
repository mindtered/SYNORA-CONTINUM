using System;
using System.IO;
using Microsoft.Win32;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.Serialization.Json;
using System.Security.Principal;
using System.Text.RegularExpressions;

public class Settings {
    public string Language="ru",Accent="#65DDEB",Restore="";
    public int Interval=1;
    public bool Tray,CloseTray,Collapsed,SkipAccess=true,Sync;
    public Dictionary<string,Bundle> Bundles=new Dictionary<string,Bundle>();
    public Dictionary<string,int[]> Profiles=new Dictionary<string,int[]>();
    public CaseCurve[] CaseFans=CaseCurve.Defaults();
    public Cooling[] Curves=Defaults();
    public static Cooling[] Defaults(){return new[]{
        new Cooling{Fan=new[]{35,40,50,65,85,100},Pump=new[]{60,65,75,85,95,100}},
        new Cooling(),
        new Cooling{Fan=new[]{55,65,75,90,100,100},Pump=new[]{75,85,95,100,100,100}}
    };}
    public Scene NzxtLast=new Scene();
    public Dictionary<string,Scene> Scenes=new Dictionary<string,Scene>();
    public string NzxtRestore="";
    public int[] Last=Enumerable.Repeat(0x01ff006a,20).ToArray();
    public static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SynoraContinum");
    public static readonly string FileName=Path.Combine(Folder,"settings-08.json");
    public static bool ValidName(string name){return !string.IsNullOrWhiteSpace(name)&&name.Length<=40&&!name.Any(char.IsControl);}
    public void Validate(){
        if((Language!="ru"&&Language!="en")||!Regex.IsMatch(Accent??"",@"^#[0-9a-fA-F]{6}$")||
            !new[]{1,2,5,10}.Contains(Interval)||Profiles==null||Profiles.Count>200||Restore==null)throw new InvalidDataException();
        foreach(var p in Profiles){if(!ValidName(p.Key))throw new InvalidDataException();Rgb.Check(p.Value);}
        if(Restore!=""&&!Profiles.ContainsKey(Restore))throw new InvalidDataException();
        if(Bundles==null)Bundles=new Dictionary<string,Bundle>();
        if(Bundles.Count>60)throw new InvalidDataException("Sync");
        foreach(var p in Bundles){if(!ValidName(p.Key)||p.Value==null)throw new InvalidDataException("Sync");p.Value.Validate();}
        if(CaseFans==null)CaseFans=CaseCurve.Defaults();
        if(CaseFans.Length!=9||CaseFans.Any(c=>c==null))throw new InvalidDataException("Smart");
        foreach(var c in CaseFans)c.Validate();
        if(Curves==null)Curves=Defaults();
        if(Curves.Length!=3)throw new InvalidDataException("Curves");
        foreach(var c in Curves){if(c==null)throw new InvalidDataException("Curve");c.Validate();}
        if(NzxtLast==null)NzxtLast=new Scene();
        if(Scenes==null)Scenes=new Dictionary<string,Scene>();
        if(NzxtRestore==null)NzxtRestore="";
        NzxtLast.Validate();
        if(Scenes.Count>80||(NzxtRestore!=""&&!Scenes.ContainsKey(NzxtRestore)))throw new InvalidDataException("NZXT");
        foreach(var entry in Scenes){
            if(!ValidName(entry.Key)||entry.Value==null||entry.Value.Mask==0)throw new InvalidDataException("NZXT");
            entry.Value.Validate();
        }
        Rgb.Check(Last);
    }
    public static Settings Load(string file){
        using(var f=File.OpenRead(file)){
            if(f.Length>1048576)throw new InvalidDataException();
            var value=(Settings)new DataContractJsonSerializer(typeof(Settings)).ReadObject(f);
            value.Validate();return value;
        }
    }
    public void Save(string file=null){
        Validate();
        if(file==null){Directory.CreateDirectory(Folder);file=FileName;}
        string temp=file+Guid.NewGuid().ToString("N")+".tmp";
        using(var f=File.Open(temp,FileMode.CreateNew,FileAccess.Write))new DataContractJsonSerializer(typeof(Settings)).WriteObject(f,this);
        if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
    }
    public static Settings First(){
        string previous=Path.Combine(Folder,"settings-07.json");
        if(!File.Exists(previous))previous=Path.Combine(Folder,"settings-06.json");
        if(!File.Exists(previous))previous=Path.Combine(Folder,"settings-05.json");
        if(!File.Exists(previous))previous=Path.Combine(Folder,"settings-04.json");
        if(!File.Exists(previous))previous=Path.Combine(Folder,"settings.json");
        if(File.Exists(previous))return Load(previous);
        var v=new Settings();
        string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NordRAM");
        if(Directory.Exists(dir))foreach(string path in Directory.EnumerateFiles(dir,"p_*.txt").Take(100)){
            try{
                string name=Path.GetFileNameWithoutExtension(path).Substring(2);
                if(ValidName(name)&&new FileInfo(path).Length<256)v.Profiles[name]=Rgb.Parse(File.ReadAllText(path));
            }catch{}
        }
        try{var last=File.ReadAllText(Path.Combine(dir,"last.txt")).Split('|');if(last[0]=="15")v.Last=Rgb.Parse(last[1]);}catch{}
        return v;
    }
    const string Key=@"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool Enabled(string name){
        using(var k=Registry.CurrentUser.OpenSubKey(Key))return k!=null&&k.GetValue(name)!=null;
    }
    public static bool Ours(){
        using(var k=Registry.CurrentUser.OpenSubKey(Key))return k!=null&&string.Equals(k.GetValue("SynoraContinum") as string,"\""+Rgb.Exe+"\" --startup",StringComparison.OrdinalIgnoreCase);
    }
    public static void Start(bool value){
        using(var k=Registry.CurrentUser.CreateSubKey(Key)){
            if(value)k.SetValue("SynoraContinum","\""+Rgb.Exe+"\" --startup");
            else k.DeleteValue("SynoraContinum",false);
        }
    }
}
static class Rgb {
    public static readonly string Exe=Assembly.GetExecutingAssembly().Location;
    public static void Check(int[] values){
        if(values==null||values.Length!=20)throw new InvalidDataException();
        for(int i=0;i<20;i++){Ene.Validate(values[i]);if((values[i]>>24)!=(values[i/5*5]>>24))throw new InvalidDataException();}
    }
    public static int[] Parse(string packed){var a=packed.Split(',').Select(int.Parse).ToArray();if(a.Length==4)a=a.SelectMany(v=>Enumerable.Repeat(v,5)).ToArray();Check(a);return a;}
    public static bool Conflict(){return new[]{"OpenRGB","NordRAM","SignalRgb"}.Any(n=>Process.GetProcessesByName(n).Length>0);}
    public static int Execute(int[] values,int mask){
        if(values!=null)Check(values);
        if(!Core.MatchKit())return 40;
        if(Conflict())return 41;
        var bus=new Ene();bus.Run(values,mask);
        return values==null?bus.Found:0;
    }
}






