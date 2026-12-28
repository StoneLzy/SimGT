using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    public sealed partial class Setup
    {
        // Offset zero preserves the production suspension and driver profile.
        // Steering geometry, differential ramps and driver aids are independent.
        public int rack,clutchLsd;
        public bool driftControls;
        public bool CanAngleKit=>Model.All[car].drive==Drive.FR&&!Model.All[car].Competition;
        public void NormaliseRack(){
            if(!CanAngleKit){rack=clutchLsd=0;driftControls=false;return;}
            rack=Limit(rack,0,2);
            clutchLsd=Limit(clutchLsd,0,2);
        }
        public float LockDegrees=>rack==2?52:rack==1?44:34;
        internal float Ackermann=>rack==2?.15f:rack==1?.39f:.76f;
        public bool SameRack(Setup b)=>rack==b.rack&&clutchLsd==b.clutchLsd&&driftControls==b.driftControls;
        public static Assists Sideways(bool automatic=true)=>new Assists{
            automatic=automatic,abs=true,tc=0,stability=0,steer=1,corner=0,slowing=0
        };
    }

    // All corrections stop at the steering rack. Tyre forces and the car's
    // angular momentum determine whether the driver catches or loses a slide.
    internal static class DriftSteering
    {
        public static float Aim(Vehicle car,float input,bool analog,float limit){
            float front=car.vr+car.yawRate*car.spec.front;
            float travel=Atan2(front,Max(4,car.vf));
            float speed=Smooth((car.vf-3)*.18f);
            int level=car.aids.steer;
            if(analog)input*=.57f+.43f*input*input;
            if(level==0)return input*limit;
            float caster=level==1?.56f:level==2?.78f:.96f;
            // Gentle near centre, but the driver can still reach BOTH stops
            // at any road speed. Moderate trail feedback as the tyres slide.
            float slip=Abs(travel)*speed;
            float centre=travel*caster*speed*Smooth(slip/.155f);
            float driver=input*limit;
            return driver+Clamp(centre,-limit,limit)*(1-Abs(input));
        }
        public static float Rate(float angle,float rack,bool analog){
            // A lightly loaded handwheel can unwind faster than it winds on.
            float rate=analog?3.96f:2.16f;
            if(Abs(angle)<Abs(rack)||angle*rack<0)rate*=1.39f;
            return rate;
        }
    }
}
