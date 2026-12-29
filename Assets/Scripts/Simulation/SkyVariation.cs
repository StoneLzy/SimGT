using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Event-specific atmosphere. All properties are functions of the same
    // race clock, including the integral of the horizontal wind. There is
    // no camera RNG, replay history or frame-rate dependent cloud drift.
    internal readonly struct SkyVariation
    {
        readonly float bank,temperature,sunYaw,tilt,phase,humidity,airflow;
        readonly float originX,originZ,windX,windZ;
        readonly bool active;
        internal int Id{get;}
        internal static int Next(int serial)=>serial<1||serial==int.MaxValue?1:serial+1;
        internal static int Online(int shared,int round)=>1+(int)(unchecked((uint)shared+0x2e71ce5du*(uint)round)&0x3fffffffu);

        internal SkyVariation(int course,int serial){
            this=default;
            if(serial<=0||course<0)return;
            Id=serial;active=true;
            // The three Eifel routes are parts of the same physical site.
            int site=Tracks.Eifel(course)?13:course;
            uint state=unchecked((uint)serial*747796405u+(uint)(site+1)*2891336453u);
            float Pick(){
                state=unchecked(state*1664525u+1013904223u);
                return (state>>8)*(1f/8388608f)-1;
            }
            // Stagger the prevailing conditions across successive events
            // instead of rolling nearly identical days back to back.
            bank=((((serial&7)*3+site)&7)-3.5f)*.238f+Pick()*.112f;
            temperature=Pick();
            phase=PI*Pick();
            sunYaw=Pick()*.136f;
            tilt=Pick();
            float local=site switch{1=>-.38f,3=>.14f,6=>.29f,9=>.36f,10=>.27f,11=>.19f,13=>.17f,_=>0};
            humidity=Clamp(local+.56f*Pick()+.28f*bank,-1,1);
            originX=Pick()*8150;originZ=Pick()*8150;
            float yaw=Pick()*.562f;
            airflow=.79f+.24f*Pick()+.19f*bank;
            windX=(-8.11f*Cos(yaw)-3.96f*Sin(yaw))*airflow;
            windZ=(-8.11f*Sin(yaw)+3.96f*Cos(yaw))*airflow;
        }

        // Keep the near shadow map, horizon cache and solar disk aligned.
        internal void Solar(ref Weather w){
            if(!active)return;
            float day=1-w.night;
            w.azimuth+=sunYaw;
            float span=Lerp(1.74f,.43f+5.38f*Smooth((w.altitude-4)/48),day);
            w.altitude=Clamp(w.altitude+tilt*span,1.57f,61.5f);
        }
        internal void Apply(Sky sky,ref Weather w){
            if(!active)return;
            Solar(ref w);
            float t=w.clock;
            float wave=Sin(t*.0237f+phase);
            float layer=Sin(t*.0103f+phase*2.42f);
            float gust=Sin(t*.061f+phase*.728f);
            float deck=.715f*bank+.197f*wave+.088f*layer;
            float mist=.716f*humidity+.17f*layer+.114f*wave;
            float wet=w.shower;
            float closed=w.overcast;
            float broken=sky==Sky.Cloudy?1:Weather.Evolving(sky)?Smooth(closed*3.15f)*(1-closed):0;
            float daytime=1-w.night;
            float pressure=deck*(1-.21f*w.heavy);
            // Rain does not appear on a dry schedule. Cloudy days can
            // oscillate between bright spells and a filtered sun.
            w.overcast=Sat(closed+broken*(.054f+.269f*pressure));
            float coverage=pressure*Lerp(.193f,.108f,closed)+.026f*mist;
            if(sky==Sky.Cloudy)w.cloud=Clamp(w.cloud+coverage,.50f,.884f);
            else if(sky==Sky.Day||sky==Sky.Sunset)w.cloud=Clamp(w.cloud+coverage,.039f,.433f);
            else w.cloud=Clamp(w.cloud+coverage,.06f+.69f*wet,1);
            w.haze=Sat(w.haze+mist*Lerp(.195f,.105f,wet)+.027f*deck);
            w.ceiling=Max(354,w.ceiling-(341*pressure+119*mist)*(1-.42f*wet));
            w.thickness*=1+.26f*pressure+.058f*wave;
            // Dense cloud has a darker, cooler underside. Apply this to
            // the measured dome and to incident irradiance before metering.
            w.deckShade=pressure*(.798f+.202f*daytime);
            w.airMass=.64f*mist+.36f*deck;
            w.skyWarmth=.64f*temperature-.23f*deck-.13f*mist;
            float sin0=Sin(phase);
            float sway=(Sin(t*.018f+phase)-sin0)*airflow;
            w.windX=originX+t*windX+79*sway;
            w.windZ=originZ+t*windZ+34*sway;
            // GPU drop positions need an integral. Their streaks need its
            // derivative. Multiplying a changing gust by t causes jumps.
            float gustTravel=(gust-Sin(phase*.728f))*(.344f/.061f);
            float gustSpeed=Cos(t*.061f+phase*.728f)*.344f;
            float dx=(-windX-8.11f)*.271f,dz=(-windZ+3.96f)*.271f;
            w.rainMove=new V2(dx*t+gustTravel,dz*t-.416f*gustTravel);
            w.rainDrift=new V2(dx+gustSpeed,dz-.416f*gustSpeed);
        }
    }
}
