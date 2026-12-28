using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // QA driver, shared by the numerical bench and the Unity inspection lap.
    // Like a human this can only observe the car and move the controls.
    internal sealed class SlideTestDriver
    {
        readonly int side,delay,period,method;
        readonly float initial,beta,release,approach;
        readonly Command[] queue;
        float prev,throttle=.34f,prevSlip,integral,delta;
        Command cmd;

        internal SlideTestDriver(int side,float initial,float beta,int delay,int period,int method,float release,float approach){
            this.side=side;this.initial=initial;this.beta=beta;this.delay=delay;
            this.period=period;this.method=method;this.release=release;this.approach=approach;
            queue=new Command[delay+1];
        }
        static float StickAngle(Vehicle c,float target){
            float lo=-1,hi=1;
            for(int i=0;i<14;i++){float x=(lo+hi)*.5f;
               if(c.Handwheel(x,true,Abs(c.vf))<target)lo=x;else hi=x;}
            return (lo+hi)*.5f;
        }
        internal Command Sample(Vehicle c,int i){
            var pad=c.road;
            bool circuit=release>0;
            float now=i*Step;
            float angle=-Atan2(c.vr,c.vf)*side;
            float link=circuit?0:Smooth((now-4.1f)/1.30f);
            float exit=circuit?Smooth((c.s-release)/24f):Smooth((now-8.3f)/1.44f);
            float dir=1-2*link;
            float target=beta*Rad*Smooth((now-.31f)/.81f)*dir*(1-exit);
            float vx=c.vf,vy=c.vr*side,r=c.yawRate*side,v=c.Speed;
            float rearSlip=(c.wheels[2].slip+c.wheels[3].slip)*.5f;
            if(i%period==0){
                float dt=period*Step;
                float slope=(angle-prev)/dt;prev=angle;
                float anticipate=delay*Step+dt*.48f;
                float projected=angle+Clamp(slope,-1.65f,1.65f)*anticipate;
                float apex=Clamp(dir*1.6f,-1,1)*(1-exit);
                float radius=Min(1f,8.8f/Max(v,6f));
                if(circuit){
                    // Look through the bend along the velocity vector, as a
                    // driver would when changing line with the throttle.
                    float heading=WrapAngle(c.current.t.Angle-c.velocity.Angle)*side;
                    radius+=Clamp(heading*.92f-c.d*side*.026f+Min(0,initial-approach)*.23f,-.24f,.24f);
                }
                float desired=apex*radius+Clamp(2.85f*(target-projected),-1.22f,1.22f);
                float fd=Atan2(vy+r*c.spec.front,Max(3,vx));
                delta=fd+Rad*Clamp(4.85f*apex+(desired-r)*9.4f-.38f*slope,-9,10)-slope*anticipate*.38f;
                if(now<.42f)delta=Rad*8.7f*Smooth(now*4);
                float slipTarget=.10f+Sq(projected)*1.03f+Clamp(.52f*(target-projected)*dir,-.18f,.23f);
                slipTarget=Lerp(slipTarget,.055f,1-Abs(dir))*(1-exit);
                float predicted=rearSlip+Clamp((rearSlip-prevSlip)*anticipate/dt,-.135f,.135f);prevSlip=rearSlip;
                float error=Clamp(slipTarget-predicted,-.51f,.48f);
                var s=c.spec;
                float gear=Abs(s.ratios[c.gear]);
                float baseT=Clamp(s.mass*9.3f*(1-s.frontFraction)*s.model.radiusR/
                     Max(1,gear*s.transmissionEfficiency*s.Torque(Max(3100,c.rpm))),.29f,1.16f);
                float desiredT=baseT*(.145f+Sin(Abs(target))*.983f)+.087f;
                integral=Clamp(integral+error*dt*.48f,-.13f,.13f);
                float more=Clamp(Abs(target)-Abs(projected),-.20f,.28f);
                float next=Sat(desiredT+integral+(1.52f*error+more*.94f)*baseT);
                throttle=Approach(throttle,next,dt*3.95f);
                if(!circuit&&now>9.55f){delta=-(projected*1.02f+r*.089f);throttle=.102f;}
                if(circuit){
                    if(exit>.45f){
                        var look=pad.At(c.s+12).p-c.position;
                        float aim=WrapAngle(look.Angle-c.yaw)*side;
                        float tracking=Atan2(2*c.spec.model.wheelbase*Sin(aim),Max(6,look.Length));
                        float blend=Smooth((exit-.45f)/.55f);
                        delta=Lerp(delta,tracking-.49f*projected-.096f*r,blend);
                        throttle=Lerp(throttle,.12f,blend);
                    }
                }
                float hb=method==1&&((now>.36f&&now<.59f)||(!circuit&&now>4.76f&&now<4.94f))?1:0;
                float x=StickAngle(c,delta*side);
                cmd=new Command{analog=true,directThrottle=true,steer=Round(x*100f)/100f,throttle=now<.46f?.185f:Round(throttle*100f)*.01f,
                    handbrake=hb,up=now<.05f&&c.gear<2};
            }
            queue[i%queue.Length]=cmd;
            return i>=delay?queue[(i-delay)%queue.Length]:default;
        }
    }
}
