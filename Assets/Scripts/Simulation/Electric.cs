using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Simulation calibration for a rear electric axle. Power is measured
    // at the rotor, not at a fictitious clutch. Battery energy is in joules.
    public struct ElectricAxle
    {
        public const double Capacity=35.5*3600000.0;
        public double joules;
        public float power,regen,requestedRegen,available,torque;
        public float Charge=>Sat((float)(joules/Capacity));
        public float NetKW=>(power-regen)*.001f;
        public void Reset(){
            power=regen=torque=requestedRegen=0;
        }
        public void Run(Vehicle v,float dt,float wheelSpeed){
            var spec=v.spec;
            var a=spec.setup;
            float ratio=spec.ratios[v.gear];
            float omega=wheelSpeed*ratio;
            v.rpm=Abs(omega)*Rpm;
            v.boost=0;v.clutch=1;
            bool forward=ratio>0;
            float governed=forward?(145.4f+a.ecu*5+a.turbo*3)/3.6f:11.11f;
            float taper=1-Smooth((Abs(v.vf)-governed+.64f)/.76f);
            v.limiting=v.rpm>spec.limit||Abs(v.vf)>governed;
            float control=v.shift>0||v.limiting||v.brake>.02f?0:v.throttle;
            if(v.brake>.02f||v.limiting)torque=0;
            float limit=Min(1,Charge*50);
            // Blend in peak torque from rest. The single-speed envelope
            // is calibrated against the 17-inch Advance.
            float launch=.672f+.328f*Smooth(v.rpm/6600);
            float target=spec.Torque(v.rpm)*control*limit*launch*taper;
            float speed=Abs(v.vf);
            float rise=(4.25f+a.flywheel*1.4f)*spec.model.peakTorque;
            torque=Approach(torque,target,dt*(torque<target?rise:4650));
            // Limit axle force from each loaded contact, just as for the
            // engine traction cut. Regeneration remains separately blended.
            if(v.aids.tc>0&&torque>0){
                float cap=0;
                for(int i=2;i<4;i++){
                    var w=v.wheels[i];
                    float force=w.load*v.Grip*(1-.2f*w.wear);
                    cap+=Sqrt(Max(0,Sq(force)-Sq(w.fy)))*w.radius;
                }
                cap*=1.17f-.047f*v.aids.tc;
                float permitted=cap/(Abs(ratio)*.963f);
                if(torque>permitted){torque=permitted;v.tcActive=true;}
            }
            float efficiency=.902f+.011f*a.exhaust;
            // Shaft losses, accessories and low-speed copper loss.
            float drag=Sq(torque/spec.model.peakTorque)*2350;
            power=Max(0,omega*torque);
            joules=System.Math.Max(0,joules-(power/efficiency+drag+427)*dt);
            float output=torque*ratio*.963f;
            v.coupling.Deliver(spec,output,wheelSpeed,wheelSpeed);
            v.wheels[0].drive=v.wheels[1].drive=0;
            float diff=v.coupling.Differential(v,1,output,v.wheels[2].omega-v.wheels[3].omega);
            v.wheels[2].drive=output*.5f-diff;
            v.wheels[3].drive=output*.5f+diff;
            float rate=Sat(a.response*.01f);
            regen=0;
            available=forward&&v.vf>0&&v.handbrake<.01f&&power<.1f?
                (46000+5800*a.intake)*Smooth((speed-1.4f)/6)*Smooth((.999f-Charge)*67):0;
            float lift=1-Smooth(v.requestedThrottle/.145f);
            requestedRegen=Min(available/Max(1,Abs(wheelSpeed)),rate*2.12f*spec.mass*spec.model.radiusR*lift);
        }
        public float Recover(Wheel w,float servicePower,float dt){
            if(available<=0||w.load<90||w.omega<0||servicePower<=0)return 0;
            float part=Min(servicePower,.5f*available);
            regen+=part;
            joules=System.Math.Min(Capacity,joules+part*.806*dt);
            return part;
        }
    }
}
