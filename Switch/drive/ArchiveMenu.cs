using System;
using System.Runtime.InteropServices;
using SimGT;

// Read existing sparse best-lap table without mutating race, VIN or settings.
internal sealed unsafe partial class DriverBook {
    internal float ArchiveBest(int car,int course,Sky sky,DayPart period){
        int key=Tracks.RecordIndex(car,course,sky,period);
        for(int i=0;i<data[Count];i++)if(data[Header+i*2]==key)return BitConverter.Int32BitsToSingle(data[Header+i*2+1]);
        return 0;
    }
}
internal sealed unsafe class ArchiveMenu {
#if SWITCH_NX
    const string Native="__Internal";
#else
    const string Native="simdrive";
#endif
    [DllImport(Native)] static extern void drive_archive(int open,int row,byte* captions);
    readonly DriverBook book;int car,sky,period=(int)DayPart.Noon,row;
    internal ArchiveMenu(DriverBook b){book=b;car=b.Selected;}
    static int Cycle(int value,int delta,int length)=>(value+delta+length)%length;
    static string TimeText(float sec){if(!(sec>0))return "—";int ms=(int)MathF.Round(sec*1000);return $"{ms/60000}:{ms/1000%60:00}.{ms%1000:000}";}
    internal bool Input(int key){
        if(key==12){drive_archive(0,0,null);return false;}
        if(key==1||key==2)row=Cycle(row,key==1?-1:1,3);
        if(key==5||key==6){car=Cycle(car,key==5?-1:1,Model.All.Length);row=0;}
        if(key==3||key==4){int d=key==3?-1:1;if(row==0)car=Cycle(car,d,Model.All.Length);else if(row==1)sky=Cycle(sky,d,Weather.Options.Length);else period=Cycle(period,d,6);}
        if(key==9){car=book.Selected;sky=0;period=(int)DayPart.Noon;row=0;}
        var current=Model.All[car];byte* text=stackalloc byte[40*160];new Span<byte>(text,40*160).Clear();
        void Line(int n,string s)=>Drive.Caption(text+n*160,160,s);
        Line(0,current.make+"  "+current.name);Line(1,ClubGame.Skies[(int)Weather.Options[sky]]);Line(2,ClubGame.Hours[period]);
        int n=0;
        for(int i=0;i<Tracks.Code.Length;i++){
            float best=book.ArchiveBest(car,i,Weather.Options[sky],(DayPart)period);if(best>0)n++;
            Line(4+2*i,ClubGame.TrackNames[i]);Line(5+2*i,TimeText(best));
        }
        Line(3,$"{n} / {Tracks.Code.Length} 条有效最佳圈   ·   全部有效圈 {book.CleanLaps}");
        drive_archive(1,row,text);return true;
    }
}
