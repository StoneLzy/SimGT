using static System.MathF;
using static SimGT.SMath;
namespace SimGT
{
    // Isolated 80 ms impacts, not a loop. The scatter rate, gain and
    // pitch are driven by weather. Each droplet owns its azimuth.
    sealed class RainDrops
    {
        struct Grain { public int clip;public float age,pitch,gain,side; }
        const int Length=1920,Count=12;
        readonly Grain[] voices=new Grain[9];
        int next,active;
        uint seed=2213181487;
        public volatile byte[] samples;
        float Unit(){
            uint x=seed;x^=x<<13;x^=x>>17;x^=x<<5;seed=x;return (x&0xFFFF)/65536f;
        }
        public void Reset(){active=0;next=0;}
        public void Mix(float dt,float rainfall,float cabin,float speed,ref float center,ref float width)
        {
            byte[] data=samples;
            if(data==null||data.Length!=2*Length*Count)return;
            if(Unit()<(5+47*rainfall+13*speed)*rainfall*dt){
                float weight=Unit();
                voices[next]=new Grain{clip=Length*(int)(Unit()*Count),pitch=1.38f-.58f*weight,
                    gain=(.017f+.061f*weight*weight)*(.26f+.74f*cabin),side=(Unit()-.5f)*1.23f};
                active|=1<<next;
                if(++next==voices.Length)next=0;
            }
            for(int i=0,mask=active;mask!=0;i++,mask>>=1){
                if((mask&1)==0)continue;
                ref var hit=ref voices[i];
                int t=(int)hit.age;
                int j=(hit.clip+t)*2;
                float a=(short)(data[j]+(data[j+1]<<8));
                float b=(short)(data[j+2]+(data[j+3]<<8));
                float wave=Lerp(a,b,hit.age-t)*(1f/32768)*hit.gain;
                center+=wave;width+=wave*hit.side;
                hit.age+=24000*dt*hit.pitch;
                if(hit.age>=Length-1)active&=~(1<<i);
            }
        }
    }
}
