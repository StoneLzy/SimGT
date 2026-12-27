using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Independent point impacts excite the roof skin and laminated glass.
    // Rate is events/second, not a fixed probability per output sample.
    sealed class WetSound
    {
        struct Panel
        {
            Resonator skin,glass,frame;
            float scatter,body,colour,edge,size,ring,spread;
            public void Set(float dt,float hz,float tilt){
                body=Min(.48f,dt*PI*hz);colour=Min(.68f,dt*PI*(hz*2.29f+93));
                edge=Min(.79f,dt*PI*(hz*tilt+289));
            }
            public float Strike(float impact,float mist,float dt,float cabin,float speed){
                if(impact>0){
                    // The impact sets a transient resonance and a brief
                    // splash. Big drops are lower and louder than fine spray.
                    size=Sat(impact*dt*48000);
                    ring=Max(ring,size);
                }
                ring*=1-dt*167;
                spread+=Min(.91f,dt*12750)*(mist-spread);
                float pressure=impact*(1.57f+.94f*size)+spread*ring*.23f;
                scatter+=Min(.97f,dt*10471)*(pressure-scatter);
                float a=skin.Band(scatter+.018f*mist,body*(1.21f-.37f*size),.32f);
                float b=frame.Band(scatter,colour*(1.17f-.31f*size),.42f);
                float c=glass.Band(scatter+mist*.017f,edge*(1.35f-.58f*size),.29f);
                return (a*.94f+b*.417f)*(.29f+.71f*cabin)+c*(.497f+.21f*speed);
            }
        }

        Panel left,right;
        public readonly RainDrops grains=new RainDrops();
        Resonator squeegee,link,archL,archR;
        float velocity,target,film,water,tap,settle,swish,arm,wipe,swirl,wetL,wetR;
        float lowL,lowR,body,blade,noiseL,noiseR;
        int previous;
        uint seed=0xCED274A1;
        float Random(){
            uint x=seed;x^=x<<13;x^=x>>17;x^=x<<5;seed=x;return (x&0xFFFFFF)*(1f/16777216);
        }
        public void Begin(float dt,float phase,float wet,float frequency,float length,bool splice){
            // Follow the recorded motor instead of starting an independent
            // loop when the camera switches to a wet cockpit.
            float u=Wrap(phase,1);
            target=Sat(wet);
            float movement=frequency>0&&u>0?Sin(2*PI*u):0;
            int half=(int)Floor(2*phase);
            if(!splice&&half-previous==1)tap=(half&1)!=0?.75f:1;
            if(splice){tap=0;swish=0;grains.Reset();}
            previous=half;
            velocity=Abs(movement);
            settle=.5f-.5f*Cos(2*PI*u);
            float pitch=Clamp(4.5f/length,.82f,1.19f);
            left.Set(dt,323*pitch,3.9f);right.Set(dt,386*pitch,4.29f);
        }
        float Drop(float rate,float dt){
            // Large droplets are less frequent than the fine grain. Scale
            // each impulse by sample rate to keep the injected area fixed.
            if(Random()>=dt*rate)return 0;
            float a=Random();
            return (.106f+1.02f*a*a*a)*(.7f+.3f*Random())/(dt*48000);
        }
        public void Sample(float dt,float n,float m,float cabin,float velocity01,float roll,
                           float shower,float track,float pickup,out float mid,out float side)
        {
            mid=side=0;
            if(shower+track+tap+target+film+water<.00001f)return;
            film+=dt*18*(target-film);
            water+=dt*15*(pickup-water);
            float count=(90+324*shower+102*velocity01)*shower;
            float l=left.Strike(Drop(count,dt),n*shower,dt,cabin,velocity01);
            float r=right.Strike(Drop(count,dt),m*shower,dt,cabin,velocity01);
            // Rubber over water is a short, band-limited wash, with a
            // mechanical reversal at the top and bottom of each stroke.
            swish+=dt*52*(velocity-swish);arm+=dt*21*(settle-arm);
            wipe+=dt*1077*(m-wipe);blade+=dt*3931*(m-blade);
            float drag=squeegee.Band(n+.5f*blade,dt*PI*(185+112*arm),.84f);
            tap*=1-dt*42;
            body+=dt*249*(tap-body);
            float thunk=link.Band(m,dt*PI*121,.38f)*body;
            float stroke=(swish*((.051f+.099f*film)*(blade-wipe)+.146f*drag)+1.37f*thunk)*(.047f+.953f*cabin);
            // Broad water displacement is lower than the airborne plume.
            // Water in the contact patches can spike even after rain stops.
            noiseL+=Min(.93f,dt*7142)*(n-noiseL);noiseR+=Min(.93f,dt*6851)*(m-noiseR);
            wetL+=dt*2925*(noiseL-wetL);wetR+=dt*3041*(noiseR-wetR);
            lowL+=dt*652*(wetL-lowL);lowR+=dt*703*(wetR-lowR);
            swirl+=dt*63*(n-swirl);
            float plume=(.025f+.104f*velocity01)*roll*track*(1-.63f*cabin);
            float sheet=roll*(.039f*track+.16f*water)*(.4f+.83f*velocity01);
            float push=sheet*(1+1.4f*swirl);
            float a=archL.Band(n,dt*PI*217,.74f);
            float b=archR.Band(m,dt*PI*257,.69f);
            float wind=shower*(.067f-.048f*cabin);
            l=l*.97f+plume*(noiseL-.47f*wetL)+push*(wetL-.69f*lowL+a)+wind*(wetL+lowL);
            r=r*.97f+plume*(noiseR-.47f*wetR)+push*(wetR-.69f*lowR+b)+wind*(wetR+lowR);
            mid=.6f*(l+r)+stroke;
            side=.366f*(l-r)+stroke*(.24f-.5f*arm);
            grains.Mix(dt,shower,cabin,velocity01,ref mid,ref side);
        }
    }
}
