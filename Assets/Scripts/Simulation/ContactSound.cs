using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // The synthesis inputs are recorded with the pose. One uint per tyre
    // gives atomic transfers to the mixer and bounds the replay ring size.
    public struct ContactSound
    {
        public uint fl,fr,rl,rr,surface,weights,offsets,driven;
        public float metres,rate;
        static uint B(float x)=>(uint)(255*Sat(x)+.5f);
        static uint Pack(float a,float b,float c,float d)=>B(a)|(B(b)<<8)|(B(c)<<16)|(B(d)<<24);
        public static float Part(uint x,int shift)=>((x>>shift)&255)*(1f/255);
        public static uint Patch(Wheel w,Compound compound)
        {
            float drive=w.tread.PoweredScrub;
            if(!w.grounded||(w.utilisation<.59f&&drive<=0)||w.contact.Loose>=.995f)return 0;
            float road=Abs(w.contactSpeed);
            float spin=Abs(w.omega*w.radius-w.contactSpeed);
            float side=Abs(w.lateralSpeed);
            float slide=Sqrt(spin*spin+side*side);
            float lateral=side/Max(.35f,side+spin);
            float braking=Smooth((w.braking-40)/310)*(1-lateral);
            float lockup=braking*Smooth((spin/Max(2,road)-.28f)*1.9f);
            float wet=Sat(w.contact.film+.358f*w.water);
            float press=Sat((w.livePressure-170)/134);
            float hot=Sat((w.temperature-compound.Low)/(2*compound.window));
            // Friction work, rather than pedal travel. A stationary wheel
            // cannot squeal at rest, but spinning a driven wheel still can.
            float work=Abs(w.fx)*spin+Abs(w.fy)*side;
            float shear=Smooth((w.utilisation-.59f)/.93f);
            float energy=Sqrt(Sat(work/25600f))*Smooth((slide-.39f)*.51f);
            float load=Sat(w.loadRatio*.84f);
            float amplitude=(.185f*Smooth((w.utilisation-.59f)*2.9f)+.815f*shear)
                *energy*(.71f+.29f*load)*Sat(1-w.contact.Loose)*(1-.795f*wet)*(1-.36f*w.liftFraction);
            // Slip far past the force peak reduces utilisation, but the tyre
            // is still doing considerable work. Keep that contact audible.
            amplitude=Max(amplitude,.81f*drive*(.72f+.28f*load)*Sat(1-w.contact.Loose));
            if(amplitude<.002f)return 0;
            // Longitudinal lock is a low, broad rubbing sound. Transverse
            // scrub excites a higher, narrower band. Pressure, temperature,
            // sliding velocity and tread pattern all shift these resonances.
            float rate=Sqrt(Sat((.53f*road+.7f*slide)/51));
            float hz=267+391*rate+124*Smooth(slide/13)+164*lateral-102*lockup
                +67*press-51*hot-74*wet-47*load-43*compound.channels;
            float ring=Sat(.52f+.23f*lateral+.105f*shear-.27f*lockup-.12f*braking
                -.34f*wet+.094f*(1-compound.channels)-.07f*hot);
            float grain=Sat(.23f+.57f*lockup+.26f*wet+.29f*(1-w.abs)+.12f*w.grit);
            hz+=drive*(69+118*Smooth((slide-3)/16)+42*Smooth(spin/12));
            return Pack(amplitude,(hz-120)/1020,ring,grain);
        }
        public static ContactSound Capture(Vehicle v){
            var wheels=v.wheels;
            var rubber=Compound.All[(int)v.tyre];
            float sand=0,stones=0,grass=0,kerb=0;
            uint weights=0,offsets=0,driven=0;
            for(int i=0;i<4;i++){
                var w=wheels[i];
                float f=.25f*Sat(w.loadRatio*1.65f)*Sat(Abs(w.contactSpeed)*.35f);
                var c=w.contact;
                sand+=f*c.sand;stones+=f*c.gravel;grass+=f*c.grass;
                float bite=w.grounded?c.kerb*Sat(.71f*w.loadRatio)*(.82f+.23f*c.rough+.19f*Sat(Abs(w.vy))):0;
                driven|=B(w.tread.PoweredScrub)<<(i*8);
                weights|=B(bite)<<(i*8);
                // Ground() projects each contact onto the road. Encode the
                // signed offset before wrapping, so a 40 Hz replay at 75 m/s
                // can interpolate through more than one slab in a sample.
                offsets|=B(.5f+(c.station-v.s)/8)<<(i*8);
                kerb+=.25f*bite;
            }
            return new ContactSound{fl=Patch(wheels[0],rubber),fr=Patch(wheels[1],rubber),
                rl=Patch(wheels[2],rubber),rr=Patch(wheels[3],rubber),surface=Pack(kerb,grass,sand,stones),
                metres=v.s,weights=weights,offsets=offsets,driven=driven,
                rate=v.velocity.Dot(v.current.t)/Max(.46f,1-v.d*v.current.k)};
        }
        // A silent endpoint has no meaningful pitch. Only ramp the gain
        // across it so that a release cannot whistle down to 120 Hz.
        static uint Mix(uint a,uint b,float t,bool patch=true){
            if(a==b)return a;
            if(patch){
                if(a==0)a=b&0xffffff00u;
                if(b==0)b=a&0xffffff00u;
            }
            return Pack(Lerp(Part(a,0),Part(b,0),t),Lerp(Part(a,8),Part(b,8),t),
                Lerp(Part(a,16),Part(b,16),t),Lerp(Part(a,24),Part(b,24),t));
        }
        public static ContactSound Blend(ContactSound a,ContactSound b,float t)=>new ContactSound{
            fl=Mix(a.fl,b.fl,t),fr=Mix(a.fr,b.fr,t),rl=Mix(a.rl,b.rl,t),rr=Mix(a.rr,b.rr,t),
            driven=Mix(a.driven,b.driven,t,false),
            surface=Mix(a.surface,b.surface,t,false),weights=Mix(a.weights,b.weights,t,false),
            offsets=Mix(a.offsets,b.offsets,t,false),metres=Lerp(a.metres,b.metres,t),rate=Lerp(a.rate,b.rate,t)};
    }

    // Topology-preserving band-pass. k is inverse Q, the output is
    // normalised for resonance. All state is owned by the render thread.
    struct Resonator
    {
        float i,j;
        public float Band(float input,float g,float k){
            float v=(i+g*(input-j))/(1+g*(g+k));
            float u=j+g*v;
            i=2*v-i;j=2*u-j;
            return k*v;
        }
        public void Clear(){i=j=0;}
    }
    struct TyreVoice
    {
        Resonator body,tread,edge,shoulder;
        float gain,g,ring,grain,wow,wander,grainNoise,texture;
        float target,centre,q,grit,slide,heat;
        public void Set(uint patch,float dt,float spread,float driven=0){
            slide=driven;
            target=ContactSound.Part(patch,0);
            if(target<=0)return;
            centre=Min(.36f,PI*dt*(120+1020*ContactSound.Part(patch,8))*spread);
            q=ContactSound.Part(patch,16);
            grit=ContactSound.Part(patch,24);
            if(gain<.0001f){g=centre;ring=q;grain=grit;}
        }
        public float Sample(float n,float dt){
            if(target<=0&&gain<.00003f){
                if(gain>0){gain=texture=heat=0;body.Clear();tread.Clear();edge.Clear();shoulder.Clear();}
                return 0;
            }
            gain+=(target-gain)*dt*(target>gain?38:23);
            float a=dt*32;
            g+=(centre-g)*a;ring+=(q-ring)*a;grain+=(grit-grain)*a;
            // Each patch excites independent, constantly detuned bands.
            // No looping sine or discontinuous oscillator restart.
            wow+=dt*79*(n-wow);
            wander+=dt*26*(wow-wander);
            grainNoise+=dt*1250*(n-grainNoise);
            float h=g*(1+(1-.58f*heat)*Clamp(wow*.72f+wander*2.76f,-.134f,.134f));
            float scrub=body.Band(n,h*.525f,.44f+.51f*grain);
            float flex=tread.Band(n,h,(.141f-.107f*ring)*(1-.52f*heat));
            float gritBand=edge.Band(n,h*1.61f,.58f);
            float energy=(scrub*(.173f+.126f*grain)+flex*(.59f+.66f*ring)+gritBand*(.047f+.038f*grain));
            // Driven sliding rubber builds two moving formants. The second
            // is wide and decorrelated from the engine's harmonic orders.
            if(slide>0||heat>.0001f){
                heat+=(slide-heat)*dt*(slide>heat?22:13);
                float singing=shoulder.Band(n,Min(.59f,h*(1.22f+.092f*heat-.24f*wow)),.051f);
                energy+=heat*(2.84f*flex+.96f*singing+.065f*scrub);
            }else if(heat>0){heat=0;shoulder.Clear();}
            texture+=Min(dt*11204,.92f)*(energy-texture);
            return .896f*gain*(1+Clamp(wander*7.9f+grainNoise*grain,-.27f,.27f))*texture;
        }
    }
}
