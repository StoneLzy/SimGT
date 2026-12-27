using UnityEngine;
using System.Collections;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator FrontFilm(){
            ChangeCar(5);pilot.view=0;pilot.mapView=0;pilot.guide=false;pilot.braking=false;
            pilot.plan=new WeekendPlan{laps=2,course=2,sky=Sky.Dynamic,period=DayPart.Morning,grid=8};
            StartWeekend(true);
            yield return WaitPage(Page.Run);
            var folder=System.IO.Path.Combine(inspectionOutput,"Front");
            System.IO.Directory.CreateDirectory(folder);
            var wait=new WaitForEndOfFrame();
            int index=0;
            // Cuts between stages of a single race. Clock and weather are
            // continuous inside each segment, at the normal playback speed.
            foreach(float at in new[]{9,28,42,55,85,153}){
                inspectionDt=.46f;
                while(!started||race.time<at)yield return null;
                inspectionDt=1/60f;
                pilot.view=at==42?3:0;
                yield return WaitFrames(12);
                for(int j=0;j<194;j++){
                    yield return null;
                    yield return wait;
                    var img=ScreenCapture.CaptureScreenshotAsTexture();
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder,(index++).ToString("D5")+".jpg"),img.EncodeToJPG(94));
                    VFX.Drop(img);
                }
            }
            Change(Page.Pause);yield return ReturnToClub();
            Verify(index==1164,"one weather event");
        }
        IEnumerator SkyInspection(){
            bool moving=suite=="fronts",night=suite=="lights";
            int count=moving?1:night?Tracks.Count:8;
            for(int i=0;i<count;i++){
                int course=night?i:moving?2:0;
                var sky=moving?Sky.Dynamic:night?Sky.Day:i<5?Sky.Day:i==5?Sky.Rain:Sky.Storm;
                var part=moving?DayPart.Morning:night||i==7?DayPart.Night:i<5?(DayPart)i:DayPart.Noon;
                string key=night?courses[i].code+"-Dark":sky==Sky.Day?part.ToString():sky+"-"+part;
                ChangeCar(5);pilot.view=0;
                pilot.guide=false;pilot.braking=false;pilot.mirror=false;pilot.rivals=false;
                pilot.plan=new WeekendPlan{laps=2,course=course,sky=sky,period=part,grid=8};
                StartWeekend(true);
                yield return WaitPage(Page.Run);
                inspectionDt=.15f;while(!started)yield return null;
                Verify(race.period==part&&Player.lowBeam==Weather.Headlamps(sky,part),"lighting "+key);
                if(moving){
                    foreach(float sec in new[]{.15f,11,25,34,43,57,71,88,121,161,187,204,233}){
                        inspectionDt=.55f;
                        while(page==Page.Run&&race.time<sec)yield return null;
                        inspectionDt=1f/60;
                        yield return Expose("Weather-"+(int)sec,10);
                        Verify(Mathf.Abs(rig.climate.water-Machine.rain)<.025f,"visible and physical condition "+sec);
                    }
                    Change(Page.Pause);yield return Expose("Pit-Strategy",40);
                    StartReplay();play=false;
                    foreach(float t in new[]{42,2,148,56,196}){
                        Scrub(t);yield return Expose("Rewind-"+(int)t,6);
                        var p=frame[subject].pose.center;
                        Verify(Mathf.Abs(rig.climate.rainfall-Weather.Rate(sky,t,p.x,p.z))<.0001f,"replay rain at "+t);
                    }
                    Back();yield return ReturnToClub();continue;
                }
                hud=false;
                inspectionDt=1f/60;
                yield return Expose(key+"-Grid",13);
                inspectionDt=.18f;
                while(race.time<7.18f)yield return null;
                inspectionDt=1f/60;
                yield return Expose(key+"-Cars",14);
                pilot.view=3;yield return Expose(key+"-Inside",14);
                if(night||part==DayPart.Night||sky==Sky.Storm){
                    pilot.view=0;inspectionDt=.418f;
                    while(race.time<35)yield return null;
                    inspectionDt=1f/60;
                    yield return Expose(key+"-Track",13);
                    Change(Page.Pause);StartReplay();Scrub(11.5f);
                    hidden=true;
                    yield return Expose(key+"-Long",11);
                }else Change(Page.Pause);
                yield return ReturnToClub();
            }
        }
    }
}
