using static System.MathF;
using static SimGT.SMath;
namespace SimGT
{
    // One independent engine per opponent. The leading ear hears the
    // direct arrival. Shadowing around the head mainly affects treble.
    public sealed class TrafficVoice
    {
        public volatile float electrical,rotorSpeed;
        public volatile float rpm,gain,pan,load,speed,skid,wet,rear,distance,boost;
        public volatile int entrant=-1,car,exhaust,intake;
        public volatile float doppler=1,redline,micAxis;
        public volatile int turboStage,antiLag;
        public volatile bool turbo,built3S;
        internal EngineOrders texture;
        readonly float[] flight=new float[256];
        uint seed;
        RecordedMotor engine;
        ElectricVoice motor;
        HybridSound assist;
        bool integrated;
        EngineState state;
        float pitch,charge;
        int slot,write,age,last=-2,engineID=-2;
        float hertz,amount,angle,phase,order,across,level,open,air,beat;
        float style,body,rate,breath,slide,gas,drive,travel,road,traction,plume;
        float red,driveBoost,induction,pipeGain;
        float carryLeft,carryRight,release,prevLeft,prevRight,voiceLP,headLP,shade;
        float airDamping,hemisphere,obscured,taps,shadowDamping,trim;
        Resonator pipe,tread;
        bool ev;
        public TrafficVoice(int index=0){
            slot=index;seed=37425783u+(uint)index*194447u;
        }
        float Random(){
            uint x=seed;x^=x<<13;x^=x>>17;x^=x<<5;seed=x;
            return (x&0xffff)/32768f-1;
        }
        public void Read(int hz,float cabin,bool cut){
            int next=entrant,id=Limit(car,0,Model.All.Length-1);
            var model=Model.All[id];
            var setup=new EngineState(model,doppler,redline,micAxis,speed,turbo,turboStage,antiLag,built3S);
            hertz=Clamp(rpm/120,model.Direct?0:645/120f,290);
            level=Clamp(gain,0,1.27f);
            bool changed=next!=last||engineID!=id||state.built!=setup.built;
            state=setup;red=120/state.limit;
            if(changed){
                last=next;engineID=id;
                ev=model.Electric;order=ev?8:EngineOrders.Events(model);
                pitch=state.pitch;charge=Clamp(boost,-1,1.6f);
                style=model.Competition?1.121f:model.year<=1987?.953f:1;
                body=101+80*Sat(1-model.peakTorque/730);
                engine.Setup(texture?.field,model,id,slot+1,state.built);
                phase=Frac(.341f*(slot+1)+.17f*(id+1));
                if(ev)motor.Setup(texture?.field,phase);
                integrated=model.eCVT||model.PrototypeERS;
                if(integrated)assist.Setup(model,texture?.field);
                rate=hertz;gas=Sat(load);
                air=road=breath=beat=slide=drive=0;
                pipe.Clear();tread.Clear();
            }
            engine.Configure(state);
            if(integrated)assist.Set(rotorSpeed,electrical);
            // A cut resets the listener path, never the engine clock.
            if(cut||changed){
                carryLeft=prevLeft;carryRight=prevRight;release=1;
                angle=Clamp(pan,-1,1);
                amount=shade=voiceLP=headLP=0;
                write=age=0;
            }
            across=Clamp(pan,-1,1);open=Sat(load);
            travel=Sat(speed/51);traction=Sat(skid);plume=Sat(wet);
            driveBoost=Clamp(boost,-1,1.7f);
            induction=Sat(intake/3f);pipeGain=Sat(exhaust/3f);
            float metres=Max(0,distance),behind=Sat(rear);
            hemisphere=behind;
            // Air loss at distance. Window glass attenuates intake hiss
            // substantially more than the low exhaust orders.
            float corner=(13800-7760*cabin)/(1+.026f*metres+.353f*behind);
            airDamping=1-Exp(-2*PI*corner/hz);
            shadowDamping=1-Exp(-2*PI*(1380+370*cabin)/hz);
            trim=1-.105f*behind;
            // Spherical head path, max delay near 0.65 ms at 90 degrees.
            float a=Abs(across);
            taps=Min(254,hz*(.00051f+.000144f*a*a)*a);
        }
        static float Frac(float t)=>t-Floor(t);
        public void Sample(float dt,float noise,out float middle,out float side){
            if(level<=0&&amount<.0001f&&release<.0001f){middle=side=0;return;}
            amount+=dt*44*(level-amount);
            angle+=dt*52*(across-angle);
            rate+=dt*58*(hertz-rate);gas+=dt*35*(open-gas);drive+=dt*23*(travel-drive);
            slide+=dt*36*(traction-slide);
            float n=Random()*noise;
            beat+=dt*79*(n-beat);
            pitch+=dt*49*(state.pitch-pitch);
            charge+=dt*27*(driveBoost-charge);
            float turn=dt*rate*pitch*(1+.053f*beat);
            phase=Frac(phase+turn);
            air+=Min(.94f,dt*3506)*(n-air);breath+=dt*652*(air-breath);
            road+=Min(.95f,dt*14204)*(n-road);
            float tire=tread.Band(n,dt*PI*(418+246*drive),.47f);
            float note;
            if(ev){
                note=motor.Read(dt,turn,phase,120*rate,Sat(rate*red),gas,charge,road-air);
            }else if(engine.active){
                float rev=Sat(rate*red);
                float baseWave=engine.Read(dt,turn,rev,gas,charge,pipeGain,induction,0);
                float chest=pipe.Band(baseWave+air*.18f,dt*PI*body,.66f);
                note=(baseWave+.16f*chest+air*(.027f+.056f*gas))*style;
                note=note/(1+.68f*Abs(note));
            }else{
                float pulse=2*PI*phase;
                note=(Sin(pulse*order)+.26f*Sin(2*pulse*order)+.24f*Sin(pulse*2))*(.064f+.089f*gas);
            }
            if(integrated)note=assist.Mix(note,dt,120*rate,pitch,road-air);
            note+=drive*((air+.71f*breath)*.085f+road*(.029f+.084f*plume))+slide*tire*.195f;
            voiceLP+=airDamping*(note-voiceLP);
            obscured+=dt*32*(hemisphere-obscured);
            float dry=amount*trim*voiceLP;
            flight[write]=dry;
            shade+=dt*54*(taps-shade);
            int k=(int)shade;
            float late=age>k?Lerp(flight[(write-k)&255],flight[(write-k-1)&255],shade-k):dry;
            age=System.Math.Min(256,age+1);write=(write+1)&255;
            headLP+=shadowDamping*(late-headLP);
            float amountSide=Abs(angle);
            float near=dry*(1+.224f*amountSide);
            float far=Lerp(late,headLP,amountSide*(.635f+.13f*obscured))*(1-.484f*amountSide);
            float l=angle<0?near:far,r=angle<0?far:near;
            release*=1-dt*152;
            prevLeft=Lerp(l,carryLeft,release);
            prevRight=Lerp(r,carryRight,release);
            middle=.5f*(prevLeft+prevRight);side=.5f*(prevLeft-prevRight);
        }
    }
}
