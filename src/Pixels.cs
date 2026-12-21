using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

partial class Nzxt {
    internal static int Count(byte id){
        switch(id){case 4:return 10;case 5:return 8;case 6:return 6;case 12:return 8;default:return 0;}
    }
    internal static string Layout(byte[] ids){
        if(ids==null||ids.Length==0||ids.Any(id=>Count(id)==0)||ids.Sum(id=>Count(id))>40)return "";
        return BitConverter.ToString(ids);
    }
    static void Pixel(byte[] target,int at,int rgb,int level,bool grb){
        int r=(rgb>>16),g=(rgb>>8)&255,b=rgb&255;
        target[at]=(byte)(((grb?g:r)*level+50)/100);
        target[at+1]=(byte)(((grb?r:g)*level+50)/100);
        target[at+2]=(byte)((b*level+50)/100);
    }
    internal static byte[][] PixelFrames(int channel,Light a){
        a.Validate();
        if(channel<1||channel>2||a.Pixels==null||!a.Mapped)throw new InvalidDataException("LED");
        var frames=new[]{new byte[64],new byte[64],new byte[64]};
        for(int i=0;i<3;i++){frames[i][0]=34;frames[i][1]=(byte)(i==2?160:16+i);frames[i][2]=(byte)channel;}
        for(int i=0;i<a.Pixels.Length;i++)Pixel(frames[i/20],4+3*(i%20),a.Pixels[i],a.Level,true);
        frames[2][4]=(byte)(a.Mode==2?3:1);frames[2][5]=(byte)(a.Mode==2?25:0);
        frames[2][10]=100;frames[2][12]=50;frames[2][15]=1;
        return frames;
    }
    internal static void VerifyPixels(int zone,Light a,byte[][] ports){
        if(!a.Mapped)return;
        if(zone==1&&a.Layout=="ring"&&a.Pixels.Length==8)return;
        if(zone>=2&&ports!=null&&ports[zone-2]!=null&&Layout(ports[zone-2])!=""&&
            Layout(ports[zone-2])==a.Layout&&a.Pixels.Length==ports[zone-2].Sum(id=>Count(id)))return;
        throw new InvalidDataException("LED · изменилась схема подключения");
    }
}
