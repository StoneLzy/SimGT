using System;
using System.IO;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // One continuous pass through the actual forecast. A locked camera
        // separates lighting discontinuities from moving cars and scenery.
        IEnumerator ContinuousFront(bool locked){
            if(!Pilot.Trial)yield break;
            FramePacer.Set(-1);
            inspectionSky=2;
            pilot.quality=3;rig.SetQuality(3);pilot.mirror=false;pilot.view=0;ChangeCar(5);
            pilot.speedBlur=pilot.guide=pilot.brakeArea=false;
            pilot.art=0;pilot.exposure=100;
            pilot.plan=new WeekendPlan{laps=2,course=2,sky=Sky.Dynamic,period=DayPart.Morning,
                mode=locked?Discipline.Free:Discipline.Sprint,grid=8};
            inspectionDt=1/30f;
            StartWeekend(!locked);yield return WaitPage(Page.Run,1800);
            if(page!=Page.Run)yield break;
            if(locked){
                holdGuidePose=true;hud=false;
                var v=Machine;var e=Player;
                e.started=true;e.BeginLap();e.lapStart=0;
                race.ticks=0;race.time=0;e.clock=0;
                v.Reset(527,race.road.At(527).line,0);
                last[0]=now[0]=frame[0]=new Motion(e);
                director.ResetHead();director.Cut();
                yield return WaitFrames(15);
            }else{
                while(page==Page.Run&&(!started||race.time<.04f))yield return null;
            }
            string folder=Path.Combine(inspectionOutput,"Frames");
            Directory.CreateDirectory(folder);
            using var entries=new StreamWriter(Path.Combine(inspectionOutput,"front.csv")){AutoFlush=true};
            entries.WriteLine("frame,clock,sky,cover,haze,heavy,water,direct,incident,fog,exposure,deck,windX,windZ");
            float lastStamp=-1,peak=0;
            var wait=new WaitForEndOfFrame();
            int length=locked?126:137;
            for(int j=0;j<length*30&&page==Page.Run;j++){

                yield return wait;
                float stamp=rig.climate.clock;
                if(j!=0)peak=Mathf.Max(peak,Mathf.Abs((stamp-lastStamp)-1/30f));
                lastStamp=stamp;
                var w=rig.climate;
                entries.WriteLine(FormattableString.Invariant($"{j},{stamp:F5},{w.cloud:F6},{w.overcast:F6},{w.haze:F5},{w.heavy:F5},{w.water:F5},{Shader.GetGlobalVector("_SunEnergy").y:F5},{Shader.GetGlobalVector("_SkyEnergy").y:F5},{Shader.GetGlobalVector("_Mist").w:F7},{rig.film.exposure:F5},{Shader.GetGlobalFloat("_BlendDeck"):F6},{w.windX:F3},{w.windZ:F3}"));
                var image=ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder,j.ToString("D5")+".jpg"),image.EncodeToJPG(locked?90:96));
                VFX.Drop(image);
                if(locked){race.ticks=(j+1)*8;race.time=(j+1)/30f;Player.clock=race.time;Machine.Wetness(race.sky,race.time);}
                if((j+1)%600==0)Debug.Log($"FRONT {j+1} frames at {stamp:F3}");
                yield return null;
            }
            Verify(lastStamp>length-.12f&&peak<.005f,"continuous 30 Hz time / max clock error "+peak);
            holdGuidePose=false;hud=true;inspectionSky=0;
            Change(Page.Pause);yield return ReturnToClub();
        }

        IEnumerator OutlookRepeat(){
            if(!Pilot.Trial)yield break;
            inspectionSky=-1;
            pilot.weatherSerial=36;pilot.quality=3;rig.SetQuality(3);
            pilot.plan=new WeekendPlan{course=0,period=DayPart.Noon,sky=Sky.Showers,laps=3};
            pilot.mirror=false;
            ChangeCar(2);pilot.view=0;inspectionDt=.195f;
            StartWeekend(true);yield return WaitPage(Page.Run,1800);
            Verify(rig.outlook.Id==37&&pilot.weatherSerial==37,"advance one physical weekend");
            while(page==Page.Run&&race.time<35)yield return null;
            Change(Page.Pause);
            float stamp=rig.climate.clock;
            Weather sky=rig.climate;
            StartReplay();
            Scrub(18);inspectionDt=0;yield return WaitFrames(3);
            Scrub(stamp);yield return WaitFrames(4);
            var q=rig.climate;
            Verify(rig.outlook.Id==37&&Mathf.Abs(q.windX-sky.windX)<2&&Mathf.Abs(q.cloud-sky.cloud)<.005f&&
                Mathf.Abs(q.overcast-sky.overcast)<.01f,"replay preserves front "+stamp+" / "+q.clock);
            Back();inspectionDt=1/60f;
            if(page==Page.Run)Change(Page.Pause);
            Restart();yield return WaitPage(Page.Run,1800);
            Verify(rig.outlook.Id==37&&pilot.weatherSerial==37,"restart preserves weather serial");
            Change(Page.Pause);yield return ReturnToClub();
            StartWeekend(true);yield return WaitPage(Page.Run,1800);
            Verify(rig.outlook.Id==38&&pilot.weatherSerial==38,"next weekend uses new weather");
            var reloaded=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(pilot));
            reloaded.Validate();Verify(reloaded.weatherSerial==38,"weather survives save");
            Change(Page.Pause);yield return ReturnToClub();
            inspectionSky=0;
        }

        // Real loading, field, chase lens, wet shading and camera metering.
        IEnumerator OutlookChecks(){
            if(!Pilot.Trial)yield break;
            FramePacer.Set(-1);
            pilot.quality=3;rig.SetQuality(3);pilot.mirror=false;pilot.view=0;ChangeCar(5);
            pilot.speedBlur=pilot.guide=pilot.brakeArea=false;
            pilot.art=0;pilot.exposure=100;
            using var entries=new StreamWriter(Path.Combine(inspectionOutput,"outlook.csv")){AutoFlush=true};
            entries.WriteLine("image,sunAltitude,solarAngle,cloud,cover,haze,ceiling,rain,heavy,water,flood,transmission250,sunG,skyG,exposure,windX,windZ");
            var shortSet=suite=="skyshort";
            foreach(var scene in new[]{
                ("FJ",3501,Sky.Day,DayPart.Noon),("SZ",973,Sky.Cloudy,DayPart.Noon),
                ("SP",414,Sky.Rain,DayPart.Noon),("NN",14347,Sky.Storm,DayPart.Noon),
                ("RB",1293,Sky.Day,DayPart.Morning),("NN",4621,Sky.Day,DayPart.Noon),
                ("FJ",3501,Sky.Cloudy,DayPart.Noon),("FJ",3501,Sky.Rain,DayPart.Noon),
                ("FJ",3501,Sky.Storm,DayPart.Noon),("NG",387,Sky.Rain,DayPart.Dusk),
                ("NE",20534,Sky.Day,DayPart.Dawn),("TK",2943,Sky.Storm,DayPart.Night),
                ("TK",2943,Sky.Rain,DayPart.Night),("TK",2943,Sky.Day,DayPart.Night),
                ("TK",5520,Sky.Storm,DayPart.Night),("NN",13200,Sky.Rain,DayPart.Night),
                ("DY",975,Sky.Cloudy,DayPart.Dusk),("LS",1102,Sky.Day,DayPart.Noon),
                ("SP",414,Sky.Dynamic,DayPart.Noon),("NN",14347,Sky.Clearing,DayPart.Morning)
            }){
                var (code,at,sky,period)=scene;
                if(shortSet&&code=="RB")break;
                int course=Array.IndexOf(Tracks.Code,code);
                foreach(int number in new[]{0,1,2,3}){
                    pilot.plan=new WeekendPlan{mode=Discipline.Free,course=course,period=period,sky=sky};
                    inspectionDt=1/60f;inspectionSky=number;
                    StartWeekend();yield return WaitPage(Page.Run,1800);
                    if(page!=Page.Run)yield break;
                    yield return WaitFrames(15);
                    holdGuidePose=true;hud=false;
                    var v=Machine;var e=Player;var road=race.road;
                    e.started=true;e.BeginLap();e.lapStart=0;
                    Verify(number==rig.outlook.Id,"same outlook for "+code+" "+sky+" "+number);
                    foreach(int t in Weather.Evolving(sky)?new[]{3,30,49,86,138}:new[]{29}){
                        race.ticks=t*240;race.time=t;e.clock=race.time;
                        v.Reset(at,road.At(at).line,35);
                        v.Wetness(race.sky,t);
                        last[0]=now[0]=frame[0]=new Motion(e);
                        director.ResetHead();director.Cut();
                        string suffix=code=="TK"&&at!=2943?"-"+at:"";
                        string label=$"{code}-{sky}-{period}-{t:D3}-{number}"+suffix;
                        yield return Expose(label,29);
                        var w=rig.climate;
                        var rho=Shader.GetGlobalVector("_Mist").w;
                        var direct=Shader.GetGlobalVector("_SunEnergy");
                        var skyLight=Shader.GetGlobalVector("_SkyEnergy");
                        Verify(w.cloud>=0&&w.cloud<=1&&rho>0&&direct.y>0&&skyLight.y>0,label+" bounded");
                        entries.WriteLine(FormattableString.Invariant($"{label},{w.altitude:F3},{w.azimuth:F3},{w.cloud:F3},{w.overcast:F3},{w.haze:F3},{w.ceiling:F1},{w.rainfall:F3},{w.heavy:F3},{w.water:F3},{w.flood:F3},{Mathf.Exp(-250*rho):F4},{direct.y:F4},{skyLight.y:F4},{rig.film.exposure:F4},{w.windX:F2},{w.windZ:F2}"));
                    }
                    holdGuidePose=false;hud=true;
                    Change(Page.Pause);yield return ReturnToClub();
                }
            }
            inspectionSky=0;
        }
    }
}
