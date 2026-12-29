using System;
using System.Collections.Generic;
using SimGT;
using static SimGT.DrivingSchool;
using static SimGT.SMath;
using static System.MathF;

static partial class SchoolProbe
{
    // A repeatable, machine-driven benchmark. No analogue controls, direct
    // pedals, automatic driver or pose writes in the scored run.
    sealed class Keys
    {
        public const int Hold=12; // 50 ms at 240 Hz for both a tap and a release
        int x,p,nextX,nextP;
        float last,trim;
        public int presses,gas,stop,left,right,taps,completed;
        int Choose(int tick,int old,int next,ref int unlock)
        {
            if(tick<unlock||next==old)return old;
            if(old!=0){
                completed++;
                if(tick-unlock+Hold<=16)taps++; // at most four 60 Hz frames
            }
            if(next!=0)presses++;
            unlock=tick+Hold;
            return next;
        }
        struct Sample
        {
            internal float s,d,yaw,rate,rack,speed,drive,load;
        }
        readonly List<Sample> line=new List<Sample>();
        int at;
        // Measure the certified example on its own car. Index by road
        // distance, including the untimed approach to a flying lap.
        public Keys(int id){
            var job=Lessons[id];
            if(job.Stop)return; // straight-line stops need just W followed by S
            var mark=Marks[id];
            var race=new Session(Course(job.course),job.Loan(),Instructor.Controls,Discipline.TimeTrial,job.sky,1,3,period:job.period);
            job.Grid(race);
            var v=race.player.car;var teacher=mark.Teacher(v);var run=new LessonRun(job);
            while(!run.Done){
                var pad=teacher.Drive(race);
                if(race.ticks%4==0)line.Add(new Sample{s=v.s,d=v.d,yaw=v.yaw,rate=v.yawRate,
                    rack=v.steer,speed=v.Speed,drive=pad.throttle-pad.brake*2,load=Abs(v.lateralG)});
                float start=v.s;
                race.StepOnce(pad);run.Sample(race,start,mark.Timeout);
            }
            Must(run.Valid,"missing reference for "+Code(id));
        }
        Sample At(float s){
            int i=at;
            while(i+1<line.Count&&line[i+1].s<s)i++;
            if(i+1==line.Count)return line[i];
            var a=line[i];var b=line[i+1];float k=b.s>a.s?Inverse(a.s,b.s,s):0;
            return new Sample{d=Lerp(a.d,b.d,k),yaw=a.yaw+WrapAngle(b.yaw-a.yaw)*k,rate=Lerp(a.rate,b.rate,k),
                rack=Lerp(a.rack,b.rack,k),speed=Lerp(a.speed,b.speed,k),
                drive=Lerp(a.drive,b.drive,k),load=Lerp(a.load,b.load,k)};
        }
        public Command Drive(Vehicle v,Command pad,int tick)
        {
            float speed=Abs(v.vf);
            float goal=pad.steer*(.63f+.37f*pad.steer*pad.steer)*34*Rad;
            if(line.Count!=0){
                while(at+1<line.Count&&line[at+1].s<v.s)at++;
                // Follow the live teacher with a short preview from the example.
                // Allow extra margin under cornering load and on wet tarmac.
                var here=At(v.s);var st=At(v.s+.05f*speed);var pedals=At(v.s+.064f*speed);
                float travel=4.12f+.439f*speed;
                float angular=WrapAngle(here.yaw-v.yaw);
                float adjust=2*v.spec.model.wheelbase/travel*((here.d-v.d)/travel+angular)+.073f*(here.rate-v.yawRate);
                goal=Lerp(goal,st.rack+adjust,.25f);
                float bend=Smooth(Max(here.load,At(v.s+.32f*speed).load));
                float err=(here.speed-speed)-speed*(.015f+.014f*v.rain)*bend;
                float input=Lerp(pad.throttle-pad.brake*2,pedals.drive+.47f*err,.9f);
                pad.throttle=Sat(input);pad.brake=Sat(-.5f*input);
            }
            float aim=goal*1.04f+Clamp((goal-last)*.45f,-.03f,.03f);
            last=goal;
            trim=Clamp(.76f*trim+(goal-v.steer)*.16f,-.016f,.016f);
            // Forecast the physical rack and pedal travel of one minimum
            // press from their current measured states, then choose a key.
            if(tick>=nextX&&line.Count>0){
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
                x=Choose(tick,x,turn,ref nextX);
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
                p=Choose(tick,p,next,ref nextP);
            }
            return new Command{keyboard=true,steer=x,throttle=p>0?1:0,brake=p<0?1:0};
        }
        public void CountTick(){
            if(p>0)gas++;if(p<0)stop++;if(x>0)right++;if(x<0)left++;
        }
    }
    static void Digital(string which)
    {
        which=which.Trim().ToUpperInvariant().Replace(" ","").Replace("·","");
        // Preserve old M01..M10 commands. Master classes use MN..MS.
        if(which=="M"||which.Length>1&&which[0]=='M'&&char.IsDigit(which[1]))which="S"+which.Substring(1);
        int number=which.Length>1&&which[0]=='M'?2:1;
        if(which.Length==number+1&&char.IsDigit(which[number]))which=which.Insert(number,"0");
        int n=0,clean=0,pass=0,gold=0,silver=0;
        Console.WriteLine("lesson,course,car,reason,medal,time_s,gold_s,delta_ms,elapsed_s,station_m,gates,required,W_pct,A_pct,S_pct,D_pct,presses,presses_per_s,short_presses_pct");
        for(int id=0;id<Count;id++){
            string code=Codes[id/PerStage]+(1+id%PerStage).ToString("00");
            if(which.Length>0&&which!=code&&which!=Codes[id/PerStage])continue;
            var job=Lessons[id];var mark=Marks[id];
            var race=new Session(Course(job.course),job.Loan(),new Assists{automatic=true,corner=0,slowing=0},
                Discipline.TimeTrial,job.sky,1,3,period:job.period);
            job.Grid(race);
            var v=race.player.car;var teacher=mark.Teacher(v);var keys=new Keys(id);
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
        if(n==0)throw new ArgumentException("Expected a lesson (N01..MS10) or stage (N/B/I/A/S, MN/MB/MI/MA/MS)");
        Console.Error.WriteLine($"WASD / {Keys.Hold*Step*1000:F1} ms: {clean}/{n} valid, {pass}/{n} passed ({100f*pass/n:F1}%), {gold} gold, {silver} silver, {pass-gold-silver} bronze");
    }
}
