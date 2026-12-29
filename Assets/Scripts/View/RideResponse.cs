using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Driver's head relative to the sprung mass. Input is the displayed
    // suspension pose, so a replay and a live lap share the same surface.
    internal struct RideResponse
    {
        struct Band
        {
            float road,fast;
            internal float Sample(float x,float lo,float hi,bool reset){
                if(reset){road=fast=x;return 0;}
                // Difference of two continuous one-poles. Reject chassis
                // attitude, static ride height and wheel-frequency buzz.
                road+=lo*(x-road);
                fast+=hi*(x-fast);
                return fast-road;
            }
        }
        Band heave,nod,tilt;
        float previousSpeed,previousHit,acceleration,kick,feedback,clock;
        bool ready;
        internal float Lift{get;private set;}
        internal float Fore{get;private set;}
        internal float Pitch{get;private set;}
        internal float Roll{get;private set;}
        internal float Width{get;private set;}
        internal float Rush{get;private set;}
        internal bool Active=>ready;

        internal void Advance(float time,bool snap,int mode,float speed,float fl,float fr,float rl,float rr,float hit){
            if(mode==3){this=default;return;}
            float dt=time-clock;
            snap|=!ready||dt<0||dt>.145f;
            if(!snap&&dt==0)return;
            clock=time;ready=true;
            float lo=snap?1:1-Exp(-7.65f*dt);
            float hi=snap?1:1-Exp(-36f*dt);
            float y=heave.Sample((fl+fr+rl+rr)*.25f,lo,hi,snap);
            float p=nod.Sample((fl+fr-rl-rr)*.25f,lo,hi,snap);
            float r=tilt.Sample((fr+rr-fl-rl)*.25f,lo,hi,snap);
            if(snap){
                acceleration=kick=feedback=0;
            }else{
                float g=Clamp((speed-previousSpeed)/(G*dt),-1.28f,.82f);
                acceleration+=(1-Exp(-10.5f*dt))*(g-acceleration);
                // A change in impact speed excites a single short impulse.
                // Sustained contact and a paused replay generate no noise.
                kick=Min(1,kick+Max(0,hit-previousHit)*.115f)*Exp(-dt*19);
                feedback+=(1-Exp(-dt*34))*(kick-feedback);
            }
            previousHit=hit;previousSpeed=speed;
            float amount=mode==1?.48f:mode==2?1.39f:1;
            float move=Smooth((speed-.9f)/6);
            float gForce=move*acceleration;
            Lift=amount*Clamp(.78f*y*move+.004f*gForce-.016f*feedback,-.024f,.024f);
            Fore=amount*Clamp(-.017f*gForce+.023f*feedback,-.019f,.03f);
            Pitch=amount*Clamp(move*9.6f*p-.276f*gForce+.64f*feedback,-.475f,.64f);
            Roll=amount*Clamp(move*11.3f*r,-.43f,.43f);
            Rush=Smooth((speed-11f)/62f);
            Width=amount*(2.37f*Rush+.32f*gForce);
        }
    }
}
