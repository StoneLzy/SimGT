using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // The audio thread only consumes scalar targets. No locks, Unity calls
    // or managed allocations in the render loop. All gains ramp per sample.
    public sealed class MotorDSP
    {
        public volatile float rpm,throttle,speed,boost,wet,rain,level,cueLevel,cockpit;
        public volatile float engineMix=1,roadMix=1,tyreMix=1,trafficMix=1,alertMix=1;
        public volatile float listening=1,travelRate=1,stereo=1;
        public volatile float focusGain=1,pack=1,orientation,trackMic;
        public volatile float phase,wiper,film,pickup,service=-1,focusPan,far;
        public volatile bool feeding;
        public readonly Reflections room=new Reflections();
        readonly KerbSet joints=new KerbSet();
        readonly WetSound water=new WetSound();
        public EngineOrders Orders{set{engine.residual=value;foreach(var voice in voices)voice.texture=value;}}
        public byte[] DropSamples{set=>water.grains.samples=value;}
        readonly ServiceAudio crew=new ServiceAudio();
        public volatile uint fl,fr,rl,rr,surface;
        public volatile int car,exhaust,intake,shiftId,impactId,beepId;
        public volatile bool turbo,raceCue;
        public volatile float force,tickHz,impactPan;
        public const int Rivals=7;
        public readonly TrafficVoice[] voices=new TrafficVoice[Rivals];
        public TrafficVoice left=>voices[0];
        public TrafficVoice right=>voices[1];
        public TrafficVoice third=>voices[2];
        public TrafficVoice fourth=>voices[3];
        public MotorDSP(){for(int i=0;i<Rivals;i++)voices[i]=new TrafficVoice(i);}
        readonly StereoBody bodySound=new StereoBody();
        float fieldLevel=1,mainLevel=1,wideAir,wideWind,wideFloor,wideLow;
        readonly PowerVoice engine=new PowerVoice();
        TyreVoice a,b,c,d;
        Resonator gravelTick,bodyHit,gearbox,chassis;
        float amount,gas,road,grip,others,alerts,inside,pace,track,shower;
        float high,air,roller,wind,side,low,low2,rumble,thump,roar;
        float grass,stones,sand,stoneTick,whirl;
        float hand=1,pan,muffle,airLoss,mainLow;
        float hit,click,clunk,impactSide,shiftBody,bodyNoise,signal,tailCue,cuePhase,frequency,cueAttack;
        float motorL,motorR,stoneSide,mix=1,tyreLowL,tyreLowR,compression;
        int changes,hits,beeps,cut=-1;
        bool warning;
        uint random=12735853;
        const float Tau=PI*2;
        static float Osc(float phase)=>Sin(Tau*phase);
        float Noise(){
            uint x=random;x^=x<<13;x^=x>>17;x^=x<<5;random=x;
            return (x&0xffff)/32768f-1;
        }
        public void Tyres(ContactSound capture){
            fl=capture.fl;fr=capture.fr;rl=capture.rl;rr=capture.rr;surface=capture.surface;
            joints.metres=capture.metres;joints.rate=capture.rate;
            joints.offsets=capture.offsets;joints.weights=capture.weights;
        }
        public void Process(float[] data,int channels,int rate){
            if(rate<8000||channels<=0||data.Length%channels!=0){Array.Clear(data,0,data.Length);return;}
            float dt=1f/rate,slow=dt*21,fast=dt*43,noise=Sqrt(rate/48000f);
            int id=Limit(car,0,Model.All.Length-1);
            var model=Model.All[id];
            float drive=Max(0,speed),rainfall=Sat(rain),wetness=Sat(wet),camera=Sat(cockpit);
            float output=Sat(level),cue=Sat(cueLevel)*Sat(alertMix),duck=Sat(listening);
            float eng=Sat(engineMix),surfaceMix=Sat(roadMix),tire=Sat(tyreMix),ai=Sat(trafficMix);
            float travel=1/(Tau*model.radius);
            float sideAxis=Clamp(stereo,-1,1),facing=Clamp(focusPan,-.8f,.8f),distance=Sat(far);
            float pickupLevel=Sat(pickup),weight=Sat(focusGain),packLevel=Sat(pack),remote=Sat(trackMic);
            float detail=Min(dt*15517,.95f),broad=Min(dt*6481,.9f);
            uint floor=surface;
            float curb=ContactSound.Part(floor,0),grassTarget=ContactSound.Part(floor,8);
            float sandTarget=ContactSound.Part(floor,16),rockTarget=ContactSound.Part(floor,24);
            bool ev=model.Electric;
            a.Set(fl,dt,1.014f);b.Set(fr,dt,.967f);c.Set(rl,dt,1.039f);d.Set(rr,dt,.986f);
            engine.Set(model,id,rpm,throttle,boost,dt,exhaust,intake,turbo);
            if(changes!=shiftId){changes=shiftId;clunk=ev?0:model.dualClutch?.42f:model.sequential?.94f:.67f;}
            if(hits!=impactId){hits=impactId;hit=Sat(force*.079f);impactSide=Clamp(impactPan,-.55f,.55f);}
            if(beeps!=beepId){
                beeps=beepId;tailCue=click;signal=1;cuePhase=0;cueAttack=0;
                frequency=Clamp(tickHz,200,1510);warning=raceCue;
            }
            // Skip expensive synthesis in the lounge, but keep the menu cue
            // independent of the vehicle fader so it is never cut off.
            bool live=output>0||amount>.00005f;
            if(!live){hit=clunk=amount=0;room.Stop();cut=-1;}
            else {
                int splice=room.cut;
                bool fresh=splice!=cut;cut=splice;
                joints.Set(curb,drive,Clamp(travelRate,0,3),model.wheelbase,fresh);
                room.Begin(rate,camera);
                foreach(var voice in voices)voice.Read(rate,camera,fresh);
                bodySound.Begin(model,rate,fresh,camera,remote,orientation);
                water.Begin(dt,phase,film,wiper,model.length,fresh);
                crew.Begin(service,feeding,model,fresh);
                if(fresh){hit=0;clunk=0;}
            }
            if(!live&&signal<.00012f&&Abs(tailCue)<.00002f){
                Array.Clear(data,0,data.Length);return;
            }
            for(int i=0;i<data.Length;i+=channels){
                float center=0,width=0;
                alerts+=fast*(cue-alerts);
                if(live){
                    amount+=slow*(output-amount);
                    mix+=dt*6.4f*(duck-mix);
                    gas+=fast*(eng-gas);road+=fast*(surfaceMix-road);
                    fieldLevel+=slow*(packLevel-fieldLevel);mainLevel+=fast*(weight-mainLevel);
                    grip+=fast*(tire-grip);others+=fast*(ai-others);
                    inside+=slow*(camera-inside);pace+=fast*(drive-pace);
                    track+=slow*(wetness-track);shower+=slow*(rainfall-shower);
                    float n=Noise()*noise,m=Noise()*noise;
                    float engineWave=engine.Step(dt,n,m,inside);
                    float l=a.Sample(Noise()*noise,dt)+c.Sample(Noise()*noise,dt);
                    float r=b.Sample(Noise()*noise,dt)+d.Sample(Noise()*noise,dt);
                    tyreLowL+=broad*(l-tyreLowL);tyreLowR+=broad*(r-tyreLowR);
                    l=Lerp(l,tyreLowL,inside*.72f);r=Lerp(r,tyreLowR,inside*.72f);
                    float tyreBus=grip*(1-inside*.346f);
                    // Tyre carcass, rail joints, speed-dependent wind and
                    // moving-water spray have distinct spectra. Standing
                    // water is silent until a tyre actually displaces it.
                    float velocity=Sat(pace/64),roll=Sat(pace*.192f);
                    whirl+=dt*pace*travel;whirl-=Floor(whirl);
                    hand+=fast*(sideAxis-hand);
                    pan+=fast*(facing-pan);
                    muffle+=slow*(distance-muffle);
                    high+=detail*(n-high);air+=dt*2517*(high-air);
                    roller+=dt*261*(air-roller);side+=broad*(m-side);
                    low+=dt*1171*(m-low);low2+=dt*123*(low-low2);
                    wind+=dt*419*(n-wind);rumble+=dt*736*(n-rumble);thump+=dt*188*(rumble-thump);
                    roar+=dt*73*(low-roar);
                    float tyreBed=(.054f+.132f*velocity)*roll;
                    float dry=tyreBed*((air-roller)*(.84f+.091f*Osc(whirl))+roller*1.32f+low*.42f);
                    float wake=velocity*velocity*((low-low2)*.281f+(wind-roar)*.391f+side*.043f);
                    water.Sample(dt,n,m,inside,velocity,roll,shower,track,pickupLevel,out float rainNoise,out float rainWidth);
                    grass+=fast*(grassTarget-grass);
                    sand+=fast*(sandTarget-sand);stones+=fast*(rockTarget-stones);
                    joints.Sample(dt,n,m,rumble,low,out float concrete,out float kerbWidth);
                    crew.Sample(dt,n,m,low,out float work,out float tools);
                    float stoneRate=(117+247*velocity)*dt;
                    if(m>(1-stoneRate)*noise){
                        stoneTick=1-(1-m/noise)/stoneRate;stoneSide=n/noise*.61f;
                    }
                    stoneTick*=1-dt*165;
                    float rock=gravelTick.Band(m,Min(.59f,dt*PI*(975+515*stoneTick)),.77f);
                    float ticks=(stones+.18f*sand)*stoneTick*(rock*.88f+side*.215f);
                    float loose=grass*((low-low2)*.453f+air*.086f+rumble*.31f)
                        +sand*(side*.103f+air*.269f+wind*.45f)
                        +stones*(low*.419f+high*.117f+roller*.54f)+ticks;
                    float roadScene=dry+wake+concrete+loose+work;
                    // Air, side windows and tyre beds have independent turbulence
                    // on either side, not a copy of the centre channel.
                    float sheet=Noise()*noise;
                    wideAir+=detail*(sheet-wideAir);wideWind+=dt*775*(wideAir-wideWind);
                    wideFloor+=dt*1955*(wideAir-wideFloor);wideLow+=dt*195*(wideWind-wideLow);
                    float diffuse=roll*(wideFloor-wideLow)*(.032f+.105f*velocity)+
                        velocity*velocity*(.213f*(wideWind-wideLow)+.028f*(wideAir-wideFloor));
                    float roadSide=diffuse+(side-low)*(.013f*velocity)+kerbWidth+tools
                        +(wind-low)*(.054f*velocity)+ticks*stoneSide;
                    bodyNoise+=dt*2371*(roadScene-bodyNoise);
                    roadScene=Lerp(roadScene,.55f*bodyNoise+.222f*roadScene,inside);
                    // Cabin rain is already an interior source. Keep it
                    // out of the exhaust and track reflection network.
                    // Mechanical shift and collision transients include a
                    // brief initial contact, followed by slower body decay.
                    float slam=bodyHit.Band(n,dt*PI*117,.41f);
                    float mass=chassis.Band(m,dt*PI*64,.49f);
                    float damage=hit*(1.61f*slam+1.21f*mass+rumble*.837f+hit*(.235f*side+.338f*air));
                    float metal=gearbox.Band(n,dt*PI*277,.274f);
                    shiftBody+=dt*109*(clunk-shiftBody);
                    float shift=shiftBody*(.535f*metal+.442f*low+.045f*side);
                    clunk*=1-dt*30;hit*=1-dt*10;
                    float rival=0,rivalSide=0;
                    foreach(var voice in voices){
                        voice.Sample(dt,noise,out float p,out float ps);
                        rival+=p;rivalSide+=ps;
                    }
                    bodySound.Mix(engine.induction,engine.exhaustWave,engineWave,dt,inside,hand,out float motorRoom,out float sourceSide);
                    // Leave the transient cues and tyre onset intelligible
                    // under an external track. Make space first in continuous
                    // engine, wind and traffic, only while music is playing.
                    float blend=1-mix;
                    compression+=dt*(Abs(engineWave)>compression?37:6)*(Abs(engineWave)-compression);
                    float bed=road*(1-.84f*blend);
                    float traffic=others*fieldLevel*Lerp(.795f,1f,remote)*(1-.296f*inside)*(1-.74f*blend);
                    float motorGain=gas*(1-.72f*blend*Smooth((compression-.021f)/.091f));
                    tyreBus*=1-.26f*blend;
                    float power=motorGain*(engineWave+motorRoom)*mix,environment=roadScene*bed*mix;
                    float field=mix*traffic*rival,contact=(l+r)*tyreBus;
                    float attack=(gas*shift+damage)*(1-.46f*blend);
                    float direct=power+environment+attack+contact;
                    mainLow+=broad*(direct-mainLow);
                    airLoss+=dt*3668*(mainLow-airLoss);
                    direct=Lerp(direct,.31f*mainLow+.69f*airLoss,muffle);
                    center=mainLevel*direct+field+rainNoise*bed*mix;
                    width=mainLevel*(hand*(mix*bed*roadSide*(1-.31f*inside)+(l-r)*tyreBus*.45f)
                        +mix*motorGain*sourceSide+damage*impactSide*(1-.46f*blend)-pan*direct)
                        +mix*(hand*bed*rainWidth+traffic*rivalSide);
                    room.Mix(mainLevel*(power+contact*.77f+attack*.87f+environment*.61f)+field*.66f,dt,ref center,ref width);
                    center*=amount;width*=amount;
                }
                // A short attack and an exponential tail keep fast menu
                // navigation and retriggered countdowns free of clicks.
                if(signal>.0001f||Abs(tailCue)>.00001f){
                    float pitch=frequency*(warning?1:.776f+.044f*signal);
                    cuePhase+=dt*pitch;cuePhase-=Floor(cuePhase);
                    cueAttack+=dt*(warning?510:730)*(1-cueAttack);
                    float tone=Osc(cuePhase)+.216f*signal*Osc(cuePhase*2+.016f);
                    click=tailCue+tone*signal*cueAttack*(warning?.144f:frequency>700?.081f:.069f);
                    center+=click*alerts;
                    signal*=1-dt*(warning?12:frequency>700?19:33);
                    tailCue*=1-dt*999;
                }else click=0;
                motorL=center+width;motorR=center-width;
                for(int ch=0;ch<channels;ch++){
                    float sample=channels==1?center:ch==0?motorL:ch==1?motorR:0;
                    data[i+ch]=sample/(1+Abs(sample)*.92f);
                }
            }
        }
    }
}
