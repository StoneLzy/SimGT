using UnityEngine;
using System.Collections;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator GlassChecks(bool stream)
        {
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);
            pilot.plan=new WeekendPlan{laps=2,course=3,mode=Discipline.Sprint,level=2,sky=Sky.Storm};
            ChangeCar(2);pilot.view=3;pilot.mirror=false;pilot.guide=false;
            inspectionDt=1/60f;
            StartWeekend(true);yield return WaitPage(Page.Run,1800);
            if(page!=Page.Run)yield break;
            gridSkipped=true; // Exercise the full windscreen stroke from the first second.
            yield return Expose("Glass-Grid-A",17);
            float start=Shader.GetGlobalFloat("_RaceClock"),phase=frame[0].pose.screenWater.x;
            yield return Expose("Glass-Grid-B",15);
            float startB=Shader.GetGlobalFloat("_RaceClock"),phaseB=frame[0].pose.screenWater.x;
            Verify(startB<0&&startB-start>.19f&&race.time==0&&race.ticks==0,"animated prelude without timing the lap");
            Verify(phaseB>phase+.18f&&phaseB<phase+.43f,"two moving blades on grid");
            Change(Page.Pause);
            yield return WaitFrames(15);
            Verify(Shader.GetGlobalFloat("_RaceClock")==startB&&frame[0].pose.screenWater.x==phaseB,"pause holds rain before launch");
            Change(Page.Run);
            inspectionDt=.041667f;
            while(!started&&countdown>.086f)yield return null;
            var lastPose=frame[0].pose.screenWater;
            float lastTime=Shader.GetGlobalFloat("_RaceClock");
            while(!started)yield return null;
            Verify(Mathf.Abs(lastPose.x-frame[0].pose.screenWater.x)<.18f&&lastTime<.02f&&race.time<.05f,
                "continuous water at green");
            hud=false;inspectionDt=.09f;
            while(race.time<10.68f)yield return null;
            inspectionDt=1/60f;
            yield return Expose("Glass-Driver",8);
            Change(Page.Pause);
            StartReplay();hidden=true;play=false;playAngle=(int)Viewpoint.Cockpit;
            float t=7.25f;
            Scrub(t);yield return WaitFrames(4);
            var expected=tape.At(t,0).pose.screenWater;
            Verify(frame[0].pose.screenWater==expected&&cars[0].WetGlass,"recorded driver's water");
            Scrub(t+1.11f);yield return WaitFrames(4);
            Verify(frame[0].pose.screenWater.x>expected.x+1.1f,"faster downpour stroke");
            Scrub(t);yield return Expose("Glass-Rewind",3);
            Verify(frame[0].pose.screenWater==expected&&Mathf.Abs(Shader.GetGlobalFloat("_RaceClock")-t)<.0001f,
                "water and blade after reverse seek");
            subject=1;director.Cut();
            yield return Expose("Glass-Rival",6);
            Verify(cars[1].WetGlass&&cars[1].pose.screenWater==tape.At(t,1).pose.screenWater&&
                Mathf.Abs(cars[1].pose.screenWater.x-expected.x)>.013f,"independent wiper mechanisms");
            subject=0;director.Cut();
            if(stream){
                yield return Take("Windscreen",(int)Viewpoint.Cockpit,1.77f,404);
            }
            Back();yield return ReturnToClub();
        }
    }
}

