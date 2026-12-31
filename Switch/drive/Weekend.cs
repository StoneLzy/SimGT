using System;
using SimGT;

// Layout shared with grid.h. The first 36 floats preserve the original
// single-car pose ABI. All entries use one shared simulation time.
internal sealed unsafe partial class Weekend
{
    internal const int Stride=40, Timing=8*Stride, Pit=Timing+12, Stops=Pit+18, Climate=Stops+2*8, CommandInfo=Climate+32, CareerInfo=CommandInfo+8, SchoolInfo=Radar+MapPoints*MapPoints, GuideInfo=SchoolInfo+8,HudInfo=GuideInfo+Stride+1,Size=HudInfo+32;
    internal readonly Session Run;
    readonly int course,round;
    internal readonly int CommandRound;
    internal readonly FrameSampler[] samples;
    double remaining,carry;
    internal int Steps {get; private set;}
    internal Weekend(Road road,int id,bool demo,int mode=0,int laps=1,Setup tune=null,int stock=0,WeekendPlan options=null,
                     Assists assists=null,int energy=-1,int tyre=-1,bool automaticWet=true,
                     int cup=0,TeamBook team=null,int round=0,int serial=0)
    {
        var plan=options?.Copy()??new WeekendPlan{level=3};
        course=plan.course;this.round=round;CommandRound=plan.commandRound;
        plan.mode=mode==1 ? Discipline.Sprint : mode==2 ? Discipline.TimeTrial : mode==3 ? Discipline.Endurance :
                  mode==4 ? Discipline.Cup : mode==5 ? plan.mode : Discipline.Free;
        plan.laps=laps;
        bool manual=tune!=null && !demo;
        if(tune!=null && tune.car!=id)throw new ArgumentException("Wrong vehicle setup");
        var entry=tune?.Copy()??Setup.Factory(id);
        int dry=Compound.All[entry.tyre].rain?-1:entry.tyre;
        if(tyre<0 && automaticWet && !manual)entry.tyre=Weather.GridTyre(plan.sky,entry.tyre);
        if((uint)tyre<Compound.All.Length && (stock&(1<<tyre))!=0){
            entry.tyre=tyre;
            if(!Compound.All[tyre].rain)dry=tyre;
        }
        Run=new Session(road,entry,assists??new Assists(),plan.mode,plan.sky,plan.Length,plan.level,
                        championship:cup,academy:manual?team:null,directing:plan.directing,
                        initialEnergy:manual&&energy>0?energy:-1,preferredDry:dry,
                        demo:demo,entries:plan.Count,period:plan.TimeOfDay,openGrid:manual&&CommandRound==0,
                        startPosition:manual&&CommandRound==0?plan.startPosition:0,noContact:manual&&!plan.OpenLaps&&plan.noContact,
                        rolling:!plan.OpenLaps&&plan.startMode>0,interval:Session.SpacingChoice(plan.startMode),
                        freeFly:plan.freeFly,freeConsumption:plan.freeConsumption);
        Run.suggestWet=automaticWet;
        if(serial>0)Run.BriefDrivers(serial);
        if(manual)Run.SetPitStock(stock);
        // Same stage duration and split at the green light as Competition.Tick.
        remaining=Run.FreeRun || Run.rolling ? 0 : Run.TimeTrial ? 1.85 : 3.27;
        samples=new FrameSampler[Run.field.Length];
        for(int i=0;i<samples.Length;i++) samples[i]=new FrameSampler();
        Capture(true);
    }
    float notice;
    int noticeKind;
    internal void Service(bool box,bool compound){
        var e=Run.player;
        if(Run.demo||Run.Ended||Run.Forming)return;
        if(compound && Run.CyclePitTyre(1)){notice=3;noticeKind=1;}
        if(!box)return;
        notice=3;noticeKind=0;
        if(e.Fuelling){Run.EndFill();noticeKind=2;return;}
        if(e.CanChooseSupply){Run.Supply(e.PlannedEnergy==0,true);return;}
        if(e.Guided){notice=0;return;}
        if(!Run.OpenLaps&&e.completed+1>=Run.laps){noticeKind=3;return;}
        if(e.service!=SimGT.Service.Booked && e.keepSet && e.energyOrder==0){noticeKind=4;return;}
        Run.Request(Run.suggestWet);
        if(e.service==SimGT.Service.None)noticeKind=5;
    }
    internal void Order(bool pace,bool attack,bool defend,bool side){
        if(!Run.CanCall)return;
        if(side)Run.PreferSide(Run.PassSide==0?-1:Run.PassSide<0?1:0);
        if(attack)Run.Order(DriverOrder.Attack);
        else if(defend)Run.Order(DriverOrder.Defend);
        else if(pace)Run.Order(Run.PaceOrder switch {
            DriverOrder.Balance=>DriverOrder.Push, DriverOrder.Push=>DriverOrder.Hard,
            DriverOrder.Hard=>DriverOrder.Save, _=>DriverOrder.Balance
        });
    }
    void Capture(bool cut=false)
    {
        for(int i=0;i<samples.Length;i++) samples[i].Capture(Run.field[i],cut);
    }

    internal void Update(int action,float seconds,Command input,Instructor sampledInput=null)
    {
        Steps=0;
        if(action!=0 && notice>0)notice-=seconds;
        if(action==0 || SchoolReady || Attempt?.Done==true || Run.Classified) return;
        if(Run.Ended){
            // Score every remaining car without moving the finish camera.
            Run.Classify(12);
            return;
        }
        if(action==4 && Attempt==null && !Run.ComputerDriver && !Run.Forming && remaining<=0){
            Run.Reposition(Run.player);
            samples[0].Capture(Run.player,true);
            carry=0;
        }
        double dt=Math.Clamp(seconds,0,SMath.MaxFrame);
        if(remaining>0){
            double stage=Math.Min(remaining,dt);
            if(!Run.OpenLaps && stage>0) Run.StageControls(input,(float)stage);
            remaining-=stage;
            dt-=stage;
            Capture(true);
        }
        carry+=dt*240;
        int ticks=(int)carry;
        carry-=ticks;
        for(int j=0;j<ticks && !Run.Ended && Attempt?.Done!=true;j++){
            float from=Run.player.car.s;int previousLap=Run.lapSerial;
            Run.StepOnce(Teacher!=null?Teacher.Drive(Run):sampledInput!=null?sampledInput.Drive(Run):Run.Forming?default:input);
            Attempt?.Sample(Run,from,SchoolLimit);
            if(FreeClock)RecordTrial(previousLap);
            Steps++;
            Capture();
        }
        if(Run.Ended || Attempt?.Done==true) carry=1;
    }
    internal void Write(float* p)
    {
        for(int i=0;i<samples.Length;i++){
            var e=Run.field[i];
            float* q=p+Stride*i;
            samples[i].Sample(q,(float)carry);
            q[13]=e.completed; // Scoring continues after the player camera freezes.
            p[Stops+2*i]=e.stops;p[Stops+2*i+1]=e.penalties.missedStops;
            q[36]=e.rank;q[37]=e.finish;q[38]=e.penalty;q[39]=e.car.spec.setup.car;
        }
        WriteStudy(p+SchoolInfo);
        ModeHud(p+HudInfo);
        WriteReference(p+GuideInfo,p);
        InstrumentsFrame(p+Instruments);
        p[Timing]=samples.Length;
        p[Timing+1]=Run.Forming?Math.Max(0,-Run.GreenClock):(float)remaining;
        p[Timing+2]=Run.Classified?2:Run.Ended?1:0;
        p[Timing+3]=Run.OpenLaps?0:Run.laps;
        p[Timing+4]=Run.Finishers;
        var road=Run.road;
        p[Timing+5]=road.length;p[Timing+6]=road.sector1;p[Timing+7]=road.sector2;
        p[Timing+8]=road.entry;p[Timing+9]=road.exit;p[Timing+10]=road.box;
        p[Timing+11]=Run.ticks;
        WeatherView.Write(Run,course,p+Climate);
        var player=Run.player;
        var car=player.car;
        p[CommandInfo]=Run.directing?1:0;
        p[CommandInfo+1]=Run.directing?(int)player.ai.Order:0;
        p[CommandInfo+2]=Run.directing?Run.PassSide:0;
        p[CommandInfo+3]=Run.CallRemaining;p[CommandInfo+4]=Run.MarkedDriver;
        p[CommandInfo+5]=Run.mode==Discipline.Cup?Run.cup+1:0;
        p[CommandInfo+6]=round+1;p[CommandInfo+7]=(int)Run.PaceOrder;
        p[CareerInfo]=CommandRound;
        if(CommandRound>0){
            var goal=TeamRound.Calendar[CommandRound-1];
            p[CareerInfo+1]=(int)goal.task;p[CareerInfo+2]=goal.goal;
            p[CareerInfo+3]=goal.Progress(Run);p[CareerInfo+4]=goal.target;
            p[CareerInfo+5]=goal.Marks(Run);
        }
        var input=Run.Intervention;
        p[CareerInfo+8]=input.Active?(input.overtake?1:input.slipstream?2:input.brake>0?3:input.throttle>0?4:5):0;
        p[CareerInfo+9]=input.lane;
        p[Pit]=(int)player.service;p[Pit+1]=player.stops;p[Pit+2]=Run.NeedsPit?1:0;
        p[Pit+3]=car.Stored;p[Pit+4]=car.Capacity;p[Pit+5]=car.spec.model.Electric?1:0;
        p[Pit+6]=car.Wear;p[Pit+7]=(int)car.tyre;p[Pit+8]=car.Temp;
        p[Pit+9]=player.keepSet?-1:(int)player.order;p[Pit+10]=player.PlannedEnergy;
        p[Pit+11]=player.InBox?Math.Max(0,player.serviceTime-player.boxTime):player.EstimateService();
        p[Pit+12]=player.Fuelling?2:player.CanChooseSupply?1:0;p[Pit+13]=Run.PitSpeed*3.6f;
        p[Pit+14]=notice>0?noticeKind:-1;p[Pit+15]=car.aids.automatic?1:0;
        p[Pit+16]=player.penalties.missedStops;p[Pit+17]=player.Fuelling?player.delivered:0;
    }
}
