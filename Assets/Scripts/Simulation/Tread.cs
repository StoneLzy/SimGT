using static System.MathF;
using static SimGT.SMath;
namespace SimGT
{
    // An optical model of material leaving the contact patch. Its short
    // memory represents localised tread heating, separate from bulk rubber
    // and rotor temperature. It never enters the tyre force calculation.
    public struct Tread
    {
        public float smoke,dust,print,work;
        // Driven slip has a longer heat history than a brake lock. Carry its
        // optical thickness in the existing signed replay channel (dust < 0).
        float drivenHeat,burn;
        // Instantaneous driven friction work for audio. Never use residual
        // smoke as an audio trigger after the wheel hooks back up.
        public float PoweredScrub {get;private set;}
        public float Residue=>Max(smoke,3.6f*burn)-dust;
        void PoweredSlide(float dt,Wheel w,float along,float across,float delta,float power,float dry,float bearing){
            float source=0,scrub=Abs(delta);
            if(dry>0&&w.drive*delta>0&&w.braking<Abs(w.drive)*.72f&&scrub>.48f){
                float drive=Smooth((w.drive*w.omega-1150f)/6700f);
                float side=Smooth((across-3)/2.95f)*Smooth((across/Max(4,along)-.165f)/.205f);
                float spin=Smooth((scrub-2.9f)/4.6f)*Smooth((scrub/Max(4,along)-.21f)/.27f);
                float slip=Max(spin,side*Smooth((scrub-.48f)/1.76f));
                // Dissipated watts per newton of nominal wheel load. A light
                // car sliding on narrow tyres should also leave a wake.
                float energy=Smooth((power/Max(1450,w.staticLoad)-1.44f)/6.38f);
                source=slip*energy*drive*dry*bearing;
            }
            PoweredScrub=Sqrt(source)*(.6f+.4f*Smooth(drivenHeat/.39f));
            drivenHeat+=(source-drivenHeat)*Min(1,dt*(source>drivenHeat?3.6f:6.6f));
            float onset=Lerp(.32f,.125f,Smooth((w.temperature-35f)/77f));
            burn=Smooth((drivenHeat-onset)/.86f)*dry*bearing;
            burn*=.62f+.38f*Smooth((w.temperature-55f)/50f);
        }
        public void Advance(float dt,Wheel wheel,float rolling,float lateral,float power)
        {
            smoke=dust=print=burn=PoweredScrub=0;
            float load=wheel.load;
            float along=Abs(rolling),across=Abs(lateral);
            float delta=wheel.omega*wheel.radius-rolling,scrub=Abs(delta);
            float film=wheel.contact.film;
            var kind=wheel.contact.type;
            float bearing=Smooth((load-335)/1330);
            if(load<=335||kind!=Surface.Road&&kind!=Surface.Kerb){
                work*=Max(0,1-dt*7.4f);
                drivenHeat*=Max(0,1-dt*9.6f);
                // Only loose ground supplies dust. Reduce emission on the
                // grass and suppress it progressively on wet ground.
                if(kind==Surface.Grass||kind==Surface.Gravel||kind==Surface.Sand){
                    float roll=Smooth((along+across-3)/17);
                    dust=bearing*roll*(kind==Surface.Sand?1:kind==Surface.Gravel?.89f:.38f)*(1-Smooth(film/.34f));
                }
                return;
            }
            float dry=1-Smooth((film-.012f)/.233f);
            // A loaded tyre at its peak can squeal on four rolling wheels.
            // Require a real difference between tread and road velocities
            // before counting energy towards a visible plume.
            float ratio=scrub/Max(3,along);
            float longitudinal=Smooth((ratio-.32f)/.39f)*Smooth((scrub-3.45f)/6.72f);
            float lateralSlip=Smooth((across-4.86f)/5.31f)*Smooth((across/Max(4,along)-.19f)/.214f);
            float sliding=Max(longitudinal,lateralSlip);
            float heat=Min(112000,power)*bearing*sliding*dry;
            // Integrate at 240 Hz. Fast release on reattachment prevents
            // repeated short ABS corrections accumulating a false lock-up.
            float cooling=Lerp(13.1f,2.44f,sliding*dry);
            work=Max(0,work+dt*(heat-work*cooling));
            float onset=Clamp(1-(wheel.temperature-67)*.0036f,.73f,1.17f);
            float hot=Smooth((work-6100*onset)/(13200*onset));
            PoweredSlide(dt,wheel,along,across,delta,power,dry,bearing);
            smoke=Max(burn,hot*Smooth((heat-6800)/25300)*dry);
            float marking=Max(Smooth((ratio-.172f)/.40f)*Smooth((scrub-1.54f)/4.3f),
                              Smooth((across/Max(3,along)-.142f)/.22f)*Smooth((across-2.4f)/4.7f));
            if(kind==Surface.Road)print=bearing*marking*Smooth((work-135)/1610)*(1-.82f*Smooth(film/.46f));
        }
    }
}
