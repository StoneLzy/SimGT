using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // -simSuite studyperf [-studyCourse I02|I03] [-studyView 0] [-studyFrames 180]
        // [-studySeek 210] (60 Hz frames before the 42-frame warmup)
        // [-studyCases Full,NoGhost,NoMarks,NoLine,NoHUD,NoCar,Race]
        // [-studyFlow -studyRetries 3] tests actual launches on a fresh QA profile.
        // [-studyHz 20 -studySeek 0] samples a longer segment per interval.
        // Use the production frame clock, fleet counters and movement. Read back
        // neither pictures nor text while the player is timing these intervals.
        sealed class StudyMeter : IDisposable
        {
            struct Point {
                internal long managed,allocation,used,reserved,draws,instanced;
                internal float separation;
                internal bool ghost;
            }
            readonly ClubGame game;
            readonly Point[] frames;
            // Unity 6.6 splits the former "Draw Calls Count" into several paths.
            readonly ProfilerRecorder draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Standard Draw Calls Count");
            readonly ProfilerRecorder instanced=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Standard Instanced Draw Calls Count");
            readonly ProfilerRecorder allocations=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            readonly ProfilerRecorder memory=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"Total Used Memory");
            readonly ProfilerRecorder reserve=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"Total Reserved Memory");
            int count,visible;
            internal StudyMeter(ClubGame owner,int n){
                game=owner;frames=new Point[n];
                Camera.onPostRender+=Sample;
            }
            static long Value(ProfilerRecorder r)=>r.Valid&&r.Count>0?r.LastValue:-1;
            void Sample(Camera cam){
                if(!FramePacer.measuring||cam!=game.rig.camera||count==frames.Length)return;
                ref var p=ref frames[count++];
                p.ghost=game.ghost!=null&&game.ghost.root.activeInHierarchy;
                if(p.ghost){
                    visible++;
                    p.separation=(game.ghost.pose.center-game.frame[0].pose.center).magnitude;
                }
                p.managed=GC.GetTotalMemory(false);
                p.allocation=Value(allocations);
                p.draws=Value(draws);p.instanced=Value(instanced);
                p.used=Value(memory);p.reserved=Value(reserve);
                // Release players can strip counters. Fall back to native
                // memory queries only once per run to avoid stalling the GPU.
                if(count==1){
                    if(p.used<0)p.used=Profiler.GetTotalAllocatedMemoryLong();
                    if(p.reserved<0)p.reserved=Profiler.GetTotalReservedMemoryLong();
                }
            }
            internal void Save(string label,bool expectGhost){
                var csv=new StringBuilder("frame,ghost_active,separation_m,managed_bytes,allocated_bytes,used_bytes,reserved_bytes,standard_draws,instanced_draws\n");
                for(int i=0;i<count;i++){
                    var p=frames[i];
                    csv.AppendFormat(CultureInfo.InvariantCulture,"{0},{1},{2:F3},{3},{4},{5},{6},{7},{8}\n",
                        i+1,p.ghost?1:0,p.separation,p.managed,p.allocation,p.used,p.reserved,p.draws,p.instanced);
                }
                File.WriteAllText(Path.Combine(game.inspectionOutput,label+"-memory.csv"),csv.ToString());
                game.Verify(count==frames.Length&&(expectGhost?visible>count*.95f:visible==0),
                    $"{label} {count} renders, ghost active on {visible}, managed {frames[0].managed/1048576} MiB, Unity {frames[0].used/1048576} MiB");
            }
            public void Dispose(){
                Camera.onPostRender-=Sample;
                allocations.Dispose();memory.Dispose();reserve.Dispose();draws.Dispose();instanced.Dispose();
            }
        }

        // Reuse the loaded scene and models. The session, tyres, driveline,
        // effects and controller all start at the same instant for every pass.
        void StudyPerfStart(int id,int seek){
            var task=DrivingSchool.Lessons[id];
            var road=race.road;
            effects.Dispose();
            race=new Session(road,submitted.Copy(),Instructor.Controls,plan.mode,plan.sky,plan.Length,
                plan.level,entries:cars.Length,period:plan.TimeOfDay,preferredDry:submitted.tyre,driverName:pilot.card.name);
            task.Grid(race);
            effects=new TrackEffects(transform,race);
            instructor=DrivingSchool.Marks[id].Teacher(Machine);
            attempt=InStudy?new LessonRun(task):null;
            tape=new Replay(race);
            started=gridSkipped=true;studyWaiting=false;
            studyAmbient=countdown=hit=lastKm=elapsedToast=displaySpeed=shiftNeedle=0;
            accumulator=0;transition=1;
            Snapshot(now);Snapshot(last);
            if(seek>0){
                inspectionDt=seek/60f;
                AdvanceClock(inspectionDt);
            }
            inspectionDt=1f/60;
            director.ResetHead();director.Cut();
            rig.film.edges.Cut();
        }

        // Unlike the matched road passes, use the real menu, load, retry and
        // demonstration paths here. The Sprint starts on its own eight-car grid.
        IEnumerator StudyFlow(int id,string prefix,int size,int retries){
            var task=DrivingSchool.Lessons[id];
            inspectionDt=1f/60;
            Book.follow=pilot.mirror=pilot.guide=pilot.brakeArea=true;
            ChangeCar(task.car);pilot.garage[pilot.SlotIndex]=task.Loan();
            OpenAcademy();SetLesson(id);MenuFocus(AcademyRow(id));
            yield return WaitFrames(30);
            Verify(page==Page.Academy&&Book.lesson==id,prefix+"selected in academy");
            IEnumerator TimePhase(string label,bool active,bool warm=false){
                using var memory=new StudyMeter(this,size);
                using var render=new FleetMeter(size);
                yield return TestInterval(label,size,!warm,render);
                memory.Save(label,active);
                render.Write(inspectionOutput,label);
            }
            for(int turn=0;turn<retries+3;turn++){
                bool sprint=turn==retries+2,demo=turn==retries+1;
                string tag=prefix+(sprint?"Grid8":demo?"Demo":turn==0?"First":"Retry"+turn);
                double entered=Time.realtimeSinceStartupAsDouble;
                if(sprint){
                    pilot.plan=new WeekendPlan{mode=Discipline.Sprint,course=task.course,grid=8,period=task.period,sky=task.sky};
                    StartWeekend();
                }else if(turn==0||demo)StartLesson(id,demo);
                else Restart();
                yield return WaitPage(Page.Run,2400);
                if(page!=Page.Run)yield break;
                Debug.Log($"STUDY ENTER {tag} elapsed_ms={(Time.realtimeSinceStartupAsDouble-entered)*1000:F1} study={InStudy} demo={observe} racers={cars.Length}");
                Verify(sprint?!InStudy&&cars.Length==8:studyWaiting&&observe==demo&&
                    (demo?ghost==null&&instructor!=null:ghost!=null&&referenceLap!=null),tag+" lifecycle");
                if(!sprint){
                    if(turn==0||turn==retries||demo)yield return TimePhase(tag+"Ready",false);
                    StartStudyCountdown();
                    if(!demo)instructor=Goals.Teacher(Machine);
                }else testDrive=new Command{throttle=1};
                if(turn==0||turn==retries||sprint||demo)yield return TimePhase(tag+"Countdown",false);
                for(int i=0;i<260&&!started;i++)yield return null;
                Verify(started&&page==Page.Run,tag+" green");
                if(!started)yield break;
                yield return TimePhase(tag+"Drive",!sprint&&!demo);
                if(turn==0||turn==retries||sprint){
                    Change(Page.Pause);
                    yield return TimePhase(tag+"Pause",!sprint,true);
                    Change(Page.Run);
                }
                if(turn>=retries)yield return ReturnToClub();
                testDrive=default;
            }
        }

        // Diagnostic only. Select static scenery from its existing material or
        // export name. Do not change the geometry asset, visibility or shadows
        // outside the matching measurement.
        Renderer[] StudyScenery(string mode){
            if(mode is not ("NoParking" or "NoTrees" or "NoStaff" or "NoWorld" or "NoBarriers" or "NoTerrain"))return null;
            var set=Array.FindAll(stage.root.GetComponentsInChildren<Renderer>(),r=>{
                var m=r.sharedMaterial;
                return mode switch{
                    "NoParking"=>r.name.EndsWith("Paddock buildings")||r.name.EndsWith("Paddock cars")||
                        r.name.EndsWith("Race parking")||r.name.EndsWith("Tyre service"),
                    "NoTrees"=>m.name=="World 11"||m.name=="Leaves 0"||m.name=="Leaves 1",
                    "NoStaff"=>m.IsKeywordEnabled("SGSTAFF"),
                    "NoWorld"=>m.name=="World 0",
                    "NoBarriers"=>m.name=="World 10",
                    _=>m.name.StartsWith("Ranges ")||r.name.EndsWith("Surrounding landscape")
                };
            });
            Debug.Log($"STUDY SCENE {mode} renderers {set.Length}");
            foreach(var r in set)r.forceRenderingOff=true;
            return set;
        }

        IEnumerator StudyPerfChecks(){
            if(!Pilot.Trial){Verify(false,"studyperf requires a QA profile");yield break;}
            var args=Environment.GetCommandLineArgs();
            string Option(string key,string fallback){
                int i=Array.IndexOf(args,"-study"+key);
                return i>=0&&i+1<args.Length?args[i+1]:fallback;
            }
            int Number(string key,int fallback,int lo,int hi)=>
                int.TryParse(Option(key,""),out int n)?Mathf.Clamp(n,lo,hi):fallback;
            int cadence=Number("Hz",60,15,60);
            int frames=Number("Frames",180,32,1000),seek=Number("Seek",210,0,1300);
            string course=Option("Course","both");
            string[] cases=Option("Cases","Full,NoGhost,NoGhostMesh,NoMask,NoMarks,NoLine,NoHUD,NoMirror,NoCar,Road,Repeat,Race").Split(',');
            pilot.quality=Number("Quality",3,0,3);pilot.view=Number("View",0,0,6);
            pilot.antialiasing=Number("AA",EdgeResolve.Auto,0,4);
            pilot.aids=Instructor.Controls;pilot.art=0;pilot.goldGuide=false;
            Book.advance=Number("Advance",3,1,12);Book.resetAtSector=false;
            for(int i=0;i<DrivingSchool.Count;i++){Book.times[i]=DrivingSchool.Marks[i].gold;Book.medals[i]=3;}
            ApplyOptions();FramePacer.Set(-1);
            bool photos=Array.IndexOf(args,"-studyPhotos")>=0;
            int samples=0;
            foreach(int id in new[]{21,22}){
                var task=DrivingSchool.Lessons[id];
                string key=id==21?"I02":"I03";
                if(course!="both"&&course!=key)continue;
                string prefix=key+"-"+Tracks.Code[task.course]+"-";
                Debug.Log($"STUDY {key} {Tracks.Code[task.course]} {task.car} gates {task.gates.Length} view {pilot.view} quality {pilot.quality} AA {pilot.antialiasing} lead {Book.advance} seek {seek} Hz {cadence}");
                if(Array.IndexOf(args,"-studyFlow")>=0){
                    yield return StudyFlow(id,prefix,Math.Min(144,frames),Number("Retries",3,1,10));
                    samples++;
                    continue;
                }
                FleetMeter reference=null;
                int loaded=-1;
                foreach(string mode in cases){
                    int grid=mode=="Race"?1:0;
                    if(loaded!=grid){
                        if(loaded>=0)yield return ReturnToClub();
                        loaded=grid;
                        if(grid==0){
                            Book.follow=true;
                            OpenAcademy();SetLesson(id);StartLesson(id);
                        }else{
                            ChangeCar(task.car);pilot.garage[pilot.SlotIndex]=task.Loan();
                            pilot.plan=new WeekendPlan{mode=Discipline.Sprint,course=task.course,grid=grid,period=task.period,sky=task.sky};
                            StartWeekend();
                        }
                        yield return WaitPage(Page.Run,2400);
                        bool ok=page==Page.Run&&cars.Length==Math.Max(1,grid)&&submitted.car==task.car&&
                            (grid==0?InStudy&&ghost!=null&&referenceLap!=null&&!observe:!InStudy&&ghost==null);
                        Verify(ok,prefix+"loaded "+grid);
                        if(!ok)yield break;
                    }
                    string label=prefix+mode;
                    bool bare=mode=="Road";
                    var marks=markers;
                    var hiddenParts=StudyScenery(mode);
                    var parts=ghost?.root.GetComponentsInChildren<Renderer>(true);
                    try{
                        Book.follow=grid==0&&!bare&&mode!="NoGhost";
                        pilot.mirror=!bare&&mode!="NoMirror";
                        pilot.guide=pilot.brakeArea=!bare&&mode!="NoLine";
                        hud=!bare&&mode!="NoHUD";
                        cars[0].root.SetActive(!bare&&mode!="NoCar");
                        if(bare||mode=="NoMarks"){marks?.Show(false);markers=null;}
                        if(mode=="NoGhostMesh")foreach(var r in parts)r.forceRenderingOff=true;
                        if(mode=="NoMask")rig.film.edges.matchTrialLens=_=>rig.film.edges.guide=false;
                        rig.passTest=mode=="NoProbe"?"FreezeProbe":mode=="NoShadow"?"Shadow":null;
                        rig.probeTest=mode=="OneFace"?1:0;
                        skipVerge=mode=="NoVerge";
                        StudyPerfStart(id,seek);
                        inspectionDt=1f/cadence;
                        using var meter=new StudyMeter(this,frames);
                        using var render=new FleetMeter(frames);
                        GC.Collect();
                        yield return TestInterval(label,frames,false,render);
                        meter.Save(label,Book.follow);
                        render.Write(inspectionOutput,label);
                        Verify(page==Page.Run&&Machine.s>task.start&&Machine.s<task.finish,label+" stayed in segment");
                        if(reference!=null)Verify(render.Matched(reference),label+" matched camera and time");
                        else reference=render;
                        if(photos)yield return Expose(label,0);
                        samples++;
                    }finally{
                        if(mode=="NoGhostMesh")foreach(var r in parts)r.forceRenderingOff=false;
                        if(hiddenParts!=null)foreach(var r in hiddenParts)r.forceRenderingOff=false;
                        rig.passTest=null;rig.probeTest=0;skipVerge=false;
                        rig.film.edges.matchTrialLens=null;
                        cars[0].root.SetActive(true);
                        markers=marks;
                    }
                }
                yield return ReturnToClub();
            }
            Verify(samples>0,"studyperf completed intervals "+samples);
        }
    }
}
