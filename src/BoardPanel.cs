using System;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;

partial class App {
    bool boardPage;
    int boardMode=1,boardA=0xff006a,boardB=0x00e9ff,boardRate=1;
    string boardNote="",boardProfile="";
    TextBox inputA,inputB;
    static bool ParseBoardColor(string text,out int value){
        value=0;
        if(text.StartsWith("#"))text=text.Substring(1);
        return text.Length==6&&int.TryParse(text,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out value);
    }
    bool ReadColors(){
        if(boardMode==0)return true;
        int a,b=boardB;
        if(!ParseBoardColor(inputA.Text,out a)||(boardMode==3&&!ParseBoardColor(inputB.Text,out b))){
            Notify("#RRGGBB");return false;
        }
        boardA=a;boardB=b;
        return true;
    }
    FrameworkElement BoardColor(bool first){
        int value=first?boardA:boardB;
        var field=new TextBox{Text=Hex(value),MaxLength=7,Width=95,ToolTip="#RRGGBB"};
        if(first)inputA=field;else inputB=field;
        field.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter&&ReadColors())Draw();};
        var swatch=Btn("",()=>{
            if(!ReadColors())return;
            Pick(Hex(first?boardA:boardB),hex=>{
                int color=Convert.ToInt32(hex.Substring(1),16);
                if(first)boardA=color;else boardB=color;
                Draw();
            });
        });
        swatch.Background=B(Hex(PreviewColor(value)));swatch.Width=52;swatch.ToolTip=T("Выбрать цвет","Pick color");
        var actual=Text(Hex(PreviewColor(value)),13,M,true);
        field.TextChanged+=delegate{
            int v;bool ok=ParseBoardColor(field.Text,out v);
            actual.Text=ok?Hex(PreviewColor(v)):"#RRGGBB";
            if(ok){
                swatch.Background=B(actual.Text);
                if(first)boardA=v;else boardB=v;
            }
        };
        return Stack(Text(first?T("Цвет","Color"):T("Второй цвет","Second color"),14,M),Gap(8),
            Row(swatch,Gap(6),field),Gap(6),Pair(Text(T("На плате","On board"),12,M),actual));
    }
    int PreviewColor(int rgb){return core.UsbRgb==null?MsiBoard.Color(rgb):rgb;}
    string lastBoard="";
    void BoardPanel(){
        var usb=core.UsbRgb;
        string keyId=usb==null?"MSI":usb.Code;
        if(lastBoard!=keyId){
            if(lastBoard!=""){boardNote=boardProfile="";boardMode=1;}
            lastBoard=keyId;
        }
        var modes=cfg.Language=="ru"?new[]{"Выключено","Постоянный","Дыхание","Два цвета"}:
            new[]{"Off","Static","Breathing","Two colors"};
        if(usb!=null){
            modes=modes.Take(3).ToArray();
            if(boardMode>2)boardMode=1;
            Add(Pair(Text(usb.Name,19),Text(usb.Code,13,accentInk,true)),Gap(6),
                Text(T("Общий эффект для всех доступных зон контроллера","One effect for all available controller zones"),14,M),Gap(15));
        }else Add(Pair(Text("MSI  ·  X470 GAMING PRO MAX",19),Text("MS-7B79",13,accentInk,true)),Gap(6),
            Text(T("Общая зона платы и JRGB · 16 уровней на канал","Shared board and JRGB zone · 16 levels per channel"),14,M),Gap(15));
        var mode=Select(modes,boardMode,i=>{ReadColors();boardMode=i;Draw();},170);
        var settings=Stack(Text(T("Эффект","Effect"),14,M),Gap(8),mode);
        if(boardMode==3){
            var rates=cfg.Language=="ru"?new[]{"Медленно","Обычно","Быстро"}:new[]{"Slow","Normal","Fast"};
            settings.Children.Add(Gap(8));settings.Children.Add(Select(rates,boardRate,i=>boardRate=i,170));
        }
        FrameworkElement card=settings;
        if(boardMode!=0){
            var colorA=BoardColor(true);
            card=boardMode==3?Columns(settings,colorA,BoardColor(false)):Columns(settings,colorA);
        }
        Add(Box(card),Gap(12));
        if(usb!=null){
            Add(Text(T("Экспериментально. Закрой другие RGB-программы. Автоматического отката нет.",
                "Experimental. Exit other RGB apps. No automatic rollback."),13,Warn),Gap(12),
                Btn(T("Применить","Apply"),()=>{if(ReadColors())ChangeUsbBoard(usb);},true));
        }else{
            Add(Text(T("Экспериментально. Закрой другие программы RGB и включи «Доступ к железу». Возврат доступен до отключения доступа или выхода.",
                "Experimental. Exit other RGB tools and enable Hardware access. Restore is available until access ends or the app exits."),13,Warn),Gap(12));
            var restore=Btn(T("Вернуть исходное","Restore original"),()=>ChangeBoard(MsiBoard.Restore));
            restore.IsEnabled=access.CanRestoreBoard&&access.Connected;
            var buttons=new WrapPanel();
            foreach(var button in new[]{Btn(T("Проверить чип","Check chip"),()=>ChangeBoard(MsiBoard.Probe)),restore,
                Btn(T("Применить","Apply"),()=>{if(ReadColors())ChangeBoard(boardMode);},true)}){
                button.Margin=new Thickness(0,0,8,5);buttons.Children.Add(button);
            }
            Add(buttons);
        }
        Add(Gap(6),Text(boardNote,13,accentInk),Line());
        var names=cfg.BoardProfiles.Keys.Where(k=>usb==null||cfg.BoardProfiles[k][0]<=2).OrderBy(n=>n).ToArray();
        var pick=Select(names,Array.IndexOf(names,boardProfile),i=>{
            boardProfile=names[i];int[] p=cfg.BoardProfiles[boardProfile];
            boardMode=p[0];boardA=p[1];boardB=p[2];boardRate=p[3];boardNote="";Draw();
        },140);
        var name=new TextBox{Text=boardProfile,MaxLength=40,Width=145,ToolTip=T("Имя профиля","Profile name")};
        var save=Btn(T("Сохранить","Save"),()=>{
            string key=name.Text.Trim();
            if(!ReadColors())return;
            if(!Settings.ValidName(key)){Notify(T("Введи имя профиля","Enter a profile name"));return;}
            if(cfg.BoardProfiles.ContainsKey(key)){
                if(!names.Contains(key)){Notify(T("Имя занято профилем MSI","Name used by an MSI profile"));return;}
                if(MessageBox.Show(win,T("Заменить профиль?","Overwrite profile?"),key,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            }else if(cfg.BoardProfiles.Count>=50){Notify(T("Максимум 50 профилей","Up to 50 profiles"));return;}
            cfg.BoardProfiles[key]=new[]{boardMode,boardA,boardB,boardRate};boardProfile=key;Save();Draw();
        });
        var remove=Btn(T("Удалить","Delete"),()=>{
            if(MessageBox.Show(win,T("Удалить профиль?","Delete profile?"),boardProfile,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            cfg.BoardProfiles.Remove(boardProfile);boardProfile="";Save();Draw();
        });
        remove.IsEnabled=names.Contains(boardProfile);
        var fields=new WrapPanel();
        foreach(var c in new FrameworkElement[]{pick,name,save,remove}){c.Margin=new Thickness(0,0,6,6);fields.Children.Add(c);}
        Add(Text(T("Профили платы","Board profiles"),15),Gap(8),fields);
    }
    async void ChangeUsbBoard(BoardUsb usb){
        if(bench||busy||scanning||pendingDiscovery||core==null||core.UsbRgb!=usb)return;
        int mode=boardMode,color=boardA;
        busy=true;win.IsEnabled=false;
        try{
            await Task.Run(()=>usb.Apply(mode,color));
            boardNote=T("Команды отправлены. Проверь подсветку.","Commands sent. Check the lights.");
        }catch(Exception e){
            boardNote=T("Проверь USB и другие RGB-программы. ","Check USB and other RGB apps. ")+e.GetBaseException().Message;
        }finally{busy=false;win.IsEnabled=true;Draw();}
    }
    async void ChangeBoard(int mode){
        if(bench||busy||scanning||pendingDiscovery||core==null||!core.MsiRgb)return;
        if(!access.Connected){Notify(T("Включи «Доступ к железу»","Enable Hardware access"));return;}
        busy=true;win.IsEnabled=false;
        try{
            int rc=await Task.Run(()=>access.SetBoard(mode,boardA,boardB,boardRate));
            if(rc==0)boardNote=mode==MsiBoard.Probe?"Nuvoton NCT6795D · OK":
                mode==MsiBoard.Restore?T("Исходные значения восстановлены","Original settings restored"):
                T("Запись проверена. Проверь цвет на плате.","Registers verified. Check the physical color.");
            else if(rc==41)boardNote=T("Шина занята или запущена другая программа RGB.","Bus busy or another RGB controller is running.");
            else if(rc==44)boardNote=T("Нет сохранённого состояния.","No snapshot available.");
            else if(rc==45)boardNote=T("Ошибка записи. Изменения отменены.","Write failed. Changes reverted.");
            else if(rc==46)boardNote=T("Не удалось подтвердить откат. Проверь плату.","Rollback unconfirmed. Check the board.");
            else boardNote=T("Проверь модель платы, чип и PawnIO. Код ","Check board, chip and PawnIO. Code ")+rc;
        }catch(Exception e){boardNote=e.Message;}
        finally{busy=false;win.IsEnabled=true;Draw();}
    }
}
