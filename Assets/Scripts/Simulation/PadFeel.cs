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
        // Shortcuts into the existing continuous master control. No second
        // stored setting to disagree with a fine adjustment or an old save.
        public const int Light=30,Standard=60,Strong=85;
        public static int StepStrength(int level,int direction){
            if(direction>0)return level<Light?Light:level<Standard?Standard:level<Strong?Strong:Light;
            if(direction<0)return level>Strong?Strong:level>Standard?Standard:level>Light?Light:Strong;
            return level;
        }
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
            if(four)return new PadForces(volume*low,volume*high,volume*lt,volume*rt);
            // Fold brake and drive into the space left in each grip. A
            // simultaneous ABS pulse and strike must respect the master.
            return new PadForces(volume*(low+(1-low)*(.49f*lt+.10f*rt)),
                volume*(high+(1-high)*(.21f*lt+.51f*rt)),0,0);
        }
    }

    // Sample each contact once per physics step. Send the filtered envelopes
    // to the hardware separately, at presentation rate. No sine from engine rpm.
    public sealed class PadFeel
    {
        public PadForces Current{get;private set;}
        float low,high,brake,drive,punch,clack,snap,hit,gearTime;
        float road,grains,pump,spin,front,rear,roadTime,gripTime,brakeTime,driveTime;
        int gear;
        bool initialized;
        readonly float[] loads=new float[4];
        public void Reset(){
            Current=default;
            low=high=brake=drive=punch=clack=snap=hit=gearTime=0;
            road=grains=pump=spin=front=rear=roadTime=gripTime=brakeTime=driveTime=0;
            initialized=false;
        }

        // The first pulse always lands at contact, even on a one-frame kerb.
        // Hz is the envelope cadence, not a physical motor frequency.
        static float Pulse(ref float phase,float strength,float hz){
            if(strength<.01f){phase=0;return 0;}
            float a=Smooth(1-3.25f*Min(phase,1-phase));
            phase+=hz*Step;
            if(phase>=1)phase-=1;
            return a;
        }
        static float Shape(float a,float b,float attack,float release){
            float v=a+(b-a)*(b>a?attack:release);
            return v<.0035f?0:v;
        }
        // A held slide, gravel excursion and ABS each have their own
        // recovery time. A late brake application must still be felt after
        // a long run over the kerb. Short impacts bypass this attenuation.
        static float Sustain(ref float time,float level,float reduction){
            float target=Smooth((level-.055f)*3.5f);
            time+=(target-time)*(target>time?.0058f:.018f);
            return 1-reduction*Smooth((time-.20f)/.74f);
        }
        // A guest receives only the most recent predicted pose. Do not
        // integrate a packet replay or the render clock as extra feedback.
        public void Sample(Vehicle v,PadTuning tune,int ticks){
            for(int i=0;i<ticks;i++)Sample(v,tune);
        }
        public void Sample(Vehicle v,PadTuning tune){
            float speed=v.Speed,rolling=Sat((speed-.8f)*.26f);
            var tyre=Compound.All[(int)v.tyre];
            float kerb=0,loose=0,heavy=0,light=0,release=0,scrub=0,slide=0,spinup=0,lockup=0,water=0,shock=0;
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
                if(c.kerb>.003f){
                    float joint=Sat(.72f*c.rough+.18f*Abs(w.vy-w.groundVelocity));
                    kerb=Max(kerb,n*c.kerb*(.78f+.22f*joint));
                }
                if(c.Loose>.003f){
                    // Vary with the same ground sample used by suspension.
                    float grain=n*(.65f+.52f*c.rough);
                    heavy=Max(heavy,grain*(.25f*c.sand+.29f*c.gravel+.12f*c.grass));
                    light=Max(light,grain*(.10f*c.sand+.56f*c.gravel+.28f*c.grass));
                    loose=Max(loose,n*c.Loose);
                }
                // The combined tyre force peaks near utilisation 1. Report
                // lateral demand before saturation, not straight-line ABS.
                float lateral=Smooth((w.utilisation-.74f)/.30f)*Smooth((Abs(w.alpha)/tyre.angle-.48f)/.43f)
                    *n*(1-.58f*c.Loose);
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
                    // One click at engagement. Loaded upshifts have more
                    // body, downshifts have a sharper leading edge.
                    bool up=v.gear>gear;
                    clack=up?.19f+.14f*v.requestedThrottle:.15f;
                    snap=up?.13f:.24f;
                    gearTime=.19f;
                }
                if(v.impact>hit+.42f)punch=Max(punch,Sat((v.impact-.43f)*.157f));
            }
            initialized=true;gear=v.gear;hit=v.impact;
            punch=Max(punch,.65f*shock*rolling);

            float ridge=Pulse(ref road,kerb,Min(13.5f,.64f*speed));
            float grit=Pulse(ref grains,Max(loose,water),Min(16,speed*.78f));
            float frontBeat=Pulse(ref front,scrub,Min(15,9+.14f*speed));
            float rearBeat=Pulse(ref rear,slide,Min(8,4+.085f*speed));
            float cut=v.tcActive?Sat((v.requestedThrottle-v.throttle)*2.8f):0;
            float absBeat=release*(.055f+.945f*Pulse(ref pump,release,10.6f));
            float wheelBeat=Pulse(ref spin,Max(cut,spinup),7.4f);
            float tcBeat=cut*(.09f+.91f*wheelBeat);
            float skimming=Sat((water-.24f)*1.85f)*(.32f+.68f*grit);
            float roadGain=.01f*tune.surface*rolling*Sustain(ref roadTime,Max(kerb,loose)*rolling,.53f);
            float gripGain=.01f*tune.grip*rolling*Sustain(ref gripTime,Max(Max(scrub,slide),water)*rolling,.52f);
            float shockGain=.01f*tune.shock;
            float brakeGain=Sustain(ref brakeTime,Max(release,lockup),.35f);
            float driveGain=Sustain(ref driveTime,Max(cut,spinup),.40f);
            spinup*=.36f+.64f*wheelBeat;
            float triggerGain=.01f*tune.triggers;
            float l=roadGain*(kerb*(.048f+.68f*ridge)+heavy*(.43f+.57f*grit))
                +gripGain*(slide*(.109f+.18f*rearBeat)+.14f*skimming+.115f*absBeat*brakeGain)
                +shockGain*(.96f*punch+clack);
            float h=roadGain*(kerb*(.033f+.27f*ridge)+light*(.29f+.71f*grit))
                +gripGain*(scrub*(.094f+.19f*frontBeat)+.053f*slide
                    +brakeGain*(.15f*absBeat+.124f*lockup)+driveGain*(.16f*tcBeat+.137f*spinup))
                +shockGain*(.42f*punch+snap);
            float b=triggerGain*brakeGain*rolling*Sat(v.brake*3)*(.85f*absBeat+.38f*lockup+.09f*scrub);
            float r=triggerGain*driveGain*Sat(v.requestedThrottle*2)*(.54f*tcBeat+.46f*spinup)*Sat((speed+spinup*4)*.34f);
            low=Shape(low,Sat(l),.37f,.135f);
            high=Shape(high,Sat(h),.49f,.19f);
            brake=Shape(brake,Sat(b),.52f,.25f);
            drive=Shape(drive,Sat(r),.49f,.22f);
            Current=v.gear==0&&v.aids.automatic?new PadForces(low,high,drive,brake):new PadForces(low,high,brake,drive);
            punch*=.942f;clack*=.91f;snap*=.855f;
        }
    }
}
