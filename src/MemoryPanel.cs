using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class App {
    int[] memoryColors;
    int memoryMask,memoryKind,memoryCount;
    string memoryName="";
    void MemoryColor(int rgb){
        for(int i=0;i<memoryCount;i++)if((memoryMask&(1<<i))!=0)memoryColors[i]=rgb;
        Draw();
    }
    void MemoryPanel(MemoryKit kit){
        Add(Pair(Text(kit.Name,20),Text(kit.Count+" DIMM",14,accentInk,true)),Gap(12));
        if(!kit.Enabled){
            Add(Box(Text(T("Доступны сведения о памяти. Для RGB нужны одинаковые поддерживаемые модули DDR4 и совместимая шина AMD SMBus 790B.",
                "Inventory only. RGB requires matching supported DDR4 modules and an AMD 790B SMBus controller."),14,M)),Gap(12));
            foreach(var d in core.Devices.Where(d=>d.Type=="DIMM"))Add(Text(d.Name,14),Gap(5));
            return;
        }
        if(memoryKind!=kit.Kind||memoryCount!=kit.Count){
            memoryColors=Enumerable.Repeat(0xff006a,4).ToArray();
            memoryMask=kit.All;memoryKind=kit.Kind;memoryCount=kit.Count;memoryName="";
        }
        var all=Switch(T("Все","All"),memoryMask==kit.All,on=>{memoryMask=on?kit.All:0;Draw();});
        Add(Pair(Text(T("Постоянный цвет · предпросмотр","Static color · preview"),15,M),all),Gap(10));
        var cards=new UIElement[kit.Count];
        for(int n=0;n<kit.Count;n++){
            int i=n,bit=1<<i;bool selected=(memoryMask&bit)!=0;
            var tick=Switch("DIMM "+(i+1),selected,on=>{memoryMask=on?memoryMask|bit:memoryMask&~bit;Draw();});
            string color=Hex(memoryColors[i]);
            var choose=Btn(color,()=>{memoryMask=bit;Draw();});
            choose.FontFamily=new System.Windows.Media.FontFamily("Consolas");
            choose.Padding=new Thickness(3,8,3,8);
            var stripe=Box(null,color,0);stripe.Height=9;
            cards[i]=Box(Stack(tick,Gap(12),stripe,Gap(8),choose),selected?selectedPanel:P,10);
        }
        Add(Columns(cards),Gap(10),Text(T("Номер соответствует порядку контроллеров на шине. Нажми HEX на карточке для выбора одной планки.",
            "Numbers follow bus order. Click a card’s hex value to select a single module."),13,M),Gap(16));
        int rgb=memoryColors[Enumerable.Range(0,kit.Count).FirstOrDefault(i=>(memoryMask&(1<<i))!=0)];
        var input=new TextBox{Width=95,Text=Hex(rgb),MaxLength=7};
        bool dirty=false;
        input.TextChanged+=delegate{dirty=true;};
        Func<bool> applyHex=()=>{
            int value;string hex=input.Text.TrimStart('#');
            if(hex.Length!=6||!int.TryParse(hex,System.Globalization.NumberStyles.AllowHexSpecifier,null,out value)){Notify("#RRGGBB");return false;}
            MemoryColor(value);return true;
        };
        input.KeyDown+=(o,e)=>{if(e.Key==System.Windows.Input.Key.Enter)applyHex();};
        var tools=Row(input,Gap(6),Btn("HEX ↵",()=>applyHex()),Gap(6),
            Btn("RGB…",()=>Pick(Hex(rgb),v=>MemoryColor(Convert.ToInt32(v.Substring(1),16)))),Gap(6),
            Btn(T("Выключить","Off"),()=>MemoryColor(0)));
        var palette=Row();
        foreach(string hex in new[]{"#FF006A","#00E9FF","#FF8345","#FFD25C","#68EEA8","#586AFF","#B05BFF","#FFFFFF"}){
            var b=Btn("",()=>MemoryColor(Convert.ToInt32(hex.Substring(1),16)));
            b.Width=28;b.Height=27;b.Padding=new Thickness(0);b.Background=B(hex);b.ToolTip=hex;
            palette.Children.Add(b);palette.Children.Add(Gap(7));
        }
        var send=Btn(T("Применить выбранные","Apply selected"),()=>{if(!dirty||applyHex())ApplyMemory(kit);},true);
        send.IsEnabled=tools.IsEnabled=palette.IsEnabled=memoryMask!=0;
        Add(palette,Gap(12),tools,Gap(14),Text(T("Экспериментально · Закрой другие программы RGB и включи «Доступ к железу». При ошибке часть планок может уже изменить цвет.",
            "Experimental · Exit other RGB tools and enable Hardware access. A failed operation may leave some modules changed."),13,Warn),Gap(10),send,Line());
        var names=cfg.MemoryProfiles.Where(e=>e.Value.Kind==kit.Kind&&e.Value.Colors.Length==kit.Count)
            .Select(e=>e.Key).OrderBy(n=>n).ToArray();
        var pick=Select(names,Array.IndexOf(names,memoryName),index=>{
            memoryName=names[index];cfg.MemoryProfiles[memoryName].Colors.CopyTo(memoryColors,0);memoryMask=kit.All;Draw();
        },145);
        var name=new TextBox{Text=memoryName,Width=150,MaxLength=40,ToolTip=T("Имя профиля","Profile name")};
        var save=Btn(T("Сохранить","Save"),()=>{
            string key=name.Text.Trim();
            if(dirty&&!applyHex())return;
            if(!Settings.ValidName(key)){Notify(T("Введи имя профиля","Enter a profile name"));return;}
            if(cfg.MemoryProfiles.ContainsKey(key)){
                if(!names.Contains(key)){Notify(T("Имя занято другим комплектом","Name used by another kit"));return;}
                if(MessageBox.Show(win,T("Заменить профиль?","Overwrite profile?"),key,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            }else if(cfg.MemoryProfiles.Count>=100){Notify(T("Максимум 100 профилей","Up to 100 profiles"));return;}
            cfg.MemoryProfiles[key]=new MemoryPreset{Kind=kit.Kind,Colors=memoryColors.Take(kit.Count).ToArray()};
            memoryName=key;Save();Draw();
        });
        var remove=Btn(T("Удалить","Delete"),()=>{
            if(MessageBox.Show(win,T("Удалить профиль?","Delete profile?"),memoryName,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            cfg.MemoryProfiles.Remove(memoryName);memoryName="";Save();Draw();
        });
        remove.IsEnabled=names.Contains(memoryName);
        var fields=new WrapPanel();
        foreach(var c in new FrameworkElement[]{pick,name,save,remove}){c.Margin=new Thickness(0,0,6,6);fields.Children.Add(c);}
        Add(Text(T("Профили · весь комплект","Profiles · entire kit"),15),Gap(8),fields);
    }
    async void ApplyMemory(MemoryKit kit){
        if(bench||busy||scanning||pendingDiscovery||core.Memory!=kit||!kit.Enabled||memoryMask==0)return;
        if(!access.Connected){Notify(T("Включи «Доступ к железу»","Enable Hardware access"));return;}
        int mask=memoryMask;var colors=(int[])memoryColors.Clone();
        busy=true;win.IsEnabled=false;
        try{
            int rc=await Task.Run(()=>access.SetMemory(kit.Kind,kit.Count,mask,colors));
            Notify(rc==0?T("Команды отправлены. Проверь цвет планок.","Commands sent. Check the modules."):
                rc==41?T("Закрой другие контроллеры RGB","Exit other RGB controllers"):
                rc==40?T("Комплект изменился. Повтори поиск.","Kit changed. Rescan devices."):
                rc==43?T("Не удалось подтвердить контроллеры DDR4","DDR4 controller verification failed"):
                T("Ошибка SMBus. Проверь PawnIO и контроллеры.","SMBus failed. Check PawnIO and controllers."));
        }catch(Exception e){Notify(e.Message);}
        finally{busy=false;win.IsEnabled=true;}
    }
}
