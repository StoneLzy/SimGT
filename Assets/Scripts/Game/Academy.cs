using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        Page academyFrom;
        int academyOrigin;
        int lessonIndex=-1,paceLevel=1;
        Lesson exercise;
        LessonRun attempt;
        ResultSlip response;
        Instructor instructor;
        bool observe,challengeVisible;
        StudyMarks markers;
        GuideTrace referenceLap;
        Setup guideSetup;
        int loadedPace;
        CancellationTokenSource guideStop;
        Task<GuideTrace> preparingGuide;
        bool InStudy=>exercise!=null;
        bool StandardRun=>InStudy&&lessonIndex<0;
        bool InLesson=>InStudy&&lessonIndex>=0;
        SchoolBook Book=>pilot.school;
        Targets Goals=>DrivingSchool.Marks[lessonIndex];
        float TargetTime=>StandardRun?courses[Venue].GhostTime(paceLevel):Goals.gold;
        float StudyLimit=>StandardRun?courses[Venue].GhostTime(0)*1.72f+8:Goals.Timeout;
        bool ReferenceOn=>InLesson?Book.follow:StandardRun?challengeVisible:pilot.ghost;
        int PaceLevel=>StandardRun?paceLevel:Book.reference-1;
        static readonly string[] GuideNames={"低阶","中阶","高阶"};
        static readonly string[] GuideModes={"个人最佳","低阶参考","中阶参考","高阶参考"};

        void OpenAcademy()
        {
            academyOrigin=selected;
            academyFrom=page;
            for(int i=0;i<academyMarks.Length;i++)academyMarks[i]=i*AcademyBookSize;
            lessonFocus=Book.lesson;
            academyMarks[lessonFocus/AcademyBookSize]=lessonFocus;
            lessonStamp=interfaceClock;
            Change(Page.Academy,AcademyRow(lessonFocus));
        }
        void StartLesson(int id,bool watch=false)
        {
            if(!Book.Available(id))return;
            lessonIndex=Book.lesson=id;
            lessonFocus=id;academyMarks[id/AcademyBookSize]=id;
            exercise=DrivingSchool.Lessons[id];
            StartStudy(watch);
        }
        void StartStandard(int course,int level,bool watch=false)
        {
            if((uint)course>=Tracks.Count||(uint)level>=3||courses[course].GhostTime(level)<=0)return;
            paceLevel=level;lessonIndex=-1;
            exercise=new Lesson(course,DrivingSchool.ReferenceCar,courses[course].TrialEntry,courses[course].length,
                Road.EntrySpeed(Tracks.Code[course],Sky.Day),
                "基准挑战","用原厂车完成一圈","通过起跑线后计时，完整跑完一圈。");
            // A one-off challenge must not replace the player's choice for
            // ordinary time trials or lessons.
            challengeVisible=true;
            StartStudy(watch);
        }
        void StartStudy(bool watch)
        {
            observe=watch;
            factoryRun=false;series=null;
            plan=new WeekendPlan{course=exercise.course,mode=Discipline.TimeTrial,laps=1,grid=1,
                sky=exercise.sky,period=exercise.period};
            submitted=exercise.Loan();entryEnergy=-1;drySelection=submitted.tyre;
            Begin(false);
        }
        void StartStudyCountdown()
        {
            if(page!=Page.Run||!InStudy||!studyWaiting||started)return;
            studyWaiting=false;
            controls.ResetNav();
            sound.Cue(MotorDSP.Digit(3));
        }
        void TakeStudy()
        {
            if(StandardRun)StartStandard(Venue,paceLevel);
            else StartLesson(lessonIndex);
        }
        bool StudyKeys()
        {
            if(Time.frameCount==studyReadyFrame)return true;
            // Reserve the demonstration shortcuts throughout the ready shot,
            // countdown and run. Never hand a running school car to the player.
            if(observe||studyWaiting){
                if(controls.press&&StudyBack.Contains(controls.pointer)){
                    Back();
                    return true;
                }
                if(observe&&(controls.recover||controls.press&&StudyTake.Contains(controls.pointer))){
                    sound.Cue(ClubCue.Confirm);
                    TakeStudy();
                    return true;
                }
            }
            if(!studyWaiting)return false;
            if(controls.titlePressed)StartStudyCountdown();
            return true;
        }
        void SetStudyGrid()
        {
            attempt=null;instructor=null;response=default;
            if(!InStudy)return;
            exercise.Grid(race);
            attempt=new LessonRun(exercise);
            if(observe)instructor=StandardRun?
                new Instructor(Machine,Instructor.Skill(paceLevel),level:paceLevel):Goals.Teacher(Machine);
            if(!exercise.Lap)markers=new StudyMarks(transform,race.road,exercise);
        }
        void CancelGuide()
        {
            guideStop?.Cancel();guideStop?.Dispose();guideStop=null;preparingGuide=null;
            markers?.Dispose();markers=null;
        }
        void PrepareGuide(Road road,bool demonstration)
        {
            bool lesson=InLesson;
            int id=lessonIndex,level=PaceLevel;
            if(demonstration||observe||factoryRun||plan.mode!=Discipline.TimeTrial||
               !lesson&&!StandardRun&&(level<0||!pilot.ghost)){
                referenceLap=null;guideSetup=null;return;
            }
            // Retry keeps the same immutable submitted setup. A new race or a
            // change of car/conditions/tyres creates a fresh copy at the grid.
            if(guideSetup==submitted&&referenceLap!=null&&loadedPace==level)return;
            referenceLap=null;
            guideSetup=submitted;loadedPace=level;
            var tune=submitted.Copy();var sky=plan.sky;var when=plan.TimeOfDay;int fuel=entryEnergy;
            guideStop=new CancellationTokenSource();
            var token=guideStop.Token;
            preparingGuide=Task.Run(()=>lesson?GuideTrace.Example(road,id,token):
                GuideTrace.Benchmark(road,tune,sky,when,fuel,level,token),token);
        }
        bool CompleteGuide()
        {
            if(preparingGuide==null)return true;
            if(!preparingGuide.IsCompleted)return false;
            if(preparingGuide.Status==TaskStatus.RanToCompletion)referenceLap=preparingGuide.Result;
            else if(preparingGuide.IsFaulted)Debug.LogWarning("Reference lap: "+preparingGuide.Exception.GetBaseException().Message);
            preparingGuide=null;guideStop?.Dispose();guideStop=null;
            return true;
        }
        void CompleteStudy()
        {
            accumulator=0;
            Array.Copy(now,last,now.Length);
            controls.StopFeedback();elapsedToast=0;
            tape.Finish(race);
            if(attempt.Valid&&!observe){
                response=StandardRun?Book.Standard(Venue,attempt,race.road):pilot.LessonResult(lessonIndex,attempt);
                Save();
            }
            if(attempt.Valid&&!observe&&!StandardRun&&response.rank>0)sound.Prize(response.rank);
            else sound.Cue(!attempt.Valid?ClubCue.Retry:observe?ClubCue.Finish:response.rank>0?ClubCue.Record:ClubCue.Split);
            Change(Page.Assessment);
            if(InLesson&&!observe&&attempt.Valid&&response.rank>0&&(response.gift>=0||response.goldGift>=0))
                ShowLicence(lessonIndex/DrivingSchool.PerStage,true);
        }
        void StudyExit()
        {
            bool standard=StandardRun;
            exercise=null;attempt=null;instructor=null;observe=studyWaiting=false;studyAmbient=0;
            lessonIndex=-1;response=default;
            if(standard)Change(Page.Guides);
            else {
                lessonFocus=Book.lesson;
                lessonStamp=interfaceClock;
                Change(Page.Academy,AcademyRow(lessonFocus));
            }
        }
        void ToggleReference()
        {
            if(InLesson)Book.follow=!Book.follow;
            else if(StandardRun)challengeVisible=!challengeVisible;
            else pilot.ghost=!pilot.ghost;
            Save();Change(Page.Run);
        }
        void PrepareGhostCar()
        {
            // The load coroutine can complete after this frame's Present.
            // Do not draw the unposed prefab at its origin for one frame.
            ghost=new RoadCar(transform,submitted.ForWeather(plan.sky),false,true);
            ghost.root.SetActive(false);
        }
        // Timing is always measured against the unshifted full trace. Sector
        // resynchronisation affects the drawing only; it never erases a loss.
        float PlaybackTime(out float fade)
        {
            var road=race.road;var e=Player;
            // Present the guide at the exact instant already interpolated
            // for the local chassis. The most recent 240 Hz physics sample
            // can be nearly an entire tick ahead at a variable frame rate.
            float clock=frame[0].pose.lapClock;fade=1;
            // A clock resets inside the tick which crosses the line. Linear
            // interpolation from the run-up's zero (or the previous lap)
            // cannot represent that instant. Use the same fraction as Present
            // and keep even an advanced guide hidden until the car crosses.
            if(clock<SMath.Step+.0001f){
                float line=e.completed*road.length;
                if(last[0].station<line&&now[0].station>=line){
                    float f=Mathf.Clamp01((float)(accumulator/SMath.Step));
                    clock=now[0].pose.lapClock-(1-f)*SMath.Step;
                    if(clock<0){fade=0;return -1;}
                }
            }
            if((referenceLap!=null||best!=null)&&Book.resetAtSector&&(!InStudy||exercise.Lap)){
                float after=clock;
                if(e.sector>0){
                    int gate=e.sector==1?road.sector1:road.sector2;
                    after=clock-e.split1-(e.sector==1?0:e.split2);
                    float gateTime=referenceLap!=null?referenceLap.TimeAt(gate):-best.Delta(gate,0);
                    clock=gateTime+after;
                }
                if(e.sector<2){
                    float to=(e.sector==0?road.sector1:road.sector2)-road.Wrap(frame[0].station);
                    fade=SMath.Smooth(to/Mathf.Max(3,Machine.Speed*.21f));
                }
                if(e.sector>0)fade*=SMath.Smooth(after/.21f);
            }
            clock+=Book.advance*.1f;
            fade*=SMath.Smooth(((referenceLap?.duration??best?.time??0)-clock)/.22f);
            return clock;
        }
        void PresentGuide(bool replay)
        {
            markers?.Show(!replay&&page!=Page.Photo&&(started||!studyWaiting&&(countdown<=.79f||gridSkipped)));
            if(ghost==null)return;
            bool active=ReferenceOn&&!observe&&!replay&&started&&Player.started&&!Player.Guided&&
                page!=Page.Photo&&page!=Page.Assessment;
            if(active){
                float t=PlaybackTime(out float opacity);
                CarPose pose=default;
                if(referenceLap!=null)active=RoadCar.GuideAt(referenceLap,t,out pose);
                else if(best!=null&&best.Read(t,out var sample))pose=sample.pose;
                else active=false;
                if(active){
                    float distance=(pose.center-frame[0].pose.center).magnitude;
                    opacity*=SMath.Smooth((distance-2.72f)/2.43f)*(1-SMath.Smooth((distance-139)/99));
                    active=opacity>.01f;
                    if(active){
                        ghost.GuideOpacity(opacity);
                        ghost.Pose(pose);
                    }
                }
            }
            if(ghost.root.activeSelf!=active)ghost.root.SetActive(active);
        }
    }
}
