using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // These three cars publish combined output. Unlike the older LMP1
    // simulation, the electrical contribution replaces part of that output.
    // No second torque curve or speed-coupled combustion shaft on the Prius.
    internal static class PowerSplit
    {
        internal const float MotorLimit=13500;
        const float RingFraction=78f/(78+30);
        static float Final(Spec s)=>s.model.gearbox*s.setup.finalDrive*.01f;
        internal static float Top(Spec s)=>Min((180+5*s.setup.ecu+3*s.setup.turbo)/3.6f,
            MotorLimit/Rpm*s.model.radiusF/s.ratios[1]);
        internal static float EngineTarget(Spec s,float wheel,float gas,bool run){
            if(!run)return 0;
            float ring=Max(0,wheel)*Final(s)*Rpm;
            // 30-tooth sun, 78-tooth ring. Use the generating machine's
            // estimated speed limit to bound the carrier at low road speeds.
            float max=Min(s.peak,10000*(1-RingFraction)+ring*RingFraction);
            float min=Min(max,Max(970,ring*RingFraction-10000*(1-RingFraction)));
            float cruise=Min(2350,970+.254f*ring);
            return Clamp(Lerp(cruise,max,Smooth(Sat(gas)*.98f+.02f)),min,max);
        }
        internal static float Budget(Spec s)=>100000*s.hp/s.model.hp;
        // Requested axle torque before driveline losses. The ring has a
        // direct mechanical path and a separate MG2 reduction. Some engine
        // output passes through MG1 to MG2, so MG2's 60 kW is NOT additional
        // battery power. Apply both the path limits and a single system cap.
        internal static float Output(Spec s,float wheel,float gas,float rpm,float battery,float boost,out float engine){
            float omega=Abs(wheel);
            float rated=Budget(s),motorShare=Min(27000,.27f*rated);
            float engineScale=(rated-motorShare)/73000*s.model.peak/s.peak;
            float engineTorque=Min(142*engineScale,s.Torque(rpm)*(rated-motorShare)/(s.hp*735.49875f));
            engineTorque*=Smooth((rpm-530)/420);
            if(s.setup.turbo>0)engineTorque*=1-(1-boost)*(.18f+s.setup.turbo*.055f);
            engine=Min(rated-motorShare,engineTorque*rpm/Rpm);
            float ratio=s.ratios[1];
            float path=Min(207*ratio,60000/Max(1,omega))+engineTorque*RingFraction*Final(s);
            float power=Min(rated,engine+Min(motorShare,battery));
            return gas*Min(path,power/Max(.1f,omega));
        }
        internal static float Preview(Spec s,float speed){
            float wheel=speed/s.model.radiusF;
            return Output(s,wheel,1,EngineTarget(s,wheel,1,true),27000,1,out _)*s.transmissionEfficiency/s.model.radiusF;
        }
    }

    public partial struct Kers
    {
        internal const float FrontThreshold=190/3.6f;
        internal void StartIntegrated(Model model){
            this=default;
            // Usable 40 percentage points of the Prius NiMH pack. Porsche's
            // nominal battery size is public. Ferrari's window is a calibration.
            capacity=model.eCVT?201.6f*6.5f*3600*.4f:model.frontERS?2700000:1350*3600;
            motor=model.eCVT?27000:model.frontERS?200000:50000;
            energy=Window*(model.eCVT?.60f:.72f);
        }
        internal float AvailablePower(float dt)=>Min(Power*Smooth(Fill*12),Max(0,energy*DriveEfficiency/dt));
        internal void Spend(float watts,float dt){
            assist=watts;
            energy=Max(0,energy-assist*dt/DriveEfficiency);
        }
        internal float RecoverIntegrated(Vehicle v,Wheel w,float watts,float dt){
            if(watts<=0||v.gear==0||v.handbrake>.01f||v.vf<1||w.load<90||
               w.omega<=0||assist>0||energy>=Window)return 0;
            float headroom=Min(Power*Smooth((1-Fill)*30),(Window-energy)/(dt*ChargeEfficiency));
            float capture=Min(watts*Smooth((v.vf-1)*.25f),Min(.5f*Power,headroom));
            recovered+=capture;
            energy=Min(Window,energy+capture*dt*ChargeEfficiency);
            return capture;
        }
        internal void Prototype(Vehicle v,float front,float rear,float dt,float combustion){
            assist=recovered=exhaust=0;
            var s=v.spec;
            var a=s.setup;
            bool lmh=s.model.frontERS;
            int wheel=lmh?0:2;
            float gate=lmh?FrontThreshold:3;
            if(v.vf<=gate||v.gear==0||v.shift>0||v.brake>.01f||v.handbrake>.01f||
                v.wheels[wheel].load<90||v.wheels[wheel+1].load<90||
                rear<2||lmh&&front<2||v.coupling.rearTorque<=0||energy<=0){
                demand=0;
                return;
            }
            float pedal=Smooth((v.throttle-.15f)*1.4f);
            float entry=Smooth((v.vf-gate)/(lmh?3.6f:8));
            float slip=Max(v.wheels[wheel].slip,v.wheels[wheel+1].slip);
            float request=pedal*entry*(1-Smooth((slip-.052f)/.107f));
            demand=Min(request,Approach(demand,request,dt*(lmh?5:8)));
            float budget=v.coupling.rearTorque*rear;
            float share=1;
            if(lmh){
                float cap=a.centre==0?.14f+.26f*Sat(.01f*a.response):Clamp(.01f*a.driveSplit,.05f,.75f);
                // Respect the axle torque ratio even when tyre slip makes
                // the two axle speeds differ. Never lock their shaft speeds.
                share=cap*front/(cap*front+(1-cap)*rear);
            }
            float power=Min(budget*share,Min(combustion*s.transmissionEfficiency,AvailablePower(dt)));
            Spend(Max(0,power*demand),dt);
            if(!lmh)return; // 963: engine and MGU share the same rear output.
            v.coupling.frontTorque=assist/front;
            v.coupling.rearTorque=Max(0,(budget-assist)/rear);
            v.coupling.share=v.coupling.frontTorque/Max(1,v.coupling.frontTorque+v.coupling.rearTorque);
        }
    }

    public sealed partial class Vehicle
    {
        internal void HybridSpeed(float speed,float demand,float dt){
            // If the engine starts to restore the reserve, let the pack
            // recover before stopping it again at light load.
            bool charge=kers.Fill<(rpm>50?.40f:.22f)&&fuel>0;
            bool run=gear>0&&(speed>50/3.6f||demand>.18f)||charge;
            float target=PowerSplit.EngineTarget(spec,speed/spec.model.radiusF,demand,run);
            rpm=Approach(rpm,target,dt*(target>rpm?5160+430*spec.setup.flywheel:3930));
            angular=rpm/Rpm;
        }
        void RunCVT(float dt,float front){
            var a=spec.setup;
            float speed=Abs(vf),omega=Abs(front);
            bool forward=gear>0;
            float limit=forward?PowerSplit.Top(spec):11.11f;
            limiting=speed>=limit||omega*spec.ratios[1]*Rpm>=PowerSplit.MotorLimit;
            float gas=shift>0||brake>.02f||handbrake>.02f||limiting?0:throttle;
            // A light pedal can cancel overrun without applying drive.
            float neutral=forward?.052f*Smooth((speed-1)/4):0;
            gas=Max(0,gas-neutral)/(1-neutral);
            gas*=1-Smooth((speed-limit+.65f)/.65f);
            HybridSpeed(speed,brake>.02f||handbrake>.02f?0:throttle,dt);
            boost+=Sat(dt/((.152f+.042f*a.turbo)*a.LagFactor))*((a.turbo>0?gas*Sat((rpm-1330)/1880):0)-boost);
            clutch=1;
            kers.recovered=kers.assist=kers.exhaust=0;
            float available=kers.AvailablePower(dt);
            float output=PowerSplit.Output(spec,front,gas,forward?rpm:0,available,boost,out float engine);
            if(!forward)output=Min(output,780*gas);
            float efficiency=spec.transmissionEfficiency;
            float torque=output*efficiency;
            if(aids.tc>0&&torque>0){
                float cap=0;
                for(int i=0;i<2;i++){
                    var w=wheels[i];
                    float force=w.load*Grip*(1-.2f*w.wear);
                    cap+=Sqrt(Max(0,Sq(force)-Sq(w.fy)))*w.radius;
                }
                cap*=1.068f-.039f*aids.tc;
                if(torque>cap){torque=cap;tcActive=true;}
            }
            float work=Max(0,torque*(forward?front:-front))/efficiency;
            // MG1 supplies the part of the motor load already accounted
            // for in engine output. Only net pack draw depletes the buffer.
            float draw=Max(0,work-engine);
            kers.Spend(Min(available,draw),dt);
            float petrol=work-kers.assist;
            if(!forward&&rpm>930)engine=8400;
            if(fuel>0&&kers.Fill<.44f&&rpm>=930&&draw==0&&(gas>0||speed<1)){
                float generator=Min(Max(0,engine-petrol),8400*Smooth((.44f-kers.Fill)*6));
                kers.exhaust=generator;
                kers.energy=Min(kers.Window,kers.energy+generator*dt*Kers.ChargeEfficiency);
                petrol+=generator;
            }
            if(rpm>680&&(gas>0||petrol>0))
                litres=Math.Max(0,litres-dt*(.00021f+petrol*9.1e-8f));
            // Lift-off regeneration is blended into the ABS-limited brake
            // request. Above EV speed engine drag remains if the pack fills.
            float lift=forward&&vf>0&&handbrake<.01f&&torque<=0?1-Smooth(requestedThrottle/.052f):0;
            float blend=lift*Smooth((speed-1.4f)/5.7f);
            float coast=Sat(a.response*.01f)*.92f*spec.mass*spec.model.radiusF;
            battery.requestedRegen=blend*Min(coast,kers.Power/Max(1,omega))*Smooth((1-kers.Fill)*30);
            float compression=blend*Smooth((rpm-600)/620)*(32+.018f*rpm);
            float axle=(forward?torque:-torque)-compression;
            shaftTorque=axle/(spec.ratios[gear]*efficiency);
            coupling.Deliver(spec,axle,front,front);
            float diff=coupling.Differential(this,0,axle,wheels[0].omega-wheels[1].omega,dt);
            wheels[0].drive=axle*.5f-diff;
            wheels[1].drive=axle*.5f+diff;
            wheels[2].drive=wheels[3].drive=0;
        }
    }
}
