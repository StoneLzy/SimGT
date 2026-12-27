using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // End-to-end drive, including changing azimuth, approach lights and
        // headlights. Run at an exact simulation step, not display wall time.
        IEnumerator SolarChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            bool rain=suite=="solarstorm";
            ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
            pilot.plan=new WeekendPlan{laps=9,course=rain?6:10,mode=Discipline.Sprint,level=3,
                grid=8,sky=rain?Sky.Dynamic:Sky.Day,period=DayPart.Cycle};
            inspectionDt=1/12f;
            StartWeekend(true);yield return WaitPage(Page.Run,1800);
            if(page!=Page.Run)yield break;
            hud=false;
            while(!started)yield return null;
            var pixel=new Texture2D(2,1,TextureFormat.RGBAFloat,false,true);
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"sun.csv"));
            log.WriteLine("sim,hour,distance,altitude,night,lamps,beams,rain,water,cover,sun,sky,gainR,gainG,gainB,longEV,worldWarmth,worldTint,sceneEV,probeEV,base");
            var finish=new WaitForEndOfFrame();
            int frameNumber=0,index=0;
            int[] marks={2,13,19,27,47,109,201,323,358,375,384,391,400,408,413,421,434,459,557,621,684,702,716,721};
            while(page==Page.Run&&race.time<722&&frameNumber<8800){
                yield return finish;
                RenderTexture before=RenderTexture.active;
                RenderTexture.active=rig.film.Reading;
                pixel.ReadPixels(new Rect(0,0,2,1),0,0,false);
                RenderTexture.active=before;
                var fast=pixel.GetPixel(0,0);var slow=pixel.GetPixel(1,0);
                var w=rig.climate;
                float power=Shader.GetGlobalFloat("_VenuePower");
                float direct=Shader.GetGlobalVector("_SunEnergy").y;
                float sky=Shader.GetGlobalVector("_SkyEnergy").y;
                log.WriteLine(System.FormattableString.Invariant($"{race.time:F4},{w.localHour:F5},{frame[0].station:F2},{w.altitude:F3},{w.night:F5},{power:F5},{frame[0].pose.lampTravel:F4},{w.rainfall:F4},{w.water:F4},{rig.shelter:F5},{direct:F5},{sky:F5},{fast.r:F6},{fast.g:F6},{fast.b:F6},{fast.a:F6},{slow.r:F6},{slow.g:F6},{slow.b:F6},{slow.a:F6},{rig.film.exposure:F5}"));
                frameNumber++;
                if(index<marks.Length&&race.time>=marks[index]){
                    var picture=ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(inspectionOutput,$"Sun-{marks[index++]:000}.png"),picture.EncodeToPNG());
                    VFX.Drop(picture);
                    Debug.Log($"SUN {race.time:F3} h {w.localHour:F3} sky {sky:F3} gain {fast.g:F3} weather {w.rainfall:F2}");
                    log.Flush();
                }
            }
            VFX.Drop(pixel);
            Verify(index==marks.Length&&frameNumber>8600&&page==Page.Run,"complete solar arc "+frameNumber);
            if(page==Page.Run)Change(Page.Pause);
            yield return ReturnToClub();
        }
    }
}
