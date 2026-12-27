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
        public void Advance(float dt,Wheel wheel,float rolling,float lateral,float power)
        {
            smoke=dust=print=0;
            float load=wheel.load;
            float along=Abs(rolling),across=Abs(lateral);
            float scrub=Abs(wheel.omega*wheel.radius-rolling);
            float film=wheel.contact.film;
            var kind=wheel.contact.type;
            float bearing=Smooth((load-335)/1330);
            if(load<=335||kind!=Surface.Road&&kind!=Surface.Kerb){
                work*=Max(0,1-dt*7.4f);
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
            smoke=hot*Smooth((heat-6800)/25300)*dry;
            float marking=Max(Smooth((ratio-.172f)/.40f)*Smooth((scrub-1.54f)/4.3f),
                              Smooth((across/Max(3,along)-.142f)/.22f)*Smooth((across-2.4f)/4.7f));
            if(kind==Surface.Road)print=bearing*marking*Smooth((work-135)/1610)*(1-.82f*Smooth(film/.46f));
        }
    }
}
