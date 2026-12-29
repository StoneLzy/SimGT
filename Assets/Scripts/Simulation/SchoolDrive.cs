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
        V2 priorCentre;
        bool hasCentre;
        public bool Done=>reason!=Verdict.Running;
        public bool Valid=>reason==Verdict.Clean;
        readonly float[] splits;
        public LessonRun(Lesson job)
        {
            this.job=job;
            splits=job.review.Length==0?Array.Empty<float>():new float[job.review.Length];
        }
        internal float Interval(int index)=>splits[index]-(index==0?0:splits[index-1]);
        // Compare each interval, not the accumulated delay on reaching a
        // gate. The visible lead/sector reset of a ghost never enters this.
        public bool LargestLoss(GuideTrace guide,out int section,out float secondsLost)
        {
            section=-1;secondsLost=0;
            var other=guide?.Witness;
            if(!Valid||other==null||other.job!=job)return false;
            for(int i=0;i<splits.Length;i++){
                float loss=Interval(i)-other.Interval(i);
                if(loss>secondsLost){secondsLost=loss;section=i;}
            }
            return secondsLost>=.025f;
        }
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
            if(passed<job.gates.Length){
                // Intersect the rendered car centre with the actual segment
                // drawn by StudyMarks. Wheel/kerb contact is judged separately.
                int gate=job.gates[passed];
                V2 centre=v.Mid;
                if(from<gate+2&&v.s>=gate-2){
                    var sample=race.road.nodes[gate];
                    var right=sample.t.Right;
                    float before=(priorCentre-sample.p).Dot(sample.t);
                    float after=(centre-sample.p).Dot(sample.t);
                    if(hasCentre?before<0&&after>=0:from<gate&&v.s>=gate){
                        float fraction=hasCentre?Inverse(before,after,0):1;
                        V2 hit=hasCentre?priorCentre+(centre-priorCentre)*fraction:centre;
                        gap=(hit-sample.p).Dot(right)-job.GateCentre(race.road,passed);
                        if(Abs(gap)>job.HalfWindow+.001f){reason=Verdict.Gate;return;}
                        if(splits.Length>0)splits[passed]=seconds-Step*(1-fraction);
                        passed++;
                    }
                }
                priorCentre=centre;hasCentre=true;
            }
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
            if(Valid&&splits.Length>0){
                if(job.Lap){splits[0]=e.split1;splits[1]=e.split1+e.split2;}
                splits[splits.Length-1]=seconds;
            }
        }
    }

    // Coaching parameters are requests to the normal driver controls. They
    // never change the engine, brakes, tyre model, timing or track limits.
    internal readonly struct Coaching
    {
        internal readonly Lesson task;
        internal readonly float route,lateral,braking,pickup;
        internal Coaching(Lesson task,float route,float lateral,float braking,float pickup)
        {
            this.task=task;this.route=route;this.lateral=lateral;this.braking=braking;this.pickup=pickup;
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
        readonly Coaching coaching;
        Command held;
        public static Assists Controls=>new Assists{steer=0};
        public static float Skill(int level)=>level==0?.20f:level==1?.64f:1.22f;
        public Instructor(Vehicle v,float skill,float brakeAt=-1,int level=-1)
            :this(v,skill,brakeAt,level,default){}
        internal Instructor(Vehicle v,float skill,float brakeAt,int level,Coaching coaching)
        {
            this.coaching=coaching;
            this.brakeAt=brakeAt;this.level=level;
            if((level==2||coaching.task!=null&&coaching.route>=0)&&v.road.ProLine!=null)pro=new ProDriver(v,coaching);
            else if(brakeAt<0)line=new Driver(v,skill);
        }
        // A reference run that left the track in this car can try that
        // approach again with an earlier lift. Keep the requested levels and
        // the rest of the lap intact. No pose or clock corrections.
        public void EarlierLift(float station,float speed,float previousAt=0,float previousSpeed=0)
        {
            if(pro!=null){pro.EarlierLift(station,speed,previousAt,previousSpeed);return;}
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
        // Open the throttle as steering lock comes off. In an isolated
        // timed section there is no traffic to reserve space for. A car
        // still carrying rear slip or heading out of bounds must wait.
        void ExitPedal(Vehicle v){
            float speed=Max(0,v.vf);
            float travel=Clamp(speed*.64f,8,53);
            float slip=Abs(Atan2(v.vr-v.yawRate*v.spec.rear,Max(6,speed)));
            float load=Abs(v.lateralG)/Max(.42f,v.Grip*(1+.50f*speed*speed*v.spec.clA/v.Mass/G));
            float bend=Max(Abs(v.current.lineK),Abs(v.road.At(v.s+travel).lineK))*speed*speed/Max(4.6f,v.Grip*G);
            float reserve=1-Smooth((slip-.044f)/.06f);
            float clear=(1-Smooth((Max(load,bend)-.29f)/.39f))*reserve;
            float exposure=Smooth((Abs(v.d)-v.current.width+.74f)/.86f);
            reserve*=1-.72f*exposure;
            float left=coaching.task.Lap?9999:coaching.task.finish-v.s;
            float through=Smooth(1-left/Max(5,speed*.74f))*reserve;
            if(held.brake>.022f&&through<.58f){held.throttle=0;return;}
            if(through>.58f)held.brake=0;
            float request=Sat(held.throttle*coaching.pickup);
            float attack=Smooth((coaching.pickup-1.04f)*1.21f);
            float outOfBend=reserve*Smooth((held.throttle-.028f)*3.86f)*(1-Smooth((load-.61f)/.54f));
            float commit=Max(clear*Smooth(held.throttle*5),Max(through,outOfBend*attack));
            if(v.s<coaching.task.start+6&&speed<9)commit=1;
            if(held.brake<=.022f){
                held.brake=0;
                held.throttle=Lerp(request,1,commit);
            }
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
                if(coaching.task!=null)ExitPedal(v);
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
