using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;

partial class App {
    bool gpuPage;
    GpuLight shownGpu;
    int gpuZone=-1,gpuColor=0xff006a,gpuLevel=80,gpuWhite;
    string gpuNote="",gpuProfile="";
    FrameworkElement GpuLevel(string label,int value,int max,Action<int> update){
        var number=Text(value+(max==100?"%":""),14,accentInk,true);number.Width=48;
        var slider=new Slider{Minimum=0,Maximum=max,TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Value=value};
        slider.ValueChanged+=delegate{int v=(int)slider.Value;update(v);number.Text=v+(max==100?"%":"");};
        return Stack(Pair(Text(label,14,M),number),Gap(5),slider);
    }
    void GpuPanel(){
        var gpu=core.GpuRgb;
        if(shownGpu!=gpu){shownGpu=gpu;gpuZone=-1;gpuNote="";}
        Add(Pair(Text(gpu.Brand+"  ·  GeForce",20),Text("NVAPI   /   RGB",13,accentInk,true)),Gap(12));
        var zones=new WrapPanel();
        foreach(int i in new[]{-1}.Concat(gpu.Zones)){
            int z=i;
            int pos=z<0?-1:gpu.Location(z);
            string label=z<0?T("Все зоны","All zones"):pos==0?T("Верх","Top"):pos==8?T("Спереди","Front"):
                pos==12?T("Сзади","Back"):T("Зона ","Zone ")+(z+1);
            if(z>=0&&gpu.Zones.Count(j=>gpu.Location(j)==pos)>1&& (pos==0||pos==8||pos==12))label+=" "+(z+1);
            if(z>=0)label+=" · "+(gpu.White(z)?"RGBW":"RGB");
            var button=Btn(label,()=>{gpuZone=z;gpuNote="";Draw();},z==gpuZone);
            button.Margin=new Thickness(0,0,6,6);zones.Children.Add(button);
        }
        Add(zones,Gap(8));
        var field=new TextBox{Text=Hex(gpuColor),MaxLength=7,Width=100,ToolTip="#RRGGBB"};
        var palette=Stack(Pair(Text(T("Цвет","Color"),15),field),Gap(10));
        RgbSliders(palette,gpuColor,field,c=>gpuColor=c);
        Func<bool> valid=()=>{
            int rgb;
            if(!ParseBoardColor(field.Text,out rgb)){Notify("#RRGGBB");return false;}
            gpuColor=rgb;return true;
        };
        field.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter&&valid())Draw();};
        field.TextChanged+=delegate{int c;if(ParseBoardColor(field.Text,out c))gpuColor=c;};
        var levels=Stack(GpuLevel(T("Яркость","Brightness"),gpuLevel,100,v=>gpuLevel=v));
        if(gpuZone==-1?gpu.Zones.Any(gpu.White):gpu.White(gpuZone)){
            levels.Children.Add(Gap(14));
            levels.Children.Add(GpuLevel(T("Белый · RGBW","White · RGBW"),gpuWhite,255,v=>gpuWhite=v));
        }
        levels.Children.Add(Gap(18));
        levels.Children.Add(Btn(T("Выключить","Turn off"),()=>SetGpu(gpu,false,true)));
        Add(Box(Columns(palette,levels)),Gap(12));
        var restore=Btn(T("Вернуть исходное","Restore original"),()=>SetGpu(gpu,true,false));
        restore.IsEnabled=gpu.CanUndo(gpuZone);
        var apply=Btn(T("Применить","Apply"),()=>{if(valid())SetGpu(gpu,false,false);},true);
        Add(Columns(restore,apply),Gap(8),
            Text(gpuNote==""?T("Экспериментально. Возврат доступен до пересканирования или выхода.","Experimental. Restore is available until rescan or exit."):gpuNote,13,gpuNote==""?M:accentInk),Line());
        var names=cfg.GpuProfiles.Keys.OrderBy(n=>n).ToArray();
        var pick=Select(names,Array.IndexOf(names,gpuProfile),i=>{
            gpuProfile=names[i];var p=cfg.GpuProfiles[gpuProfile];
            gpuColor=p[0];gpuLevel=p[1];gpuWhite=p[2];gpuNote="";Draw();
        },138);
        var name=new TextBox{Text=gpuProfile,Width=138,MaxLength=40,ToolTip=T("Имя профиля","Profile name")};
        var save=Btn(T("Сохранить","Save"),()=>{
            string k=name.Text.Trim();
            if(!valid())return;
            if(!Settings.ValidName(k)){Notify(T("Введи имя профиля","Enter a profile name"));return;}
            if(cfg.GpuProfiles.ContainsKey(k)){
                if(MessageBox.Show(win,T("Заменить профиль?","Overwrite profile?"),k,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            }else if(names.Length>=50){Notify(T("Максимум 50 профилей","Up to 50 profiles"));return;}
            cfg.GpuProfiles[k]=new[]{gpuColor,gpuLevel,gpuWhite};gpuProfile=k;Save();Draw();
        });
        var remove=Btn(T("Удалить","Delete"),()=>{
            if(MessageBox.Show(win,T("Удалить профиль?","Delete profile?"),gpuProfile,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            cfg.GpuProfiles.Remove(gpuProfile);gpuProfile="";Save();Draw();
        });
        remove.IsEnabled=names.Contains(gpuProfile);
        var row=new WrapPanel();
        foreach(FrameworkElement e in new FrameworkElement[]{pick,name,save,remove}){e.Margin=new Thickness(0,0,6,6);row.Children.Add(e);}
        Add(Text(T("Профили GPU","GPU profiles"),15),Gap(8),row);
    }
    async void SetGpu(GpuLight gpu,bool restore,bool off){
        if(bench||busy||scanning||pendingDiscovery||core==null||core.GpuRgb!=gpu)return;
        busy=true;win.IsEnabled=false;
        int target=gpuZone,color=gpuColor,brightness=gpuLevel,white=gpuWhite;
        try{
            await Task.Run(()=>gpu.Apply(target,off?0:color,off?0:brightness,off?0:white,restore));
            gpuNote=T("Драйвер подтвердил настройки. Проверь подсветку.","Driver settings verified. Check the lights.");
        }catch(Exception e){gpuNote=T("Проверь драйвер и RGB-программы. ","Check driver and RGB apps. ")+e.GetBaseException().Message;}
        finally{busy=false;win.IsEnabled=true;Draw();}
    }
}
