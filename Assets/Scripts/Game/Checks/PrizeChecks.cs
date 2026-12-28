using System;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator PrizeChecks(){
            if(!Pilot.Trial)yield break;
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);
            OpenAcademy();SetLesson(0);StartLesson(0);
            yield return WaitPage(Page.Run,1500);
            if(page!=Page.Run)yield break;
            inspectionDt=.1f;
            for(int n=0;n<128&&!started;n++)yield return null;
            // The brake-box target is staged at three different elapsed times.
            // Each result uses the game's stop detector, scorer, audio and UI.
            for(int i=1;i<=3;i++){
                if(i>1)Change(Page.Run);
                attempt=new LessonRun(exercise);
                race.time=Goals.At(i)-.038f;
                Machine.Reset(exercise.finish+.32f,0,0);
                attempt.Sample(race,exercise.finish-.01f,StudyLimit);
                int sent=sound.ceremonies;
                if(i==3)mixCapture.Begin(3.65f);
                CompleteStudy();
                Verify(sound.ceremonies==sent+1&&sound.motor.LastCue==(i==3?ClubCue.Gold:i==2?ClubCue.Silver:ClubCue.Bronze),
                    "medal sound "+i);
                Verify(attempt.Valid&&response.rank==i,"school finish "+i);
                if(!attempt.Valid)yield break;
                foreach(float time in new[]{.284f,.60f,.84f,1.45f}){
                    pageAge=time;
                    yield return Expose("Medal-"+i+"-"+Mathf.RoundToInt(time*1000).ToString("D4"),0);
                    yield return null;
                }
                Verify(mintCase!=null,"medal visible "+i);
            }
            for(int j=0;j<360&&!mixCapture.Done;j++)yield return null;
            Verify(mixCapture.Finish(inspectionOutput,"Gold"),"captured gold fanfare");
            yield return ReturnToClub();
            Verify(mintCase==null,"medal released on exit");
            ChangeCar(5);pilot.view=1;
            pilot.plan=new WeekendPlan{course=Array.IndexOf(Tracks.Code,"DY"),grid=4,period=DayPart.Dusk,
                mode=Discipline.Sprint,sky=Sky.Day,laps=1,level=2};
            StartWeekend();yield return WaitPage(Page.Run,1500);
            if(page!=Page.Run)yield break;
            inspectionDt=.115f;
            for(int n=0;n<128&&!started;n++)yield return null;
            foreach(var e in race.field){
                e.completed=0;e.started=true;e.sector=2;
                e.car.Reset(race.road.length-67-47*e.id,0,37);
            }
            Snapshot(last);Snapshot(now);director.Cut();inspectionDt=.05f;
            int sentAtFinish=sound.ceremonies;
            for(int i=0;i<700&&!Parade;i++)yield return null;
            Verify(Parade,"complete classification before trophies");
            if(!Parade)yield break;
            Verify(sound.ceremonies==sentAtFinish+1&&sound.motor.LastCue==ClubCue.Laurel,"one live award mix");
            mixCapture.Begin(5.1f);
            inspectionDt=1/60f;
            foreach(float t in new[]{1.25f,2.75f,3.17f,3.39f,3.59f,3.93f,4.72f}){
                while(Parade&&AwardAge<t)yield return null;
                yield return Expose("Podium-"+Mathf.RoundToInt(t*1000),0);
            }
            Verify(mintCase!=null,"all three cup finishes on podium");
            Verify(mixCapture.Finish(inspectionOutput,"Rostrum"),"captured podium mix");
            OpenStandings();
            Verify(resultBoard&&mintCase==null,"release podium on Skip");
            yield return Expose("Standings",18);
            Verify(sound.ceremonies==sentAtFinish+1,"skip without retriggering music");
            yield return ReturnToClub();
        }
    }
}
