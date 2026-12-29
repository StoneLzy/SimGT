using System;
using UnityEngine;

namespace SimGT
{
    [Serializable]
    public sealed class AudioPreferences
    {
        public int revision=2,engine=100,road=80,tyre=90,traffic=80,cues=80,music=60,blend=85;
        public bool titles=true,external,pauseOnExit=true;
        public void Validate(){
            if(revision<1){Restore();external=false;revision=1;}
            blend=Mathf.Clamp(blend,35,100);
            if(revision<2){pauseOnExit=true;revision=2;}
            engine=Mathf.Clamp(engine,0,100);road=Mathf.Clamp(road,0,100);
            tyre=Mathf.Clamp(tyre,0,100);traffic=Mathf.Clamp(traffic,0,100);
            cues=Mathf.Clamp(cues,0,100);music=Mathf.Clamp(music,0,100);
        }
        public void Restore(){engine=100;road=traffic=cues=80;tyre=90;music=60;blend=85;titles=true;}
    }

    [RequireComponent(typeof(AudioSource))]
    public sealed class DriveSound:MonoBehaviour
    {
        readonly MotorDSP device=new MotorDSP();
        MotorDSP filmDSP;
        EngineOrders orders;
        ClubBank bank;
        ClubCue pending;
        double lastDetent=-1,lastHardware=-1;
        int lastMainFrame=-1;
        public int ceremonies{get;private set;}
        byte[] droplets;
        public MotorDSP motor=>filmDSP??device;
        volatile int rate=48000;
        int gear,previous=-1;
        float prevImpact;
        AudioClip silence;
        AudioSource source;
        Vector3 mic;
        bool positioned;
        Viewpoint lastView;
        Vector3 lastSource;
        const int Rivals=MotorDSP.Rivals;
        const float Horizon=172;
        readonly int[] chosen=new int[Rivals];
        readonly float[] scores=new float[Rivals];
        TrafficVoice[] channels;
        void Awake(){
            source=GetComponent<AudioSource>();
            var pressure=Resources.Load<TextAsset>("Audio/Orders");
            var recordings=Resources.Load<TextAsset>("Audio/Trackside");
            try{motor.Orders=orders=new EngineOrders(pressure.bytes,recordings.bytes);}
            finally{
                // EngineOrders owns its decoded arrays for both output devices.
                if(pressure)Resources.UnloadAsset(pressure);
                if(recordings)Resources.UnloadAsset(recordings);
            }
            motor.DropSamples=droplets=Resources.Load<TextAsset>("Audio/Impacts")?.bytes;
            var asset=Resources.Load<TextAsset>("Audio/ClubCues");
            if(asset){
                try{motor.Signals=bank=new ClubBank(asset.bytes);}
                catch(Exception e){Debug.LogError("Interface sound bank: "+e.Message);}
                finally{Resources.UnloadAsset(asset);}
            }else Debug.LogError("Missing interface sounds");
            channels=motor.voices;
            source.loop=true;source.playOnAwake=false;source.spatialBlend=0;
            source.volume=1;source.priority=6;source.bypassReverbZones=true;
            Restart(false);AudioSettings.OnAudioConfigurationChanged+=Restart;
        }
        // Core Audio can renegotiate the sample rate when a headset connects.
        void Restart(bool device){
            double began=FramePacer.measuring?Time.realtimeSinceStartupAsDouble:0;
            int hz=AudioSettings.outputSampleRate;
            rate=Mathf.Max(hz,8000);
            bool recreate=!silence||silence.frequency!=rate;
            if(recreate){
                source.Stop();
                if(silence)VFX.Drop(silence);
                source.clip=silence=AudioClip.Create("Live engine",rate/2,2,rate,false);
            }
            if(!source.isPlaying)source.Play();
            if(began>0)RouteTrace.Engine(began,device,hz,recreate);
        }
        void OnDestroy(){
            AudioSettings.OnAudioConfigurationChanged-=Restart;
            if(source)source.Stop();if(silence)VFX.Drop(silence);
        }
        public void Balance(AudioPreferences prefs,bool musicPlaying){
            motor.engineMix=prefs.engine*.01f;motor.roadMix=prefs.road*.01f;
            motor.tyreMix=prefs.tyre*.01f;motor.trafficMix=prefs.traffic*.01f;
            motor.alertMix=prefs.cues*.01f;
            motor.musicMix=prefs.music*.01f*(musicPlaying?.27f:1);
            // Leave room for an external player without changing either
            // system volume or the Music application's own volume.
            motor.listening=musicPlaying?prefs.blend*.01f:1;
        }
        // Consolidate a UI press and the operation it resolved to. A
        // purchase, a back button or a saved setup gets exactly one sound.
        public void Cue(ClubCue cue){
            if(cue==ClubCue.None)return;
            if(cue<=ClubCue.Purchase){
                if(Time.frameCount==lastMainFrame)return;
                if(cue>pending)pending=cue;
                return;
            }
            pending=ClubCue.None;
            lastMainFrame=Time.frameCount;
            motor.Play(cue);
        }
        void LateUpdate(){
            var cue=pending;pending=ClubCue.None;
            if(cue==ClubCue.None)return;
            double now=Time.unscaledTimeAsDouble;
            if(cue<=ClubCue.Adjust&&now-lastDetent<.052)return;
            // Held keys, overlapping UI buttons and rapid camera taps
            // should never build up a stack of mechanical clicks.
            if(cue>=ClubCue.Relay&&cue<=ClubCue.Transport){
                if(now-lastHardware<.089)return;
                lastHardware=now;
            }
            lastDetent=now;
            motor.Play(cue);
        }
        public void Prize(int medal=0){
            pending=ClubCue.None;lastMainFrame=Time.frameCount;
            motor.Play(ClubCue.StopAward);
            if(medal>0){
                motor.Play(ClubCue.Medal);
                motor.Play(medal==3?ClubCue.Gold:medal==2?ClubCue.Silver:ClubCue.Bronze);
            }else{
                motor.Play(ClubCue.Trophies);
                motor.Play(ClubCue.Laurel);
            }
            ceremonies++;
        }
        public void EndPrize()=>motor.Play(ClubCue.StopAward);
        public void Quiet(float volume){
            motor.level=0;motor.cueLevel=volume;
            previous=-1;positioned=false;
            foreach(var channel in channels)channel.gain=0;
        }
        // Keep the entire field on stable voices. A car travelling
        // through the centre of the listener's view never switches oscillators.
        void Traffic(Session s,Motion[] scene,int subject,Vector3 ear,Vector3 right,Vector3 velocity,
                     float wet,bool outside,float launchFocus,out float impact)
        {
            float nearest=23,energy=0;impact=0;
            Vector3 front=Vector3.Cross(right,Vector3.up).normalized;
            for(int k=0;k<Rivals;k++){chosen[k]=-1;scores[k]=Horizon*Horizon;}
            for(int i=0;i<s.field.Length;i++){
                if(i==subject)continue;
                Vector3 vec=scene[i].pose.center-ear;
                float score=vec.sqrMagnitude;
                if(score>Horizon*Horizon)continue;
                Vector3 body=scene[i].pose.center-scene[subject].pose.center;
                if(body.sqrMagnitude<nearest){
                    nearest=body.sqrMagnitude;impact=-.5f*Vector3.Dot(right,body.normalized);
                }
                for(int j=0;j<Rivals;j++)if(channels[j].entrant==i){score*=.76f;break;}
                int slot=0;
                for(int j=1;j<Rivals;j++)if(scores[j]>scores[slot])slot=j;
                if(score<scores[slot]){chosen[slot]=i;scores[slot]=score;}
            }
            // Preserve IDs first, then assign incoming voices to free slots.
            for(int i=0;i<Rivals;i++){
                int id=channels[i].entrant;
                if(id<0)continue;
                for(int k=0;k<Rivals;k++)if(chosen[k]==id){
                    chosen[k]=chosen[i];chosen[i]=id;break;
                }
            }
            for(int i=0;i<Rivals;i++){
                int id=chosen[i];var voice=channels[i];
                if(id<0){voice.gain=0;continue;}
                var pose=scene[id].pose;
                Vector3 gap=pose.center-ear;
                float distance=gap.magnitude;
                Vector3 axis=gap/Mathf.Max(distance,.1f);
                float observer=Vector3.Dot(velocity,axis);
                float emitter=Vector3.Dot(pose.Forward*pose.speed,axis);
                float doppler=Mathf.Clamp((343+observer)/Mathf.Max(166,343+emitter),.68f,1.48f);
                voice.car=s.field[id].car.spec.setup.car;
                voice.pan=Vector3.Dot(axis,right);
                voice.rear=Mathf.Max(0,-Vector3.Dot(axis,front));
                voice.distance=distance;
                var setup=s.field[id].car.spec.setup;
                voice.electrical=pose.electrical;voice.rotorSpeed=pose.rotorSpeed;
                voice.exhaust=setup.exhaust;voice.intake=setup.intake;voice.boost=pose.boost;
                voice.rpm=pose.rpm;voice.doppler=doppler;voice.redline=s.field[id].car.spec.limit;
                voice.micAxis=-Vector3.Dot(pose.Forward,axis);
                voice.turbo=setup.TurboFitted;voice.turboStage=setup.turbo;
                voice.antiLag=pose.gear>0?setup.antiLag:0;voice.built3S=setup.Built3S;
                voice.load=pose.throttle;voice.speed=pose.speed;voice.skid=pose.skid;voice.wet=wet;
                // Port direction follows the car, ear shadow follows the camera.
                float directivity=.96f+.105f*Vector3.Dot(pose.Forward,axis);
                float spread=1/(1+.068f*Mathf.Max(0,distance-3.75f));
                float edge=Mathf.SmoothStep(0,1,(Horizon-distance)/80);
                float weight=(outside?1.037f:1.122f)*spread*directivity*edge;
                // A full grid of revving opponents can mask a light blip.
                // Keep the neighbouring row audible. Use car separation so
                // moving the virtual microphone cannot pump this envelope.
                energy+=weight*weight;
                if(launchFocus>0){
                    float separation=(pose.center-scene[subject].pose.center).magnitude;
                    float reduction=Mathf.SmoothStep(.445f,.687f,(separation-4)*.07143f);
                    weight*=1-launchFocus*reduction;
                }
                voice.gain=weight;
                voice.entrant=id;
            }
            // Reserve headroom in a tight pack without suppressing a
            // single challenger or changing the subject's own level.
            motor.pack=1/Mathf.Sqrt(1+(outside?.42f:.875f)*Mathf.Max(0,energy-1.17f));
        }
        public void Live(Session s,Motion[] scene,float volume,Viewpoint lens,int subject,float water,float rain,
                         float playRate,Vector3 listener,Vector3 right,bool cameraCut=false,float launchFocus=0)
        {
            var v=s.field[subject].car;
            var sample=scene[subject];
            var pose=sample.pose;
            var setup=v.spec.setup;
            float speed=pose.speed;
            float gain=1,ratio=1;
            bool outside=lens==Viewpoint.Trackside||lens==Viewpoint.Free;
            var delta=listener-mic;
            // A cut between two external shots can move the listener several metres
            // in one frame. Do not turn that discontinuity into a Doppler shift.
            bool same=!cameraCut&&subject==previous&&lastView==lens&&positioned&&delta.sqrMagnitude<225&&
                      (lastSource-pose.center).sqrMagnitude<625;
            var observer=listener-pose.center;
            float distance=observer.magnitude;
            var velocity=pose.Forward*speed;
            if(outside){
                gain=Mathf.SmoothStep(0,1,(260-distance)/130)/(1+Mathf.Max(0,distance-6)*.053f);
                float elapsed=(filmDSP==null?Mathf.Max(.006f,Time.unscaledDeltaTime):1f/60)*Mathf.Max(.42f,playRate);
                velocity=same?Vector3.ClampMagnitude(delta/elapsed,76):Vector3.zero;
                var ray=observer.normalized;
                ratio=Mathf.Clamp((343-Vector3.Dot(velocity,ray))/(343-Vector3.Dot(pose.Forward*speed,ray)),.68f,1.48f);
            }
            var field=s.road.Space(sample.station,new V2(pose.center.x,pose.center.z),sample.serviceLane);
            // External listeners use the real optical axis. For follow views
            // the virtual microphone sits between the car and the camera.
            var offset=observer*(outside?1:lens.InCar()?.42f:.56f);
            motor.room.Locate(field,new V2(offset.x,offset.z),offset.y,new V2(right.x,right.z));
            motor.stereo=Vector3.Dot(right,pose.Right);
            motor.focusGain=gain;
            motor.orientation=Vector3.Dot(right,pose.Forward);
            motor.trackMic=outside?1:0;
            motor.focusPan=outside?-.61f*Vector3.Dot(right,observer.normalized):0;
            motor.far=outside?Mathf.Clamp01((distance-7)/87):0;
            motor.travelRate=playRate;
            if(!same)motor.room.cut++;
            mic=listener;lastSource=pose.center;positioned=true;lastView=lens;
            motor.cueLevel=volume;motor.car=setup.car;
            motor.electrical=pose.electrical;motor.rotorSpeed=pose.rotorSpeed;
            motor.rpm=pose.rpm;motor.throttle=pose.throttle;motor.speed=speed;motor.boost=pose.boost;
            motor.exhaust=setup.exhaust;motor.intake=setup.intake;motor.turbo=setup.TurboFitted;
            motor.doppler=ratio;motor.redline=v.spec.limit;
            motor.micAxis=lens.InCar()?0:Vector3.Dot(observer.normalized,pose.Forward);
            motor.turboStage=setup.turbo;motor.antiLag=pose.gear>0?setup.antiLag:0;motor.built3S=setup.Built3S;
            motor.Tyres(pose.contactSound);
            motor.pickup=.25f*(pose.water.x+pose.water.y+pose.water.z+pose.water.w);
            motor.wet=water;motor.rain=rain*.568f;
            motor.phase=pose.screenWater.x;motor.film=pose.screenWater.z;motor.wiper=pose.wiperRate;
            motor.cockpit=lens.InCar()?1:0;
            motor.service=sample.pit;motor.feeding=sample.feeding;
            Traffic(s,scene,subject,pose.center+offset,right,velocity,water,outside,launchFocus,out float pan);
            if(same&&playRate>0){
                if(pose.impact>prevImpact+1.2f){
                    motor.impactPan=pan;
                    motor.force=pose.impact;motor.impactId++;
                }
                if(gear!=pose.gear)motor.shiftId++;
            }
            previous=subject;prevImpact=pose.impact;gear=pose.gear;
            // Don't repeat impacts or a full-speed engine while scrubbing.
            motor.level=volume*(playRate<=0?0:playRate>2?.42f:1);
        }
        // Inspection reels are rendered frame by frame. A separate DSP
        // follows the same live inputs at exactly 800 stereo pairs/frame.
        // Only the device instance is ever accessed by the audio thread.
        internal void FilmPrint(bool record){
            Quiet(0);
            filmDSP=record?new MotorDSP{Orders=orders,DropSamples=droplets,Signals=bank}:null;
            channels=motor.voices;
        }
        void OnAudioFilterRead(float[] data,int channels)=>device.Process(data,channels,rate);
    }
}
