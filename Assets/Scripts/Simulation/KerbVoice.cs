using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // A rounded pressure pulse at each physical one-metre slab joint
    // (same station convention as Road.Ground). The four voices excite
    // the tyre and chassis separately. No looping kerb sample.
    struct KerbVoice
    {
        Resonator tyre,mass,tread;
        float phase,gain,target,drift,freq,stamp;
        public void Setup(float metres,float offset,float rate,float load,float hz,bool fresh){
            target=load;
            float location=metres+offset;
            // Gentle phase correction rejects frame timing jitter. Start
            // exactly under the wheel at a new contact or replay splice.
            float error=Wrap(location-phase+.5f,1)-.5f;
            bool start=fresh||gain<.001f;
            if(start)phase=Wrap(location,1);
            drift=rate+(start?0:Clamp(error*17,-.12f*Abs(rate),.12f*Abs(rate)));
            stamp=Sat(Abs(rate)*.091f);
            freq=hz;
        }
        public float Step(float dt,float grain,float body){
            if(target<.0001f&&gain<.00008f){gain=0;return 0;}
            gain+=dt*123*(target-gain);
            phase+=dt*drift;phase-=Floor(phase);
            float u=Min(phase,1-phase);
            // Compression then a smaller release through the trailing edge.
            float contact=1-Smooth(u*7.1f);
            float slap=contact-.26f*Smooth((.337f-u)*5.6f);
            float response=mass.Band(slap+.25f*body,dt*PI*freq,.72f);
            float shell=tyre.Band(slap+grain*(.19f+.36f*contact),dt*PI*(freq*2.6f+41),.48f);
            float stone=tread.Band(slap*.43f+grain*contact,dt*PI*(freq*4.3f+341),.71f);
            float bite=gain*(1.54f-.54f*gain);
            return bite*stamp*(response*.287f+shell*.236f+body*.123f+.083f*(slap-.024f)+.126f*stone);
        }
    }
    sealed class KerbSet
    {
        readonly KerbVoice[] voices=new KerbVoice[4];
        public volatile float metres,rate;
        public volatile uint weights,offsets;
        bool enabled;
        public void Set(float fallback,float speed,float playRate,float wheelbase,bool fresh)
        {
            float x=metres,v=rate;
            uint input=weights,delta=offsets;
            if(input==0&&fallback==0&&!enabled)return;
            enabled=true;
            for(int i=0;i<4;i++){
                float load=input==0?fallback:ContactSound.Part(input,i*8);
                float d=delta==0?(i<2?.5f:-.5f)*wheelbase:8*ContactSound.Part(delta,i*8)-4;
                voices[i].Setup(x,d,(delta==0?speed:v)*playRate,load,i<2?73+i:64+1.7f*i,fresh);
            }
        }
        public void Sample(float dt,float n,float m,float rumble,float roll,out float sum,out float width)
        {
            if(!enabled){sum=width=0;return;}
            float l=voices[0].Step(dt,n,rumble)+voices[2].Step(dt,-m,roll);
            float r=voices[1].Step(dt,m,roll)+voices[3].Step(dt,-n,rumble);
            sum=(l+r)*.71f;width=(l-r)*.49f;
        }
    }
}
