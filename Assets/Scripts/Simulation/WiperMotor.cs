using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Integrate distance travelled by each blade, not time * today's rate.
    // One cycle is a complete out-and-back sweep. The parked delay is
    // retained through the next outward stroke for water-age reconstruction.
    public struct WiperMotor
    {
        int completed;
        float position,rate,standing,pause,previousPause,signal,wetness,runoff;
        public float Turns=>completed+position;
        public float Phase=>position;
        public float Gap=>position==0?standing:previousPause;
        public float Frequency=>rate;
        public float Film=>wetness;
        public float Flow=>runoff;
        public float Incident=>signal;
        public bool Parked=>position==0;
        public float Travel=>.5f-.5f*Cos(2*PI*position);
        public void Prime(int car,int slot,float rain)
        {
            this=default;
            if(rain<.032f)return;
            signal=rain;
            wetness=Sat(rain*.83f);
            rate=FrequencyFor(rain);
            completed=1;
            position=Wrap(.143f+car*.129f+slot*.2761f,1);
        }
        static float FrequencyFor(float amount)=>.828f+.445f*Smooth((amount-.71f)/.91f);
        public void Move(float dt,float rain,float speed)
        {
            if(dt<=0)return;
            signal=rain;
            if(rain<.001f&&position==0&&wetness==0)return;
            float wind=Smooth((speed-7)/44);
            float film=Sat(rain*(.823f+.166f*wind));
            float damping=film>wetness?3.7f:.86f+.711f*wind;
            wetness=Approach(wetness,film,dt*(damping*Abs(film-wetness)+.037f));
            runoff+=dt*(.174f*wind-.027f);
            float left=dt;
            while(left>.000001f){
                if(position==0){
                    if(rain<.032f){standing=Min(6,standing+left);break;}
                    float wait=Min(left,Min(pause,2.41f*(1-Smooth((rain-.065f)/.73f))));
                    standing+=wait;pause-=wait;left-=wait;
                    if(left<.000001f)break;
                    previousPause=standing;standing=pause=0;
                    rate=FrequencyFor(rain+.114f*wind);
                }
                float toPark=(1-position)/rate;
                if(toPark>left){
                    position+=rate*left;break;
                }
                completed++;position=0;left-=toPark;
                pause=2.41f*(1-Smooth((rain-.065f)/.73f));
            }
        }
    }
}

