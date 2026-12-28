using System;
using System.IO;
using System.Text;
using System.Collections;
using System.Globalization;
using UnityEngine;

namespace SimGT
{
    // CPU boundaries only. A graphics command may wait inside any one of
    // these calls, so compare a spike against delayed presentation timing.
    internal struct ViewTrace
    {
        internal static ViewTrace current;
        internal double pose,scene,camera,sky,lamps,probe,rear,floor,rays;
        // Nested inside rays_ms. A new Metal target has a synchronous
        // native hand-off; measure that separately from command submission.
        internal int cropW,cropH,rayW,rayH,receivers;
        internal double allocateMs,executeMs;
        internal void Write(StringBuilder csv,double start,double end){
            double last=start;
            double Step(double tick){
                if(tick<=0)return 0;
                double ms=(tick-last)*1000;last=tick;
                return ms;
            }
            csv.AppendFormat(CultureInfo.InvariantCulture,",{0:F3},{1:F3},{2:F3},{3:F3},{4:F3},{5:F3},{6:F3},{7:F3},{8:F3},{9:F3}",
                Step(pose),Step(scene),Step(camera),Step(sky),Step(lamps),Step(probe),
                Step(rear),Step(floor),Step(rays),Step(end));
            csv.AppendFormat(CultureInfo.InvariantCulture,",{0},{1},{2},{3},{4},{5:F3},{6:F3}\n",
                cropW,cropH,rayW,rayH,receivers,allocateMs,executeMs);
        }
    }

    // Unity may synchronously reopen Core Audio before it notifies the
    // managed clips. Timestamp that notification and measure only our own
    // recovery code, separately from the main-loop gap. The audio render
    // callback never touches this diagnostic and no I/O occurs in-frame.
    internal struct RouteTrace
    {
        internal static RouteTrace current;
        internal int notifications,devices,frequency,rebuilt;
        internal double first,driveMs,musicMs;

        internal static void Engine(double began,bool changed,int rate,bool recreated){
            double elapsed=Time.realtimeSinceStartupAsDouble-began;
            if(current.notifications++==0)current.first=began;
            if(changed)current.devices++;
            current.frequency=rate;
            if(recreated)current.rebuilt++;
            current.driveMs+=elapsed*1000;
        }
    }

    public sealed partial class ClubGame
    {
        // Synchronous milestones independent of Unity's delayed timings.
        // The wait interval includes requested idle time. Subtract it
        // before attributing a stall to game logic or rendering.
        struct Trace
        {
            public double start,physicsEnd,end,pacer,arrival;
            double before,after;
            double projection,postProjection;
            ViewTrace view;
            RouteTrace route;
            public int gc;
            public void Begin(){
                ViewTrace.current=default;
                start=physicsEnd=end=Time.realtimeSinceStartupAsDouble;
                arrival=FramePacer.before;pacer=FramePacer.after;
            }
            public void End(){
                end=Time.realtimeSinceStartupAsDouble;
                gc=GC.CollectionCount(0);
            }
            public void Close(double previous,double now,double primaryStart,double primaryEnd){
                before=start>0?(start-previous)*1000:0;
                after=end>0?(now-end)*1000:0;
                // Main camera callbacks render the previously submitted
                // frame, between coroutine samples. A negative pair means
                // there was no complete main scene within this interval.
                bool sampled=primaryStart>=previous&&primaryEnd>=primaryStart&&primaryEnd<=start;
                projection=sampled?(primaryEnd-primaryStart)*1000:-1;
                postProjection=sampled?(start-primaryEnd)*1000:-1;
                view=ViewTrace.current;
                route=RouteTrace.current;RouteTrace.current=default;
                if(route.notifications!=0)route.first=(route.first-previous)*1000;
            }
            public void Write(StringBuilder csv){
                csv.AppendFormat(CultureInfo.InvariantCulture,",{0:F3},{1:F3},{2:F3},{3:F3},{4}",
                    (pacer-arrival)*1000,pacer<=0?0:(start-pacer)*1000,
                    (physicsEnd-start)*1000,(end-physicsEnd)*1000,gc);
                csv.AppendFormat(CultureInfo.InvariantCulture,",{0:F3},{1:F3},{2},{3},{4},{5},{6:F3},{7:F3},{8:F3},{9:F3},{10:F3}",
                    before,after,route.notifications,route.devices,route.frequency,route.rebuilt,
                    route.first,route.driveMs,route.musicMs,projection,postProjection);
                view.Write(csv,physicsEnd,end);
            }
        }
        Trace frameTrace;
        // Independent wall-clock samples. No image readbacks or disk I/O
        // occur inside a measured interval. Leave presentation and simulation
        // in their normal player loop, including AI, sound and UI.
        // Paired, identical-time captures isolate rendering cost from
        // replay speed, car positions and a changing screen footprint.
        IEnumerator CostCheck(){
            pilot.quality=3;rig.SetQuality(3);
            FramePacer.Set(-1);
            bool monza=suite=="monzacost";
            pilot.plan=new WeekendPlan{laps=1,course=monza?5:0,sky=Sky.Rain};
            ChangeCar(monza?5:2);pilot.view=0;
            StartWeekend(true);yield return WaitPage(Page.Run);
            inspectionDt=.143f;
            while(!started||race.time<17)yield return null;
            Change(Page.Pause);StartReplay();hidden=true;
            inspectionDt=1/60f;
            foreach(int camera in monza?new[]{0,3,5}:new[]{5,0,3}){
                var mist=suite=="fan";var check=suite=="mistcheck";
                var beams=suite=="beamcost";
                rig.film.fixedMeter=beams||check;
                if(mist&&camera==3)break;
                Scrub(monza?4.05f:camera==5?4.575f:9.843f);playAngle=camera;
                yield return Expose("Load-"+camera,21);
                string[] modes=monza?new[]{"All","NoVerge","NoFilm","NoRays","NoRear","NoSpray","NoShadow","NoMSAA","NoPlanar","NoProbe","AllAgain"}:check?new[]{"Previous","New","NoSpray","Repeat","Final","Reference"}:beams?new[]{"All","Binned","NoLamps","Direct","Again","Final"}:
                    mist?new[]{"All","Four","Two","NoMix","Empty","NoSpray","Again"}:
                    suite=="detailcost"?new[]{"Matched","Original","Detail","Previous","DetailAgain"}:
                    suite=="mirrorcost"?new[]{"Mirrors","FullMirror","FineMirror","Unchanged","MirrorAgain"}:
                    new[]{"All","NoSpray","NoRays","NoFilm","NoPlanar","NoShadow","NoMSAA","NoRear","AllAgain"};
                foreach(var mode in modes){
                    if(monza){skipVerge=mode=="NoVerge";rig.probeTest=mode=="NoProbe"?3:0;}
                    rig.lightTest=mode=="NoLamps";
                    rig.lampGrid=beams&&(mode=="All"||mode=="Direct"||mode=="Again")?0:1;
                    if(beams)yield return Expose("Road-"+camera+"-"+mode,24);
                    rig.intermediate=mode!="Original"&&mode!="Previous";
                    rig.mirrorDetail=mode!="FullMirror"&&mode!="Unchanged";
                    rig.camera.allowMSAA=mode!="NoMSAA";
                    QualitySettings.shadows=mode=="NoShadow"?ShadowQuality.Disable:ShadowQuality.All;
                    pilot.mirror=mode!="NoRear";
                    rig.tracing=mode!="NoRays";
                    rig.film.processing=mode!="NoFilm";
                    effects.spray.enabled=mode!="NoSpray";
                    effects.spray.compose=mode!="NoMix"&&mode!="Empty";
                    effects.spray.drawVolumes=mode!="Empty";
                    effects.spray.integration=mode=="Four"?4:mode=="Two"?2:
                        mode=="Previous"||mode=="Repeat"?-6:mode=="Reference"?56:10;
                    rig.planar=mode!="NoPlanar";
                    if(check){
                        yield return Expose(camera+"-"+mode,18);
                        if(mode=="Reference")continue;
                    }
                    if(mist&&mode!="Again"&&mode!="NoMix"&&mode!="Empty")yield return Expose("Mist-"+camera+"-"+mode,5);
                    if(mode=="FullMirror"||mode=="FineMirror"||mode=="Original"||mode=="Detail")yield return Expose("View-"+camera+"-"+mode,5);
                    yield return TestInterval(camera+"-"+mode,suite=="mirrorcost"?125:100);
                }
            }
            Back();yield return ReturnToClub();
        }
        IEnumerator LayerCheck(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            foreach(var sky in new[]{Sky.Day,Sky.Rain}){
                pilot.plan=new WeekendPlan{laps=2,course=0,sky=sky};
                ChangeCar(2);pilot.view=0;
                StartWeekend(true);yield return WaitPage(Page.Run);
                inspectionDt=.138f;
                while(!started||race.time<17)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;
                inspectionDt=1/60f;
                foreach(int camera in sky==Sky.Rain?new[]{5,3}:new[]{3}){
                    Scrub(camera==5?4.575f:9.843f);playAngle=camera;
                    string prefix=sky+"-"+camera+"-";
                    yield return WaitFrames(24);
                    Debug.Log("COLOUR "+rig.film.encoding);
                    string[] modes=suite=="buffer"?new[]{"All","NoContact","NoFilm","Again"}:camera==5?
                        new[]{"All","NoBlur","NoContact","NoDefocus","NoLamps","NoFilm","NoMSAA","NoSpray","Again"}:
                        new[]{"All","Wet","Clear","NoBlur","NoContact","NoLamps","NoFilm","NoMSAA","Again"};
                    foreach(var mode in modes){
                        rig.camera.allowMSAA=mode!="NoMSAA";
                        rig.glassTest=mode=="Wet"?1:mode=="Clear"?2:0;
                        rig.lightTest=mode=="NoLamps";
                        rig.film.processing=mode!="NoFilm";
                        rig.film.contact=mode=="NoContact"?0:1.083f;
                        rig.film.defocusTest=mode=="NoDefocus";
                        pilot.speedBlur=mode!="NoBlur";
                        effects.spray.enabled=mode!="NoSpray";
                        if(mode=="Wet"||mode=="Clear"||mode=="All")yield return Expose(prefix+mode,7);
                        yield return TestInterval(prefix+mode,114);
                    }
                }
                Back();yield return ReturnToClub();
            }
        }
        IEnumerator PaceCheck(){
            pilot.quality=3;rig.SetQuality(3);
            pilot.plan=new WeekendPlan{laps=1,course=0,sky=Sky.Rain};
            ChangeCar(2);pilot.view=0;
            StartWeekend(true);yield return WaitPage(Page.Run);
            inspectionDt=.145f;
            while(!started||race.time<12)yield return null;
            Change(Page.Pause);StartReplay();hidden=true;
            inspectionDt=1/60f;
            Scrub(9.843f);playAngle=0;
            yield return WaitFrames(21);
            foreach(string mode in new[]{"Initial","Monotonic","Free","EngineAgain"}){
                FramePacer.Set(mode=="Free"?-1:60,mode=="Monotonic");
                if(mode=="Initial"){
                    double end=Time.realtimeSinceStartupAsDouble+33;
                    yield return TestInterval(mode,262);
                    while(Time.realtimeSinceStartupAsDouble<end)yield return null;
                }else yield return TestInterval(mode,219);
            }
            Back();yield return ReturnToClub();
        }
        IEnumerator ReflectionCheck(){
            pilot.quality=3;rig.SetQuality(3);rig.film.fixedMeter=true;
            pilot.guide=false;pilot.mirror=false;
            FramePacer.Set(-1);
            pilot.plan=new WeekendPlan{course=0,sky=Sky.Day,laps=2};
            ChangeCar(5);pilot.view=0;
            StartWeekend(true);yield return WaitPage(Page.Run);
            inspectionDt=.147f;
            while(!started||race.time<40)yield return null;
            Change(Page.Pause);StartReplay();hidden=true;
            Verify(cars.Length==8&&pilot.car==5,"R35 replay with traffic");
            foreach(int view in new[]{5,0}){
                float start=view==5?4.38f:7.3f;
                foreach(int mode in new[]{1,0,2}){
                    rig.probeTest=mode;
                    string name=(mode==2?"Full":mode==0?"Game":"One")+view;
                    if(suite=="sheen"){
                        yield return Take(name,view,start,168);
                    }else{
                        captureVideo=true;inspectionDt=1/60f;
                        Scrub(start);playAngle=view;rate=1;hidden=true;
                        yield return WaitFrames(8);
                        play=true;
                        yield return TestInterval(name,366);
                        play=false;captureVideo=false;
                    }
                }
            }
            rig.probeTest=0;
            Back();yield return ReturnToClub();
        }
        IEnumerator GroveCheck(){
            pilot.quality=3;rig.SetQuality(3);
            FramePacer.Set(60);
            pilot.mirror=false;pilot.guide=false;
            for(int course=0;course<2;course++){
                pilot.plan=new WeekendPlan{course=course,sky=Sky.Day,laps=2};
                ChangeCar(5);pilot.view=0;
                StartWeekend(true);yield return WaitPage(Page.Run);
                inspectionDt=.247f;
                float mark=course==0?1194:2351;
                while(race.time<130&&(!started||Machine.s<mark))yield return null;
                Verify(Machine.s>=mark,"tree section "+race.road.code);
                float from=race.time;
                hud=false;inspectionDt=0;
                yield return TestInterval(race.road.code+"-grove",410);
                Change(Page.Pause);StartReplay();hidden=true;
                string prefix=race.road.code;
                if(suite=="leafmovie"){
                    yield return Take(prefix,0,from+.69f,288);
                    yield return Take(prefix+"Pan",5,from+.69f,288);
                }else{
                    foreach(int view in new[]{0,5}){
                        playAngle=view;
                        foreach(int k in new[]{0,1,2,3,4,5}){
                            Scrub(from+.81f+k);
                            yield return Expose(prefix+"-"+view+"-"+k,5);
                        }
                    }
                }
                Back();yield return ReturnToClub();
            }
        }
        IEnumerator FrameCheck(){
            bool capped=suite=="limit"||suite=="long60";
            bool full=suite=="native";
            bool endurance=suite=="long"||suite=="long60";
            bool different=suite=="laguna";
            var window=Screen.mainWindowDisplayInfo;
            Debug.Log($"MONITOR {window.width}x{window.height} {window.refreshRate.value:F1}Hz");
            pilot.quality=3;rig.SetQuality(3);
            if(full){
                pilot.resolution=4;pilot.fullscreen=true;
                ApplyDisplay(true);
                yield return WaitFrames(48);
                Debug.Log($"DISPLAY {Screen.width}x{Screen.height} full={Screen.fullScreen}");
            }
            FramePacer.Set(capped?60:-1);
            Debug.Log($"PACING native={FramePacer.NativeRate} engine={Application.targetFrameRate}");
            Verify(rig.quality==3&&FramePacer.Rate==(capped?60:-1),"maximum quality and rate");
            yield return TestInterval("Studio",capped?240:360);
            foreach(var sky in new[]{Sky.Rain,Sky.Day}){
                pilot.plan=new WeekendPlan{laps=endurance?1:2,course=different?1:0,sky=sky};
                ChangeCar(2);pilot.view=0;pilot.mirror=true;
                StartWeekend(true);
                yield return WaitPage(Page.Run);
                inspectionDt=.125f;
                while(!started)yield return null;
                inspectionDt=0;
                Verify(frame.Length==8,"eight entrants");
                if(endurance){
                    yield return TestInterval(sky+"-lap",30000,true);
                    yield return WaitPage(Page.Finish);
                    Verify(Player.done,"completed a measured lap");
                }else{
                    yield return TestInterval(sky+"-chase",530);
                    pilot.view=3;director.Cut();
                    yield return TestInterval(sky+"-cabin",511);
                    if(sky==Sky.Rain){
                        pilot.view=1;director.Cut();
                        yield return TestInterval(sky+"-close",324);
                    }
                    Change(Page.Pause);
                }
                StartReplay();
                Scrub(1.2f);
                play=true;playAngle=5;
                yield return TestInterval(sky+"-replay",capped?285:400);
                Back();yield return ReturnToClub();
            }
        }
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("SimOptics")]static extern int SGPresentation();
#else
        static int SGPresentation()=>-1;
#endif
        IEnumerator TestInterval(string label,int n,bool lap=false,FleetMeter render=null){
            if(!lap)yield return WaitFrames(42);
            var ms=new float[n];
            var seconds=new float[n];
            var station=new float[n];
            var samples=new FrameTiming[n];
            var trace=new Trace[n];
            var latest=new FrameTiming[1];
            var focus=new bool[n];
            var state=new int[n];
            int v=0;
            int w=rig.camera.pixelWidth,h=rig.camera.pixelHeight;
            long utc=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            FramePacer.before=FramePacer.after=0;
            RouteTrace.current=default;
            double mainStart=0,mainEnd=0;
            void Enter(Camera cam){if(cam==rig.camera)mainStart=Time.realtimeSinceStartupAsDouble;}
            void Leave(Camera cam){if(cam==rig.camera)mainEnd=Time.realtimeSinceStartupAsDouble;}
            Camera.onPreCull+=Enter;Camera.onPostRender+=Leave;
            FramePacer.measuring=true;
            double began=Time.realtimeSinceStartupAsDouble;
            double lastTime=began;
            try{
            for(;v<n;v++){
                if(lap&&page!=Page.Run&&!(page==Page.Playback&&play))break;
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
                double nowTime=Time.realtimeSinceStartupAsDouble;
                ms[v]=(float)((nowTime-lastTime)*1000);
                trace[v]=frameTrace;
                trace[v].Close(lastTime,nowTime,mainStart,mainEnd);
                // Graphics timestamps are asynchronously returned by Metal.
                // Adjacent samples are useful in aggregate over a run.
                if(FrameTimingManager.GetLatestTimings(1,latest)>0)samples[v]=latest[0];
                focus[v]=Application.isFocused;
                state[v]=SGPresentation();
                seconds[v]=ReplayView?reelTime:race!=null?race.time:0;
                render?.Read(v,ms[v],samples[v].gpuFrameTime,seconds[v],rig.camera,cars);
                station[v]=frame!=null?frame[Watch].station:0;
                lastTime=nowTime;
            }
            }finally{
                FramePacer.measuring=false;
                Camera.onPreCull-=Enter;Camera.onPostRender-=Leave;
            }
            if(v<30){Verify(false,"insufficient samples in "+label);yield break;}
            var csv=new StringBuilder(240+v*106);
            csv.Append("unix_ms,frame_ms,time_s,station_m,unity_cpu_ms,main_ms,render_ms,present_wait_ms,gpu_ms,focus,active,visible,timing_id,pacing_ms,engine_start_ms,input_sim_ms,view_ms,gc_count");
            csv.Append(",before_update_ms,after_update_ms,audio_events,device_changed,output_hz,clip_rebuilt,audio_offset_ms,drive_reopen_ms,music_restore_ms");
            csv.Append(",primary_ms,after_primary_ms,poses_ms,scene_ms,camera_ms,sky_ms,lamps_ms,probe_ms,rear_ms,floor_ms,rays_ms,effects_ms,crop_w,crop_h,ray_w,ray_h,receiver_mask,ray_alloc_ms,ray_submit_ms\n");
            double t=utc;
            int late=0,stall=0;
            for(int i=0;i<v;i++){
                t+=ms[i];
                if(ms[i]>18.3333f)late++;
                if(ms[i]>25f)stall++;
                FrameTiming m=samples[i];
                csv.AppendFormat(CultureInfo.InvariantCulture,"{0:F1},{1:F3},{2:F4},{3:F3},{4:F3},{5:F3},{6:F3},{7:F3},{8:F3},{9},{10},{11},{12}",
                    t,ms[i],seconds[i],station[i],m.cpuFrameTime,m.cpuMainThreadFrameTime,m.cpuRenderThreadFrameTime,
                    m.cpuMainThreadPresentWaitTime,m.gpuFrameTime,focus[i]?1:0,state[i]<0?-1:state[i]&1,state[i]<0?-1:state[i]>>1,m.frameStartTimestamp);
                trace[i].Write(csv);
            }
            File.WriteAllText(Path.Combine(inspectionOutput,label+".csv"),csv.ToString());
            Array.Sort(ms,0,v);
            Debug.Log($"RATE {label} {w}x{h} {v} frames {v/(lastTime-began):F1} FPS median {ms[v/2]:F2} p95 {ms[v*95/100]:F2} p99 {ms[v*99/100]:F2} max {ms[v-1]:F2} ms late {late} stall {stall}");
        }
    }
}
