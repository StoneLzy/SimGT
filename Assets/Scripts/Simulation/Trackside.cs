using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // One immutable set of crank-angle recordings shared by the replay,
    // streaming device, player and all seven AI. Credits in Notices/Trackside.
    sealed class Trackside
    {
        public enum Mic {
            TwinCam,Lift,Tail,Ford,Circuit,Vtec,Casing,Classic,Cabin,Idle,Back,Mount,
            Six,Bavaria,Opposed,BoxIdle,Induction,Compression,
            Diamond,DiamondBack,DiamondIdle,Rally,Hachi,Jazz,CivicOff,
            Cento,CentoOff,CentoIdle,Cooper,CooperOff,CooperIdle,SwiftIdle,SwiftRev,
            Elise,EliseOff,BoxFour,BoxFourIdle,Golf,Bimmer,Detroit,Tdi,TdiOff,TdiIdle,
            Skyline,SkylineIdle,LexusOff,LexusV8,LexusIdle,RingTen,Rotor,RotorOff,
            Roadster,RoadsterOff,RoadsterIdle,Five,M3,M3Top,M3Off,AmgIdle,Panda,
            CorollaIdle,Coil,FlatSix,FlatSixOff,V12Idle,SmallBlock,SmallOff,SmallIdle,
            CoyoteIdle,Carrera,FlatIdle,V12,V12Off,VR,VROff,VRIdle,ItaliaIdle,Crx,ZedIdle,BmwIdle,Triple,TripleOff,Fiesta,S2000,LexusLow,
            Count
        }
        internal const int Size=8192;
        const int Mask=Size-1;
        readonly Take[] recordings=new Take[(int)Mic.Count];
        public readonly float[] valve;
        public Trackside(byte[] file){
            if(file==null||file.Length<12||BitConverter.ToInt32(file,0)!=0x34535254||
               BitConverter.ToInt32(file,4)!=Size||BitConverter.ToInt32(file,8)!=recordings.Length)
                throw new ArgumentException("Bad engine recording pack");
            int cursor=12;
            // Match names, never indexes in the Python list. A reordered
            // build cannot silently put another engine into a car.
            for(int i=0;i<recordings.Length;i++){
                if(cursor>file.Length-4)throw new ArgumentException("Missing engine recording");
                int n=file[cursor++],rows=file[cursor++],period=file[cursor++],len=file[cursor++];
                if(rows<2||rows>40||n<2||n>12||period<4||period>24||len==0||
                   cursor>file.Length-len-Size*rows*2)throw new ArgumentException("Bad engine recording");
                string key=System.Text.Encoding.ASCII.GetString(file,cursor,len);
                if(!Enum.TryParse(key,out Mic id)||(uint)id>=recordings.Length||id.ToString()!=key||Get(id)!=null)
                    throw new ArgumentException("Bad engine recording name: "+key);
                cursor+=len;
                recordings[(int)id]=new Take(file,cursor,n,rows,period);
                cursor+=Size*rows*2;
            }
            if(cursor>file.Length-4)throw new ArgumentException("Missing compressor release");
            int length=BitConverter.ToInt32(file,cursor);cursor+=4;
            if(length<2||length>48000||cursor+length*2!=file.Length)throw new ArgumentException("Unrecognised engine recording data");
            valve=new float[length];
            for(int i=0;i<length;i++,cursor+=2)
                valve[i]=(short)(file[cursor]|file[cursor+1]<<8)*(1f/32768);
        }
        public Take Get(Mic id)=>recordings[(int)id];

        public sealed class Take
        {
            readonly float[] clip,makeup;
            public readonly int steps,period,events;
            public readonly float increment,firingPhase;
            public Take(byte[] src,int start,int events,int layers,int turns){
                clip=new float[layers*Size];
                steps=layers-1;period=turns;this.events=events;
                increment=Size/(float)(turns*events);
                for(int i=0;i<clip.Length;i++,start+=2)
                    clip[i]=(short)(src[start]|src[start+1]<<8)*(1f/32768);
                // Calculate phase of the first actual firing harmonic
                // once from the middle row. Each layer's crank rate stays
                // locked; only its starting phase is adjusted.
                int row=layers/2*Size;
                double real=0,imag=0,angle=2*Math.PI*events*turns/Size;
                double cs=Math.Cos(angle),sn=Math.Sin(angle),x=1,y=0;
                for(int k=0;k<Size;k++){
                    real+=clip[row+k]*x;imag-=clip[row+k]*y;
                    double next=x*cs-y*sn;y=x*sn+y*cs;x=next;
                }
                firingPhase=(float)(Math.Atan2(imag,real)/(2*Math.PI));
                // Adjacent phase-aligned grains can be almost identical at
                // idle and much less correlated on boost. Precompute the
                // midpoint correction for each pair once on the main thread.
                makeup=new float[steps];
                for(int j=0;j<steps;j++){
                    double cross=0,total=0;
                    for(int k=j*Size;k<(j+1)*Size;k++){
                        float a=clip[k],b=clip[k+Size];
                        cross+=2*a*b;total+=a*a+b*b;
                    }
                    float rho=Clamp((float)(cross/Math.Max(total,1e-9)),0,1);
                    makeup[j]=4*(Sqrt(2/(1+rho))-1);
                }
            }
            public float Phase(float offset)=>firingPhase+offset*period*events;
            public float Align(float offset,float phase){
                float diff=phase-Phase(offset);
                diff-=Floor(diff+.5f);
                float pos=offset+diff/(period*events);
                return pos-Floor(pos);
            }
            public float Read(float p,float zone){
                int index=(int)p;
                float u=p-index,v=Sat(zone)*steps;
                int row=Math.Min((int)v,steps-1);
                int a=row*Size+(index&Mask),b=row*Size+((index+1)&Mask);
                float s=Lerp(clip[a],clip[b],u),t=Lerp(clip[a+Size],clip[b+Size],u);
                v-=row;
                return Lerp(s,t,v)*(1+makeup[row]*v*(1-v));
            }
        }

        public struct Cursor
        {
            Take take;
            double at,position;
            float scale,grain,fade;
            // Let the recorded waveform run continuously. Select another
            // whole-cycle offset only every 4--8 work cycles, and crossfade
            // both moving read heads over three complete work cycles.
            // The old one-cycle selection produced audible fast flutter
            // in the Jazz exhaust around 5700 rpm. No pitch change or
            // sample-time jump occurs while a head advances.
            int activeOffset,targetOffset,remaining;
            uint sequence;
            bool vary,transition;
            public void Pick(Trackside set,Mic mic,float events,float offset){
                take=set.Get(mic);
                scale=take.increment*events;at=offset*Size;
                vary=mic==Mic.CivicOff||mic==Mic.Jazz||mic==Mic.SwiftRev;
                grain=Size/(float)take.period;position=at/grain;
                position-=Math.Floor(position);
                sequence=(uint)(offset*16777216)+((uint)mic+1)*31337;
                activeOffset=targetOffset=0;
                remaining=4+(int)(sequence%5);
                transition=false;fade=0;
            }
            float Sample(int offset,float band){
                double p=at+offset*grain;
                if(p>=Size)p-=Size;
                return take.Read((float)p,band);
            }
            public float Read(float turn,float band){
                double advance=turn*scale;
                at+=advance;if(at>=Size)at-=Size;
                if(!vary)return take.Read((float)at,band);
                position+=advance/grain;
                if(position>=1){
                    position-=Math.Floor(position);
                    if(--remaining<=0&&!transition){
                        sequence^=sequence<<13;sequence^=sequence>>17;sequence^=sequence<<5;
                        targetOffset=(int)(sequence%(uint)take.period);
                        transition=targetOffset!=activeOffset;
                        fade=0;
                        remaining=4+(int)((sequence>>16)%5);
                    }
                }
                float first=Sample(activeOffset,band);
                if(!transition)return first;
                fade+=(float)(advance/grain)/3f;
                if(fade>=1){activeOffset=targetOffset;transition=false;return Sample(activeOffset,band);}
                return Lerp(first,Sample(targetOffset,band),Smooth(fade));
            }
        }
    }

    // Same order and recovery response for the player and for a passing EV.
    // The measured cabin tone is one layer. The rotor and reduction gear
    // remain synthesised. Regen depends on motor current, never on exhaust.
    struct ElectricVoice
    {
        Trackside.Cursor coil;
        float current,mesh,energy;
        bool measured;
        public void Setup(Trackside set,float offset){
            measured=set!=null;
            if(measured)coil.Pick(set,Trackside.Mic.Coil,12,offset);
            current=mesh=0;energy=.04f;
        }
        public float Read(float dt,float turn,float phase,float rpm,float rev,float gas,float amps,float air){
            float moving=Sat(rpm*.0014f),regen=Sat(-amps);
            current+=dt*29*(Sat(Abs(amps)+.29f*gas)-current);
            float measuredTone=measured?coil.Read(turn,rev):0;
            mesh+=Min(.95f,dt*9410)*(measuredTone-mesh);
            float angle=phase*(2*PI);
            float rotor=Sin(8*angle);
            float gear=.245f*rotor+.20f*Sin(2*angle)+.31f*regen*Sin(6*angle);
            // Only one source for the 12th order. Doubling it with the
            // oscillator would cause periodic cancellation at low speed.
            // Keep the measured line steady as its sidebands crossfade.
            if(measured){
                energy+=dt*138*(mesh*mesh-energy);
                gear+=mesh*Min(6.1f,.586f/Sqrt(energy+.0012f));
            }else gear+=.61f*Sin(12*angle+.12f*rotor);
            return moving*((.021f+.036f*current)*gear+(.018f+.014f*gas)*air);
        }
    }

    // Sampled at the start of a block. Speed at the microphone changes
    // playback pitch, never the valve timing, boost or load of the motor.
    readonly struct EngineState
    {
        public readonly float pitch,limit,axis,stage,antiLag;
        public readonly bool turbo,built;
        public EngineState(Model model,float doppler,float redline,float micAxis,float speed,
                           bool fitted,int turboStage,int lag,bool forged){
            pitch=Clamp(doppler,.68f,1.48f);
            limit=redline>1000?redline:model.limit;
            axis=Clamp(micAxis,-1,1);
            turbo=!model.Electric&&(model.Turbo||fitted);
            built=turbo&&forged&&model.file=="Altezza";
            stage=turbo?Sat(turboStage/3f):0;
            antiLag=turbo?Sat(lag*.5f)*Smooth((speed-3)*.25f):0;
        }
    }

    // Four readings of a single engine cycle. All four cursors keep moving
    // even under a closed throttle or while the listener changes camera.
    struct RecordedMotor
    {
        EngineVoicing voice;
        EngineState state;
        Trackside.Cursor tail,block,back,tick;
        Resonator collector,airbox;
        float pipeFilter,mid,breath,deep,coastBody,coastLip,cooling,sub;
        float shape,tone,colour,lowBand,tune,ram,relief,push,direction,triple;
        float[] surge;
        float boostHold,rate,head,volume,throttleLag,valveFilter;
        bool toyotaTriple,roadHybrid;
        public float inlet,pipe;
        public bool active;
        public void Setup(Trackside set,Model spec,int id,int index,bool built){
            this=default;
            voice=EngineVoicing.For(spec.file,built);
            active=set!=null&&!spec.Electric&&voice.level>0;
            if(!active)return;
            surge=set.valve;head=surge.Length;
            int events=EngineOrders.Events(spec);
            int seed=(id+1)*137+(index+1)*491;
            float Offset(int k)=>((seed*k+179)&4095)*(1f/4096);
            float first=Offset(13),second=Offset(33),lift=Offset(27);
            if(voice.coast==Trackside.Mic.CivicOff&&(spec.file=="Fit"||spec.file=="Swift")){
                // These related measured layers had conflicting arbitrary
                // initial firing phases. After removing the loud repeating
                // sidebands the remaining main tones cancelled, making lift
                // sound thin and raspy. Align only the two diagnosed cars to
                // the pull's measured firing phase; no change in clock or
                // rpm, no synthesis of another engine or change to voicing.
                float phase=set.Get(voice.pull).Phase(first);
                lift=set.Get(voice.coast).Align(lift,phase);
                // Keep the measured pull/coast pressure phase aligned.
                // The measured Jazz induction layer on Swift benefits
                // from that alignment. Fit has an independently recorded
                // Casing contact mic: retain its original phase, which
                // avoids a strong mid-order beat under load.
                if(voice.induction==Trackside.Mic.Jazz)
                    second=set.Get(voice.induction).Align(second,phase+.125f);
            }
            tail.Pick(set,voice.pull,events,first);
            block.Pick(set,voice.induction,events,second);
            back.Pick(set,voice.coast,events,lift);
            tick.Pick(set,voice.idle,events,Offset(35));
            colour=Sat((spec.limit-4500)/4300);
            shape=Sat(spec.peakTorque/640f);
            tone=7800+5820*colour+(spec.Competition?1030:0)-1480*shape;
            toyotaTriple=spec.file=="GRYaris";
            roadHybrid=spec.eCVT;
            bool fourRotor=EngineOrders.FourRotor(spec);
            if(fourRotor)tone*=.88f;
            if(roadHybrid)tone*=.78f;
            lowBand=(fourRotor||EngineOrders.TwinRotor(spec))?.09f:spec.year<1983?.19f:.155f;
        }
        public void Configure(EngineState target)=>state=target;

        // Toyota Technical Review 66, section 3, figures 3 and 4. The
        // 720-degree clock is half crank speed. Blend the two groups of
        // sidebands in the torque plateau, then expose higher firing orders.
        float Triple(float turn,float rpm,float inside){
            triple+=turn;triple-=Floor(triple);
            float a=triple*(2*PI);
            float low=Smooth((rpm-2600)/400);
            float mid=Smooth((rpm-3800)/400);
            float top=Smooth((rpm-4800)/400);
            float rough=Sin(a)*Lerp(Sin(6*a),Sin(9*a),mid)*low*(1-top);
            float smooth=(.73f*Sin(12*a)+.41f*Sin(15*a))*top;
            return (.53f+.47f*inside)*(.043f*rough+.026f*smooth);
        }
        public float Read(float dt,float turn,float rev,float gas,float boost,float exhaust,float intake,float inside){
            float rpm=state.limit*rev;
            float low=1-Smooth((rpm-830)/995);
            float cam=voice.cam>0?Smooth((rpm-voice.cam+190)/545):0;
            float a=tail.Read(turn,(rev-lowBand)/(1-lowBand));
            float b=block.Read(turn,(rev-.20f)*1.25f);
            float c=back.Read(turn,(rev-.142f)*1.17f);
            float idle=tick.Read(turn,(rpm-660)/1190);
            // Retain the uneven pulses on lift while suppressing road and
            // valve hiss. A loaded turbine and anti-lag delay the roll-off.
            coastBody+=Min(.89f,dt*(2944+3702*rev))*(c-coastBody);
            coastLip+=Min(.86f,dt*(5170+4280*rev))*(coastBody-coastLip);
            c=.11f*c+.44f*coastBody+.655f*coastLip;
            float pressure=state.turbo?Sat(boost):0;
            float chase=state.antiLag*pressure*Smooth((rpm-2110)/1780)*(1-Smooth(gas/.58f));
            tune+=dt*29*(exhaust-tune);
            ram+=dt*29*(intake-ram);
            direction+=dt*39*(state.axis-direction);
            relief+=dt*18*((1-gas)*Smooth((rev-.235f)*3.4f)*(1-.29f*chase)-relief);
            push+=dt*43*(Sat(.13f+gas*.86f+.17f*pressure+.22f*chase)-push);
            float boostAir=.8f+.24f*push+.29f*tune;
            float throb=a*(.36f+.54f*gas+.153f*rev+.14f*chase)*(1-.64f*relief)
                        +c*(.09f+.49f*relief)*(1-.64f*gas);
            throb=Lerp(throb,.165f*a+.54f*idle,low*(1-.56f*gas));
            pipeFilter+=Min(.95f,dt*tone*boostAir)*(throb-pipeFilter);
            mid+=Min(.91f,dt*(2510+1170*colour))*(pipeFilter-mid);
            breath+=Min(.96f,dt*(6954+8450*push+2100*ram))*(b-breath);
            deep+=dt*1878*(breath-deep);
            // The part changes move the two acoustic resonances independently.
            // Keep their centre frequencies fixed in Hz as shaft speed rises.
            float chest=collector.Band(pipeFilter,PI*dt*voice.pipeHz*(1-.126f*tune),.76f);
            float horn=airbox.Band(breath,PI*dt*voice.inletHz*(1+.14f*ram+.08f*cam),.68f);
            float loud=.823f+.113f*rev+.123f*tune+.068f*pressure;
            float body=pipeFilter+.215f*boostAir*(throb-pipeFilter)+(.128f+.12f*shape)*chest+.32f*tune*(pipeFilter-mid);
            // Filter the cabin resonance of the power-split four at low rpm.
            sub+=dt*(roadHybrid?910-310*rev:170)*(body-sub);
            pipe=(body-sub)*loud*voice.level*(1-.114f*direction);
            float bell=voice.opening*(.34f+.76f*push+.25f*ram+.24f*cam)*(.76f+.24f*rev);
            inlet=(breath+(.27f+.18f*cam+.102f*ram)*(b-breath)-.26f*deep
                +(.13f+.16f*cam+.12f*ram)*horn)*bell*voice.level*(1+.19f*direction+.08f*pressure*state.stage);
            // GR Yaris sidebands do not belong to the 0.66 L three-cylinder,
            // even though these cars share the same exhaust recording.
            if(toyotaTriple)inlet+=Triple(turn,rpm,inside)*push;
            float note=pipe*(1-.24f*inside)+inlet*(.87f+.17f*inside);
            cooling+=Min(.94f,dt*(3510+3900*rev))*(note-cooling);
            note=Lerp(note,cooling,.39f*relief);
            // Fire a single measured valve release after a fast loaded lift.
            // A gear change, a free rev or a pedal correction alone is silent.
            throttleLag+=dt*10*(gas-throttleLag);
            boostHold+=dt*(pressure>boostHold?31:6.5f)*(pressure-boostHold);
            if(state.turbo&&boostHold>.28f&&throttleLag-gas>.305f&&head>7920&&rev>.285f){
                volume=(.093f+.082f*ram+.068f*state.stage)*boostHold*Smooth((rev-.25f)*1.76f);
                rate=.811f+.19f*rev+.068f*gas+.05f*ram-.081f*state.stage+.113f*colour-.08f*shape;
                head=0;
            }
            if(head<surge.Length-1){
                int i=(int)head;
                float sample=Lerp(surge[i],surge[i+1],head-i);
                valveFilter+=Min(.96f,dt*24300)*(sample-valveFilter);
                note+=Lerp(valveFilter,sample,.21f)*volume*(1-.58f*inside);
                head+=dt*24000*rate*state.pitch;
                volume*=1-dt*(gas>.46f?5.9f:.52f);
            }
            return note;
        }
    }
}
