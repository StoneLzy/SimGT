using System;
using System.Collections.Generic;
using System.Threading;
using static SimGT.SMath;

namespace SimGT
{
    // Unity-free snapshots for a single reference car. A job may build
    // them in parallel with the scene load. It gets its own Session,
    // Vehicle and tyres, and only the read-only road is shared.
    public readonly struct TraceWheel
    {
        public readonly float height,spin,omega,steer,travel;
        public TraceWheel(Vehicle car,int i)
        {
            var w=car.wheels[i];
            height=w.y+w.radius;spin=w.angle;omega=w.omega;steer=w.steer;travel=w.travel;
        }
    }

    public readonly struct TraceFrame
    {
        public readonly V2 centre;
        public readonly float clock,s,y,pitch,roll,yaw,steer,gas,brake,speed,stop,lamp,rpm;
        public readonly int gear;
        public readonly TraceWheel fl,fr,rl,rr;
        public TraceFrame(Session race)
        {
            var driver=race.player;
            var v=driver.car;
            clock=race.time;s=v.s;centre=v.Mid;y=v.height+v.pitch*v.bodyCenter;
            pitch=v.pitch;roll=v.roll;yaw=v.yaw;steer=v.steer;gas=v.throttle;brake=v.brake;
            speed=v.Speed;stop=v.stopLight;lamp=driver.lampTravel;rpm=v.rpm;gear=v.gear;
            fl=new TraceWheel(v,0);fr=new TraceWheel(v,1);
            rl=new TraceWheel(v,2);rr=new TraceWheel(v,3);
        }
    }

    public sealed class GuideTrace
    {
        const int Interval=8;
        readonly List<TraceFrame> keys;
        readonly float[] gates;
        readonly int first;
        float origin,oldS,oldTime;
        int next;
        bool launched;
        internal LessonRun Witness {get;private set;}
        public float duration {get;private set;}
        public int Count=>keys.Count;
        public float firstBrake {get;private set;}=-1;
        public float maxSpeed {get;private set;}
        public float exitSpeed=>keys.Count>0?keys[keys.Count-1].speed*3.6f:0;
        public float PeakOffset=>keys.Count>0?keys[keys.Count-1].s:0;
        public float TimeAt(float s)
        {
            float at=Clamp(s-first,0,gates.Length-1);
            int i=Math.Min((int)at,gates.Length-2);
            return Lerp(gates[i],gates[i+1],at-i);
        }
        public float Sector(Road road,int number)
        {
            float t1=TimeAt(road.sector1),t2=TimeAt(road.sector2);
            return number==1?t1:number==2?t2-t1:duration-t2;
        }
        public float Delta(float s,float elapsed)=>elapsed-TimeAt(s);

        GuideTrace(Road road,Lesson job=null)
        {
            first=job==null||job.Lap?0:job.start;
            int last=job==null?road.length:job.finish+job.box;
            next=first;gates=new float[last-first+1];
            int seconds=job!=null&&!job.Lap?72:road.length/27+48;
            keys=new List<TraceFrame>(seconds*(240/Interval));
        }
        void Capture(Session race)
        {
            var e=race.player;var v=e.car;
            if(race.ticks%Interval==0)keys.Add(new TraceFrame(race));
            if(firstBrake<0&&v.brake>.1f)firstBrake=Math.Max(0,v.s);
            maxSpeed=Math.Max(maxSpeed,v.Kmh);
            if(!launched&&e.started){
                origin=e.lapStart;launched=true;
                gates[0]=0;next=first+1;
            }
            if(launched){
                while(next-first<gates.Length&&v.s>=next){
                    var stamp=Lerp(oldTime,race.time,Inverse(oldS,v.s,next));
                    gates[next-first]=Math.Max(0,stamp-origin);
                    next++;
                }
            }
            oldS=v.s;oldTime=race.time;
        }
        void Finish(Session race,float elapsed)
        {
            if(race.ticks%Interval!=0)keys.Add(new TraceFrame(race));
            duration=elapsed;
            while(next-first<gates.Length)gates[next++-first]=elapsed;
            gates[gates.Length-1]=elapsed;
        }
        // Offset acts on visual playback only. Timing always uses the original
        // station clock. Keep samples on both sides of the sub-tick start line.
        public bool Pair(float seconds,out TraceFrame a,out TraceFrame b,out float blend)
            =>Pair(seconds,out a,out b,out blend,out _,out _);

        // A linear chord cuts inside every corner between the 30 Hz poses.
        // Add the Catmull-Rom correction to the visual centre only. It is
        // exactly zero at both keys, with no history or change of timing.
        internal static float Arc(float p,float a,float b,float n,float t)
            =>.5f*t*(1-t)*Lerp((a-p)-(b-a),(b-a)-(n-b),t);
        internal bool Pair(float seconds,out TraceFrame a,out TraceFrame b,out float blend,
            out V2 offset,out float rise)
        {
            a=b=default;blend=rise=0;offset=default;
            if(!(seconds>=0&&seconds<duration)||keys.Count<2)return false;
            float t=origin+seconds;
            int i=Limit((int)(t*(240/Interval)),0,keys.Count-2);
            if(i>0&&keys[i].clock>t)i--;
            else if(i+2<keys.Count&&keys[i+1].clock<t)i++;
            a=keys[i];b=keys[i+1];blend=Inverse(a.clock,b.clock,t);
            if(i>0&&i+2<keys.Count){
                var p=keys[i-1];var n=keys[i+2];
                // Finish may append a fractional final sample.
                if(n.clock-b.clock>=Interval*Step-.0001f){
                    offset=new V2(Arc(p.centre.x,a.centre.x,b.centre.x,n.centre.x,blend),
                                  Arc(p.centre.z,a.centre.z,b.centre.z,n.centre.z,blend));
                    rise=Arc(p.y,a.y,b.y,n.y,blend);
                }
            }
            return true;
        }
        public static GuideTrace Benchmark(Road road,Setup tune,Sky sky,DayPart period,int fuel,int level,
            CancellationToken token=default)
        {
            var tape=new GuideTrace(road);
            Session last=null;
            void Record(Session s){last=s;tape.Capture(s);}
            float ahead=0,target=0,previousAt=0,previousSpeed=0;
            for(int pass=0;pass<3;pass++){
                var race=DrivingSchool.Reference(road,tune,sky,period,fuel,level,Record,token,ahead,target,previousAt,previousSpeed);
                if(race!=null){
                    tape.Finish(race,race.player.last);
                    return tape;
                }
                var failure=LessonRun.Check(last.player);
                if(pass==2||failure!=Verdict.Limits&&failure!=Verdict.Wall)return null;
                token.ThrowIfCancellationRequested();
                var car=last.player.car;
                // Keep a successful correction from the first retry. A different
                // corner can become the limiting one much later in the lap.
                previousAt=ahead;previousSpeed=target;
                ahead=car.s;target=Math.Max(7,car.Speed*(pass==0?.765f:.635f));
                // Drop every sample from the failed run. Never splice a
                // favourable sector from it into the new lap.
                tape.keys.Clear();
                tape.launched=false;tape.next=0;tape.firstBrake=-1;
                tape.oldS=tape.oldTime=tape.origin=tape.maxSpeed=0;
            }
            return null;
        }
        public static GuideTrace Example(Road road,int id,CancellationToken token=default)
        {
            var job=DrivingSchool.Lessons[id];
            var goal=DrivingSchool.Marks[id];
            var race=new Session(road,job.Loan(),Instructor.Controls,Discipline.TimeTrial,
                job.sky,1,3,period:job.period);
            job.Grid(race);
            var v=race.player.car;var teacher=goal.Teacher(v);
            var run=new LessonRun(job);var tape=new GuideTrace(road,job);
            tape.Capture(race);
            while(!run.Done){
                if((race.ticks&127)==0)token.ThrowIfCancellationRequested();
                float station=v.s;race.StepOnce(teacher.Drive(race));
                run.Sample(race,station,goal.Timeout);tape.Capture(race);
            }
            if(!run.Valid)return null;
            tape.Witness=run;
            tape.Finish(race,run.seconds);
            return tape;
        }
    }
}
