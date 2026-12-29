using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // 2013 LMP1 front motor-generator. Energy in J, shaft power in W.
    // The regulations cap energy between braking events. Flywheel capacity,
    // losses, control ramps and the initial charge are calibration choices.
    // On circuits without ACO zones use a continuous >1 g, >=1 s stop.
    public partial struct Kers
    {
        public const float Capacity=500000,MaxPower=160000,Threshold=120/3.6f;
        public const float ChargeEfficiency=.789f,DriveEfficiency=.908f;
        // 2017 8 MJ category. The energy budget is scaled for non-Le Mans
        // circuits. Battery window, hub torque and turbine are estimates.
        public const float Battery=3600000,MaxMGU=294000,MaxHub=1720;
        public bool lapLimited;
        public float allowance,exhaust;
        public float Window=>capacity>0?capacity:lapLimited?Battery:Capacity;
        public float Power=>motor>0?motor:lapLimited?MaxMGU:MaxPower;
        public float LimitJ=>lapLimited?allowance:Window;
        public float RemainingBudget=>Sat(1-delivered/LimitJ);
        public float energy,delivered,assist,recovered;
        public int zones;
        public float Fill=>energy/Window;
        public float Available=>Min(LimitJ-delivered,energy*DriveEfficiency);
        public float Display=> (assist-recovered-exhaust)/1000;
        internal float brakingTime,demand;
        float capacity,motor;
        public void Start(bool lap=false,float length=13629){
            this=default;
            lapLimited=lap;
            allowance=lap?8000000*Max(1,length)*(1.55f/13629f):Capacity;
            energy=Window*.81f;
        }
        public void CrossLine(){
            if(lapLimited){delivered=0;zones++;}
        }
        // Heat recovery from combustion is independent of the front generator.
        // Only admit power with the turbo spooled and the driveline loaded.
        public void Turbine(float heatProxy,float boost,float clutch,float dt){
            if(!lapLimited||dt<=0||boost<.1f||clutch<=.3f||heatProxy<=0){exhaust=0;return;}
            float convertible=Min(49500,heatProxy*.115f)*Smooth((boost-.12f)*1.25f);
            exhaust=Min(convertible,Max(0,(Window-energy)/dt));
            energy=Min(Window,energy+exhaust*dt);
        }
        public void Disengage(){
            demand=assist=recovered=exhaust=brakingTime=0;
        }
        public float Apply(Vehicle v,float omega,float dt){
            assist=recovered=exhaust=0;
            if(!lapLimited&&v.brake>.1f&&v.longitudinalG< -1&&v.handbrake<.05f&&v.vf>0){
                if(brakingTime<1){
                    brakingTime+=dt;
                    if(brakingTime>=1){delivered=0;zones++;}
                }
            }else brakingTime=0;
            var a=v.spec.setup;
            float onset=lapLimited?3f:Threshold;
            if(v.vf<=onset||v.gear<1||v.brake>.015f||v.handbrake>.015f||omega<5||
                v.wheels[0].load<90||v.wheels[1].load<90||Available<.01f){
                demand=0;
                return 0;
            }
            float pedal=Smooth((v.throttle-.21f)/.712f);
            float response=Sat(.01f*a.response);
            float request=pedal*Smooth((v.vf-onset)*(lapLimited?.103f:.58f));
            if(a.centre==0){
                // Cut deployment through tight bends to leave side force for steering.
                request*=1-(.74f-.53f*response)*Smooth((Abs(v.lateralG)-.53f)*.91f);
                request*=Min(1,.61f+.79f*response);
            }
            demand=Approach(demand,request,dt*(request<demand?22:a.centre!=0?7:2.5f+7*response));
            var left=v.wheels[0];var right=v.wheels[1];
            float keep=1-Smooth((Max(left.slip,right.slip)-.053f)/.132f);
            float watts=lapLimited?Min(Power,MaxHub*omega):Power;
            float power=Min(watts*Min(demand,request)*keep,Max(0,Available/dt));
            // Explicit setting limits electric share without connecting the
            // two axles mechanically. No power at rest or in reverse.
            if(a.centre!=0){
                float cap=Clamp(.01f*a.driveSplit,.05f,.75f);
                power=Min(power,Max(0,v.coupling.rearTorque)*omega*cap/(1-cap));
            }
            assist=Max(0,power);
            float work=assist*dt;
            delivered=Min(LimitJ,delivered+work);
            energy=Max(0,energy-work/DriveEfficiency);
            return assist/omega;
        }
        // Blend within actual post-ABS braking work. The contact solver has
        // already applied total retardation. Only friction work heats the disc.
        public float Recover(Vehicle v,Wheel w,float power,float dt){
            if(power<=0||v.brake<.01f||v.handbrake>.02f||v.vf<2||v.gear==0||
                w.load<90||w.omega<2||assist>0||energy>=Window)return 0;
            float limit=Min(.5f*Power,(Window-energy)/(dt*ChargeEfficiency));
            float mechanical=Min(power*Smooth((v.vf-2)*.18f),limit);
            recovered+=mechanical;
            energy=Min(Window,energy+mechanical*dt*ChargeEfficiency);
            return mechanical;
        }
    }
}
