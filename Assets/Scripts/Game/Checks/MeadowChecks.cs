using System;
using System.IO;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Production chase camera and final display transfer. Store rays so a change in
        // the proportions of road, trees and sky cannot pass for a change in the grass.
        IEnumerator MeadowChecks(){
            if(!Pilot.Trial)yield break;
            FramePacer.Set(-1);
            pilot.quality=3;rig.SetQuality(3);
            pilot.guide=pilot.brakeArea=pilot.mirror=pilot.speedBlur=false;
            pilot.art=0;pilot.exposure=100;pilot.view=0;ChangeCar(5);
            var cam=rig.camera;
            Vector3 Ray(float x,float y){
                Vector3 r=cam.ViewportPointToRay(new Vector3(x,y,0)).direction;
                return r/Vector3.Dot(cam.transform.forward,r);
            }
            string Vec(Vector3 v)=>FormattableString.Invariant($"{v.x:R},{v.y:R},{v.z:R}");
            using var poses=new StreamWriter(Path.Combine(inspectionOutput,"meadow.csv")){AutoFlush=true};
            poses.WriteLine("label,station,eyeX,eyeY,eyeZ,rayX,rayY,rayZ,dxX,dxY,dxZ,dyX,dyY,dyZ");
            var seen=new System.Collections.Generic.HashSet<string>();
            foreach(var shot in new[]{
                ("TC",127,820,1595),("LS",300,1102,2385),("SZ",367,973,4870),("FJ",656,1904,3501),
                ("BH",182,832,2150),("MN",402,1744,3475),("SP",414,1684,4733),("RB",359,1293,3651),
                ("IM",421,832,2608),("YM",521,927,2120),("TK",132,2985,5796),("PI",413,1251,3021),
                ("DY",404,1252,2951),("NN",145,4621,12461),("NG",387,1888,4211),("NE",389,13868,20534),
                ("NN",3196,7791,14347),("FJ",656,3501,3810),("RB",359,1293,3651),("LS",300,1102,2385)
            }){
                string code=shot.Item1;
                int index=Array.IndexOf(Tracks.Code,code);
                if(index<0)throw new Exception("Unknown course "+code);
                bool wet=!seen.Add(code);
                pilot.plan=new WeekendPlan{mode=Discipline.Free,course=index,period=DayPart.Noon,sky=wet?Sky.Rain:Sky.Day};
                inspectionDt=1/60f;
                StartWeekend();yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                yield return WaitFrames(17);
                holdGuidePose=true;hud=false;
                var v=Machine;var e=Player;var road=race.road;
                e.started=true;e.BeginLap();e.lapStart=0;race.ticks=240*17;
                foreach(int s in new[]{shot.Item2,shot.Item3,shot.Item4}){
                    for(int j=0;j<11;j++){
                        race.ticks+=36;race.time=race.ticks*SMath.Step;e.clock=race.time;
                        v.Reset(s,road.At(s).line,35);v.Wetness(race.sky,race.time);
                    }
                    last[0]=now[0]=frame[0]=new Motion(e);
                    director.ResetHead();director.Cut();
                    string name=code+"-"+(wet?"wet":"dry")+"-"+s;
                    yield return Expose(name,22);
                    Vector3 top=Ray(0,1);
                    poses.WriteLine(FormattableString.Invariant($"{name},{frame[0].station:F3},{Vec(cam.transform.position)},{Vec(top)},{Vec(Ray(1,1)-top)},{Vec(Ray(0,0)-top)}"));
                }
                // City layouts put the greens behind continuous safety walls.
                // An elevated survey sees the gardens and the adjacent highway.
                if(code=="TK"||code=="YM"){
                    Vector3 eye=default,aim=default;
                    int mask=cam.cullingMask;
                    float lensAngle=cam.fieldOfView;
                    void Survey(Camera lens){
                        if(lens!=cam)return;
                        lens.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
                        lens.fieldOfView=54;lens.ResetProjectionMatrix();
                        lens.cullingMask=VFX.SceneryMask;
                    }
                    Camera.onPreCull+=Survey;
                    try{
                        foreach(int s in code=="TK"?new[]{4050,5728,6680}:new[]{1200,1727,2724}){
                            v.Reset(s,0,17);last[0]=now[0]=frame[0]=new Motion(e);
                            director.Cut();
                            var center=road.At(s).Point3(0);
                            Vector3 side=(road.At(s).Point3(1)-center).normalized;
                            eye=center+(code=="TK"?39:26)*Vector3.up+side*5;
                            aim=road.At(s+19).Point3(0)+side*(s==1727?-9:12);
                            string name=code+"-park-"+s;
                            yield return Expose(name,17);
                            Vector3 top=Ray(0,1);
                            poses.WriteLine(FormattableString.Invariant($"{name},{s},{Vec(cam.transform.position)},{Vec(top)},{Vec(Ray(1,1)-top)},{Vec(Ray(0,0)-top)}"));
                        }
                    }finally{
                        Camera.onPreCull-=Survey;
                        cam.cullingMask=mask;cam.fieldOfView=lensAngle;cam.ResetProjectionMatrix();
                    }
                }
                holdGuidePose=false;hud=true;
                Change(Page.Pause);yield return ReturnToClub();
            }
            Verify(seen.Count==Tracks.Code.Length,"all tracks photographed");
        }
    }
}
