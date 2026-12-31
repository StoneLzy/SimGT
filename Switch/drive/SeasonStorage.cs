using System;
using System.IO;
using SimGT;

// Cup, car, driver and round IDs retain the desktop numbering. This tail
// belongs to the same checksummed two-generation write as credits and tyres.
internal sealed unsafe partial class DriverBook
{
    const int CupMagic=0x35434753; // SGC5
    const int CareerMagic=0x36544753; // SGT6
    Series entered;
    int commandRound;
    internal TeamCareer Career=>pilot.career;
    internal int CareerBonus{get;private set;}
    internal int MarksGained{get;private set;}
    internal int RaceSerial=>pilot.raceSerial;
    internal int Briefing(){
        pilot.raceSerial=pilot.raceSerial==int.MaxValue?1:pilot.raceSerial+1;
        dirty=true;
        return pilot.raceSerial;
    }
    internal void BeginCommand(WeekendPlan p){
        int id=p.commandRound-1;
        if(!Career.Open(id) || !p.directing)throw new InvalidOperationException("Locked career event");
        BeginEvent(p.course,p.sky,p.TimeOfDay);
        commandRound=id+1;
        Career.selected=id;
    }
    void WriteTeam(BinaryWriter w){
        w.Write(CareerMagic);w.Write(pilot.raceSerial);w.Write(Career.selected);w.Write(Career.marks.Length);
        for(int i=0;i<Career.marks.Length;i++){w.Write(Career.marks[i]);w.Write(Career.best[i]);}
    }
    static void ReadTeam(BinaryReader r,Pilot p){
        if(r.ReadInt32()!=CareerMagic)throw new InvalidDataException("Team header");
        p.raceSerial=r.ReadInt32();
        var c=p.career;
        c.selected=r.ReadInt32();
        int n=r.ReadInt32();
        if(p.raceSerial<0 || n<=0 || n>c.marks.Length || (uint)c.selected>=n)throw new InvalidDataException("Career header");
        for(int i=0;i<n;i++){
            int flags=r.ReadInt32(),rank=r.ReadInt32();
            if((uint)flags>7 || (flags!=0 && ((flags&1)==0 || rank<1 || rank>TeamRound.Calendar[i].grid)) ||
               (flags==0 && rank!=0))throw new InvalidDataException("Invalid event result");
            c.marks[i]=flags;c.best[i]=rank;
        }
        c.Validate();
        for(int i=0;i<n;i++)if(c.marks[i]!=0 && !c.Open(i))throw new InvalidDataException("Locked event");
    }
    internal Series Tour=>pilot.tour;
    internal TeamBook Team=>pilot.team;
    internal int Titles=>pilot.titles;
    internal int Trophy=>pilot.finishes[Tour.cup];
    internal void SelectCup(int index){
        if((uint)index>=Championship.All.Length)throw new ArgumentOutOfRangeException(nameof(index));
        pilot.SelectCup(index);
    }
    internal bool ResetCup(){
        if(State>=2 || !Tour.Active)return false;
        var old=Tour;
        pilot.StoreCup(new Series{cup=old.cup});
        dirty=true;Checkpoint();
        if(State<2)return true;
        pilot.StoreCup(old);
        return false;
    }
    internal bool Train(int branch){
        if(State>=2 || !Team.Train(branch))return false;
        dirty=true;Checkpoint();
        if(State<2)return true;
        Team.training[branch]--;
        return false;
    }
    internal int EntrySlot(int car,int vin)=>pilot.slots[pilot.Row(car,vin)];
    internal int EntryPaint(int car,int vin)=>data[vin>0?Extras+vin:Stock+car]&3;
    internal int EntryStock(Series s)=>pilot.Stock(pilot.Row(s.car,s.vin));
    internal Setup Prepared(Series s)=>pilot.Prepared(s.car,s.vin,s.slot);
    internal int AutoTyre(Series s,Sky sky)=>pilot.StartingTyre(pilot.Row(s.car,s.vin),sky,Prepared(s).tyre);
    void BeginEvent(int course,Sky sky,DayPart hour){
        Venue=course;conditions=sky;period=Weather.ClockFor(sky,hour);
        lastCompleted=Award=0;started=scored=false;
        entered=null;commandRound=MarksGained=CareerBonus=0;
    }
    internal void BeginCup(Series s){
        if(s==null || s.round>=4 || !s.Group.Allows(s.car) || (uint)s.slot>=3 ||
           pilot.Serial(pilot.Row(s.car,s.vin))!=s.vin)throw new InvalidOperationException("Invalid cup entry");
        var plan=s.Plan();
        BeginEvent(plan.course,plan.sky,plan.TimeOfDay);
        entered=s;
    }
    internal void ChooseEntry(int car,int vin){
        if(Selected==car && Vin==vin)return;
        pilot.Select(car,vin);data[Car]=car;data[Serial]=pilot.vin;dirty=true;
        Pick();Show();
    }
    void WriteSeasons(BinaryWriter w){
        w.Write(CupMagic);w.Write(Titles);w.Write(Tour.cup);w.Write(pilot.seasons.Length);
        foreach(Series s in pilot.seasons){
            w.Write(pilot.finishes[s.cup]);
            w.Write(s.round);w.Write(s.car);w.Write(s.vin);w.Write(s.slot);
            w.Write(s.level);w.Write(s.startMode);w.Write(s.startPosition);w.Write(s.registered);
            w.Write(s.legacy);w.Write(s.directing);
            foreach(int score in s.points)w.Write(score);
            foreach(int finish in s.history)w.Write(finish);
        }
        w.Write(Team.drivers.Length);
        foreach(var d in Team.drivers){
            w.Write(d.xp);w.Write(d.starts);w.Write(d.passes);w.Write(d.cleanLaps);
            w.Write(d.podiums);w.Write(d.rounds);w.Write(d.observations);
        }
        foreach(int n in Team.training)w.Write(n);
    }
    static void ReadSeasons(BinaryReader reader,Pilot pilot){
        int Range(int top,int low=0){
            int value=reader.ReadInt32();
            if(value<low||value>top)throw new InvalidDataException("Cup value out of bounds");
            return value;
        }
        bool Flag()=>reader.ReadByte() switch {0=>false,1=>true,_=>throw new InvalidDataException()};
        if(reader.ReadInt32()!=CupMagic)throw new InvalidDataException("Season header");
        pilot.titles=Range(int.MaxValue);
        int focus=Range(Championship.All.Length-1),n=Range(Championship.All.Length,1);
        if(focus>=n)throw new InvalidDataException();
        var seasons=new Series[n];var best=new int[n];
        for(int i=0;i<n;i++){
            best[i]=Range(8);
            var s=seasons[i]=new Series{
                cup=i,round=Range(4),car=Range(Model.All.Length-1),vin=Range(pilot.deliveries.Length),slot=Range(2),
                level=Range(Session.Levels-1),startMode=Range(3),startPosition=Range(8),registered=Range(8),
                legacy=Flag(),directing=Flag()
            };
            if(pilot.Serial(pilot.Row(s.car,s.vin))!=s.vin || (s.round>0 && !s.Group.Allows(s.car)) ||
               (s.legacy && s.cup!=0))throw new InvalidDataException("Invalid season entry");
            for(int j=0;j<s.points.Length;j++)s.points[j]=Range(Series.Table[0]*s.round);
            for(int j=0;j<s.history.Length;j++)s.history[j]=Range(j<s.round?8:0);
        }
        pilot.InstallSeasons(seasons,best,focus);
        var team=pilot.team;
        int count=Range(Session.RosterSize,1);
        for(int i=0;i<count;i++){
            var d=new DriverHistory{xp=Range(4000000),starts=Range(1000000),passes=Range(8000000),
                cleanLaps=Range(50000000),podiums=Range(1000000),rounds=Range(2000000),observations=Range(1000000)};
            if(d.podiums>d.starts || d.rounds>d.starts+d.observations)throw new InvalidDataException("Driver history");
            team.drivers[i]=d;
        }
        for(int j=0;j<team.training.Length;j++)team.training[j]=Range(TeamBook.MaxTraining);
        if(team.Available<0)throw new InvalidDataException("Invalid team training");
        team.Validate();
    }
}
