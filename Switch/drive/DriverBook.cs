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
    [DllImport(Native)] static extern void drive_offer(int model,int price,int copies);
    [DllImport(Native)] static extern void drive_pick(int model,int serial,int paint,int freeSlots);
    const int Magic=0x584e4753,Version=2,Header=12,Capacity=128,Words=768;
    const int Serial=11,Stock=Header+Capacity*2,Extras=Stock+128,MaxExtra=Words-Extras-1;
    readonly Pilot pilot=new Pilot();
    const int Generation=2,Car=3,Low=4,High=5,Starts=6,Wins=7,Laps=8,Clean=9,Count=10;
    readonly int[] data=new int[Words];
    int current=-1,lastCompleted;
    bool started,scored,dirty,readOnly,recovered,failed;
    internal int Selected=>data[Car];
    internal long Balance {
        get=>((long)data[High]<<32)|(uint)data[Low];
        private set {data[Low]=(int)value;data[High]=(int)(value>>32);}
    }
    internal int Vin=>pilot.vin;
    internal int Paint=>data[PaintSlot]&3;
    int PaintSlot=>Vin>0?Extras+Vin:Stock+Selected;
    internal void PaintCar(int hue) {
        if((uint)hue>3||Paint==hue)return;
        data[PaintSlot]=(data[PaintSlot]&~3)|hue;
        dirty=true;
    }
    internal int Copies(int model)=>pilot.Copies(model);
    internal static bool Probe(int initial){
        var book=new DriverBook(initial);
        if(book.State!=0||book.Copies(initial)!=1||book.Copies(1)!=0)return false;
        if(book.Buy(3)||book.Balance!=175000)return false;
        if(!book.Buy(1)||book.Vin!=0)return false;
        book.PaintCar(2);
        if(!book.Buy(1)||book.Vin!=1)return false;
        book.PaintCar(3);book.Checkpoint();
        var reloaded=new DriverBook(initial);
        if(reloaded.State!=0||reloaded.Selected!=1||reloaded.Vin!=1||reloaded.Paint!=3||
           reloaded.Copies(1)!=2||reloaded.Balance!=175000-2*ShowroomStock.Price(1))return false;
        reloaded.Next(1);
        return reloaded.Vin==0&&reloaded.Paint==2;
    }
    internal void Register(){
        for(int i=0;i<Model.All.Length;i++)
            drive_offer(i,ShowroomStock.Price(i),Copies(i));
        Pick();Show();
    }
    void Pick()=>drive_pick(Selected,Vin,Paint,MaxExtra-data[Extras]);
    void Restore(){
        int[] extra=new int[data[Extras]];
        var owned=new bool[Model.All.Length];
        for(int i=0;i<owned.Length;i++)owned[i]=(data[Stock+i]&4)!=0;
        for(int i=0;i<extra.Length;i++)extra[i]=data[Extras+1+i]>>2;
        pilot.wins=Victories;
        pilot.RestoreNx(Selected,data[Serial],owned,extra);
        pilot.credits=Balance;
    }
    internal bool Buy(int model){
        if(readOnly||(uint)model>=Model.All.Length||data[Extras]>=MaxExtra||
           Balance<ShowroomStock.Price(model))return false;
        Checkpoint();
        if(failed||readOnly)return false;
        var before=(int[])data.Clone();
        pilot.credits=Balance;
        if(!pilot.Order(Setup.Factory(model)))return false;
        Balance=pilot.credits;
        data[Car]=model;data[Serial]=pilot.vin;
        if(pilot.vin==0)data[Stock+model]|=4;
        else {
            data[Extras]=pilot.deliveries.Length;
            data[Extras+pilot.vin]=model<<2;
        }
        dirty=true;
        Checkpoint();
        if(failed||readOnly){
            Array.Copy(before,data,Words);dirty=false;
            Restore();Register();return false;
        }
        drive_offer(model,ShowroomStock.Price(model),Copies(model));
        Pick();return true;
    }
    internal void Next(int model){
        if((uint)model>=Model.All.Length)return;
        int serial=0;
        if(model==Selected){
            for(int i=Vin;i<pilot.deliveries.Length;i++)
                if(pilot.deliveries[i]==model){serial=i+1;break;}
        }
        if(Selected!=model||serial!=Vin){
            pilot.Select(model,serial);
            data[Car]=model;data[Serial]=serial;
            dirty=true;
        }
        Pick();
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
        if((uint)d[Extras]>MaxExtra||(uint)d[Serial]>d[Extras]||Model.All.Length>128)return false;
        for(int i=0;i<Model.All.Length;i++)if((uint)d[Stock+i]>7)return false;
        for(int i=1;i<=d[Extras];i++){
            int model=d[Extras+i]>>2;
            if((uint)model>=Model.All.Length||(d[Stock+model]&4)==0)return false;
            if(i==d[Serial]&&model!=d[Car])return false;
        }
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
        data[Stock+car]=4;
        int[] candidate=new int[Words];
        for(int slot=0;slot<2;slot++){
            int result;
            fixed(int* p=candidate) result=drive_load(slot,p,Words*4);
            if(result==-2){
                // v1 (0.4.0) ended at the last lap record, before inventory.
                Array.Clear(candidate);
                fixed(int* p=candidate) result=drive_load(slot,p,Stock*4);
                if(result==1 && candidate[1]==1){
                    candidate[1]=Version;candidate[Stock+car]=4;
                } else result=-2;
            }
            if(result==0)continue;
            if(result==-1){recovered=true;continue;}
            if(result!=1||!Valid(candidate)){readOnly=true;continue;}
            if(candidate[Generation]>data[Generation]){
                Array.Copy(candidate,data,Words);current=slot;
            }
        }
        if(current<0 && recovered)readOnly=true;
        Restore();
    }
    internal void Begin(int car) {
        lastCompleted=Award=0;started=scored=false;
        if(data[Car]!=car){pilot.Select(car);data[Car]=car;data[Serial]=0;dirty=true;}
        Pick();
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
