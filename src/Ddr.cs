using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

partial class App {
    const int AllDdr=(1<<20)-1;
    int ddrBits=AllDdr,ddrAnchor=-1,gradientEnd=0x44e5ff;
    static int StickBits(int stick){return 31<<(5*stick);}
    static int RowBits(int row){return 0x8421<<row;}
    bool Chosen(int i){return (ddrBits&(1<<i))!=0;}
    int DdrMask(){
        int m=0;
        for(int i=0;i<4;i++)if((StickBits(i)&ddrBits)!=0)m|=1<<i;
        return m;
    }
    int ChangedMask(){
        int m=0;
        for(int i=0;i<20;i++)if(draft[i]!=cfg.Last[i])m|=1<<(i/5);
        return m;
    }
    void SelectDdr(int bits){
        ddrBits=bits&AllDdr;ddrAnchor=-1;Draw();
    }
    void DdrClick(int i,ModifierKeys mods){
        bool toggle=(mods&ModifierKeys.Control)!=0;
        if((mods&ModifierKeys.Shift)!=0&&ddrAnchor>=0){
            int a=ddrAnchor;ddrBits=toggle?ddrBits:0;
            for(int col=Math.Min(i/5,a/5);col<=Math.Max(i/5,a/5);col++)
                for(int row=Math.Min(i%5,a%5);row<=Math.Max(i%5,a%5);row++)ddrBits|=1<<(col*5+row);
        }else{ddrBits=toggle?ddrBits^(1<<i):1<<i;ddrAnchor=i;}
        Draw();
    }
    void Edit(int? rgb,int? mode,bool redraw=true){
        int m=DdrMask();
        for(int i=0;i<20;i++){
            if(mode.HasValue&&(m&(1<<(i/5)))!=0)draft[i]=(mode.Value<<24)|(draft[i]&0xffffff);
            if(rgb.HasValue&&Chosen(i)&&Ene.Colored(draft[i]>>24))draft[i]=(draft[i]&unchecked((int)0xff000000))|(rgb.Value&0xffffff);
        }
        if(redraw)Draw();
    }
    internal static int Blend(int a,int b,int step,int length){
        int c=0;
        for(int k=0;k<24;k+=8)c|=((((a>>k)&255)*(length-step)+((b>>k)&255)*step+length/2)/length)<<k;
        return c;
    }
    void Gradient(int start,int end){
        var indices=Enumerable.Range(0,20).Where(Chosen).ToArray();
        if(indices.Length<2)return;
        bool horizontal=indices.All(i=>i%5==indices[0]%5);
        int[] pos=indices.Select(i=>horizontal?i/5:i%5).ToArray();
        int low=pos.Min(),length=pos.Max()-low;
        for(int k=0;k<indices.Length;k++){
            int i=indices[k];
            if(Ene.Colored(draft[i]>>24))draft[i]=(draft[i]&0x0f000000)|Blend(start,end,pos[k]-low,length);
        }
        Draw();
    }
    Button DdrKey(string caption,Action action,bool selected){
        var b=Btn(caption,action,selected);b.Padding=new Thickness(4,5,4,5);b.Margin=new Thickness(2);return b;
    }
    void DdrPanel(string[] modes){
        int mask=DdrMask();
        var cells=Enumerable.Range(0,20).Where(Chosen).ToArray();
        var active=cells.Select(i=>draft[i]>>24).Distinct().ToArray();
        var board=new System.Windows.Controls.Primitives.UniformGrid{Columns=5};
        var leds=new Button[20];
        board.Children.Add(DdrKey(T("Все","All"),()=>SelectDdr(AllDdr),ddrBits==AllDdr));
        for(int j=0;j<4;j++){
            int bits=StickBits(j);
            var check=Switch("",(ddrBits&bits)==bits,v=>SelectDdr(v?ddrBits|bits:ddrBits&~bits));
            check.HorizontalAlignment=HorizontalAlignment.Center;check.ToolTip=T("Добавить или убрать планку","Toggle entire module");
            var name=DdrKey("DIMM "+(j+1),()=>SelectDdr(bits),(ddrBits&bits)!=0);name.FontSize=12;
            string number=(j+1).ToString();name.ToolTip="DIMM "+number;
            name.SizeChanged+=delegate{name.Content=name.ActualWidth<62?number:"DIMM "+number;};
            board.Children.Add(Stack(check,Gap(4),name));
        }
        for(int r=0;r<5;r++){
            int row=RowBits(r);
            var rowButton=DdrKey("LED "+(r+1),()=>SelectDdr(row),(ddrBits&row)==row);
            rowButton.FontSize=12;rowButton.Padding=new Thickness(0);board.Children.Add(rowButton);
            for(int j=0;j<4;j++){
                int ix=j*5+r,mode=draft[ix]>>24;
                var b=Btn("",()=>DdrClick(ix,Keyboard.Modifiers));leds[ix]=b;
                b.Padding=new Thickness(0);b.Height=39;
                b.Background=B(mode==0?D:Ene.Colored(mode)?Hex(draft[ix]):new[]{"#ED5267","#F5A363","#65DDEB","#67AEFF","#A48AFF"}[r]);
                b.ToolTip="DIMM "+(j+1)+" · LED "+(r+1)+" · "+(Ene.Colored(mode)?Hex(draft[ix]):modes[Array.IndexOf(Ene.Modes,mode)]);
                board.Children.Add(new Border{Child=b,BorderThickness=new Thickness(2),CornerRadius=new CornerRadius(6),Padding=new Thickness(2),Margin=new Thickness(2),BorderBrush=B(Chosen(ix)?W:D)});
            }
        }
        var left=Stack(Pair(Text(T("Зоны памяти","Memory zones"),17),Text(cells.Length+" / 20",14,accentInk,true)),Gap(8),board,Gap(10),
            Text(T("Клик · одна зона    Ctrl · несколько    Shift · прямоугольник","Click · one zone    Ctrl · multiple    Shift · rectangle"),13,M),Gap(5),
            Text(T("DIMM выбирает планку. LED выбирает ряд на всех планках.","DIMM selects a module. LED selects a row across all modules."),13,M));
        var edit=Stack(Text(T("Эффект планки","Module effect"),15,M),Gap(7));
        if(mask==0)edit.Children.Add(Text(T("Выбери зоны слева","Select zones on the left")));
        else{
            edit.Children.Add(Select(modes,active.Length==1?Array.IndexOf(Ene.Modes,active[0]):-1,i=>Edit(null,Ene.Modes[i])));
            edit.Children.Add(Gap(6));
            edit.Children.Add(Text(T("Цвет меняется по зонам. Эффект действует на всю выбранную планку.","Each zone has its own color. Effects apply to the entire selected module."),13,M));
            if(!active.All(Ene.Colored)){
                edit.Children.Add(Gap(12));
                edit.Children.Add(Btn(T("Включить постоянный цвет","Use static colors"),()=>Edit(null,1)));
            }else{
                var swatches=new WrapPanel();
                foreach(string hex in new[]{"#FF002D","#FF006A","#FF7733","#FFDE54","#61ED98","#00E9FF","#586AFF","#B05BFF","#FFFFFF","#000000"}){
                    var b=Btn("",()=>Edit(Convert.ToInt32(hex.Substring(1),16),null));b.Background=B(hex);b.Padding=new Thickness(0);
                    b.Width=24;b.Height=24;b.Margin=new Thickness(0,10,6,10);b.ToolTip=hex;swatches.Children.Add(b);
                }
                edit.Children.Add(swatches);
                int color=draft[cells[0]]&0xffffff;
                var input=new TextBox{Text=cells.All(i=>(draft[i]&0xffffff)==color)?Hex(color):"",Width=96,MaxLength=7,ToolTip="#RRGGBB"};
                Action commit=()=>{
                    string h=input.Text.TrimStart('#');
                    if(!System.Text.RegularExpressions.Regex.IsMatch(h,"^[0-9a-fA-F]{6}$")){Notify("#RRGGBB");return;}
                    Edit(Convert.ToInt32(h,16),null);
                };
                input.KeyDown+=(o,e)=>{if(e.Key==Key.Enter)commit();};
                edit.Children.Add(Row(input,Gap(5),Btn("HEX ↵",commit),Gap(5),Btn("RGB…",()=>Pick(Hex(color),v=>Edit(Convert.ToInt32(v.Substring(1),16),null)))));
                RgbSliders(edit,color,input,c=>{
                    Edit(c,null,false);var brush=B(Hex(c));foreach(int i in cells)leds[i].Background=brush;
                });
                if(cells.Length>1){
                    var stop=Btn("",()=>Pick(Hex(gradientEnd),v=>{gradientEnd=Convert.ToInt32(v.Substring(1),16);Draw();}));
                    stop.Background=B(Hex(gradientEnd));stop.Width=36;stop.ToolTip=T("Конечный цвет","End color");
                    var ramp=new WrapPanel();
                    ramp.Children.Add(Text(T("Первая зона → ","First zone → "),13,M));ramp.Children.Add(stop);ramp.Children.Add(Gap(6));
                    ramp.Children.Add(Btn(T("Градиент","Gradient"),()=>Gradient(draft[cells[0]],gradientEnd)));edit.Children.Add(ramp);
                }
            }
        }
        Add(Columns(Box(left),Box(edit)),Gap(10));
        var apply=Btn(T("Применить","Apply"),()=>Send(false,ChangedMask()|DdrMask()),true);
        apply.IsEnabled=!bench&&(mask|ChangedMask())!=0;
        var actions=new WrapPanel();
        foreach(var b in new[]{apply,Btn(T("Отменить","Undo"),()=>{draft=(int[])cfg.Last.Clone();profile=cfg.Profiles.Where(p=>p.Value.SequenceEqual(draft)).Select(p=>p.Key).FirstOrDefault()??"";SelectDdr(AllDdr);}),
            Btn(T("Выключить всё","All off"),()=>{ddrBits=AllDdr;ddrAnchor=-1;Edit(null,0);})}){
            b.Margin=new Thickness(0,0,8,4);actions.Children.Add(b);
        }
        Add(actions,Text(T("Запись выбранных и изменённых планок. Каждый профиль хранит все 20 зон.","Apply writes selected and edited modules. Profiles store all 20 zones."),13,M),Line());
    }
}
