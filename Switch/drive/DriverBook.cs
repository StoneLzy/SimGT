using System;
using System.Runtime.InteropServices;
using SimGT;

// Both targets use little-endian 32-bit words. A format/version mismatch
// prevents writes. Keys follow the desktop's stable car/track/weather IDs.
internal sealed unsafe class DriverBook
{
#if SWITCH_NX
    const string Native="__Internal";
#else
    const string Native="simdrive";
#endif
    [DllImport(Native)] static extern int drive_load(int slot,int* dst,int bytes);
    [DllImport(Native)] static extern int drive_store(int slot,int* src,int bytes);
    [DllImport(Native)] static extern void drive_balance(long balance,int wins,int starts,float best,int prize,int status);
    const int Magic=0x584e4753,Version=1,Header=12,Capacity=128,Words=Header+Capacity*2;
    const int Generation=2,Car=3,Low=4,High=5,Starts=6,Wins=7,Laps=8,Clean=9,Count=10;
    readonly int[] data=new int[Words];
    int current=-1,lastCompleted;
    bool started,scored,dirty,readOnly,recovered,failed;
    internal int Selected=>data[Car];
    internal long Balance {
        get=>((long)data[High]<<32)|(uint)data[Low];
        private set {data[Low]=(int)value;data[High]=(int)(value>>32);}
    }
    internal int Award{get;private set;}
    internal int Races=>data[Starts];
    internal int Victories=>data[Wins];
    internal int CleanLaps=>data[Clean];
    internal int State=>readOnly?2:failed?3:recovered?1:0;

    static int Key(int id)=>Tracks.RecordIndex(id,0,Sky.Day,DayPart.Noon);
    int Find(int model) {
        int key=Key(model);
        for(int i=0;i<data[Count];i++) if(data[Header+i*2]==key)return Header+i*2;
        return -1;
    }
    internal float Best(int id) {
        int p=Find(id);
        return p<0?0:BitConverter.Int32BitsToSingle(data[p+1]);
    }
    static bool Valid(int[] d) {
        if(d[0]!=Magic||d[1]!=Version||d[Generation]<=0||(uint)d[Car]>=Model.All.Length||
           d[High]<0||d[Wins]<0||d[Starts]<d[Wins]||d[Clean]<0||d[Laps]<d[Clean]||
           (uint)d[Count]>Capacity)return false;
        for(int i=0;i<d[Count];i++){
            int p=Header+2*i;
            float t=BitConverter.Int32BitsToSingle(d[p+1]);
            if(d[p]<0||t<=0||!float.IsFinite(t))return false;
            for(int j=0;j<i;j++)if(d[Header+2*j]==d[p])return false;
        }
        return true;
    }
    internal DriverBook(int car) {
        data[0]=Magic;data[1]=Version;data[Car]=car;Balance=175000;
        int[] candidate=new int[Words];
        for(int slot=0;slot<2;slot++){
            int result;
            fixed(int* p=candidate) result=drive_load(slot,p,Words*4);
            if(result==0)continue;
            if(result==-1){recovered=true;continue;}
            if(result!=1||!Valid(candidate)){readOnly=true;continue;}
            if(candidate[Generation]>data[Generation]){
                Array.Copy(candidate,data,Words);current=slot;
            }
        }
        if(current<0 && recovered)readOnly=true;
    }
    internal void Begin(int car) {
        lastCompleted=Award=0;started=scored=false;
        if(data[Car]!=car){data[Car]=car;dirty=true;}
        Show();
    }
    internal void Show()=>drive_balance(Balance,Victories,Races,Best(Selected),Award,State);
    internal void Checkpoint() {
        if(!dirty||readOnly)return;
        if(data[Generation]==int.MaxValue){readOnly=true;Show();return;}
        int next=current==0?1:0;
        data[Generation]++;
        fixed(int* p=data)failed=drive_store(next,p,Words*4)!=1;
        if(failed)data[Generation]--;
        else {current=next;dirty=recovered=false;}
        Show();
    }
    internal void Observe(Session race) {
        if(race.ComputerDriver)return;
        var e=race.player;
        if(!race.OpenLaps&&!started&&race.ticks>0){
            data[Starts]++;started=dirty=true;
        }
        if(e.completed>lastCompleted){
            lastCompleted=e.completed;
            data[Laps]++;dirty=true;
            if(e.lastEligible&&e.previous==Invalid.None&&e.last>0&&float.IsFinite(e.last)){
                data[Clean]++;
                int pos=Find(Selected);
                if(pos<0&&data[Count]<Capacity){
                    pos=Header+2*data[Count]++;
                    data[pos]=Key(Selected);
                }
                if(pos>=0 && (data[pos+1]==0||Best(Selected)>e.last))
                    data[pos+1]=BitConverter.SingleToInt32Bits(e.last);
            }
        }
        if(race.OpenLaps||!started||!race.Classified||scored)return;
        scored=dirty=true;
        var plan=new WeekendPlan{course=0,mode=race.mode,level=race.difficulty,
                                 laps=race.laps,grid=race.field.Length};
        Award=ShowroomStock.Prize(plan,e.rank,e.contacts==0&&e.resets==0);
        Balance=checked(Balance+Award);
        if(e.rank==1)data[Wins]++;
        Checkpoint();
    }
}
