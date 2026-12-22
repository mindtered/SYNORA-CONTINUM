using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

partial class App {
    string paletteKey,accentInk,onAccent,selectedPanel;
    static readonly string[] PresetColors={"#65DDEB","#FF006A","#9667FF","#4285FF","#18BF86","#FF923D"};
    static double Linear(double channel){
        double v=channel/255;
        return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);
    }
    static double Lum(int rgb){
        return .2126*Linear((rgb>>16)&255)+.7152*Linear((rgb>>8)&255)+.0722*Linear(rgb&255);
    }
    static double Ratio(int a,int b){
        double x=Lum(a),y=Lum(b);
        return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);
    }
    // Preserve the saved hue. Adjust only interface colors, never the RGB editor values.
    static int Readable(int rgb,bool light){
        int backdrop=light?0xdfe7ef:0x242e38;
        for(int i=0;i<64;i++){
            int candidate=Blend(rgb,light?0:0xffffff,i,64);
            if(Ratio(candidate,backdrop)>=4.5)return candidate;
        }
        return light?0:0xffffff;
    }
    TextBlock HeaderText(string name,int size,bool muted){
        var label=Text(name,size,W,muted);
        label.SetResourceReference(TextBlock.ForegroundProperty,muted?"Muted":"Ink");
        return label;
    }
    void ApplyAppearance(){
        string key=(cfg.LightTheme?"L":"D")+cfg.Accent;
        if(paletteKey==key)return;
        bool light=cfg.LightTheme;
        int original=Convert.ToInt32(cfg.Accent.Substring(1),16);
        int ink=Readable(original,light);
        accentInk=Hex(ink);
        onAccent=light?"#FFFFFF":"#090B0E";
        selectedPanel=Hex(Blend(light?0xeff3f7:0x181e26,ink,1,16));
        accent=B(accentInk);
        win.Resources["Accent"]=accent;
        win.Resources["OnAccent"]=B(onAccent);
        win.Resources["Ink"]=B(W);
        win.Resources["Muted"]=B(M);
        win.Resources["Panel"]=B(P);
        win.Resources["ControlFill"]=B(light?"#E2E8F0":"#1B222B");
        win.Resources["InputFill"]=B(light?"#FFFFFF":"#191F27");
        win.Resources["Stroke"]=B(light?"#C2CDD9":"#343D4B");
        win.Resources["TrackFill"]=B(light?"#8794A5":"#465363");
        win.Resources["Highlight"]=B(selectedPanel);
        win.Resources["ScrollInk"]=B(light?"#697787":"#9EAABC");
        win.Background=B(Bg);win.Foreground=B(W);
        ((DockPanel)win.Content).Background=win.Background;
        menu.Background=B(P);status.Foreground=B(M);
        paletteKey=key;
    }
    void SetAccent(string color){
        cfg.Accent=color.ToUpperInvariant();Save();Draw();
    }
    void AppearanceSettings(){
        var dark=Btn(T("Тёмная","Dark"),()=>{cfg.LightTheme=false;Save();Draw();},!cfg.LightTheme);
        var light=Btn(T("Светлая","Light"),()=>{cfg.LightTheme=true;Save();Draw();},cfg.LightTheme);
        Setting(T("Тема","Theme"),Columns(dark,light));
        var swatches=Row();
        foreach(string value in PresetColors){
            var circle=new Ellipse{Width=21,Height=21,Fill=B(value)};
            var ring=new Border{Child=circle,CornerRadius=new CornerRadius(15),BorderThickness=new Thickness(2),
                BorderBrush=string.Equals(value,cfg.Accent,StringComparison.OrdinalIgnoreCase)?B(W):Brushes.Transparent,
                Width=29,Height=29};
            var button=Btn("",()=>SetAccent(value));
            button.Background=Brushes.Transparent;button.Padding=new Thickness(0);
            button.Content=ring;button.ToolTip=value;button.Margin=new Thickness(0,0,3,0);
            System.Windows.Automation.AutomationProperties.SetName(button,value);
            swatches.Children.Add(button);
        }
        var custom=Btn("",()=>Pick(cfg.Accent,SetAccent));
        custom.Content=Text("＋",17,onAccent);
        custom.Width=38;custom.Height=31;custom.Padding=new Thickness(0);
        custom.Background=accent;
        custom.ToolTip=T("Свой цвет","Custom color")+" · "+cfg.Accent;
        System.Windows.Automation.AutomationProperties.SetName(custom,custom.ToolTip.ToString());
        swatches.Children.Add(custom);
        Setting(T("Акцент интерфейса","Interface accent"),swatches);
    }
}
