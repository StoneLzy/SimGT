using System;
using System.Collections.Generic;
using SimGT;
using static SimGT.DrivingSchool;
using static SimGT.SMath;
using static System.MathF;

static partial class SchoolProbe
{
    // A second, reproducible keyboard benchmark. Keep Digital's quicker
    // 50 ms driver separate. Grade both through the real lesson rules.
    // The only controls sent to the scored car are keyboard WASD.
    sealed class PulsedKeys
    {
        public const int Hold=16; // 66.7 ms for both a press and a release
        int x,p,nextX,nextP,heldX,heldP;
        float last,trim;
        public int presses,gas,stop,left,right,taps,completed;
        int Choose(int tick,int old,int next,ref int unlock,ref int held)
        {
            if(tick<unlock||next==old)return old;
            if(old!=0){
                completed++;
                if(tick-held<=16)taps++; // at most four 60 Hz frames
            }
            if(next!=0)presses++;
            held=tick;unlock=tick+Hold;
            return next;
        }
        // Learn a speed per 1/8 m during a separate exercise. Index
        // samples upwards and requests downwards. No playback of a line,
        // steering or pedals, and no data from a station ahead of us.
        readonly List<float> speedNotes=new List<float>();
        readonly int start;
        readonly Lesson job;
        const float Pull=.010f,Lift=.04f,Span=2.25f;

        public PulsedKeys(int id){
            job=Lessons[id];
            if(job.Stop)return; // straight-line stops need just W followed by S
            var mark=Marks[id];
            var race=new Session(Course(job.course),job.Loan(),Instructor.Controls,Discipline.TimeTrial,job.sky,1,3,period:job.period);
            job.Grid(race);
            var v=race.player.car;var teacher=mark.Teacher(v);var run=new LessonRun(job);
            start=(int)Ceiling(v.s*8);
            float prior=v.Speed;
            while(!run.Done){
                int cell=(int)Ceiling(v.s*8)-start;
                // A note cannot go into an earlier cell, even if a stopped
                // car oscillates slightly across a station boundary.
                while(speedNotes.Count<cell)speedNotes.Add(prior);
                prior=v.Speed;
                float from=v.s;
                race.StepOnce(teacher.Drive(race));run.Sample(race,from,mark.Timeout);
            }
            Must(run.Valid,"missing reference for "+Code(id));
        }
        public Command Drive(Vehicle v,Command pad,int tick)
        {
            float speed=Abs(v.vf);
            float goal=pad.steer*(.63f+.37f*pad.steer*pad.steer)*34*Rad;
            int cell=(int)Floor(v.s*8)-start;
            if(cell>=0&&speedNotes.Count>0){
                float targetSpeed=speedNotes[Math.Min(cell,speedNotes.Count-1)];
                float bend=Smooth(Abs(v.lateralG));
                // Leave a slightly wider margin on intermediates where
                // grip varies most over a wet-to-dry or dry-to-wet run.
                bool intermediate=v.tyre==Tyre.Intermediate;
                float reserve=((intermediate?.032f:.024f)+.014f*v.rain)*bend;
                // For a visible gate, allow for lateral drift on approach and
                // ease off if carrying a large error relative to its opening.
                for(int j=0;j<job.gates.Length;j++){
                    float time=(job.gates[j]-v.s)/Max(8,speed);
                    if(time<-.06f)continue;
                    if(time>Span)break;
                    var a=v.road.At(v.s-2);var b=v.road.At(v.s+2);
                    var lane=(b.Point(b.line)-a.Point(a.line)).Unit;
                    float target=Lerp(v.current.line,job.GateCentre(v.road,j),Smooth(1-Abs(time)/.28f));
                    float drift=lane.Cross(v.velocity);
                    float miss=v.d-target+Clamp(time,0,.30f)*drift;
                    float extent=Smooth((Span-time)/.70f)*Smooth((time+.06f)/.27f);
                    float danger=Smooth((Abs(miss)/job.HalfWindow-.27f)/.58f);
                    goal-=Pull*Clamp(miss,-2.5f,2.5f)*extent*danger;
                    reserve+=Lift*extent*danger;
                    break;
                }
                float err=targetSpeed-speed-speed*reserve;
                float input=pad.throttle-pad.brake*2+(intermediate?.54f:.46f)*err;
                pad.throttle=Sat(input);pad.brake=Sat(-.5f*input);
            }
            // All correction terms affect the choice of a digital key.
            // The scored car receives neither rack nor pedal targets.
            float aim=goal*1.04f+Clamp((goal-last)*.45f,-.03f,.03f);
            last=goal;
            trim=Clamp(.76f*trim+(goal-v.steer)*.16f,-.016f,.016f);
            // Forecast the physical rack and pedal travel of one minimum
            // press from their current measured states, then choose a key.
            if(tick>=nextX&&!job.Stop){
                float best=float.MaxValue;int turn=0;
                float rear=Atan2(v.vr-v.yawRate*v.spec.rear,Max(5,speed));
                float assist=Clamp(rear,-.37f,.37f)*(v.aids.steer/3f)*.83f*Smooth((speed-6)*.1f);
                for(int key=-1;key<=1;key++){
                    float desired=v.Handwheel(key,false,speed)+assist;
                    float rack=v.steer,sum=0;
                    for(int n=0;n<Hold;n++){
                        rack=Approach(rack,desired,Step*KeyboardDrive.RackRate(rack,desired,speed,key));
                        sum+=rack;
                    }
                    float error=Abs(Lerp(sum/Hold,rack,.32f)-aim-trim);
                    if(error<best){best=error;turn=key;}
                }
                x=Choose(tick,x,turn,ref nextX,ref heldX);
            }
            if(tick>=nextP){
                bool braking=pad.brake>0;
                float want=braking?pad.brake:pad.throttle;
                float pedal=braking?v.brake:v.requestedThrottle,up=pedal,down=pedal;
                for(int n=0;n<Hold;n++){
                    up=braking?KeyboardDrive.Stop(up,1,Step):KeyboardDrive.Gas(up,1,Step);
                    down=braking?KeyboardDrive.Stop(down,0,Step):KeyboardDrive.Gas(down,0,Step);
                }
                int next=want>(up+down)*.5f?(braking?-1:1):0;
                p=Choose(tick,p,next,ref nextP,ref heldP);
            }
            return new Command{keyboard=true,steer=x,throttle=p>0?1:0,brake=p<0?1:0};
        }
        public void CountTick(){
            if(p>0)gas++;if(p<0)stop++;if(x>0)right++;if(x<0)left++;
        }
    }
    static void Pulses(string which)
    {
        which=which.Trim().ToUpperInvariant().Replace(" ","").Replace("·","");
        if(which.Length>1&&char.IsDigit(which[which.Length-1])&&!char.IsDigit(which[which.Length-2]))
            which=which.Insert(which.Length-1,"0");
        int n=0,clean=0,pass=0,gold=0,silver=0;
        Console.WriteLine("lesson,course,car,reason,medal,time_s,gold_s,delta_ms,elapsed_s,station_m,gates,required,W_pct,A_pct,S_pct,D_pct,presses,presses_per_s,short_presses_pct");
        for(int id=0;id<Count;id++){
            string stage=Codes[id/PerStage],code=stage+(1+id%PerStage).ToString("00");
            if(which.Length>0&&which!=code&&which!=stage)continue;
            var job=Lessons[id];var mark=Marks[id];
            var race=new Session(Course(job.course),job.Loan(),new Assists{automatic=true,corner=0,slowing=0},
                Discipline.TimeTrial,job.sky,1,3,period:job.period);
            job.Grid(race);
            var v=race.player.car;var teacher=mark.Teacher(v);var keys=new PulsedKeys(id);
            var run=new LessonRun(job);Command input=default;
            while(!run.Done){
                if(race.ticks%4==0)input=keys.Drive(v,teacher.Drive(race),race.ticks);
                float from=v.s;
                race.StepOnce(input);run.Sample(race,from,mark.Timeout);keys.CountTick();
            }
            int medal=run.Valid?mark.Medal(run.seconds):0;
            n++;if(run.Valid)clean++;if(medal>0)pass++;if(medal==3)gold++;if(medal==2)silver++;
            float duty=100f/race.ticks;
            string time=run.Valid?run.seconds.ToString("F3"):"";
            string gap=run.Valid?(Round(run.seconds*1000)-Round(mark.gold*1000)).ToString():"";
            Console.WriteLine($"{code},{race.road.code},{v.spec.model.file},{run.reason},{medal},{time},{mark.gold:F3},{gap},{race.time:F3},{v.s:F1},{run.passed},{job.gates.Length},"+
                $"{keys.gas*duty:F1},{keys.left*duty:F1},{keys.stop*duty:F1},{keys.right*duty:F1},{keys.presses},{keys.presses/race.time:F2},{100f*keys.taps/Math.Max(1,keys.completed):F1}");
        }
        if(n==0)throw new ArgumentException("Expected a lesson or stage from " + string.Join(", ",Codes));
        Console.Error.WriteLine($"WASD pulse benchmark / {PulsedKeys.Hold*Step*1000:F1} ms: {clean}/{n} valid, {pass}/{n} passed ({100f*pass/n:F1}%), {gold} gold, {silver} silver, {pass-gold-silver} bronze");
    }
}
