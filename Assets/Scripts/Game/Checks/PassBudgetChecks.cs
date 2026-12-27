using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Diagnostic only. Never use a bypass measurement as the delivered
        // frame rate. Each intervention has a full-pipeline control before
        // and after its group, with the same moving camera and simulation.
        IEnumerator PassBudgetChecks(){
            pilot.quality=3;rig.SetQuality(3);
            pilot.guide=false;pilot.mirror=true;pilot.speedBlur=true;
            FramePacer.Set(-1);
            const int frames=108;
            foreach(var (course,sky,period) in new[]{
                (10,Sky.Storm,DayPart.Night),(6,Sky.Day,DayPart.Noon)}){
                bool wet=sky==Sky.Storm;
                string key=Tracks.Code[course];
                pilot.plan=new WeekendPlan{laps=2,course=course,mode=Discipline.Sprint,
                    level=3,sky=sky,period=period};
                ChangeCar(2);pilot.garage[pilot.SlotIndex]=Setup.Factory(2);
                pilot.view=0;inspectionDt=.1875f;
                StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started||race.time<13)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;captureVideo=true;rate=1;
                inspectionDt=1f/60;subject=0;SetAngle(Viewpoint.Chase);
                Verify(race.field.Length==8&&FramePacer.Rate<0,key+" eight cars, uncapped");
                string[] recipe=wet?
                    new[]{"Full","Probe","Rear","Trace","Full","Floor","Rain","Spray",
                          "Full","Road","Walls","Bodies","Full","Temporal","Film","Lamps","Full"}:
                    new[]{"Full","Probe","Rear","Trace","Full","Road","Walls","Bodies",
                          "Full","Temporal","Film","Shadow","Full"};
                int i=0;
                try{
                    foreach(string mode in recipe){
                        rig.passTest=mode=="Full"?null:mode;
                        rig.tracing=mode!="Trace";rig.probeTest=mode=="Probe"?3:0;
                        rig.lightTest=mode=="Lamps";pilot.mirror=mode!="Rear";
                        rig.film.rainAir.disabled=mode=="Rain";effects.spray.enabled=mode!="Spray";
                        rig.film.processing=mode!="Film";
                        pilot.antialiasing=mode=="Temporal"?EdgeResolve.Hardware:EdgeResolve.Auto;
                        ApplySampling();
                        const float start=.85f;
                        Scrub(start);play=true;
                        yield return TestInterval($"{key}-{i++:00}-{mode}",frames);
                        play=false;
                        Verify(Mathf.Abs((reelTime-start)*60-(42+frames))<1.2f&&
                               QualitySettings.antiAliasing==4&&rig.quality==3,key+" matched "+mode);
                    }
                }finally{
                    rig.passTest=null;rig.tracing=true;rig.probeTest=0;rig.lightTest=false;
                    pilot.mirror=true;rig.film.rainAir.disabled=false;effects.spray.enabled=true;
                    rig.film.processing=true;pilot.antialiasing=EdgeResolve.Auto;ApplySampling();
                    captureVideo=false;
                }
                Back();yield return ReturnToClub();
            }
        }
    }
}
