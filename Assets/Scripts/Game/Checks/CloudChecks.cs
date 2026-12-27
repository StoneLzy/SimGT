using System.Collections;
using System.IO;
using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator CloudChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"layers.csv"));
            using var maps=new BinaryWriter(File.Create(Path.Combine(inspectionOutput,"layers.dat")));
            log.WriteLine("track,sky,time,quality,seconds,n,offset,sx,sy,sz,wx,wz,low,thick,cx,cz,inv,alt,rain,amount,night");
            foreach(var (site,sky,period) in new[]{
                (6,Sky.Day,DayPart.Noon),(6,Sky.Cloudy,DayPart.Noon),
                (3,Sky.Day,DayPart.Morning),(2,Sky.Cloudy,DayPart.Morning),
                (1,Sky.Day,DayPart.Dusk),(10,Sky.Dynamic,DayPart.Cycle),
                (6,Sky.Dynamic,DayPart.Cycle),(12,Sky.Day,DayPart.Cycle)}){
                rig.Conditions(site,sky,period);
                foreach(int q in new[]{2,3}){
                    var texture=new Texture2D(q==3?128:96,q==3?128:96,TextureFormat.RGBAFloat,false,true);
                    foreach(float t in new[]{0,6.67f,19.5f,26.671f,44.72f,87.78f,101.005f,101.0216667f,
                        130.79f,193.314f,253.61f,314.06f,350.34f,389.21f,566.459f,710.07f,101.005f}){
                        var current=Weather.At(sky,t,Tracks.Temperate(site),period);
                        rig.AdvanceSky(current,current.water);
                        var before=RenderTexture.active;
                        rig.skyField.ProjectClouds(rig.climate,q,true);
                        var at=Shader.GetGlobalVector("_CloudPlane");
                        if(current.night>.999f){
                            RenderTexture.active=before;
                            Verify(at.z<0,"night skips cloud integration");continue;
                        }
                        var rt=Shader.GetGlobalTexture("_WeatherMap") as RenderTexture;
                        Verify(rt&&rt.width==texture.width&&at.z>0,"transmittance "+site+" "+t);
                        if(!rt){RenderTexture.active=before;continue;}
                        RenderTexture.active=rt;
                        texture.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);
                        RenderTexture.active=before;
                        var d=Shader.GetGlobalVector("_SunDir");var w=Shader.GetGlobalVector("_Drift");
                        var offset=maps.BaseStream.Position;
                        log.WriteLine(FormattableString.Invariant($"{Tracks.Code[site]},{sky},{period},{q},{t:F5},{rt.width},{offset},{d.x:F8},{d.y:F8},{d.z:F8},{w.x:F6},{w.y:F6},{w.z:F6},{w.w:F6},{at.x:F4},{at.y:F4},{at.z:F10},{at.w:F4},{current.shower:F6},{rig.climate.cloud:F6},{current.night:F6}"));
                        var pixels=texture.GetRawTextureData<float>();
                        for(int i=0;i<pixels.Length;i+=4)maps.Write(pixels[i]);
                    }
                    VFX.Drop(texture);maps.Flush();log.Flush();
                }
                yield return null;
            }
            rig.Conditions(-1,Sky.Day);
            foreach(var (site,sky,period) in new[]{
                (6,Sky.Day,DayPart.Noon),(6,Sky.Cloudy,DayPart.Noon),
                (3,Sky.Day,DayPart.Morning),(2,Sky.Cloudy,DayPart.Morning),
                (1,Sky.Day,DayPart.Dusk),(10,Sky.Dynamic,DayPart.Cycle)}){
                ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
                pilot.plan=new WeekendPlan{laps=3,course=site,mode=Discipline.Sprint,level=3,grid=8,sky=sky,period=period};
                inspectionDt=.25f;
                StartWeekend(true);yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                while(!started)yield return null;
                while(page==Page.Run&&race.time<59)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;captureVideo=true;play=false;subject=0;
                SetAngle(Viewpoint.Chase);inspectionDt=1/60f;
                rig.film.fixedMeter=true;
                foreach(int sec in new[]{4,13,24,52}){
                    Scrub(sec+.431f);play=false;
                    string label=Tracks.Code[site]+sky+"-"+sec;
                    foreach(string tag in new[]{"Weather","Footprint","Replay"}){
                        rig.passTest=tag=="Footprint"?"CloudShade":null;
                        director.Cut();yield return Expose(label+"-"+tag,9);
                    }
                }
                rig.film.fixedMeter=false;captureVideo=false;Back();yield return ReturnToClub();
            }
        }
    }
}
