using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Input;
partial class App {
    bool DdrTest{get{return bench&&Environment.GetEnvironmentVariable("SYNORA_CHECK07")=="1";}}
    async Task Test07(){
        Assert06(core.Kit,"DDR hardware not matched");
        nzPage=false;Navigate(1);
        var original=(int[])draft.Clone();
        DdrClick(2,ModifierKeys.None);DdrClick(19,ModifierKeys.Control);
        Edit(0x123456,null);
        Assert06(ChangedMask()==9&&draft[2]==0x01123456&&draft[19]==0x01123456,"Ctrl");
        DdrClick(5,ModifierKeys.None);DdrClick(12,ModifierKeys.Shift);
        Assert06(DdrMask()==6&&ddrBits==((7<<5)|(7<<10)),"rectangle");
        Edit(null,2);Rgb.Check(draft);
        Assert06((draft[9]>>24)==2&&(draft[14]>>24)==2&&(draft[15]>>24)==1,"mode");
        for(int i=0;i<20;i++)draft[i]=0x01000000|((i+1)*0x080604);
        for(int j=0;j<4;j++){
            var writes=new Dictionary<int,int>();Ene.ProgramZones(draft,j,(r,v)=>writes.Add(r,v));
            for(int i=0;i<5;i++){
                int r=0x8160+3*i;
                Assert06((writes[r]*65536+writes[r+1]+writes[r+2]*256)==(draft[5*j+i]&0xffffff),"RBG");
            }
        }
        cfg.Profiles["Demo"]=(int[])draft.Clone();cfg.Save("test07.json");
        Assert06(Settings.Load("test07.json").Profiles["Demo"].SequenceEqual(draft),"round trip");
        Settings.First().Validate();
        draft=original;SelectDdr(AllDdr);Gradient(0xff002d,0x00e9ff);
        Assert06(draft[0]==0x01ff002d&&draft[19]==0x0100e9ff&&draft[1]==draft[6],"gradient");
        SelectDdr(RowBits(2));Edit(0x8233ff,null);
        Assert06(draft[2]==draft[17]&&draft[17]==0x018233ff&&draft[1]!=draft[2],"row");
        await Task.Delay(250);Shot("DDR07");
        win.Width=800;win.Height=600;await Task.Delay(250);Shot("DDRsmall");
        win.Width=1180;win.Height=810;
        if(Environment.GetEnvironmentVariable("SYNORA_MEMORY")=="1")await SampleFor("DDR");
        Log("OK");
    }
}
