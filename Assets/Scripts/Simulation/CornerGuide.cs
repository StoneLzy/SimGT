using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    public sealed partial class Session
    {
        // Driving tests can disable path and speed guidance without altering
        // the driver's stored preference or the car's mechanical aids.
        public bool guidanceLocked;
        public float TurnAssist=>guide.trim;
        public float BrakeAssist=>guide.extraBrake;
        public float LiftAssist=>guide.cut;
        struct Guide
        {
            public int next,corner,slowing,settling;
            public float rack,curve,trim,follow;
            public float targetBrake,targetLift,brake,lift,extraBrake,cut;
            public float released,authority;
            public bool pressing,overridePedal;
        }
        Guide guide;

        static float GripScale(float grip,float reference)=>Sqrt(Clamp(grip/Max(.2f,reference),.38f,1.55f));
        internal float LineGrip=>GripScale(Max(.2f,Pace.Estimate(player.car)),player.ai.pace.estimate);
        // A falling speed envelope or a turn can call for braking. A
        // constant speed at the rev limiter must never turn a straight red.
        static float BrakeZone(float here,float next,float curve,float speed){
            float falling=Smooth((here-next)/1.6f);
            float corner=Smooth((Abs(curve)*Sq(speed)/G-.08f)*3);
            return Max(falling,corner);
        }
        internal float LineTarget(float station,float speed,float gripScale,out float zone){
            var pace=player.ai.pace;
            float here=pace.At(station);
            float next=pace.At(station+speed*.52f);
            float curve=road.nodes[road.Index((int)Floor(station))].lineK;
            zone=BrakeZone(here,next,curve,speed);
            return here*gripScale;
        }

        bool NearPit(Vehicle v,float speed){
            float s=road.Signed(v.s);
            if(player.service==Service.Booked&&s>road.entry-Max(38,speed*1.6f)&&s<=road.entryDivider)return true;
            return s>=road.entryOpen-speed*.96f&&s<=road.entryDivider
                &&v.d*road.side>v.current.width-2.65f;
        }

        // Re-use the racing line's backwards braking pass. Evaluate grip at
        // the player's actual tread temperature, water depth and wear even
        // between pit stops. Sampling a short distance ahead also pays for
        // pedal slew and reaction time. Never impose a speed limit on a
        // straight simply because a gearbox has reached its design speed.
        void PlanSpeed(Vehicle v,float speed,float risk){
            var pace=player.ai.pace;
            int level=guide.slowing;
            float grip=Max(.2f,Pace.Estimate(v));
            float ratio=GripScale(grip,pace.estimate);
            float lead=speed*(.145f+.073f*level+.1f*v.flood);
            float there=pace.At(v.s+lead),later=pace.At(v.s+lead+speed*.52f);
            float active=BrakeZone(there,later,guide.curve,speed);
            float excess=speed-there*ratio;
            float pressure=Max(active*Smooth((excess+.72f)/3.5f),risk);
            guide.targetLift=Max(active*Smooth((excess+2.3f)/2.55f),risk);
            guide.targetBrake=0;
            if(level==1){guide.targetLift*=.72f;return;}
            // Reserve lateral force for the turn. Assist sets a floor on
            // driver demand but cannot take away a firmer manual brake.
            float friction=grip*G;
            float lateral=Sat(Abs(v.lateralG)/grip);
            float available=friction*Sqrt(Max(.08f,1-Sq(lateral)));
            float ceiling=Min((level==2?.29f:.48f)*G,.64f*available);
            float decel=v.spec.braking/(v.Mass*v.spec.model.radius);
            guide.targetBrake=pressure*Min(.47f,ceiling/Max(1,decel));
        }

        // Follow the bend at the player's current lane offset. Avoid chasing
        // the ideal line through a car being passed. With no steering input
        // there is no turn-in, even with maximum assistance.
        void PlanGuide(Vehicle v,float speed){
            guide.next=ticks+8; // 30 Hz preview, 240 Hz steering and pedals.
            float risk=0;
            bool alongside=false;
            if(!noContact)foreach(var q in field){
                if(q==player||q.Guided||q.done||q.cooldown>0)continue;
                Vehicle other=q.car;
                float gap=road.Signed(other.s-v.s);
                if(gap< -7||gap>62)continue;
                float width=.5f*(v.spec.fit.width+other.spec.fit.width);
                float length=.5f*(v.spec.model.length+other.spec.model.length);
                float lateral=other.d-v.d;
                if(Abs(gap)<length+1.8f&&Abs(lateral)<width+1.4f)alongside=true;
                if(guide.slowing<3||gap<=length*.82f||Abs(lateral)>width)continue;
                float closing=speed-other.GroundSpeed;
                if(closing<=1.4f)continue;
                float ttc=(gap-length)/closing;
                float drift=other.velocity.Dot(other.current.t.Right)-v.velocity.Dot(v.current.t.Right);
                float clearance=Max(Abs(lateral),Abs(lateral+drift*Clamp(ttc,0,.42f)));
                risk=Max(risk,Smooth((width-clearance)/.85f)*Smooth((1.4f-ttc)/.84f)*Smooth((closing-1.4f)/3));
            }
            float look=Clamp(4.4f+.5f*speed,7.8f,34);
            var future=road.At(v.s+look);
            guide.curve=.5f*(v.current.k+future.k);
            if(guide.corner>0){
                float room=Max(.45f,future.width-v.spec.fit.width*.62f);
                var aim=future.Point(Clamp(v.d,-room,room))-v.position;
                float curvature=2*v.Forward.Cross(aim)/Max(10,aim.Sq);
                float load=Clamp((guide.curve*Sq(speed)/G-v.current.bank)/Max(.32f,v.Grip),-1,1);
                float rack=Atan(curvature*v.spec.model.wheelbase)+.026f*load
                          +.041f*Clamp(guide.curve*speed-v.yawRate,-.5f,.5f);
                // Reducing excessive lock is allowed, choosing the opposite
                // direction on the driver's behalf is not.
                guide.rack=alongside?0:Sign(guide.curve)*Max(.0001f,Sign(guide.curve)*rack);
            }
            if(guide.slowing>0)PlanSpeed(v,speed,risk);
        }

        void AssistTurn(ref Command cmd,Vehicle v){
            float hand=v.Handwheel(Clamp(cmd.steer,-1,1),cmd.analog,Abs(v.vf));
            if(guide.curve*cmd.steer>0&&Abs(cmd.steer)>.025f)guide.follow=1;
            else guide.follow=Max(0,guide.follow-Step*4.4f);
            bool fighting=cmd.steer*guide.curve<0||guide.rack*guide.curve<=0||cmd.analog&&Abs(cmd.steer)>=.87f;
            if(fighting||guide.follow==0){guide.trim=0;return;}
            float level=guide.corner;
            float weight=Smooth((Abs(guide.curve)-.0007f)*480)*guide.follow;
            if(cmd.analog)weight*=1-Smooth((Abs(cmd.steer)-.52f)/.35f);
            float limit=(.005f+.010f*level)*weight;
            float request=Clamp((guide.rack-hand)*(.172f*level)*weight,-limit,limit);
            guide.trim=Approach(guide.trim,request*guide.authority,Step*.255f);
            float permitted=.035f*guide.authority;
            guide.trim=Clamp(guide.trim,-permitted,permitted);
            if((hand+guide.trim)*guide.curve<0)guide.trim=-hand;
            cmd.cornerTrim=guide.trim;
        }

        void AssistSpeed(ref Command cmd){
            // Lift and re-apply full throttle to commit to a pass. Re-arm
            // when the driver releases the pedal or clears the braking zone.
            bool active=Max(guide.lift,guide.targetLift)>.1f;
            guide.released=Max(0,guide.released-Step);
            if(!active){guide.pressing=guide.overridePedal=false;guide.released=0;}
            else if(cmd.throttle<.14f){
                if(guide.pressing)guide.released=.54f;
                guide.pressing=guide.overridePedal=false;
            }else if(cmd.throttle>.42f){
                guide.pressing=true;
                if(cmd.throttle>.93f&&guide.released>0)guide.overridePedal=true;
            }
            if(guide.overridePedal){
                guide.brake=guide.lift=guide.extraBrake=guide.cut=0;
                return;
            }
            guide.brake=Approach(guide.brake,guide.targetBrake,Step*(guide.targetBrake>guide.brake?1.95f:3.1f));
            guide.lift=Approach(guide.lift,guide.targetLift,Step*6.7f);
            float pressure=guide.brake*guide.authority;
            guide.extraBrake=Max(0,pressure-cmd.brake);
            guide.cut=cmd.throttle*Max(guide.lift,Smooth(guide.brake/.08f))*guide.authority;
            cmd.brake=Max(cmd.brake,pressure);
            cmd.throttle-=guide.cut;
        }

        // The rear axle can already be rotating out of line while the centre
        // of mass is travelling straight. Fade both path and speed control
        // from four to eight degrees of rear slip, then discard their state.
        bool YieldToSlide(Vehicle v,float handbrake){
            const int settleTicks=(int)(.25f/Step+.5f);
            const float aligned=.069927f,sliding=.140541f; // tan(4°), tan(8°)
            float rear=Abs(v.vr-v.yawRate*v.spec.rear)/v.vf;
            if(handbrake>.02f||v.handbrake>.02f||rear>=sliding||Abs(v.vr)>v.vf*.25f){
                guide=new Guide{settling=settleTicks};
                return true;
            }
            // A flick through zero when changing direction is not a
            // recovery. Require a continuous settled interval, then ramp
            // back in from zero using a fresh preview of the bend.
            if(guide.settling>0){
                if(rear>aligned||Abs(v.vr)>v.vf*sliding)guide.settling=settleTicks;
                else guide.settling--;
                return true;
            }
            guide.authority=Min(guide.authority+Step*4,1-Smooth((rear-aligned)/(sliding-aligned)));
            return false;
        }

        Command ApplyGuidance(Command cmd){
            Vehicle v=player.car;
            int turn=v.aids.corner,slow=v.aids.slowing;
            if(turn+slow==0&&guide.next==0&&guide.settling==0)return cmd;
            float speed=v.GroundSpeed;
            if(turn+slow==0||guidanceLocked||!player.Human||cmd.autoDriver||
               player.cooldown>0||player.wrongWay||v.gear==0||v.vf<5||speed<5||v.outside>=3||
               v.airborne>0||v.impact>1||NearPit(v,speed)){
                guide=default;return cmd;
            }
            if(turn!=guide.corner||slow!=guide.slowing)
                guide=new Guide{corner=turn,slowing=slow,settling=guide.settling,authority=guide.settling>0?0:1};
            if(YieldToSlide(v,cmd.handbrake))return cmd;
            if(ticks>=guide.next)PlanGuide(v,speed);
            if(turn>0)AssistTurn(ref cmd,v);
            if(slow>0)AssistSpeed(ref cmd);
            return cmd;
        }
    }
}
