using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using Collection=UnityEngine.Rendering.GraphicsStateCollection;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Standalone measurement only. No screen readback, file logging or
        // managed lists in the timed loop. Every action uses the live screen.
        enum Stop { Idle, Hover, Settings, Profile, Garage, Dealer, Works, World, Cup, Academy, Archive, Photo, Salon }
        static readonly int[] tourTicks={42,192,132,86,164,164,198,152,136,90,90,92};
        // The expanded map adds two destinations. The last 40 ticks after
        // each return let the animated camera fully settle before clicking.
        static readonly int[] expandedTicks={42,240,151,88,170,170,204,158,142,94,96,97,151};
        static readonly int[] tourCars={1,2,5,6,38,39,40,0};
        MenuMeter uiMeter;
        sealed class MenuMeter : IDisposable
        {
            struct Cost {
                internal Stop stop;
                internal Page page;
                internal int pass,tick,choice,car,route,collections,fonts,native,letters;
                internal long bytes,paintBytes,draws;
                internal double ms,moveMs,paintMs,afterMs,gpu;
            }
            internal Stop stop;
            internal int pass,tick,homeChanges;
            internal bool finish,useLegacyText,rail,noReadAhead;
            readonly long[] allocatedAt=new long[12],texturesAt=new long[12];
            internal readonly ProfileStore storage;
            internal readonly int[] ticks;
            readonly string path;
            readonly Cost[] costs=new Cost[4800];
            readonly FrameTiming[] timing=new FrameTiming[1];
            readonly ProfilerRecorder draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count");
            readonly ProfilerRecorder allocated=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            readonly bool threadCounter=GC.GetAllocatedBytesForCurrentThread()>0;
            int count=-1;
            double start,drawStart,drawEnd;
            long allocation,paint;
            int collections;
            bool measuring;
            static double Now=>Time.realtimeSinceStartupAsDouble;
            static long Bytes=>GC.GetAllocatedBytesForCurrentThread();
            internal MenuMeter(string output,int stations){
                ticks=stations>8?expandedTicks:tourTicks;
                // Include real, durable profile writes to a separate synthetic
                // file. A UI benchmark never opens the player's profile.
                path=Path.Combine(output,"ui-"+Guid.NewGuid().ToString("N")+".json");
                storage=new ProfileStore(path);
                storage.Read();
                Font.textureRebuilt+=Atlas;
            }
            void Atlas(Font f){if(measuring)costs[count].fonts++;}
            internal void Begin(){
                double next=Now;
                if(measuring){
                    ref var previous=ref costs[count];
                    previous.ms=(next-start)*1000;
                    previous.bytes=threadCounter?Bytes-allocation:allocated.Valid&&allocated.Count>0?allocated.LastValue:-1;
                    if(!threadCounter)previous.paintBytes=-1;
                    previous.collections=GC.CollectionCount(0)-collections;
                    previous.afterMs=(next-drawEnd)*1000;
                    previous.draws=draws.Valid&&draws.Count>0?draws.LastValue:-1;
                    previous.gpu=FrameTimingManager.GetLatestTimings(1,timing)>0?timing[0].gpuFrameTime:-1;
                }
                measuring=!finish;
                if(!measuring)return;
                FrameTimingManager.CaptureFrameTimings();
                start=drawEnd=Now;allocation=Bytes;collections=GC.CollectionCount(0);
                costs[++count]=new Cost{pass=pass,tick=tick,stop=stop};
            }
            internal void ActionDone(){
                if(measuring)costs[count].moveMs=(Now-start)*1000;
                if(rail&&(stop==Stop.Garage||stop==Stop.Dealer)&&(tick==43||tick==85||tick==128)){
                    int q=pass*6+(stop==Stop.Garage?0:3)+(tick==43?0:tick==85?1:2);
                    allocatedAt[q]=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
                    texturesAt[q]=Texture.totalTextureMemory==0?-1:(long)Texture.totalTextureMemory;
                }
            }
            internal void PaintStart(){
                if(!measuring)return;
                drawStart=Now;paint=Bytes;
            }
            internal void Text(int length,bool native){
                if(!measuring)return;
                if(native)costs[count].native+=length;
                else costs[count].letters+=length;
            }
            internal void PaintEnd(ClubGame g){
                if(!measuring)return;
                ref var c=ref costs[count];
                drawEnd=Now;c.paintMs+=(drawEnd-drawStart)*1000;
                c.paintBytes+=Bytes-paint;c.page=g.page;c.choice=g.selected;
                c.car=g.page==Page.Dealer?g.catalogueCar.car:g.pilot.car;c.route=g.place;
            }
            internal void Write(string directory){
                var rows=new StringBuilder("pass,step,tick,page,choice,car,place,frame_ms,control_ms,gui_ms,present_ms,alloc_bytes,gui_bytes,gc,font_rebuilds,draws,gpu_ms,native_chars,baked_chars\n");
                for(int i=0;i<=count;i++){
                    var q=costs[i];
                    rows.AppendFormat(CultureInfo.InvariantCulture,
                        "{0},{1},{2},{3},{4},{5},{6},{7:F4},{8:F4},{9:F4},{10:F4},{11},{12},{13},{14},{15},{16:F4},{17},{18}\n",
                        q.pass,q.stop,q.tick,q.page,q.choice,q.car,q.route,q.ms,q.moveMs,q.paintMs,q.afterMs,
                        q.bytes,q.paintBytes,q.collections,q.fonts,q.draws,q.gpu,q.native,q.letters);
                }
                File.WriteAllText(Path.Combine(directory,"ui.csv"),rows.ToString());
                var totals=new StringBuilder("pass,step,frames,p50_ms,p95_ms,p99_ms,max_ms,over_25,over_50,kib_per_frame,gc,font_rebuilds\n");
                for(int run=0;run<2;run++)for(int j=0;j<ticks.Length;j++){
                    var times=new double[ticks[j]];
                    int n=0,gc=0,rebuild=0,hitches=0,stalls=0;long memory=0;
                    for(int i=0;i<=count;i++){
                        var q=costs[i];
                        if(q.pass!=run||q.stop!=(Stop)j)continue;
                        times[n++]=q.ms;memory+=q.bytes;gc+=q.collections;rebuild+=q.fonts;
                        if(q.ms>25)hitches++;
                        if(q.ms>50)stalls++;
                    }
                    if(n==0)continue;
                    Array.Sort(times,0,n);
                    totals.AppendFormat(CultureInfo.InvariantCulture,"{0},{1},{2},{3:F3},{4:F3},{5:F3},{6:F3},{7},{8},{9:F3},{10},{11}\n",
                        run,(Stop)j,n,times[n/2],times[n*95/100],times[n*99/100],times[n-1],hitches,stalls,memory<0?-1:memory/(n*1024.0),gc,rebuild);
                    if(n!=ticks[j])Debug.LogError("CHECK FAIL UI timing samples "+(Stop)j+" "+n);
                }
                File.WriteAllText(Path.Combine(directory,"ui-summary.csv"),totals.ToString());
                if(rail){
                    var memory=new StringBuilder("pass,step,tick,allocated_bytes,texture_bytes\n");
                    for(int i=0;i<allocatedAt.Length;i++){
                        memory.AppendLine($"{i/6},{(i%6<3?Stop.Garage:Stop.Dealer)},{(i%3==0?43:i%3==1?85:128)},{allocatedAt[i]},{texturesAt[i]}");
                    }
                    File.WriteAllText(Path.Combine(directory,"ui-memory.csv"),memory.ToString());
                }
            }
            public void Dispose(){
                Font.textureRebuilt-=Atlas;draws.Dispose();allocated.Dispose();
                foreach(var f in new[]{path,path+".previous",path+".pending"})if(File.Exists(f))File.Delete(f);
            }
        }

        void MenuInput(){
            var m=uiMeter;
            if(m.finish)return;
            int t=m.tick;
            TestPoint(900,857);
            void Expect(Page expected){if(page!=expected)Debug.LogError($"CHECK FAIL {m.stop} at {t} expected {expected}, on {page}");}
            void Tap(int item){
                var p=mapPositions[item];TestPoint(p.x,p.y,true);
            }
            void Return(int tick,Page from){
                if(t!=tick)return;
                Expect(from);
                if(page==from)Back();
            }
            switch(m.stop){
                case Stop.Idle:if(t==2)Expect(Page.Home);break;
                case Stop.Hover:
                    int n=(1+t/12)%mapPositions.Length;
                    var point=mapPositions[n];TestPoint(point.x,point.y);
                    if(t%12==10&&place==n)m.homeChanges++;
                    break;
                case Stop.Settings:
                    if(t==0)TestPoint(1762,36,true);
                    if(t>=16&&t<=96&&t%16==0)TestPoint(222+295*(t/16),170,true);
                    Return(111,Page.Setup);break;
                case Stop.Profile:
                    if(t==0)TestPoint(1158,39,true);
                    if(t==24||t==37)Garment(t==24?1:0);
                    Return(48,Page.Profile);break;
                case Stop.Garage:case Stop.Dealer:
                    bool garage=m.stop==Stop.Garage;
                    if(t==0){collectionMode=1;Tap(garage?1:2);}
                    if(t>=48&&t<128&&(t-48)%10==0){
                        int sequence=(t-48)/10;
                        int id=m.rail?(garage?3:38)+sequence:tourCars[sequence];
                        if(garage&&page==Page.Garage)DriveRow(id,m.rail?1:0);
                        if(!garage&&page==Page.Dealer)PreviewStock(id%Model.All.Length,m.rail?1:0);
                    }
                    Return(130,garage?Page.Garage:Page.Dealer);break;
                case Stop.Works:
                    if(t==0)Tap(3);
                    if(t>=48&&t<160&&page==Page.Parts){
                        int phase=(t-48)/10;
                        if((t-48)%10==0&&phase<Parts.Length)ChangePart(phase);
                        TestPoint(t%10<5?305:599,336);
                    }
                    Return(164,Page.Parts);break;
                case Stop.World:
                    if(t==0)Tap(0);
                    if(t==53){Expect(Page.World);EnterCourse(0);}
                    if(t>=70&&t<108&&t%8==0)pilot.plan.course=t/8%Tracks.Count;
                    if(t==109)WorldOverview(true);
                    Return(118,Page.World);break;
                case Stop.Cup:
                    if(t==0)Tap(4);
                    if(t>=50&&t<=90&&t%10==0&&page==Page.Cup)FocusCup((t/10-4)%cupNames.Length);
                    Return(102,Page.Cup);break;
                case Stop.Academy:
                    if(t==0){if(mapPositions.Length>8)Tap(8);else TestPoint(844,937,true);}
                    Return(54,Page.Academy);break;
                case Stop.Archive:
                    if(t==0)Tap(7);
                    Return(56,Page.Archive);break;
                case Stop.Photo:
                    if(t==0)Tap(5);
                    Return(57,Page.Showcase);break;
                case Stop.Salon:
                    if(t==0)Tap(9);
                    if(t==49){
                        Expect(Page.Dealer);
                        if(!InSalon)Debug.LogError("CHECK FAIL expected tuner salon");
                    }
                    if(page==Page.Dealer&&InSalon){
                        if(t==56||t==70||t==84)BrowseStock(1);
                        if(t==95||t==101)CompareEdition(t==95);
                    }
                    Return(111,Page.Dealer);break;
            }
            m.ActionDone();
        }

        static readonly int[] shotTicks={37,118,76,42,128,66,77,68,66,51,48,47,81};
        // Keep IDs only. Taking references to the meshes under test would
        // prevent the very release this test is intended to observe.
        IEnumerator CheckRailRelease(){
            if(SystemInfo.systemMemorySize<8192){
                Verify(garageAhead<0&&dealerAhead<0,"read-ahead suppressed on low-memory machines");
                yield break;
            }
            var meshes=new System.Collections.Generic.HashSet<EntityId>();
            int Ready(){
                int packs=0;
                foreach(var pack in Resources.FindObjectsOfTypeAll<ModelAsset>()){
                    if(!(garageAhead>=0&&pack.name==Model.All[garageAhead].file||
                         dealerAhead>=0&&pack.name==Model.All[dealerAhead].file))continue;
                    packs++;
                    foreach(var part in pack.parts)if(part.mesh)meshes.Add(part.mesh.GetEntityId());
                }
                return packs;
            }
            int expected=(garageAhead>=0?1:0)+(dealerAhead>=0?1:0);
            int loaded=Ready();
            Verify(loaded==expected&&meshes.Count>0,$"loaded {loaded}/{expected} reserved packages, {meshes.Count} meshes");
            pilot.plan=new WeekendPlan{mode=Discipline.TimeTrial,course=0,sky=Sky.Day,period=DayPart.Noon};
            StartWeekend();
            yield return WaitPage(Page.Run,1800);
            if(page!=Page.Run)yield break;
            int retained=0;
            foreach(var mesh in Resources.FindObjectsOfTypeAll<Mesh>())if(meshes.Contains(mesh.GetEntityId()))retained++;
            Verify(retained==0&&garageAhead<0&&dealerAhead<0&&display==null,
                $"time trial retained {retained}/{meshes.Count} reserved showroom meshes");
            Change(Page.Pause);yield return ReturnToClub();
            Verify(page==Page.Home&&display!=null,"return to club after showroom resource sweep");
        }
        // Keep graphics-state tracing separate from benchmark runs. A trace
        // is specific to the player platform and its active graphics API.
        IEnumerator MenuStateChecks(){
            // Unity 6000.6 accepts BeginTrace in release players but does
            // not collect PSOs. Avoid silently reporting an empty trace.
            if(!Debug.isDebugBuild){
                Debug.LogWarning("UI PSO capture skipped. Run uitrace on a Development Build.");
                yield break;
            }
            var states=new Collection();
            try{
                states.BeginTrace();
                if(!states.isTracing){
                    Debug.Log("UI state trace unavailable on "+SystemInfo.graphicsDeviceType);
                    yield break;
                }
                yield return MenuFlowChecks();
                states.EndTrace();
                int count=states.totalGraphicsStateCount;
                Debug.Log($"UI trace {states.runtimePlatform} {states.graphicsDeviceType}, {states.variantCount} variants and {count} states");
                Verify(count>0,"recorded non-empty graphics state collection");
                if(count==0)yield break;
                string file=Path.Combine(inspectionOutput,"Showroom.graphicsstate");
                Verify(states.SaveToFile(file),"save graphics state trace");
                if(!File.Exists(file))yield break;
                var replay=new Collection();
                try{
                    bool read=replay.LoadFromFile(file);
                    Verify(read&&replay.totalGraphicsStateCount==count,"reload graphics state trace");
                    if(!read||replay.totalGraphicsStateCount==0)yield break;
                    int frames=0;
                    double start=Time.realtimeSinceStartupAsDouble;
                    while(!replay.isWarmedUp){
                        int before=replay.completedWarmupCount;
                        var work=replay.WarmUpProgressively(6);
                        do{frames++;yield return null;}while(!work.IsCompleted);
                        work.Complete();
                        if(replay.completedWarmupCount<=before)break;
                    }
                    Debug.Log($"UI trace replay {replay.completedWarmupCount}/{count}, {frames} frames, {(Time.realtimeSinceStartupAsDouble-start)*1000:F1}ms, {new FileInfo(file).Length} bytes");
                    Verify(replay.isWarmedUp,"replay graphics states in batches");
                }finally{VFX.Drop(replay);}
            }finally{
                if(states.isTracing)states.EndTrace();
                VFX.Drop(states);
            }
        }
        IEnumerator MenuFlowChecks(){
            if(!Pilot.Trial)throw new InvalidOperationException("Trial profile required");
            pilot.quality=3;rig.SetQuality(3);pilot.frameCap=3;FramePacer.Set(-1);
            yield return WaitFrames(12);
            using var meter=new MenuMeter(inspectionOutput,mapPositions.Length);
            uiMeter=meter;
            bool shots=suite=="uishots";
            meter.rail=suite=="uirail"||suite=="uirailbase";
            meter.noReadAhead=suite=="uirailbase";
            Verify(menuGlyphs!=null,"menu atlas loaded");
            try{
                for(meter.pass=0;meter.pass<2;meter.pass++)
                    for(int j=0;j<meter.ticks.Length;j++){
                        meter.stop=(Stop)j;
                        if(meter.rail&&meter.stop!=Stop.Garage&&meter.stop!=Stop.Dealer)continue;
                        meter.useLegacyText=shots&&meter.pass==0;
                        for(meter.tick=0;meter.tick<meter.ticks[j];meter.tick++){
                            yield return null;
                            if(!shots||meter.tick!=shotTicks[j])continue;
                            yield return new WaitForEndOfFrame();
                            var image=ScreenCapture.CaptureScreenshotAsTexture();
                            var target=Path.Combine(inspectionOutput,meter.stop+(meter.useLegacyText?"-stock.png":"-formed.png"));
                            File.WriteAllBytes(target,image.EncodeToPNG());VFX.Drop(image);
                        }
                    }
                meter.finish=true;yield return null;
                if(!shots)meter.Write(inspectionOutput);
                if(meter.rail)Verify(page==Page.Home,"two complete vehicle rail routes, 32 live car changes");
                else Verify(meter.homeChanges==4*mapPositions.Length&&page==Page.Home,$"two complete animated menu routes, {meter.homeChanges} map selections");
            }finally{uiMeter=null;injectCursor=false;}
            if(suite=="uirail")yield return CheckRailRelease();
        }
    }
}
