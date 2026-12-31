using System;
using System.Runtime.InteropServices;
using SimGT;

// Both targets use little-endian 32-bit words. A format/version mismatch
// prevents writes. Keys follow the desktop's stable car/track/weather IDs.
internal sealed unsafe partial class DriverBook
{
#if SWITCH_NX
    const string Native="__Internal";
#else
    const string Native="simdrive";
#endif
    [DllImport(Native)] static extern int drive_load(int slot,byte* dst,int bytes);
    [DllImport(Native)] static extern int drive_store(int slot,byte* src,int bytes);
    [DllImport(Native)] static extern void drive_balance(long balance,int wins,int starts,float best,int prize,int status);
    [DllImport(Native)] static extern void drive_offer(int model,int price,int copies);
    [DllImport(Native)] static extern void drive_rating(int model,int slot,int points,int redline,int mask,int compound,int capacity,int electric,byte* display);
    [DllImport(Native)] static extern void drive_forecast(int* tyres,int count);
    [DllImport(Native)] static extern void drive_pick(int model,int serial,int paint,int freeSlots);
    const int Magic=0x584e4753,Version=12,Header=12,Capacity=2048;
    const int LegacyStock=268,LegacyWords=768,Words=LegacyWords+(Capacity-128)*2;
    const int Serial=11,Stock=Header+Capacity*2,Extras=Stock+128,MaxExtra=Words-Extras-1;
    Pilot pilot;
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
    internal static bool Probe(int initial,Road road){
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
        if(reloaded.Vin!=0||reloaded.Paint!=2)return false;
        // A loan car can be set up before purchase. Copy B to C and undo.
        reloaded.Begin(0);
        var workshop=reloaded.OpenWorkshop();
        if(reloaded.Owned||workshop==null)return false;
        workshop.Switch(1);
        var edit=workshop.Edit.Copy();
        edit.Preset(1);edit.ecu=2;edit.tyre=(int)Tyre.Soft;
        workshop.Set(edit);
        workshop.Duplicate(2);
        int cost=Pilot.RubberPrice(edit.tyre);
        if(workshop.Price!=cost||workshop.active!=2)return false;
        workshop.Undo();
        if(workshop.active!=1||!WorkshopSession.Same(edit,workshop.Edit))return false;
        long due=reloaded.Balance-cost;
        if(!workshop.Store())return false;
        var saved=new DriverBook(initial);
        if(saved.State!=0||saved.Owned||saved.Slot!=1||saved.Balance!=due||
           !WorkshopSession.Same(saved.Tune,edit)||saved.OpenWorkshop().Price!=0)return false;
        var run=new Weekend(road,0,false,1,1,saved.Tune,saved.Tyres).Run;
        run.StepOnce(default);
        return run.ticks==1&&run.field.Length==8&&run.player.car.spec.setup.ecu==2&&
            (int)run.player.car.tyre==edit.tyre&&Array.IndexOf(run.TyreOptions,edit.tyre)>=0;
    }
    internal void Register(){
        for(int i=0;i<Model.All.Length;i++)
            drive_offer(i,ShowroomStock.Price(i),Copies(i));
        Pick();Show();
    }
    void Pick(){
        drive_pick(Selected,Vin,Paint,MaxExtra-data[Extras]);
        var spec=new Spec(Tune);
        int* starters=stackalloc int[Weather.Options.Length];
        for(int i=0;i<Weather.Options.Length;i++)starters[i]=StartingTyre(Weather.Options[i]);
        drive_forecast(starters,Weather.Options.Length);
        // Same tuned data as MotorGallery.Market, sent only on garage changes.
        var model=spec.model;
        byte* info=stackalloc byte[6*64];
        new Span<byte>(info,6*64).Clear();
        string drivetrain=model.frontERS?"MR + e-AWD":model.drive.ToString();
        Drive.Caption(info,64,$"{model.code}     ·     {drivetrain}     ·     {model.transmission}");
        Drive.Caption(info+64,64,spec.setup.Built3S?"3S-GE   2.0 L   I4   TURBO":model.engine);
        Drive.Caption(info+128,64,$"长度  {model.length*1000:F0} mm     轴距  {model.wheelbase*1000:F0} mm");
        Drive.Caption(info+192,64,$"{spec.hp:F0}");
        Drive.Caption(info+256,64,$"{spec.mass:F0}");
        Drive.Caption(info+320,64,$"{spec.PP:F2}");
        drive_rating(Selected,Slot,(int)MathF.Round(spec.PP),(int)spec.limit,Tyres,Tune.tyre,spec.model.EnergyCapacity,spec.model.Electric?1:0,info);
    }
    internal void RefreshCar(){Pick();Show();}
    internal bool Buy(int model){
        if(readOnly||(uint)model>=Model.All.Length||Model.All[model].TunerOnly||data[Extras]>=MaxExtra||
           Balance<ShowroomStock.Price(model))return false;
        Checkpoint();
        if(failed||readOnly)return false;
        var before=Pack();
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
            Buffer.BlockCopy(before,0,data,0,Words*4);dirty=false;
            pilot=Unpack(data,before,before.Length,revision:Version);
            Register();return false;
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

    internal int Venue{get;private set;}
    internal int StartingTyre(Sky sky)=>pilot.StartingTyre(pilot.Parked,sky,Tune.tyre);
    Sky conditions;
    DayPart period=DayPart.Noon;
    int Key(int id)=>Tracks.RecordIndex(id,Venue,conditions,period);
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
        LoadProfile(car);
    }
    internal void Begin(int car,int venue=0,Sky sky=Sky.Day,DayPart time=DayPart.Noon) {
        BeginEvent(venue,sky,time);
        if(data[Car]!=car){pilot.Select(car);data[Car]=car;data[Serial]=0;dirty=true;}
        Pick();
        Show();
    }
    internal void Show()=>drive_balance(Balance,Victories,Races,Best(Selected),Award,State);
    internal void Checkpoint() {
        if((!dirty&&!failed)||readOnly)return;
        if(data[Generation]==int.MaxValue){readOnly=true;Show();return;}
        int next=current==0?1:0;
        data[Generation]++;
        byte[] profile=Pack();
        fixed(byte* p=profile)failed=drive_store(next,p,profile.Length)!=1;
        if(failed)data[Generation]--;
        else {current=next;dirty=recovered=false;}
        Show();
    }
    internal void Observe(Session race) {
        if(race.demo)return;
        var e=race.player;
        if(!race.OpenLaps&&!started&&!race.Forming&&race.ticks>0){
            if(!race.directing){data[Starts]++;dirty=true;}
            started=true;
        }
        if(!race.directing && e.completed>lastCompleted){
            int model=entered?.car??Selected;
            lastCompleted=e.completed;
            data[Laps]++;dirty=true;
            if(e.lastEligible&&e.previous==Invalid.None&&e.last>0&&float.IsFinite(e.last)){
                data[Clean]++;
                int pos=Find(model);
                if(pos<0&&data[Count]<Capacity){
                    pos=Header+2*data[Count]++;
                    data[pos]=Key(model);
                }
                if(pos>=0 && (data[pos+1]==0||Best(model)>e.last))
                    data[pos+1]=BitConverter.SingleToInt32Bits(e.last);
            }
        }
        if(race.OpenLaps||!started||!race.Classified||scored)return;
        scored=dirty=true;
        var plan=new WeekendPlan{course=Venue,mode=race.mode,level=race.difficulty,sky=race.sky,period=race.period,
                                 laps=race.laps,grid=race.field.Length};
        Award=ShowroomStock.Prize(plan,e.rank,e.contacts==0&&e.resets==0);
        Balance=checked(Balance+Award);
        if(e.rank==1 && !race.directing)data[Wins]++;
        if(entered!=null){
            entered.Score(race);
            pilot.StoreCup(entered);
            if(entered.round==4 && entered.Position(0)==1)pilot.titles++;
        }
        pilot.team.Settle(race,entered?.round==4);
        if(commandRound>0){
            CareerBonus=Career.Record(commandRound-1,race,out var gained);
            MarksGained=gained;
            Balance=checked(Balance+CareerBonus);
            Award+=CareerBonus;
        }
        Checkpoint();
    }
}
