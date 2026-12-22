using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Collections.Generic;

partial class App {
    int pixelZone=-1,anchor=-1;
    HashSet<int> dots=new HashSet<int>();
    void Zone(int selection){nzSelection=selection;pixelZone=-1;dots.Clear();anchor=-1;Draw();}
    void ColorEdit(int rgb,bool repaint=true){
        if(pixelZone>0&&nzSelection==(1<<pixelZone)&&dots.Count>0){
            var v=nzDraft.Zones[pixelZone];
            if(v.Pixels!=null)foreach(int i in dots)if(i<v.Pixels.Length)v.Pixels[i]=rgb;
        }else Alter(v=>{v.Color=rgb;v.Pixels=null;v.Layout=null;},false);
        if(repaint)Draw();
    }
    void Map(StackPanel left,int zone){
        var v=nzDraft.Zones[zone];
        var ids=zone==1?new byte[]{12}:ports[zone-2];
        string layout=zone==1?"ring":Nzxt.Layout(ids);
        if(layout=="")return;
        int n=ids.Sum(id=>Nzxt.Count(id));
        if(v.Mode!=1&&v.Mode!=2){
            left.Children.Add(Btn(T("Диоды · постоянный","LEDs · static"),()=>{v.Mode=1;Zone(1<<zone);}));
            return;
        }
        bool mapped=v.Pixels!=null&&v.Layout==layout&&v.Pixels.Length==n;
        if(!mapped&&v.Pixels!=null){
            left.Children.Add(Btn(T("Сбросить старую раскладку","Reset old layout"),()=>{v.Pixels=null;Zone(1<<zone);}));return;
        }
        Action ensure=()=>{if(v.Pixels==null){v.Pixels=Enumerable.Repeat(v.Color,n).ToArray();v.Layout=layout;}pixelZone=zone;};
        left.Children.Add(Line());
        left.Children.Add(Pair(Text(T("Диоды","LEDs")+" · "+(dots.Count==0?n:dots.Count)+" / "+n,15),
            Btn(T("Вся зона","Whole zone"),()=>Zone(1<<zone))));
        left.Children.Add(Text(T("Клик · один    Ctrl · несколько    Shift · ряд","Click · one    Ctrl · multiple    Shift · range"),12,M));
        var wrap=new WrapPanel();
        int offset=0;
        for(int j=0;j<ids.Length;j++){
            int length=Nzxt.Count(ids[j]),start=offset;
            bool circle=ids[j]==12;
            var panel=new Canvas{Width=circle?113:length*26,Height=circle?114:29};
            var label=Btn((zone==1?T("Кольцо","Ring"):(circle?"Fan ":"Strip ")+(j+1)),()=>{
                ensure();dots.Clear();for(int k=start;k<start+length;k++)dots.Add(k);anchor=start;Draw();
            });
            label.Padding=new Thickness(5,2,5,2);
            for(int k=0;k<length;k++){
                int index=offset+k;
                bool chosen=dots.Contains(index);
                var b=Btn("",()=>{
                    ensure();var mods=Keyboard.Modifiers;
                    if((mods&ModifierKeys.Control)==0)dots.Clear();
                    if((mods&ModifierKeys.Shift)!=0&&anchor>=0){
                        for(int x=Math.Min(index,anchor);x<=Math.Max(index,anchor);x++)dots.Add(x);
                    }else{if(!dots.Add(index))dots.Remove(index);anchor=index;}
                    Draw();
                });
                int rgb=mapped?v.Pixels[index]:v.Color;
                b.ToolTip="LED "+(index+1)+" · "+Hex(rgb);b.Padding=new Thickness(0);
                b.Width=21;b.Height=21;b.Background=B(Hex(rgb));
                var frame=new Border{Child=b,BorderThickness=new Thickness(2),BorderBrush=B(chosen?W:P),CornerRadius=new CornerRadius(5)};
                double angle=k*Math.PI/4;
                Canvas.SetLeft(frame,circle?44+42*Math.Sin(angle):k*26);Canvas.SetTop(frame,circle?44-42*Math.Cos(angle):2);
                panel.Children.Add(frame);
            }
            if(circle){Canvas.SetLeft(label,31);Canvas.SetTop(label,44);panel.Children.Add(label);wrap.Children.Add(panel);}
            else{var line=Row(label,Gap(4),panel);line.Margin=new Thickness(0,4,0,0);wrap.Children.Add(line);}
            offset+=length;
        }
        left.Children.Add(wrap);
    }
    void RgbSliders(StackPanel editor,int rgb,TextBox input,Action<int> change=null){
        if(change==null)change=c=>ColorEdit(c,false);
        var swatch=Box(null,Hex(rgb),0);swatch.Height=18;
        var controls=Stack();controls.VerticalAlignment=VerticalAlignment.Center;
        var labs=new TextBlock[3];var bars=new Slider[3];
        for(int j=0;j<3;j++){
            int i=j;int val=(rgb>>(16-8*i))&255;
            labs[i]=Text(val.ToString(),13,W,true);labs[i].Width=32;
            bars[i]=new Slider{Minimum=0,Maximum=255,Value=val,IsMoveToPointEnabled=true,IsSnapToTickEnabled=true,TickFrequency=1};
            bars[i].ValueChanged+=delegate{
                labs[i].Text=bars[i].Value.ToString("0");
                int c=((int)bars[0].Value<<16)|((int)bars[1].Value<<8)|(int)bars[2].Value;
                change(c);input.Text=Hex(c);swatch.Background=B(Hex(c));
            };
            bars[i].PreviewMouseLeftButtonUp+=delegate{DispatcherRefresh();};
            
            var tag=Text("RGB"[i].ToString(),14,(cfg.LightTheme?new[]{"#B42640","#167040","#225EB3"}:new[]{"#FF7088","#63DA99","#6FAAFF"})[i],true);tag.Width=22;
            controls.Children.Add(Track(tag,bars[i],labs[i]));
        }
        controls.Children.Add(Gap(6));controls.Children.Add(swatch);
        var wheel=Wheel(c=>{for(int j=0;j<3;j++)bars[j].Value=(c>>(16-8*j))&255;change(c);input.Text=Hex(c);});
        var row=new DockPanel();row.Children.Add(wheel);row.Children.Add(controls);editor.Children.Add(row);
        row.SizeChanged+=delegate{double size=row.ActualWidth<295?84:132;wheel.Width=wheel.Height=size;};
    }
    void DispatcherRefresh(){win.Dispatcher.BeginInvoke(new Action(()=>{if(!closed&&page==1)Draw();}));}
}
