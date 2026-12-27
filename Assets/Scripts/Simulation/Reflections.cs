using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // One producer (the active camera) and one consumer (the audio device).
    // All sample memory is allocated at construction, even for a device
    // renegotiation. UI sounds and both music sources bypass this field.
    public sealed class Reflections
    {
        public volatile float leftDelay,rightDelay,ceilingDelay;
        public volatile float leftSend,rightSend,ceilingSend,leftPan,rightPan;
        public volatile float diffuse,enclosure;
        public volatile int cut;
        public void Locate(in AcousticSpace field,V2 offset,float up,V2 ear)
        {
            field.Path(false,offset,up,ear,out float dl,out float pl,out float l);
            field.Path(true,offset,up,ear,out float dr,out float pr,out float r);
            leftDelay=dl/343;rightDelay=dr/343;
            leftSend=l*.735f;rightSend=r*.735f;
            leftPan=pl;rightPan=pr;
            float direct=Sqrt(offset.Sq+up*up);
            float top=Sqrt(offset.Sq+Sq(field.height*2-up));
            ceilingDelay=Max(1,top-direct)/343;
            ceilingSend=.639f*field.topGain*Smooth((field.height+.5f-up)*.58f)*Min(1,(3.5f+direct)/(3.5f+top));
            diffuse=field.diffuse;enclosure=field.enclosure;
        }

        const int Mask=65535;
        readonly float[] dry=new float[Mask+1];

        // Short movements continuously vary propagation delay (Doppler).
        // Crossfade independent read heads at a jump between two buildings
        // rather than pitching the exhaust through the entire gap.
        struct Image
        {
            float from,to,desired,morph,amplitude,send,pan,ear,tone,filter;
            public void Set(int rate,float seconds,float weight,float angle,float lowPass,bool reset)
            {
                desired=Clamp(rate*seconds,2,Mask-2);
                send=weight;ear=angle;
                filter=1-Exp(-2*PI*lowPass/rate);
                if(reset){
                    from=to=desired;morph=1;tone=0;
                    amplitude=send;pan=ear;
                }else if(morph>=1&&Abs(desired-to)>rate*.00157f){
                    from=to;to=desired;morph=0;
                }
            }
            static float Tap(float[] track,int write,int age,float delay){
                int q=(int)delay;
                if(q>=age)return 0;
                int head=write-q;
                return Lerp(track[head&Mask],track[(head-1)&Mask],delay-q);
            }
            public void Process(float[] track,int write,int age,float dt,ref float sum,ref float side)
            {
                float gain=dt*48;
                to+=Clamp((desired-to)*gain,-.052f,.052f);
                amplitude+=gain*(send-amplitude);
                pan+=gain*(ear-pan);
                morph=Min(1,morph+dt*48);
                float a=Tap(track,write,age,to);
                if(morph<1)a=Lerp(Tap(track,write,age,from),a,Smooth(morph));
                tone+=filter*(a-tone);
                float v=tone*amplitude;
                sum+=v;side-=pan*(.68f*v);
            }
        }

        // Four decorrelated lines mixed with a unitary Hadamard transform.
        // The 60 dB decay parameter is a perceptual design value for these
        // venues, not a field measurement. Each line compensates for its
        // own length, so switching sample rates keeps the tail duration.
        sealed class Line
        {
            readonly float[] buffer=new float[12288];
            readonly float period;
            int cursor,count;
            float gain,feedback,damp,lo,cutoff;
            public Line(float seconds){period=seconds;}
            public void Set(int rate,float rt,float hz,bool reset){
                count=Limit((int)(period*rate+.5f)|1,7,buffer.Length-1);
                feedback=Exp(-6.907755f*count/(rate*rt));
                cutoff=1-Exp(-2*PI*hz/rate);
                if(reset){cursor=0;damp=cutoff;gain=feedback;lo=0;}
            }
            public float Read(int age,float slew){
                float a=age>=count?buffer[cursor]:0;
                gain+=slew*(feedback-gain);damp+=slew*(cutoff-damp);
                lo+=damp*(a-lo);
                return lo;
            }
            public void Feed(float drive,float sum){
                buffer[cursor]=drive+gain*sum;
                if(++cursor==count)cursor=0;
            }
        }
        sealed class Scatter
        {
            readonly float[] memory=new float[4096];
            readonly float seconds,strength;
            int head,delay;
            public Scatter(float time,float amount){seconds=time;strength=amount;}
            public void Reset(int rate){head=0;delay=Limit((int)(seconds*rate+.5f)|1,1,memory.Length-1);}
            public float AllPass(float sample,int age){
                float y=(age<delay?0:memory[head])-strength*sample;
                memory[head]=sample+strength*y;
                if(++head==delay)head=0;
                return y;
            }
        }
        readonly Line a=new Line(.02083f),b=new Line(.02917f),c=new Line(.03751f),d=new Line(.04791f);
        readonly Scatter first=new Scatter(.00607f,.596f),second=new Scatter(.01063f,-.52f);
        Image left,right,ceiling;
        int currentRate,seen,age,write;
        float directLow,brightness,send,late,absorb,cabin;
        float priorL,priorR,carryL,carryR,recover;
        bool parked=true,active;
        public void Stop(){parked=true;priorL=priorR=0;}
        public void Begin(int rate,float inside){
            int splice=cut;
            bool reset=parked||rate!=currentRate||splice!=seen;
            if(reset){
                currentRate=rate;seen=splice;parked=false;age=write=0;
                directLow=brightness=late=0;first.Reset(rate);second.Reset(rate);
                carryL=priorL;carryR=priorR;recover=1;
            }
            float cover=Sat(enclosure),side=Sat(diffuse);
            float rt=.18f+.412f*side+.882f*cover;
            cabin=inside;
            send=.158f*side+.079f*side*side+.391f*cover;
            float hf=Lerp(5400,3770,cover)*(1-.43f*inside);
            absorb=1-Exp(-2*PI*hf/rate);
            left.Set(rate,leftDelay,leftSend,leftPan,hf/(1+5*leftDelay),reset);
            right.Set(rate,rightDelay,rightSend,rightPan,hf/(1+5*rightDelay),reset);
            ceiling.Set(rate,ceilingDelay,ceilingSend,0,hf*.9f,reset);
            a.Set(rate,rt,hf*.703f,reset);b.Set(rate,rt,hf*.622f,reset);
            c.Set(rate,rt,hf*.86f,reset);d.Set(rate,rt,hf*.64f,reset);
            active=active||leftSend+rightSend+ceilingSend+send>0;
        }
        public void Mix(float excitation,float dt,ref float center,ref float width)
        {
            if(!active)return;
            directLow+=dt*231*(excitation-directLow);
            brightness+=absorb*(excitation-directLow-brightness);
            dry[write]=brightness;
            float middle=0,side=0;
            left.Process(dry,write,age,dt,ref middle,ref side);
            right.Process(dry,write,age,dt,ref middle,ref side);
            ceiling.Process(dry,write,age,dt,ref middle,ref side);
            write=(write+1)&Mask;
            // Fade the input only. Existing energy remains audible when
            // the car crosses a portal, then dies out in the open.
            late+=dt*17*(send-late);
            float impulse=second.AllPass(first.AllPass(late*(brightness+.39f*middle),age),age)*.352f;
            float p=a.Read(age,dt*8.1f),q=b.Read(age,dt*8.1f);
            float r=c.Read(age,dt*8.1f),s=d.Read(age,dt*8.1f);
            a.Feed(impulse,.5f*(p+q+r+s));b.Feed(-impulse,.5f*(p-q+r-s));
            c.Feed(impulse,.5f*(p+q-r-s));d.Feed(impulse,.5f*(p-q-r+s));
            age=System.Math.Min(Mask+1,age+1);
            float gain=1-.41f*cabin;
            recover*=1-dt*211;
            priorL=Lerp(gain*(middle+.53f*(p+r-q+s)),carryL,recover);
            priorR=Lerp(gain*(side+.601f*(p-r+q+s)),carryR,recover);
            center+=priorL;width+=priorR;
        }
    }
}
