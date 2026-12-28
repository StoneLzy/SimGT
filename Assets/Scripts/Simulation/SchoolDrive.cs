using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    public enum Verdict { Running, Clean, Limits, Wall, Pit, Reverse, Overshoot, Gate, Time, Reset }

    // Separate from race standings and from the player's normal lap record.
    // This runs after EACH simulation step, including on a slow display.
    public sealed class LessonRun
    {
        public readonly Lesson job;
        public Verdict reason {get;private set;}
        public float seconds {get;private set;}
        public float firstBrake {get;private set;}=-1;
        public float peak {get;private set;}
        public float exit {get;private set;}
        public float endpoint {get;private set;}
        public int passed {get;private set;}
        public float gap {get;private set;}
        float previousLine;
        public bool Done=>reason!=Verdict.Running;
        public bool Valid=>reason==Verdict.Clean;
        public LessonRun(Lesson job){this.job=job;}
        public static Verdict Check(Entrant e)
        {
            var v=e.car;
            if(e.Guided)return Verdict.Pit;
            if(e.wrongWay||v.GroundSpeed< -3.5f)return Verdict.Reverse;
            if(v.outside==4&&v.airborne==0)return Verdict.Limits;
            if(v.impact>2.3f)return Verdict.Wall;
            switch(e.completed>0?e.previous:e.invalid){
                case Invalid.Limits:return Verdict.Limits;
                case Invalid.Barrier:
                case Invalid.Contact:return Verdict.Wall;
                case Invalid.Reset:return Verdict.Reset;
                case Invalid.Service:return Verdict.Pit;
                default:return Verdict.Running;
            }
        }
        public void Sample(Session race,float from,float timeout)
        {
            if(Done)return;
            var e=race.player;var v=e.car;
            endpoint=v.s;exit=v.Kmh;peak=Max(peak,exit);
            if(firstBrake<0&&v.brake>.1f)firstBrake=Max(0,v.s);
            seconds=job.Lap?(e.completed==0?e.lapTime:e.last):race.time;
            reason=Check(e);
            if(Done)return;
            if(passed<job.gates.Length&&from<job.gates[passed]&&v.s>=job.gates[passed]){
                float d=Lerp(previousLine,v.d,Inverse(from,v.s,job.gates[passed]));
                gap=d-job.GateCentre(race.road,passed);
                if(Abs(gap)>job.HalfWindow){reason=Verdict.Gate;return;}
                passed++;
            }
            previousLine=v.d;
            if(job.Stop){
                if(v.s>job.finish+job.box){reason=Verdict.Overshoot;return;}
                if(v.s>=job.finish&&v.Speed<.09f)reason=Verdict.Clean;
            }else if(job.Lap){
                if(e.completed>0&&e.last>0)reason=Verdict.Clean;
            }else if(v.s>=job.finish&&v.s>from){
                seconds=race.time-Step*Sat((v.s-job.finish)/(v.s-from));
                reason=passed==job.gates.Length?Verdict.Clean:Verdict.Gate;
            }
            if(seconds>timeout||!e.started&&race.time>race.road.ApproachLimit)reason=Verdict.Time;
        }
    }

    // The same 60 Hz stick/trigger sample held for four 240 Hz steps is
    // used for the offline witnesses, demonstrations and reference ghosts.
    // No pose writes, automatic-driver branch or clock retiming.
    public sealed class Instructor
    {
        readonly Driver line;
        readonly ProDriver pro;
        readonly int level;
        readonly float brakeAt;
        float warningAt,cornerSpeed;
        Command held;
        public static Assists Controls=>new Assists{steer=0};
        public static float Skill(int level)=>level==0?.20f:level==1?.64f:1.22f;
        public Instructor(Vehicle v,float skill,float brakeAt=-1,int level=-1)
        {
            this.brakeAt=brakeAt;this.level=level;
            if(level==2&&v.road.ProLine!=null)pro=new ProDriver(v);
            else if(brakeAt<0)line=new Driver(v,skill);
        }
        // A reference run that left the track in this car can try that
        // approach again with an earlier lift. Keep the requested levels and
        // the rest of the lap intact. Only pedal requests are changed.
        public void EarlierLift(float station,float speed)
        {
            if(pro!=null){pro.EarlierLift(station,speed);return;}
            warningAt=station;cornerSpeed=speed;
        }
        void ApproachCorner(Vehicle v)
        {
            float left=warningAt-v.s;
            if(left>235||left< -37)return;
            float span=Smooth((235-left)/74)*Smooth((left+37)/42);
            float target=Sqrt(Sq(cornerSpeed)+4.55f*Max(0,left-38));
            float error=v.GroundSpeed-target;
            held.throttle*=1-span*Sat((error+1.25f)*.79f);
            held.brake=Max(held.brake,span*Clamp(.184f*error,0,.545f));
        }
        static float Stick(float x)
        {
            // Vehicle.Handwheel(x,true) == 34° * (.63*x+.37*x^3)
            float t=x;
            for(int i=0;i<4;i++)t-=(t*(.63f+.37f*t*t)-x)/(.63f+1.11f*t*t);
            return Clamp(t,-1,1);
        }
        public Command Drive(Session race)
        {
            if(race.ticks%4!=0)return held;
            var e=race.player;var v=e.car;
            if(brakeAt>=0){
                float yaw=WrapAngle(v.current.t.Angle-v.yaw);
                held=new Command{steer=Clamp(yaw*1.05f-v.d*.008f-v.yawRate*.15f,-.14f,.14f),
                    throttle=v.s<brakeAt?1:0,brake=v.s>=brakeAt?1:0};
            }else{
                held=pro!=null?pro.Next():line.Race(4*Step,e,race.field);
                if(level==0||level==1){
                    // The stock R34 can run the whole speedway flat. Lift in
                    // the banking at the slower levels instead of stretching
                    // a copy of the quick lap or hard-capping vehicle speed.
                    float lift=level==0?.065f:.016f;
                    if(race.road.Superspeedway){
                        float bank=Abs(race.road.At(v.s+Max(16,v.Speed*.72f)).bank);
                        lift+=Smooth((bank-.13f)/.28f)*(level==0?.39f:.182f);
                    }
                    held.throttle*=1-lift;
                }
                if(cornerSpeed>0)ApproachCorner(v);
            }
            held.steer=Stick(held.steer);held.autoDriver=false;
            held.analog=held.directThrottle=held.directBrake=true;
            return held;
        }
    }
}
