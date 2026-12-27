using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Retain the real film, motion history and game camera. Store rays
        // for a later trace against the actual track triangles. A fixed
        // distance to the car alone cannot identify a material transition.
        IEnumerator TurfSeamChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
            var end=new WaitForEndOfFrame();
            var film=rig.film;
            var cam=rig.camera;
            bool fixedMeter=film.fixedMeter;
            using var poses=new StreamWriter(Path.Combine(inspectionOutput,"verges.csv"));
            poses.WriteLine("label,station,time,exposure,water,eyeX,eyeY,eyeZ,rayX,rayY,rayZ,dxX,dxY,dxZ,dyX,dyY,dyZ,sunX,sunY,sunZ,sunG");
            Vector3 RayAt(float u,float v){
                Vector3 d=cam.ViewportPointToRay(new Vector3(u,v,0)).direction;
                return d/Vector3.Dot(cam.transform.forward,d);
            }
            string Row(Vector3 v)=>FormattableString.Invariant($"{v.x:R},{v.y:R},{v.z:R}");
            void Save(string label){
                var eye=cam.transform.position;
                var top=RayAt(0,1);
                var across=RayAt(1,1)-top;
                var down=RayAt(0,0)-top;
                Vector3 sun=Shader.GetGlobalVector("_SunDir");
                float green=Shader.GetGlobalVector("_SunEnergy").y;
                poses.WriteLine(FormattableString.Invariant($"{label},{frame[0].station:F3},{reelTime:F4},{film.exposure:F5},{rig.climate.water:F4},{Row(eye)},{Row(top)},{Row(across)},{Row(down)},{Row(sun)},{green:F6}"));
                EdgeShot(label);
            }
            try{
                for(int pass=0;pass<3;pass++){
                    var period=pass==1?DayPart.Noon:DayPart.Morning;
                    bool wet=pass==2;
                    string name=wet?"Wet":pass==0?"Morning":"Noon";
                    pilot.plan=new WeekendPlan{laps=2,course=3,mode=Discipline.Sprint,level=3,
                        grid=8,sky=wet?Sky.Rain:Weather.Canonical(Sky.Day,period),period=period};
                    inspectionDt=.55f;pilot.view=0;
                    StartWeekend(true);yield return WaitPage(Page.Run,1800);
                    if(page!=Page.Run)yield break;
                    hud=false;
                    while(!started)yield return null;
                    inspectionDt=1.4f;
                    while(race.time<211&&Machine.s<race.road.length-148&&page==Page.Run)yield return null;
                    Verify(page==Page.Run&&Machine.s>3910,name+" runoff lap");
                    if(page!=Page.Run)yield break;
                    Change(Page.Pause);StartReplay();hidden=true;play=false;rate=1;
                    inspectionDt=1f/60;subject=0;captureVideo=true;
                    film.fixedMeter=true;
                    foreach(int s in new[]{3501,3550,3590,3618,3665,3814,3850}){
                        SetAngle(Viewpoint.Chase);Scrub(OnTape(s));
                        yield return WaitFrames(8);yield return end;
                        Verify(Mathf.Abs(frame[0].station-s)<.14f,name+" marker "+s);
                        Save(name+"-"+s);
                    }
                    if(pass==0){
                        // Run through the board without cuts. A second side
                        // survey follows the same patch after it leaves the
                        // chase image and distinguishes a fixed seam from LOD.
                        SetAngle(Viewpoint.Chase);Scrub(OnTape(3470));play=true;
                        int[] markers={3486,3501,3520,3544,3565,3582,3597,3606,3615,3625,3642,3660};
                        int n=0;
                        for(int step=0;step<960&&n<markers.Length;step++){
                            yield return null;yield return end;
                            if(frame[0].station<markers[n])continue;
                            Save("Drive-"+markers[n++]);
                        }
                        play=false;
                        Verify(n==markers.Length,"continuous approach past 50 m board "+n);
                        Vector3 eye=default;Quaternion aim=Quaternion.identity;
                        void Survey(Camera lens){
                            if(lens!=cam)return;
                            lens.transform.SetPositionAndRotation(eye,aim);
                            lens.fieldOfView=52;lens.ResetProjectionMatrix();
                            lens.cullingMask=VFX.SceneryMask;
                            effects.verge.Show(cam,3);
                        }
                        int mask=cam.cullingMask;
                        float lensAngle=cam.fieldOfView;
                        Camera.onPreCull+=Survey;
                        try{
                            foreach(int s in new[]{3558,3594,3609,3618,3626,3646,3671,3827,3836,3845}){
                                int join=s<3750?3618:3836;
                                var edge=race.road.At(join);
                                eye=race.road.At(s).Point3(-2f)+Vector3.up*2.18f;
                                aim=Quaternion.LookRotation(edge.Point3(-edge.width-5.3f)-eye);
                                Scrub(OnTape(s));yield return WaitFrames(8);yield return end;
                                Save("Side-"+s);
                            }
                        }finally{
                            Camera.onPreCull-=Survey;
                            cam.cullingMask=mask;cam.fieldOfView=lensAngle;cam.ResetProjectionMatrix();
                        }
                    }
                    poses.Flush();film.fixedMeter=fixedMeter;captureVideo=false;
                    Back();yield return ReturnToClub();
                }
            }finally{film.fixedMeter=fixedMeter;captureVideo=false;}
        }
    }
}
