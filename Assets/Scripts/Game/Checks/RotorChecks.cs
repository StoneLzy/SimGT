using System.Collections;
using System.IO;
using UnityEngine;
namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator RotorCheck(){
            pilot.quality=3;rig.SetQuality(3);pilot.mirror=false;pilot.guide=false;
            FramePacer.Set(60);ChangeCar(5);pilot.view=0;
            var setup=pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
            setup.tyre=(int)Tyre.Soft;setup.brakes=3;setup.turbo=3;setup.ecu=3;
            setup.intake=3;setup.exhaust=3;
            pilot.plan=new WeekendPlan{course=5,mode=Discipline.TimeTrial,sky=Sky.Day,period=DayPart.Night};
            testDrive=default;assistCheck=true;inspectionDt=.78f;
            StartWeekend();yield return WaitPage(Page.Run,1200);
            while(race.time<196&&page==Page.Run)yield return null;
            float peak=0,at=0;
            for(float t=tape.Start+5;t<tape.End-9;t+=.025f){
                var p=tape.At(t,0).pose;
                if(p.rotor.y>peak){peak=p.rotor.y;at=t;}
            }
            Verify(peak>440,"heat on a driven lap "+peak.ToString("F1")+" C / "+at.ToString("F2")+"s");
            assistCheck=false;testDrive=default;
            Change(Page.Pause);StartReplay();hidden=true;
            SetAngle(Viewpoint.Free);director.PhotoDefault();
            var wait=new WaitForEndOfFrame();
            int frameIndex=0;
            string folder=Path.Combine(inspectionOutput,"Disc");Directory.CreateDirectory(folder);
            bool film=suite=="rotorfilm";
            for(int k=0;k<2;k++){
                director.azimuth=k==0?77:-105;director.elevation=k==0?0:3;
                director.zoom=k==0?.46f:.89f;director.offset=k==0?new Vector2(1.54f,-.36f):new Vector2(0,-.065f);
                float begin=at-(k==0?3.7f:1.5f);
                Scrub(begin);yield return WaitFrames(8);
                if(film){
                    for(int j=0;j<326;j++){
                        reelTime=begin+j/60f;yield return null;yield return wait;
                        var image=ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(folder,(frameIndex++).ToString("D5")+".jpg"),image.EncodeToJPG(94));
                        VFX.Drop(image);
                    }
                }else{
                    foreach(int dt in new[]{-5,-2,0,1,4,8}){
                        Scrub(at+dt);yield return Expose("Rotor-"+k+"-"+dt,4);
                        Debug.Log($"DISC {k} {dt} rotor {frame[0].pose.rotor} brake {frame[0].pose.brake:F2} speed {frame[0].pose.speed*3.6f:F0}");
                    }
                    Scrub(at);yield return WaitFrames(4);
                    Verify(Mathf.Abs(frame[0].pose.rotor.y-peak)<1,"repeated heat after seeking");
                }
            }
            Back();yield return ReturnToClub();
        }
    }
}

