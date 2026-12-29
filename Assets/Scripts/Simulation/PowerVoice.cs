using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Motor current is signed, and is recorded separately from boost.
    // A stationary or stopped petrol engine does not make induction noise.
    struct HybridSound
    {
        ElectricVoice rotor;
        float speed,phase,load,target,amps;
        bool road,front,initial;
        public float combustion;
        public void Setup(Model model,Trackside set){
            road=model.eCVT;front=model.frontERS;initial=true;
            rotor.Setup(road?set:null,.14f);
            speed=phase=load=0;combustion=road?0:1;
        }
        public void Set(float rpm,float current){
            target=Clamp(Abs(rpm),0,20000);
            amps=Clamp(current,-1,1);
            // Selecting a moving replay subject must not wind up its motor from zero.
            if(initial){speed=target;load=amps;initial=false;}
        }
        public float Mix(float sound,float dt,float rpm,float pitch,float air,float cabin=0){
            speed+=dt*48*(target-speed);
            load+=dt*39*(amps-load);
            float turn=speed*pitch*dt/120;
            phase+=turn;phase-=Floor(phase);
            // Keep the winding continuous during engine cranking. Suppress
            // slowed-down combustion grains well below firing speed. A
            // short release follows real stop events, including regen.
            float effort=Abs(load);
            float level=(front?.279f:.247f)*effort;
            if(road){
                float fire=Smooth((rpm-360)/1130);
                combustion+=dt*(fire>combustion?13:42)*(fire-combustion);
                if(combustion<.00001f&&fire==0)combustion=0;
                level=.365f+.17f*effort;
            }
            var winding=rotor.Read(dt,turn,phase,speed,Sat(speed/13500),Sat(load),load,air);
            return sound*combustion+level*winding*(1-.23f*cabin);
        }
    }

    // Continuous crank and manifold state. Harmonics are in shaft orders,
    // with under-load induction noise and a short, lossy exhaust reflection.
    sealed class PowerVoice
    {
        readonly float[] pipe=new float[4096];
        int write,taps,car=-1,cyl;
        float phase,rpm,load,boost,blower,flow,coast,head,tail,hydro,rattle;
        float jitter,breath,rumble,rumble2,filter,leak,whistle,compressor,chaos,delay;
        float radiator,range,bottom,throat,body,uneven,turbo,pipeGain,inlet,boostTarget;
        float red,engineTarget,open,scale,throttleFall,trim;
        public EngineOrders residual;
        RecordedMotor recorded;
        ElectricVoice motor;
        HybridSound assist;
        bool integrated;
        EngineState state;
        float pitch,carry,release,last;
        public float induction=>recorded.active?recorded.inlet*(integrated?assist.combustion:1):0;
        public float exhaustWave=>recorded.active?recorded.pipe*(integrated?assist.combustion:1):0;
        int family,lastPulse=-1;
        float phaseRatio,record,imbalance,burn,pressureRise,casing,gate,variance,bright;
        float pipeTone,ringNoise,port,blast,cut;
        Resonator scavenging,headNoise,peripheralPort,velocityStack;
        float rotorFace,lowBeat,edgeRattle;
        bool rotary,fourRotor,flat,vee,electric,highCam,hybrid,competition,large,american;
        Resonator intake,muffler,block,spool;
        const float Tau=2*PI;
        static float S(float p)=>Sin(p*Tau);
        public void Set(Model model,int id,float dt,MotorDSP source){
            var setup=new EngineState(model,source.doppler,source.redline,source.micAxis,source.speed,
                                      source.turbo,source.turboStage,source.antiLag,source.built3S);
            engineTarget=Clamp(source.rpm,model.Direct?0:645,34800);
            open=Sat(source.throttle);boostTarget=Clamp(source.boost,-1,1.6f);
            if(car!=id||state.built!=setup.built){
                carry=last;release=car<0?0:1;
                car=id;
                rpm=engineTarget;pitch=setup.pitch;load=open;boost=boostTarget;
                phase=record=rotorFace=throttleFall=compressor=coast=cut=0;
                recorded.Setup(residual?.field,model,id,0,setup.built);
                if(model.Electric)motor.Setup(residual?.field,.125f);
                integrated=model.eCVT||model.PrototypeERS;
                if(integrated)assist.Setup(model,residual?.field);
                string code=model.engine;
                cyl=EngineOrders.Events(model);electric=model.Electric;
                fourRotor=EngineOrders.FourRotor(model);
                rotary=fourRotor||EngineOrders.TwinRotor(model);
                family=EngineOrders.Family(model);
                phaseRatio=EngineOrders.Ratio(cyl,family);
                lastPulse=-1;burn=pressureRise=casing=gate=0;
                flat=code.Contains(" F6")||code.Contains(" F4");
                vee=code.Contains(" V")||code.StartsWith("V4",System.StringComparison.Ordinal);
                highCam=model.file=="Civic"||model.file=="NSX"||model.file=="Elise";
                hybrid=model.hasKers;competition=model.Competition;
                american=model.file=="Stingray"||model.file=="Mustang"||model.file=="FordGT";
                large=american||model.file=="LeMans"||model.file=="GT1";
                uneven=american?.348f:flat?.258f:cyl==5?.213f:rotary?.146f:vee?.185f:model.year<1987?.161f:.098f;
                range=(model.file=="SVJ"?.72f:fourRotor?1.053f:rotary?1.16f:large?1.02f:model.Competition?1.09f:1f);
                float torque=Sat(model.peakTorque/630);
                radiator=93+94*(1-torque)+(competition?26:0);
                bottom=(model.drive==Drive.RR?65:78)+36*(1-torque);
                throat=(large?322:rotary?716:flat?398:450)+205*(1-torque);
                body=(model.drive==Drive.FR||model.drive==Drive.FF?.0059f:.0039f)+.0011f*torque;
                trim=1f-.025f*Max(0,cyl-6);
                bright=(fourRotor?1.08f:rotary?1.26f:highCam?1.14f:american?.92f:model.year<1983?.82f:1);
                pipeTone=(rotary?1247:american?663:flat?778:vee?926:1035)+(1-torque)*141;
                variance=model.year<1988?.33f:rotary?.245f:american?.26f:competition?.19f:.154f;
            }
            state=setup;recorded.Configure(state);
            if(integrated)assist.Set(source.rotorSpeed,source.electrical);
            red=1/state.limit;turbo=state.turbo?1:0;
            pipeGain=Sat(source.exhaust/3f);inlet=Sat(source.intake/3f);
            taps=Limit((int)(body*(1-.18f*pipeGain)/dt+.5f),1,pipe.Length-1);
            scale=Min(.985f,dt*13423);
        }
        float Blend(float sample,float dt){
            // A replay subject change must not make a step in the output.
            release*=1-dt*156;
            if(release<.00001f)release=0;
            return last=Lerp(sample,carry,release);
        }
        public float Step(float dt,float n,float grain,float inside){
            float old=load;
            load+=(open-load)*dt*53;
            boost+=(boostTarget-boost)*dt*27;
            rpm+=dt*62*(engineTarget-rpm);
            float rev=Sat(rpm*red);
            float hz=rpm/60;
            jitter+=dt*148*(n-jitter);
            chaos+=dt*492*(grain-chaos);
            float wander=1+jitter*(.072f-.042f*rev)+chaos*.012f;
            pitch+=dt*49*(state.pitch-pitch);
            float turn=dt*hz*.5f*wander*pitch;
            phase+=turn;phase-=Floor(phase);
            breath+=scale*(n-breath);
            rattle+=dt*1817*(breath-rattle);
            float air=breath-rattle;
            if(electric)return Blend(motor.Read(dt,turn,phase,rpm,rev,load,boost,air),dt);
            float crank=S(phase*2),cycle=S(phase);
            float order=phase*cyl+.048f*uneven*cycle+.016f*jitter;
            float fire=S(order);
            // A pressure wave with a short positive front and smooth recovery.
            // Chamber and port variations break the line spectrum at fixed revs.
            float fire2=S(2*order+.118f);
            float pulse=.494f*fire+.376f*fire2+.236f*S(3*order+.254f);
            float edge=Sat(.54f+.51f*fire+.23f*fire2);
            float bank=.64f*cycle+.45f*S(phase*3+.107f)+.28f*S(phase*5+.231f);
            float cam=highCam?Smooth((rev-.63f)*6.1f):0;
            float bark=load*(.39f+.49f*rev+.29f*pipeGain+.11f*cam);
            float mechanical=crank*.182f+cycle*.134f+bank*(.215f+uneven);
            if(american)mechanical+=.28f*S(phase*2+.076f*bank)+.17f*S(phase*5+.13f);
            else if(flat)mechanical+=.27f*S(phase*3+.036f*crank)+.18f*S(phase*(cyl-1));
            else if(rotary)mechanical+=.196f*S(phase*(cyl+2)+.045f)+.133f*S(phase*(2*cyl+2)+.137f)*rev;
            else if(cyl==5)mechanical+=.215f*S(phase*3)+.151f*S(phase*8+.134f);
            else if(vee||cyl>=8)mechanical+=.21f*S(phase*(cyl/2)+.102f*bank);
            // Per-firing amplitude and a finite valve opening give a
            // sharper pressure front than a small collection of sine waves.
            int slot=(int)(phase*cyl);
            if(slot!=lastPulse){
                lastPulse=slot;
                float beat=american?((0x69>>slot)&1)*.46f-.23f:
                    flat?((slot&1)==0?.15f:-.15f):vee?.094f*bank:.049f*cycle;
                imbalance=Clamp(1+beat+variance*grain,.33f,1.7f);
                burn=imbalance*(.53f+.79f*load+.31f*boost);
                if(coast>.29f&&n>.82f)burn+=coast*(.49f+pipeGain*.62f);
            }
            burn*=1-Min(.94f,dt*(517+1.91f*hz*cyl));
            pressureRise+=Min(.94f,dt*(6412+6061*rev))*(burn-pressureRise);
            casing+=dt*1329*(pressureRise-casing);
            gate+=dt*216*(casing-gate);
            float slap=pressureRise-.68f*casing-.32f*gate;
            float pressure=(pulse*(.786f+1.37f*uneven*bank+1.38f*jitter+.65f*chaos)
                +mechanical+.136f*S(4*order+.356f)*bark)*(.48f+.52f*load+.13f*pipeGain);
            pressure+=(breath*.43f+chaos*1.77f)*(.22f+.66f*bark)*edge;
            pressure+=slap*(.69f+.19f*pipeGain+.12f*cam)+.091f*(casing-gate);
            // Reflect the preceding pulses along the exhaust path. Tap time
            // depends on engine placement, manifold length and installed pipe.
            float back=pipe[(write-taps)&4095];
            leak+=Min(.95f,dt*(5520+6240*pipeGain))*(back-leak);
            pipe[write]=pressure-.382f*leak;write=(write+1)&4095;
            flow=pressure+.47f*leak;
            delay+=Min(.95f,dt*(4870+6800*bark))*(flow-delay);
            filter+=Min(.96f,dt*(7820+5240*bark))*(delay-filter);
            hydro+=dt*114*(filter-hydro);
            float texture=filter-hydro;
            float cone=muffler.Band(flow,dt*PI*(radiator+rev*61),.71f);
            float baseTone=block.Band(pressure,dt*PI*bottom,.57f);
            float throatNoise=intake.Band(flow*.42f+breath*(.99f+inlet*.59f),dt*PI*(throat+rev*298),.615f);
            float intakeGain=(.087f+.318f*bark+.103f*cam+.073f*inlet);
            // Turbo pressure is released after a closed throttle transition.
            float release=Max(0,old-load)*Sat(boost)*turbo;
            throttleFall=Min(1,throttleFall*(1-7*dt)+2.1f*release);
            compressor+=dt*9*(turbo*Sat(boost)-compressor);
            blower+=dt*pitch*(431+rev*458+compressor*(763-83*state.stage));blower-=Floor(blower);
            whistle=compressor*compressor*(1+.21f*state.stage)*(.007f*S(blower+.031f*chaos)+.051f*air);
            float vent=spool.Band(n,Min(.53f,dt*PI*(766+693*throttleFall)),.83f);
            whistle+=throttleFall*(.13f*vent+.074f*air)*(recorded.active?.231f:1);
            if(hybrid)whistle+=.009f*load*S(phase*12);
            // Engine braking has a softer manifold, with low, short pressure
            // fluctuations on closed-throttle overrun rather than fake bangs.
            coast+=dt*19*((1-load)*Smooth((rev-.33f)*2.9f)-coast);
            rumble+=dt*289*(n-rumble);rumble2+=dt*95*(rumble-rumble2);
            float overrun=coast*(rumble-rumble2)*(.48f+.41f*pipeGain+(competition?.29f:0))*(1+bank*.64f);
            // The angular residual contributes the non-uniform exhaust
            // harmonics. It follows crank speed through load cuts and
            // gear changes. No recorded acceleration is played back.
            record+=turn*phaseRatio;
            if(record>=8)record-=8;
            float run=residual==null?0:residual.Sample(record,(rev-.134f)*1.14f,family);
            float detail=residual==null?0:Smooth((rev-.105f)*2.34f);
            float forward=scavenging.Band(slap*(1+chaos)+.26f*air*edge,
                Min(.73f,dt*PI*pipeTone*(.74f+.43f*rev)),.45f);
            float click=headNoise.Band(n,Min(.76f,dt*PI*(1330+691*rev)),.46f);
            port+=dt*192*(pressureRise-port);
            ringNoise+=dt*319*(chaos-ringNoise);
            blast+=dt*85*(slap-blast);
            cut+=dt*21*(Smooth((rev-.937f)*18)*load-cut);
            float combustion=forward*(.23f+.24f*bark+.21f*cam)
                +click*pressureRise*(.147f+.161f*bark)+.061f*(slap-blast)
                +.38f*ringNoise*(port+.34f*edge)*(.52f+load);
            float textureGain=detail*(.153f+.33f*load+.081f*pipeGain+.077f*cam+.044f*boost);
            // Each rotor contributes two events per two shaft revolutions.
            // The three chamber faces return more slowly.
            // Port opening is sharp, with a broader, raspier release.
            float signature=0;
            if(rotary){
                rotorFace+=turn*(2f/3);
                if(rotorFace>=1)rotorFace-=1;
                float face=S(rotorFace+.061f*crank);
                lowBeat+=dt*21*(rumble-lowBeat);
                float opening=slap*(1+.38f*face)+(.19f+.28f*edge)*(breath+.26f*air);
                float portTone=peripheralPort.Band(opening,Min(.77f,dt*PI*(1021+738*rev)),.43f);
                float rasp=S(2*order+.24f+.093f*face+.2f*chaos)+.39f*S(3*order+.192f*bank);
                signature=portTone*(.22f+.22f*load)+.076f*rasp*(.47f+load*rev)
                    +(.5f+.5f*load)*(1-rev)*(.061f*face+.49f*(rumble-lowBeat)*edge);
                if(fourRotor){
                    // Avoid imposing a V8 residual on the four-rotor note.
                    // Favour the tuned intake as the ports open at high revs.
                    float stack=velocityStack.Band(opening+flow*.14f,
                        Min(.72f,dt*PI*(1120+rev*669)),.47f);
                    signature=signature*.78f+stack*bark*(.13f+.21f*rev);
                    textureGain*=.19f;
                }else textureGain*=.51f;
            }else if(highCam){
                float horn=velocityStack.Band(pressure+.62f*air,dt*PI*(635+rev*398),.346f);
                edgeRattle+=dt*1426*(chaos-edgeRattle);
                signature=load*(.061f+.178f*cam)*(horn+edgeRattle*.72f);
            }
            float main=texture*(.244f+.098f*pipeGain)+cone*.185f+baseTone*.27f+throatNoise*intakeGain*.87f;
            float sound=(main*(1-detail*.185f)*(rotary?.84f:1)+combustion*bright+run*textureGain+overrun+signature)*range*trim;
            if(recorded.active){
                float live=recorded.Read(dt,turn,rev,load,boost,pipeGain,inlet,inside);
                // Keep individual combustion and plumbing transients. Measured
                // exhaust and induction carry the sustained note.
                sound=(live*(rotary?1.1f:1.06f)+.139f*main+.078f*run*textureGain+.51f*overrun
                    +.48f*combustion*bright+.49f*signature)*range*(.58f+.42f*trim);
            }
            sound*=1-.28f*cut*Sat(.49f+4*rumble);
            head+=Min(.97f,dt*5157)*(sound-head);
            tail+=Min(.97f,dt*1852)*(head-tail);
            float cab=Lerp(sound,.249f*sound+.484f*head+.316f*tail,inside);
            float result=cab/(1+.89f*Abs(cab))+whistle*(1-.49f*inside);
            return Blend(integrated?assist.Mix(result,dt,rpm,pitch,air,inside):result,dt);
        }

    }
}
