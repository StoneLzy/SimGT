using System;
using SimGT;

// Layout shared with grid.h. The first 36 floats preserve the original
// single-car pose ABI. All entries use one shared simulation time.
internal sealed unsafe class Weekend
{
    internal const int Stride=40, Timing=8*Stride, Size=Timing+12;
    internal readonly Session Run;
    internal readonly FrameSampler[] samples;
    double remaining,carry;
    internal int Steps {get; private set;}
    internal Weekend(Road road,int id,bool demo,int mode=0,int laps=1,Setup tune=null,int stock=0,WeekendPlan options=null)
    {
        var plan=options?.Copy()??new WeekendPlan{level=3};
        plan.mode=mode==1 ? Discipline.Sprint : mode==2 ? Discipline.TimeTrial : mode==3 ? Discipline.Endurance : Discipline.Free;
        plan.laps=laps;
        bool manual=tune!=null && !demo;
        if(tune!=null && tune.car!=id)throw new ArgumentException("Wrong vehicle setup");
        Run=new Session(road,tune?.Copy()??Setup.Factory(id),new Assists(),plan.mode,plan.sky,plan.Length,plan.level,
                        demo:demo,entries:plan.Count,period:plan.TimeOfDay,openGrid:manual,
                        startPosition:manual?plan.startPosition:0,noContact:manual&&!plan.OpenLaps&&plan.noContact,
                        rolling:!plan.OpenLaps&&plan.startMode>0,interval:Session.SpacingChoice(plan.startMode),
                        freeFly:plan.freeFly,freeConsumption:plan.freeConsumption);
        if(manual)Run.SetPitStock(stock);
        // Same stage duration and split at the green light as Competition.Tick.
        remaining=Run.FreeRun || Run.rolling ? 0 : Run.TimeTrial ? 1.85 : 3.27;
        samples=new FrameSampler[Run.field.Length];
        for(int i=0;i<samples.Length;i++) samples[i]=new FrameSampler();
        Capture(true);
    }
    void Capture(bool cut=false)
    {
        for(int i=0;i<samples.Length;i++) samples[i].Capture(Run.field[i],cut);
    }

    internal void Update(int action,float seconds,Command input)
    {
        Steps=0;
        if(action==0 || Run.Classified) return;
        if(Run.Ended){
            // Score every remaining car without moving the finish camera.
            Run.Classify(12);
            return;
        }
        if(action==4 && !Run.demo && !Run.Forming && remaining<=0){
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
        for(int j=0;j<ticks && !Run.Ended;j++){
            Run.StepOnce(Run.Forming?default:input);
            Steps++;
            Capture();
        }
        if(Run.Ended) carry=1;
    }
    internal void Write(float* p)
    {
        for(int i=0;i<samples.Length;i++){
            var e=Run.field[i];
            float* q=p+Stride*i;
            samples[i].Sample(q,(float)carry);
            q[13]=e.completed; // Scoring continues after the player camera freezes.
            q[36]=e.rank;q[37]=e.finish;q[38]=e.penalty;q[39]=e.car.spec.setup.car;
        }
        p[Timing]=samples.Length;
        p[Timing+1]=Run.Forming?Math.Max(0,-Run.GreenClock):(float)remaining;
        p[Timing+2]=Run.Classified?2:Run.Ended?1:0;
        p[Timing+3]=Run.OpenLaps?0:Run.laps;
        p[Timing+4]=Run.Finishers;
        var road=Run.road;
        p[Timing+5]=road.length;p[Timing+6]=road.sector1;p[Timing+7]=road.sector2;
        p[Timing+8]=road.entry;p[Timing+9]=road.exit;p[Timing+10]=road.box;
        p[Timing+11]=Run.ticks;
    }
}
