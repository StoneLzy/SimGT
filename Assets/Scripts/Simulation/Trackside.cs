using System;
using static System.MathF;
using static SimGT.SMath;
namespace SimGT
{
    // One immutable set of crank-angle recordings shared by the replay,
    // streaming device, player and all seven AI. Credits in Notices/Trackside.
    sealed class Trackside
    {
        public enum Mic { TwinCam,Lift,Tail,Ford,Circuit,Vtec,Casing,Classic,Cabin,Idle,Back,Mount,
            Six,Bavaria,Opposed,BoxIdle,Induction,Compression }
        const int Size=16384,Mask=Size-1,Turns=12;
        readonly Take[] recordings;
        public readonly float[] valve;
        public Trackside(byte[] file){
            if(file==null||file.Length<16||BitConverter.ToInt32(file,0)!=0x33535254||
               BitConverter.ToInt32(file,4)!=Size||BitConverter.ToInt32(file,8)!=(int)Mic.Compression+1||
               BitConverter.ToInt32(file,12)!=Turns)throw new ArgumentException("Bad engine recording pack");
            int cursor=16;
            recordings=new Take[(int)Mic.Compression+1];
            for(int i=0;i<recordings.Length;i++){
                int n=BitConverter.ToInt32(file,cursor),rows=BitConverter.ToInt32(file,cursor+4);
                if(rows<2||rows>40||n<2||n>12||cursor+8+Size*rows*2>file.Length)throw new ArgumentException("Bad engine recording");
                recordings[i]=new Take(file,cursor+8,n,rows);
                cursor+=8+Size*rows*2;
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
            readonly float[] clip;
            readonly float count;
            public readonly float increment;
            public Take(byte[] src,int start,int events,int layers){
                clip=new float[layers*Size];
                count=layers-1;
                increment=Size/(float)(Turns*events);
                for(int i=0;i<clip.Length;i++,start+=2)
                    clip[i]=(short)(src[start]|src[start+1]<<8)*(1f/32768);
            }
            public float Read(float p,float zone){
                int index=(int)p;
                float u=p-index,v=Sat(zone)*count;
                int row=Math.Min((int)v,(int)count-1);
                int a=row*Size+(index&Mask),b=row*Size+((index+1)&Mask);
                float s=Lerp(clip[a],clip[b],u),t=Lerp(clip[a+Size],clip[b+Size],u);
                v-=row;
                return Lerp(s,t,v)*(1+.48f*v*(1-v));
            }
        }

        public struct Cursor
        {
            Take take;
            float at,scale;
            public void Pick(Trackside set,Mic mic,float events,float offset){
                take=set.Get(mic);
                // The near-side exhaust bank is dominant on the R8 pass.
                scale=take.increment*events*(mic==Mic.Circuit?.5f:1);
                at=offset*Size;
            }
            public float Read(float turn,float band){
                at+=turn*scale;
                if(at>=Size)at-=Size;
                return take.Read(at,band);
            }
        }
    }

    // One cycle clock drives tailpipe, head/casing, and closed throttle
    // recordings. A throttle change never seeks or restarts any recording.
    struct RecordedMotor
    {
        Trackside.Cursor tail,block,back,tick;
        float response,tone,energy,filter,mid,bass,breath,deep,colour;
        float shape,openBias,boxGain,idleGain,tune,relief,push,coastBody,coastLip,cooling;
        float[] surge;
        float boostHold,rate,head,volume,throttleLag;
        int code;
        public float inlet,pipe;
        public bool active;
        public void Setup(Trackside set,Model spec,int id,int index){
            active=set!=null&&!spec.Electric;
            if(!active)return;
            surge=set.valve;
            boostHold=throttleLag=coastBody=coastLip=cooling=volume=0;head=surge.Length;
            int events=EngineOrders.Events(spec);
            int seed=(id+1)*137+(index+1)*491;
            float Offset(int k)=>((seed*k+179)&4095)*(1f/4096);
            var primary=Trackside.Mic.TwinCam;
            var induction=Trackside.Mic.Casing;
            var coast=Trackside.Mic.Compression;
            var idle=Trackside.Mic.Idle;
            bool classic=spec.year<1983;
            bool rotor=EngineOrders.TwinRotor(spec);
            bool us=spec.file=="Stingray"||spec.file=="Mustang"||spec.file=="FordGT";
            bool sports=spec.Competition||spec.file=="SVJ"||spec.file=="Ferrari";
            bool high=spec.file=="Civic"||spec.file=="Elise"||spec.file=="NSX";
            if(events==4){
                if(classic){primary=Trackside.Mic.Classic;coast=Trackside.Mic.Lift;}
                if(spec.file=="Trueno"||spec.file=="Roadster"){induction=Trackside.Mic.Induction;coast=Trackside.Mic.Lift;}
                if(spec.file=="Cooper"||spec.file=="Uno")induction=Trackside.Mic.TwinCam;
                if(spec.file=="Civic"||spec.file=="Elise")primary=Trackside.Mic.Induction;
                if(spec.file=="Bug"||spec.file=="Golf")induction=Trackside.Mic.Mount;
                if(high||spec.file=="E30")induction=Trackside.Mic.Vtec;
                if(spec.Turbo)induction=Trackside.Mic.Mount;
                if(spec.file=="Bug"){idle=Trackside.Mic.BoxIdle;primary=Trackside.Mic.Opposed;}
                if(rotor){primary=Trackside.Mic.Induction;induction=Trackside.Mic.Casing;coast=Trackside.Mic.Lift;}
            }else{
                primary=Trackside.Mic.Tail;coast=Trackside.Mic.Back;
                induction=Trackside.Mic.Cabin;
                if(classic){primary=Trackside.Mic.Classic;induction=Trackside.Mic.Tail;}
                if(high)induction=Trackside.Mic.Vtec;
                if(spec.file=="E36"){primary=Trackside.Mic.Bavaria;induction=Trackside.Mic.Six;coast=Trackside.Mic.Cabin;}
                if(spec.file=="GRSupra"){primary=Trackside.Mic.Six;induction=Trackside.Mic.Mount;coast=Trackside.Mic.Compression;}
                if(spec.file=="R34"){primary=Trackside.Mic.Six;induction=Trackside.Mic.Bavaria;coast=Trackside.Mic.Cabin;}
                if(spec.file=="R35"){induction=Trackside.Mic.Six;coast=Trackside.Mic.Compression;}
                if(spec.file=="Quattro"){induction=Trackside.Mic.Induction;coast=Trackside.Mic.Lift;}
                if(spec.drive==Drive.RR){primary=Trackside.Mic.Opposed;induction=Trackside.Mic.Tail;coast=Trackside.Mic.Compression;idle=Trackside.Mic.BoxIdle;}
                if(us){primary=Trackside.Mic.Ford;induction=Trackside.Mic.Classic;coast=Trackside.Mic.Bavaria;idle=Trackside.Mic.BoxIdle;}
                if(spec.file=="R8"||sports){primary=Trackside.Mic.Circuit;induction=Trackside.Mic.Tail;}
                if(spec.file=="LeMans"){primary=Trackside.Mic.Ford;induction=Trackside.Mic.Cabin;}
                if(spec.file=="LMP"||spec.file=="Ferrari")induction=Trackside.Mic.Vtec;
                if(spec.file=="SVJ")induction=Trackside.Mic.Casing;
                if(spec.file=="GT1"){induction=Trackside.Mic.Opposed;idle=Trackside.Mic.BoxIdle;}
                if(spec.file=="EcoGT")induction=Trackside.Mic.Six;
            }
            if(spec.file=="Hybrid"){induction=Trackside.Mic.Circuit;coast=Trackside.Mic.Back;}
            tail.Pick(set,primary,events,Offset(13));
            block.Pick(set,induction,events,Offset(33));
            back.Pick(set,coast,events,Offset(27));
            tick.Pick(set,idle,events,Offset(35));
            code=rotor?1:high?2:us?3:sports?4:classic?5:0;
            colour=Sat((spec.limit-4500)/4300);
            shape=Sat(spec.peakTorque/640f);
            response=(spec.Turbo?.84f:1)*(classic?.91f:1);
            tone=7500+6300*colour+1200*(sports?1:0)-1750*shape;
            energy=classic?.96f:sports?1.06f:us?1.04f:1f;
            openBias=primary==Trackside.Mic.Classic?.23f:rotor?.06f:.17f;
            boxGain=(induction==Trackside.Mic.Cabin?.35f:us?.57f:rotor?.78f:.53f)*response;
            idleGain=classic?.49f:us?.78f:.69f;
            tune=filter=mid=bass=breath=deep=relief=push=0;
        }
        public float Read(float dt,float turn,float rev,float gas,float boost,float exhaust,float intake,float inside){
            float band=Sat((rev-openBias)/(1-openBias));
            float low=1-Smooth((rev-.106f)*5.7f);
            float cam=code==2?Smooth((rev-.635f)*7.4f):0;
            float a=tail.Read(turn,band);
            float b=block.Read(turn,Sat((rev-.219f)*1.364f));
            float c=back.Read(turn,Sat((rev-.142f)*1.22f));
            float idle=tick.Read(turn,rev*2.56f);
            // Closing the throttle suppresses broadband hiss while leaving
            // the uneven exhaust pulses and cylinder braking audible.
            coastBody+=Min(.89f,dt*(2944+3702*rev))*(c-coastBody);
            coastLip+=Min(.86f,dt*(5170+4280*rev))*(coastBody-coastLip);
            c=.11f*c+.44f*coastBody+.655f*coastLip;
            tune+=dt*29*(exhaust-tune);
            relief+=dt*18*((1-gas)*Smooth((rev-.235f)*3.4f)-relief);
            push+=dt*43*(Sat(.13f+gas*.86f+.17f*boost)-push);
            float boostAir=.8f+.24f*push+.31f*tune;
            float throb=a*(.36f+.54f*gas+.153f*rev)*(1-.64f*relief)+c*(.09f+.49f*relief)*(1-.64f*gas);
            throb=Lerp(throb,.28f*a+.61f*idle*idleGain,low*(1-.56f*gas));
            filter+=Min(.95f,dt*tone*boostAir)*(throb-filter);
            mid+=Min(.91f,dt*(2510+1170*colour))*(filter-mid);
            bass+=dt*651*(mid-bass);
            breath+=Min(.96f,dt*(6954+8450*push+2100*intake))*(b-breath);
            deep+=dt*1878*(breath-deep);
            float loud=energy*(.84f+.115f*rev+.123f*tune+.07f*boost);
            pipe=(filter+.26f*boostAir*(throb-filter)+.261f*shape*bass+.38f*tune*(filter-mid))*loud;
            float bell=boxGain*(.47f+.71f*push+.25f*intake+.295f*cam)*(.76f+.24f*rev);
            inlet=(breath+(.34f+.27f*cam+.11f*intake)*(b-breath)-.16f*deep)*bell;
            float note=pipe*(1-.22f*inside)+inlet*(.87f+.22f*inside);
            cooling+=Min(.94f,dt*(3510+3900*rev))*(note-cooling);
            note=Lerp(note,cooling,.38f*relief);
            // Detect a fast, loaded throttle closure. Atmospheric engines,
            // coasting and small pedal corrections never trigger a valve.
            throttleLag+=dt*10*(gas-throttleLag);
            boostHold+=dt*(boost>boostHold?31:6.5f)*(Sat(boost)-boostHold);
            if(boostHold>.28f&&throttleLag-gas>.305f&&head>7920&&rev>.285f){
                volume=(.17f+.11f*intake)*boostHold*Smooth((rev-.25f)*1.76f);
                rate=.868f+.17f*rev+.067f*gas+.054f*intake;
                head=0;
            }
            if(head<surge.Length-1){
                int i=(int)head;
                note+=Lerp(surge[i],surge[i+1],head-i)*volume*(1-.58f*inside);
                head+=dt*24000*rate;
                volume*=1-dt*(gas>.46f?5.9f:.52f);
            }
            return note;
        }
    }
}
