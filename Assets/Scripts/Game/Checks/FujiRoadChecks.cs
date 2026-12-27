using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Use surveyed road samples, inset from both white lines. Exclude
        // footprints hidden by other cars before reading display luminance.
        void RoadPoints(StreamWriter points,string name){
            var cam=rig.camera;
            Vector3 eye=cam.transform.position;
            var dir=(Vector3)Shader.GetGlobalVector("_SunDir");
            for(int j=0;j<72;j++){
                float run=5+.55f*j+.009f*j*j;
                var q=race.road.At(frame[0].station+run);
                for(int k=-13;k<=13;k++){
                    float x=k*(q.width-.66f)/13;
                    var v=q.Point(x);
                    Vector3 p=new Vector3(v.x,q.Elevation(x)+.024f,v.z);
                    Vector3 screen=cam.WorldToScreenPoint(p);
                    if(screen.z<=1||screen.x<4||screen.x>Screen.width-4||screen.y<4||screen.y>Screen.height-4)continue;
                    bool masked=false;
                    Vector3 ray=p-eye;
                    foreach(var f in frame){
                        Vector3 gap=f.pose.center+Vector3.up*.57f-eye;
                        // The driver and bumper views begin inside their
                        // own proxy. They still have a clear view forward.
                        if(gap.sqrMagnitude<7.3f)continue;
                        float t=Vector3.Dot(gap,ray)/ray.sqrMagnitude;
                        if(t<=.001f||t>1.11f)continue;
                        Vector3 axis=f.pose.Forward,closest=gap-ray*t;
                        float along=Vector3.Dot(axis,closest);
                        if(closest.sqrMagnitude-.78f*along*along<1.65f){masked=true;break;}
                    }
                    if(masked)continue;
                    var right=q.t.Right;
                    Vector3 n=new Vector3(right.x*q.bank-q.t.x*q.grade,1,right.z*q.bank-q.t.z*q.grade).normalized;
                    float back=Vector3.Dot(dir,Vector3.Reflect(ray.normalized,n));
                    points.WriteLine(FormattableString.Invariant($"{name},{run:F2},{x:F2},{screen.x:F1},{Screen.height-screen.y:F1},{back:F4}"));
                }
            }
        }
        // This diagnostic runs the normal replay camera. The two optional
        // ablations remove only the solar specular or the road's reflected
        // image at the same time, viewpoint, exposure and jitter sequence.
        IEnumerator FujiRoadChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            var end=new WaitForEndOfFrame();
            var film=rig.film;
            float adaptation=film.adaptation;
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"fuji.csv"));
            using var points=new StreamWriter(Path.Combine(inspectionOutput,"patches.csv"));
            log.WriteLine("file,mode,sky,period,view,time,hour,station,alignment,elevation,sunR,sunG,sunB,skyG,water,flood,night,filmEV");
            points.WriteLine("name,distance,lateral,x,y,cosine");
            void Capture(string label,string mode,Viewpoint view){
                var w=rig.climate;
                var energy=Shader.GetGlobalVector("_SunEnergy");
                var fill=Shader.GetGlobalVector("_SkyEnergy");
                float axis=Vector3.Dot(rig.camera.transform.forward,(Vector3)Shader.GetGlobalVector("_SunDir"));
                string file=label+"-"+mode;
                EdgeShot(file);
                log.WriteLine(FormattableString.Invariant($"{file},{mode},{race.sky},{race.period},{view},{w.clock:F4},{w.localHour:F4},{frame[0].station:F2},{axis:F5},{w.altitude:F3},{energy.x:F5},{energy.y:F5},{energy.z:F5},{fill.y:F5},{w.water:F4},{w.flood:F4},{w.night:F5},{film.exposure:F4}"));
                if(mode=="Full")RoadPoints(points,label);
            }
            ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
            try{
                foreach(var period in new[]{DayPart.Dusk,DayPart.Dawn,DayPart.Morning,DayPart.Noon,DayPart.Night,DayPart.Cycle})
                foreach(bool wet in new[]{false,true}){
                    if(suite=="fujidusk"&&period!=DayPart.Dusk)continue;
                    bool cycle=period==DayPart.Cycle;
                    var sky=wet?Sky.Rain:Weather.Canonical(Sky.Day,period);
                    pilot.plan=new WeekendPlan{laps=cycle?12:2,course=3,mode=Discipline.Sprint,level=3,
                        grid=8,sky=sky,period=period};
                    string prefix="FJ-"+period+(wet?"-Wet":"-Dry");
                    inspectionDt=.55f;pilot.view=0;
                    StartWeekend(true);yield return WaitPage(Page.Run,1800);
                    if(page!=Page.Run)yield break;
                    hud=false;
                    while(!started)yield return null;
                    if(cycle){
                        int n=0;
                        foreach(int mark in new[]{5,22,39,55,113,198,297,336,364,389,412,468,560,671,715}){
                            bool cockpit=(n++&1)!=0;pilot.view=cockpit?3:0;
                            while(race.time<mark-.0043f&&page==Page.Run){
                                inspectionDt=Mathf.Min(2.7f,mark-race.time);
                                yield return null;
                            }
                            if(page!=Page.Run)break;
                            inspectionDt=1f/60;
                            yield return WaitFrames(7);yield return end;
                            Capture(prefix+"-"+mark,"Full",cockpit?Viewpoint.Cockpit:Viewpoint.Chase);
                        }
                        Verify(n==15&&race.time>714&&page==Page.Run,prefix+" whole solar arc");
                        Change(Page.Pause);yield return ReturnToClub();
                        continue;
                    }
                    inspectionDt=1.4f;
                    while(race.time<211&&Machine.s<race.road.length-148&&page==Page.Run)yield return null;
                    Verify(page==Page.Run&&Machine.s>race.road.length-281,prefix+" survey lap");
                    Change(Page.Pause);StartReplay();hidden=true;play=false;rate=1;
                    inspectionDt=1f/60;subject=0;captureVideo=true;
                    Vector3 light=Shader.GetGlobalVector("_SunDir");
                    float peak=-2,at=0;
                    for(float t=tape.Start+7;t<tape.End-3;t+=.25f){
                        var m=tape.At(t,0);
                        float a=Vector3.Dot(light,m.pose.Forward);
                        if(a>peak){peak=a;at=t;}
                    }
                    foreach(var (place,view) in new[]{
                        (302,Viewpoint.Trackside),(472,Viewpoint.Cockpit),(1540,Viewpoint.Chase),
                        (3501,Viewpoint.Chase),(4190,Viewpoint.Cockpit),(0,Viewpoint.Chase),(0,Viewpoint.Bumper),
                        (1540,Viewpoint.Trackside),(4218,Viewpoint.Trackside)}){
                        if(period!=DayPart.Dusk&&view==Viewpoint.Trackside&&place!=302)continue;
                        string label=prefix+"-"+(place==0?"Axial":place.ToString())+"-"+view;
                        float t=place==0?at:OnTape(place);
                        bool paired=place==0||period==DayPart.Dusk;
                        int passes=paired?(period==DayPart.Dusk?5:wet?4:3):1;
                        for(int k=0;k<passes;k++){
                            Vector4 quiet=k==2?new Vector4(1,0,0,0):k==3?new Vector4(0,1,0,0):Vector4.zero;
                            if(k==4)quiet.z=1;
                            Shader.SetGlobalVector("_PavementStudy",quiet);
                            film.fixedMeter=true;
                            film.adaptation=k==0?adaptation:0;
                            SetAngle(view);Scrub(t);
                            yield return WaitFrames(8);yield return end;
                            Capture(label,k==0?"Full":k==1?"Locked":k==2?"NoSun":k==3?"NoMirror":"NoBeam",view);
                        }
                        Shader.SetGlobalVector("_PavementStudy",Vector4.zero);
                        film.adaptation=adaptation;film.fixedMeter=false;
                    }
                    log.Flush();points.Flush();
                    captureVideo=false;Back();yield return ReturnToClub();
                }
            }finally{
                Shader.SetGlobalVector("_PavementStudy",Vector4.zero);
                film.fixedMeter=false;film.adaptation=adaptation;captureVideo=false;
            }
        }
    }
}
