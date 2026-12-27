using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Freeze the real replay at the same instant and projection. Alternate
        // adjacent meshes without moving either the camera or its lighting.
        IEnumerator CoachMeshChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
            pilot.plan=new WeekendPlan{laps=3,course=3,mode=Discipline.Sprint,level=3,
                grid=8,sky=Sky.Day,period=DayPart.Morning};
            inspectionDt=.35f;StartWeekend(true);
            yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
            while(!started||race.time<18)yield return null;
            Change(Page.Pause);StartReplay();
            hidden=true;play=false;rate=1;inspectionDt=1f/60;captureVideo=true;
            SetAngle(Viewpoint.Free);rig.film.fixedMeter=true;
            var end=new WaitForEndOfFrame();
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"coach.csv"));
            log.WriteLine("model,slot,stage,angle,px_per_m,speed_kmh,width,height");
            for(subject=0;subject<cars.Length;subject++){
                var actor=cars[subject];
                Scrub(12.417f);
                foreach(int angle in new[]{174,139}){
                    director.PhotoDefault();director.azimuth=angle;
                    director.elevation=angle==174?6.5f:8.5f;
                    for(int stage=1;stage<=3;stage++){
                        float ppm=stage==1?341:stage==2?156:63;
                        director.zoom=Screen.height*.5f/Mathf.Tan(14*Mathf.Deg2Rad)/ppm/6.861f;
                        int w=Mathf.Min(Screen.width,Mathf.CeilToInt((angle==174?3.24f:5.28f)*ppm));
                        int h=Mathf.Min(Screen.height,Mathf.CeilToInt(2.18f*ppm));
                        int x=(Screen.width-w)/2,y=(Screen.height-h)/2;
                        var crop=new Texture2D(w,h,TextureFormat.RGB24,false);
                        string stem=$"{subject}-{actor.model.file}-{stage}-{angle}";
                        foreach(string pass in new[]{"Fine","Next","Repeat"}){
                            actor.detailProbe=pass=="Next"?stage:stage-1;
                            director.Cut();
                            yield return WaitFrames(7);yield return end;
                            if(actor.DrawnMesh!=actor.detailProbe)Debug.LogError("wrong replay mesh "+stem);
                            crop.ReadPixels(new Rect(x,y,w,h),0,0,false);
                            crop.Apply(false,false);
                            File.WriteAllBytes(Path.Combine(inspectionOutput,stem+"-"+pass+".png"),crop.EncodeToPNG());
                        }
                        VFX.Drop(crop);
                        float projected=Screen.height*.5f/Mathf.Tan(rig.camera.fieldOfView*Mathf.Deg2Rad*.5f)/
                            Mathf.Max(1,Vector3.Distance(actor.pose.center,rig.camera.transform.position));
                        log.WriteLine(FormattableString.Invariant($"{actor.model.file},{subject},{stage},{angle},{projected:F3},{actor.pose.speed*3.6f:F3},{w},{h}"));
                    }
                }
                actor.detailProbe=-1;
                log.Flush();
            }
            subject=0;
            rig.film.fixedMeter=false;captureVideo=false;
            Back();yield return ReturnToClub();
        }
    }
}
