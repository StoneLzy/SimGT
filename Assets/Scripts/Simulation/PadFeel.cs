using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    [Serializable]
    public sealed class PadTuning
    {
        public int steeringDead=9,pedalDead=0;
        public int surface=80,grip=85,shock=75,triggers=80;
        public void Validate(){
            steeringDead=Math.Clamp(steeringDead,0,30);
            pedalDead=Math.Clamp(pedalDead,0,15);
            surface=Math.Clamp(surface,0,100);grip=Math.Clamp(grip,0,100);
            shock=Math.Clamp(shock,0,100);triggers=Math.Clamp(triggers,0,100);
        }
        // Apply once, after hardware normalization. Both endpoints are kept.
        public static float Axis(float x,int dead){
            float centre=dead*.01f;
            return Sat((Abs(x)-centre)/(1-centre))*(x<0?-1:1);
        }
        public float Pedal(float value)=>Max(0,Axis(value,pedalDead));
    }

    public readonly struct PadForces
    {
        public readonly float low,high,lt,rt;
        public PadForces(float l,float h,float b,float t){
            low=Sat(l);high=Sat(h);lt=Sat(b);rt=Sat(t);
        }
        public float Peak=>Max(Max(low,high),Max(lt,rt));
        public float Change(PadForces p)=>Max(Max(Abs(low-p.low),Abs(high-p.high)),Max(Abs(lt-p.lt),Abs(rt-p.rt)));
        public PadForces Output(float gain,bool four){
            float volume=Sat(gain);
            return four?new PadForces(volume*low,volume*high,volume*lt,volume*rt):
                new PadForces(volume*(low+.45f*lt+.15f*rt),volume*(high+.24f*lt+.46f*rt),0,0);
        }
    }

    // Sample each contact once per physics step. Send the filtered envelopes
    // to the hardware separately, at presentation rate. No sine from engine rpm.
    public sealed class PadFeel
    {
        public PadForces Current{get;private set;}
        float low,high,brake,drive,punch,clack,hit,gearTime,road,grains,pump,spin,energy;
        int gear;
        bool initialized;
        readonly float[] loads=new float[4];
        public void Reset(){
            Current=default;
            low=high=brake=drive=punch=clack=hit=gearTime=road=grains=pump=spin=energy=0;
            initialized=false;
        }
        static float Phase(ref float t,float hz){
            t+=hz*Step;
            if(t>=1)t-=1;
            return t;
        }
        static float Pulse(float x){
            x-=Floor(x);
            float a=Sat(1-Abs(x-.32f)*3.125f);
            return a*a*(3-2*a);
        }
        static float Shape(float a,float b,float attack,float release){
            float v=a+(b-a)*(b>a?attack:release);
            return v<.0035f?0:v;
        }
        public void Sample(Vehicle v,PadTuning tune){
            float speed=v.Speed,rolling=Sat((speed-.8f)*.26f);
            float ridge=Phase(ref road,Min(19,1.25f*speed));
            float grit=Phase(ref grains,Min(16,speed*.78f));
            float abs=Phase(ref pump,10.7f),tc=Phase(ref spin,8.6f);
            var tyre=Compound.All[(int)v.tyre];
            float heavy=0,light=0,release=0,scrub=0,slide=0,spinup=0,lockup=0,water=0,shock=0;
            for(int i=0;i<4;i++){
                Wheel w=v.wheels[i];
                float load=w.loadRatio;
                float strike=initialized?load-loads[i]:0;
                loads[i]=load;
                if(!w.grounded)continue;
                float n=Sat(load*1.17f);
                float bump=Sat((strike-.32f)*.89f)*Sat((load-1.45f)*.82f);
                shock=Max(shock,bump);
                Contact c=w.contact;
                if(c.kerb+c.Loose>.003f){
                    float delay=(i>=2?.22f:0)+(i%2)*.083f;
                    float ridgeAmp=Pulse(ridge+delay);
                    float texture=Pulse(grit+delay*.64f)*(.36f+.64f*Pulse(ridge*2+delay));
                    float ripple=c.kerb*n*(.79f+Sat(Abs(w.vy-w.groundVelocity)*.36f)*.21f);
                    heavy=Max(heavy,ripple*(.035f+.65f*ridgeAmp)+n*(.14f*c.sand+.25f*c.gravel+.093f*c.grass)*(.31f+texture));
                    light=Max(light,ripple*(.06f+.31f*ridgeAmp)+n*(.085f*c.sand+.42f*c.gravel+.192f*c.grass)*(.24f+texture));
                }
                float lateral=Sat((Abs(w.alpha)/tyre.angle-.84f)*1.45f)*Sat((w.utilisation-.7f)*4)*n;
                if(i<2)scrub=Max(scrub,lateral);
                else slide=Max(slide,lateral);
                float slip=w.slip*(w.contactSpeed<0?-1:1)/tyre.ratio;
                if(v.absActive)release=Max(release,Sat((1-w.abs)*2.14f)*n);
                if(w.braking>1)lockup=Max(lockup,Sat((-slip-1.22f)*.55f)*n);
                if(Abs(w.drive)>4)spinup=Max(spinup,Sat((slip-.92f)*.91f)*n);
                water=Max(water,w.liftFraction*n);
            }
            gearTime=Max(0,gearTime-Step);
            if(initialized){
                if(v.gear!=gear&&v.gear>0&&gear>0&&speed>4&&gearTime<=0){
                    clack=.095f+.18f*v.requestedThrottle;gearTime=.19f;
                }
                if(v.impact>hit+.42f)punch=Max(punch,Sat((v.impact-.43f)*.157f));
            }
            initialized=true;gear=v.gear;hit=v.impact;
            punch=Max(punch,.65f*shock*rolling);
            float cut=v.tcActive?Sat((v.requestedThrottle-v.throttle)*2.8f):0;
            float absBeat=release*(.08f+.92f*Pulse(abs));
            float tcBeat=cut*(.14f+.86f*Pulse(tc));
            float skimming=Sat((water-.24f)*1.85f)*(.32f+.68f*Pulse(grit));
            float roadGain=.01f*tune.surface*rolling,gripGain=.01f*tune.grip*rolling;
            float shockGain=.01f*tune.shock,triggerGain=.01f*tune.triggers;
            float l=roadGain*heavy+gripGain*(.235f*slide+.14f*skimming+.115f*absBeat)+shockGain*(.96f*punch+clack);
            float h=roadGain*light+gripGain*(.224f*scrub+.095f*slide+.16f*tcBeat+.15f*absBeat+.124f*lockup+.137f*spinup)+shockGain*(.42f*punch+.51f*clack);
            float b=triggerGain*rolling*Sat(v.brake*3)*(.78f*absBeat+.38f*lockup+.13f*scrub);
            float r=triggerGain*Sat(v.requestedThrottle*2)*(.51f*tcBeat+.46f*spinup)*Sat((speed+spinup*4)*.34f);
            // A long excursion into gravel or sustained lock-up should lose
            // intensity. A single kerb or new wall hit remains distinct.
            energy+=(Sat(Max(Max(l,h),Max(b,r)))-energy)*.0066f;
            float ease=1-.47f*Sat((energy-.18f)*3.4f);
            low=Shape(low,Sat(l)*ease,.37f,.106f);
            high=Shape(high,Sat(h)*ease,.49f,.16f);
            brake=Shape(brake,Sat(b)*ease,.49f,.22f);
            drive=Shape(drive,Sat(r)*ease,.49f,.2f);
            Current=v.gear==0&&v.aids.automatic?new PadForces(low,high,drive,brake):new PadForces(low,high,brake,drive);
            punch*=.942f;clack*=.886f;
        }
    }
}
