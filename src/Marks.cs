using System;
using System.IO;
using System.Threading.Tasks;
partial class App {
    int knownColors;
    async void MarkPixels(){
        int m=nzSelection&PortMask()&(Catalog.X3(core.Cooler)?12:14);
        if(bench||busy||looking||scanning||m==0)return;
        if((m&knownColors)!=m){Notify(T("Сначала примени нужный цвет для возврата","Apply the desired return color first"));return;}
        var back=cfg.NzxtLast.Copy();back.Mask=m;
        var test=back.Copy();
        busy=true;win.IsEnabled=false;
        try{
            var actual=(m&12)!=0?await Task.Run(()=>InspectPorts()):ports;
            for(int i=1;i<4;i++)if((m&(1<<i))!=0){
                Nzxt.VerifyPixels(i,back.Zones[i],actual);
                byte[] ids=i==1?new byte[]{12}:actual[i-2];
                if(Nzxt.Layout(ids)==""||(i>=2&&Nzxt.Layout(ids)!=Nzxt.Layout(ports[i-2])))throw new IOException("LED · USB");
                var v=test.Zones[i]=new Light{Layout=i==1?"ring":Nzxt.Layout(ids),Pixels=new int[System.Linq.Enumerable.Sum(ids,id=>Nzxt.Count(id))]};
                int start=0;
                foreach(byte id in ids){v.Pixels[start]=0x00ffbb;start+=Nzxt.Count(id);v.Pixels[start-1]=0xff6600;}
            }
            await Task.Run(async delegate{
                try{test.Send(actual,core);await Task.Delay(4000);}
                finally{back.Send(actual,core);}
            });
            Notify(T("Отправлен последний применённый цвет","Last applied colors sent"));
        }catch(Exception e){knownColors&=~m;Notify(e.Message);}
        finally{busy=false;win.IsEnabled=true;Draw();}
    }
}
