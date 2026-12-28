using System;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator LineChecks()
        {
            pilot.plan=new WeekendPlan{course=3,sky=Sky.Day,mode=Discipline.TimeTrial};
            pilot.view=0;
            pilot.aids=Instructor.Controls;
            pilot.ghost=true;
            Book.reference=3;
            Book.advance=12;
            Book.resetAtSector=true;
            long priorCredits=pilot.credits;
            Change(Page.Races,1);
            OpenGuides();
            yield return Expose("LineBoard",42);
            foreach(string code in new[]{"FJ","SZ","MN","DY"}){
                int id=Array.IndexOf(Tracks.Code,code);
                float before=Book.standard[id],km=pilot.kilometres;
                pilot.plan.course=id;
                inspectionDt=.12f;
                StartStandard(id,2,true);
                yield return WaitPage(Page.Run);
                if(page!=Page.Run)yield break;
                Verify(StandardRun&&observe&&instructor!=null&&ghost==null&&referenceLap==null&&
                    race.field.Length==1&&race.guidanceLocked,"isolated reference demonstration "+code);
                if(code=="FJ"){
                    yield return ViewLine("Outside",520,-1);
                    yield return ViewLine("Release",690,0);
                    yield return ViewLine("Apex",748,1);
                    yield return ViewLine("Exit",827,-1);
                }else if(code=="SZ"){
                    yield return ViewLine("First",683,1);
                    yield return ViewLine("Second",841,1);
                    yield return ViewLine("Esses",1128,0);
                }else if(code=="MN"){
                    yield return ViewLine("Approach",785,-1);
                    yield return ViewLine("Chicane",910,0);
                }else yield return ViewLine("Banking",1485,0);
                inspectionDt=.67f;
                yield return WaitPage(Page.Assessment,480);
                if(page!=Page.Assessment)yield break;
                Verify(attempt.Valid&&Mathf.Abs(attempt.seconds-TargetTime)<.0005f&&
                    Book.standard[id]==before&&pilot.credits==priorCredits&&pilot.kilometres==km,
                    "exact live demonstration without awards or records "+code);
                int actual=0,goal=0;
                for(int k=0;k<3;k++){
                    StudySegment(k,out var run,out var target,out _);
                    actual+=Mathf.RoundToInt(run*1000);
                    goal+=Mathf.RoundToInt(target*1000);
                }
                Verify(actual==Mathf.RoundToInt(attempt.seconds*1000)&&goal==Mathf.RoundToInt(TargetTime*1000),
                    "visible sector intervals sum to both lap clocks "+code);
                if(code=="FJ")yield return Expose("LineSegments",54);
                yield return ReturnToClub();
                Verify(page==Page.Guides&&!InStudy&&!observe,"clean demonstration return "+code);
            }
        }

        IEnumerator ViewLine(string label,int station,int edge)
        {
            var r=race.road;
            int attempts=0;
            while(page==Page.Run&&Machine.s<station-Machine.Speed*.083f&&attempts++<460){
                float to=(station-Machine.s)/Mathf.Max(6,Machine.Speed);
                inspectionDt=Mathf.Clamp((to-.073f)*.64f,.009f,.61f);
                yield return null;
            }
            if(page!=Page.Run){Verify(false,"line progress "+r.code+label);yield break;}
            inspectionDt=1/90f;
            yield return Expose("Line"+r.code+label,7);
            var v=Machine;
            bool expected=r.GhostPace(v.s,2,out var sample);
            Debug.Log(FormattableString.Invariant($"PRO LINE {r.code} {v.s:F1} m  {v.d:F2}/{v.current.width:F2}  {v.Kmh:F1} km/h  throttle {v.throttle:F2}  brake {v.brake:F2}"));
            Verify(expected&&Mathf.Abs(v.s-station)<4.5f&&Mathf.Abs(sample.line-v.d)<.16f&&
                Mathf.Abs(sample.speed-v.Speed)<.29f&&v.outside<4&&
                (edge==0||edge*v.d>v.current.width*.62f),"live line, applied speed and side "+r.code+label);
        }
    }
}
