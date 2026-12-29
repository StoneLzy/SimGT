using System;

namespace SimGT
{
    // Display-space metres. No session state, steering, or collision response is
    // modified. The same calculation can follow a network interpolant or a tape.
    internal struct PassingEnvelope
    {
        internal readonly float x,y,z,fwX,fwZ,side,end,halfHeight,speed;
        float vx,vy,vz,turn,precision;
        internal readonly bool present;

        internal PassingEnvelope(float x,float y,float z,float yaw,float width,float length,float height,float speed){
            this.x=x;this.y=y+height*.5f;this.z=z;
            fwX=MathF.Sin(yaw);fwZ=MathF.Cos(yaw);
            side=width*.5f;end=length*.5f;halfHeight=height*.5f;
            this.speed=speed;present=true;
            vx=speed*fwX;vz=speed*fwZ;vy=turn=precision=0;
        }

        internal bool Travel(in PassingEnvelope before,float seconds){
            if(!before.present||!present)return true;
            float dx=x-before.x,dy=y-before.y,dz=z-before.z;
            if(seconds<=.00001f||seconds>.21f)return true;
            float max=1.4f+seconds*126;
            if(dx*dx+dy*dy+dz*dz>max*max||fwX*before.fwX+fwZ*before.fwZ<.64f)return true;
            // Actual, not nominal speed: a spinning or reversing car can
            // move directly sideways even though it points along the road.
            vx=dx/seconds;vy=dy/seconds;vz=dz/seconds;
            turn=(fwX*before.fwZ-fwZ*before.fwX)/seconds;
            // Velocity magnifies float-position quantisation at 144+ Hz,
            // especially on long routes several kilometres from the origin.
            // Blend only sub-12-ms deltas and scale the minimum predictive
            // approach to the remaining measurement error. Never suppress
            // actual overlap, even at walking speed.
            float weight=before.precision>0?MathF.Min(1,seconds/.012f):1;
            vx=before.vx+(vx-before.vx)*weight;
            vy=before.vy+(vy-before.vy)*weight;
            vz=before.vz+(vz-before.vz)*weight;
            turn=before.turn+(turn-before.turn)*weight;
            precision=MathF.Max(1,MathF.Max(MathF.Abs(x),MathF.Abs(z)))*1.12e-7f*weight/seconds;
            return false;
        }

        // Support distance of a rounded rectangle along a unit horizontal
        // axis. Short bumper corners should not predict a side-swipe when
        // two cars simply pass the opposite ends of a kerb.
        float Radius(float ax,float az){
            const float corner=.18f;
            return (side-corner)*MathF.Abs(fwZ*ax-fwX*az)
                +(end-corner)*MathF.Abs(fwX*ax+fwZ*az)+corner;
        }

        struct Window
        {
            internal float start,stop,clearance;
            internal bool Axis(float gap,float rate,float size){
                float edge=MathF.Abs(gap)-size;
                clearance=MathF.Max(clearance,edge);
                if(MathF.Abs(rate)<.025f)return edge<=0;
                float front=gap*(rate>0?-1:1);
                float inv=1/MathF.Abs(rate);
                start=MathF.Max(start,(front-size)*inv);
                stop=MathF.Min(stop,(front+size)*inv);
                return start<=stop;
            }
        }

        internal float Risk(in PassingEnvelope b){
            if(!present||!b.present)return 0;
            float dx=b.x-x,dy=b.y-y,dz=b.z-z;
            // Includes splitters, tall prototypes and low roadsters on
            // different decks. Never bridge a jump or a flyover in plan.
            if(dx*dx+dz*dz>225||MathF.Abs(dy)>halfHeight+b.halfHeight+.18f)return 0;
            float dxdt=b.vx-vx,dzdt=b.vz-vz;
            // The separation vector itself rotates through a bend. Remove
            // common yaw so equal-speed cars in adjacent lanes stay solid.
            if(turn*b.turn>0){
                float omega=MathF.Min(MathF.Abs(turn),MathF.Abs(b.turn))*(turn>0?1:-1);
                dxdt-=omega*dz;dzdt+=omega*dx;
            }
            var window=new Window{start=0,stop=.235f,clearance=-10};
            if(!window.Axis(dy,b.vy-vy,halfHeight+b.halfHeight+.085f))return 0;
            for(int i=0;i<8;i++){
                float a=i<4?fwX:b.fwX,c=i<4?fwZ:b.fwZ;
                float ax,az;
                switch(i&3){
                    case 0:ax=c;az=-a;break;
                    case 1:ax=a;az=c;break;
                    case 2:ax=(a+c)*.70710678f;az=(c-a)*.70710678f;break;
                    default:ax=(a-c)*.70710678f;az=(c+a)*.70710678f;break;
                }
                if(!window.Axis(dx*ax+dz*az,dxdt*ax+dzdt*az,Radius(ax,az)+b.Radius(ax,az)))return 0;
            }
            // Tight side-by-side or bumper-to-bumper traffic is opaque
            // unless the swept intervals intersect at one common instant.
            if(window.clearance>0){
                if(window.clearance>8f||window.start<=0)return 0;
                float speed=window.clearance/window.start;
                if(speed<MathF.Max(.115f,precision+b.precision))return 0;
                float time=Smooth((.235f-window.start)/.184f);
                return .774f*time*Smooth((8-window.clearance)/4.5f);
            }
            return .774f+.108f*Smooth(-window.clearance/.56f);
        }

        static float Smooth(float f){f=MathF.Max(0,MathF.Min(1,f));return f*f*(3-2*f);}

        internal struct Fade
        {
            internal float amount;
            float hold;
            internal void Step(float wanted,float dt,bool snap){
                if(snap){amount=wanted;hold=0;return;}
                if(dt<=0)return;
                // Attack is fast enough even for crossing the full width in
                // one frame. Release has a short guard against edge jitter.
                if(wanted>=amount){
                    amount+=MathF.Min(wanted-amount,dt*13.5f);
                    hold=amount>.15f?.061f:0;
                }else{
                    hold=MathF.Max(0,hold-dt);
                    if(hold<=0)amount=MathF.Max(wanted,amount-dt*(1.65f+2.3f*amount));
                }
                if(amount<.002f)amount=0;
            }
        }
    }
}
