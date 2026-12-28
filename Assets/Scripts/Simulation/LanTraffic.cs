#if SIMGT_ONLINE
using System;
using static SimGT.SMath;

namespace SimGT
{
    // Guest-side presentation only. Snapshots, result ordering and the
    // driver's local simulation never inherit a correction from this class.
    internal sealed class LanTraffic
    {
        internal struct Pose
        {
            internal V2 position,velocity;
            internal float yaw,omega;
            internal static Pose Between(Pose a,Pose b,float duration,float u){
                // Match speed at both ends of the interval. Folding a recovery
                // or a discontinuity through the spline makes cars fly.
                V2 chord=b.position-a.position;
                V2 mismatch=chord-(a.velocity+b.velocity)*(.5f*duration);
                if(mismatch.Sq>9||duration>.28f)return b;
                float ease=u*u*(3-2*u);
                float early=duration*u*(1-u)*(1-u),late=-duration*u*u*(1-u);
                return new Pose{
                    position=a.position+chord*ease+a.velocity*early+b.velocity*late,
                    velocity=a.velocity+(b.velocity-a.velocity)*u,
                    yaw=WrapAngle(a.yaw+WrapAngle(b.yaw-a.yaw)*ease+a.omega*early+b.omega*late),
                    omega=Lerp(a.omega,b.omega,u)
                };
            }
            internal Pose Forward(Pose prior,float interval,float lead){
                if(lead<=0)return this;
                var v=this;
                // Bounded extrapolation only. In particular, do not integrate
                // an impact as if it were sustained acceleration.
                float t=MathF.Min(lead,.23f);
                V2 accel=velocity.Right*Clamp(omega,-1.5f,1.5f);
                if(interval>.002f&&interval<.2f){
                    V2 observed=(velocity-prior.velocity)/interval;
                    if(observed.Sq<27*27)accel=observed;
                    else accel=default;
                }
                if(accel.Sq>22*22)accel=accel.Unit*22;
                v.position+=(velocity+accel*(.5f*t))*t;
                v.velocity+=accel*t;
                v.yaw=WrapAngle(yaw+Clamp(omega*t,-.45f,.45f));
                return v;
            }
        }

        struct Car
        {
            internal bool ready;
            internal Pose display;
            internal float proximity;
            internal void Follow(Pose target,float dt){
                if(!ready){display=target;ready=true;return;}
                var pos=display.position+(display.velocity+target.velocity)*(.5f*dt);
                float angle=display.yaw+(display.omega+target.omega)*(.5f*dt);
                var delta=target.position-pos;
                float turn=WrapAngle(target.yaw-angle);
                if(delta.Sq>100||Math.Abs(turn)>1.4f||dt>.2f){
                    display=target;return;
                }
                float follow=1-MathF.Exp(-dt*10);
                // Carry velocity between packets, blend only the residual.
                // Limit catches after a burst of delayed data.
                float amount=MathF.Min(follow,dt*(4+delta.Length)/MathF.Max(.001f,delta.Length));
                target.position=pos+delta*amount;
                target.yaw=WrapAngle(angle+Clamp(turn*follow,-dt*1.8f,dt*1.8f));
                display=target;
            }
        }

        readonly Car[] cars=new Car[LanRoom.Seats+LanRoom.MaxBots];
        int lastSerial;
        double lastArrival;
        float nearTime,farTime,spacing,noise,previousTime;
        internal void Reset(){
            Array.Clear(cars,0,cars.Length);
            lastSerial=0;lastArrival=0;
            spacing=.0333f;noise=farTime=nearTime=previousTime=0;
        }
        static float Clock(float previous,float target,float dt,bool reset){
            float next=previous+dt;
            if(reset||MathF.Abs(next-target)>.30f)return target;
            return next+Clamp((target-next)*dt*3,-dt*.04f,dt*.04f);
        }
        void Advance(LanSnapshot current,float lead,float dt){
            bool first=lastSerial==0;
            if(lastSerial!=current.serial){
                if(!first){
                    float step=current.time-previousTime;
                    if(step>.001f&&step<.25f){
                        float drift=MathF.Abs((float)(current.arrived-lastArrival)-step);
                        noise=Lerp(noise,MathF.Min(drift,.10f),drift>noise?.22f:.055f);
                        spacing=Lerp(spacing,Clamp(step,.016f,.0667f),.08f);
                    }
                }
                previousTime=current.time;lastArrival=current.arrived;lastSerial=current.serial;
                farTime=Clock(farTime,current.time-Clamp(1.65f*spacing+noise*2,.035f,.135f),
                    dt,first);
            }else farTime+=dt;
            nearTime=Clock(nearTime,current.time+lead,dt,first);
        }

        internal void Draw(Session race,LanRoom room,LanSnapshot current,float dt,float lead,V2 offset,float heading){
            if(current.countdown>0||race.Classified)return;
            Advance(current,lead,dt);
            var own=race.player.car;
            V2 anchor=own.Mid+offset;
            for(int i=1;i<race.field.Length;i++){
                int k=room.Index(i);
                ref Car state=ref cars[i];
                if(room.Gone(k)){state=default;continue;}
                var car=race.field[i].car;
                float distance=(car.Mid-anchor).Length;
                float weight=1-Smooth((distance-30)/105);
                state.proximity=state.ready?Approach(state.proximity,weight,dt*1.2f):weight;
                float sample=Lerp(farTime,nearTime,state.proximity);
                Pose target=room.MotionAt(k,sample);
                state.Follow(target,dt);
                float old=car.current.Elevation(car.d);
                car.position=state.display.position;
                car.yaw=state.display.yaw;
                car.velocity=state.display.velocity;
                car.yawRate=state.display.omega;
                car.vf=car.velocity.Dot(car.Forward);car.vr=car.velocity.Dot(car.Right);
                // A confirmed collision can be one round trip behind the
                // local driver's pose. Never report a speculative impact.
                if(!race.player.done&&!race.field[i].done&&distance<18){
                    V2 move=Contacts.DisplaySeparation(own,anchor,heading,car);
                    car.position+=move;state.display.position+=move;
                }
                car.s=race.road.Project(car.position,car.s,out car.d,out car.current);
                float rise=car.current.Elevation(car.d)-old;
                car.height+=rise;
                float phase=Clamp(sample-race.time,-.15f,.23f);
                foreach(var wheel in car.wheels){
                    wheel.y+=rise;wheel.angle=WrapAngle(wheel.angle+wheel.omega*phase);
                }
            }
        }
    }
}
#endif
