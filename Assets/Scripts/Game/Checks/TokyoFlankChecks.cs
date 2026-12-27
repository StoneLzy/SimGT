using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Ordered by distance in the direction of travel. The leftmost
        // bend of the default map is not the westernmost world position.
        IEnumerator TokyoFlankChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            ChangeCar(0);pilot.garage[pilot.SlotIndex]=Setup.Factory(0);
            int course=System.Array.IndexOf(Tracks.Code,"TK");
            int left=0;
            var route=maps[course].p;
            for(int i=1;i<route.Length;i++)if(route[i].x<route[left].x)left=i;
            Verify(Mathf.Abs(left-5854)<5,"full map west bend "+left);
            var cam=rig.camera;
            Vector3 eye=default;
            Quaternion aim=Quaternion.identity;
            float fov=47;
            void Survey(Camera lens){
                if(cam!=lens)return;
                lens.transform.SetPositionAndRotation(eye,aim);
                lens.fieldOfView=fov;lens.ResetProjectionMatrix();
                lens.cullingMask=VFX.SceneryMask;
                effects.verge.Show(cam,3);
            }
            var eof=new WaitForEndOfFrame();
            using var frames=new StreamWriter(Path.Combine(inspectionOutput,"western.csv"));
            frames.WriteLine("label,s,x,z,height,unit_right_x,unit_right_z,map_x,map_y,yaw");
            int count=0;
            foreach(var period in new[]{DayPart.Noon,DayPart.Night}){
                pilot.plan=new WeekendPlan{laps=2,course=course,mode=Discipline.Sprint,level=3,
                    grid=4,sky=Sky.Day,period=period};
                inspectionDt=.3f;StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started||race.time<4)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;play=false;rate=1;
                inspectionDt=1f/60;captureVideo=true;subject=0;
                SetAngle(Viewpoint.Chase);Scrub(3.12f);
                Camera.onPreCull+=Survey;
                try{
                    foreach(int s in new[]{5200,5290,5358,5430,5490,5540,5580,5625,5660,5698,5716,5740,5775,5818,left,5905,5940,5990,6040,6120,6200,6310,6420,6500}){
                        var road=race.road;
                        var seg=road.At(s);
                        foreach(int yaw in new[]{0,57,94,180}){
                            if(yaw==180&&(s<5625||s>5940))continue;
                            if(period==DayPart.Night&&(yaw==94||s<5430||s>6310))continue;
                            float height=yaw==94?2.5f:yaw==0?2.12f:1.22f;
                            fov=yaw==94?45:yaw==0?43:52;
                            eye=seg.Point3(yaw==0?0:2.2f,height);
                            var tangent=road.At(s+(yaw==0?22:4)).Point3(yaw==0?0:2.2f,height)-eye;
                            aim=Quaternion.AngleAxis(yaw,Vector3.up)*Quaternion.LookRotation(tangent)*Quaternion.Euler(yaw>0?-3f:2,0,0);
                            if(yaw==180){
                                // Match Shift on a car stopped hard against the right barrier.
                                float off=seg.right-1.02f;
                                Quaternion mount=Quaternion.LookRotation(road.At(s+1).Point3(off)-seg.Point3(off));
                                eye=seg.Point3(off)+mount*new Vector3(0,1.045f,-1.43f);
                                aim=mount*Quaternion.LookRotation(new Vector3(0,-.041f,-1));
                                fov=68;
                            }
                            string label=$"{(period==DayPart.Noon?"Day":"Night")}-{s:D4}-{yaw:D2}";
                            if(yaw==180||s==5716){
                                var saved=new System.Collections.Generic.List<Renderer>();
                                foreach(var renderer in stage.root.GetComponentsInChildren<Renderer>()){
                                    var name=renderer.gameObject.name;
                                    if(!renderer.enabled||!(name.Contains("Azabu")||name.Contains("Furukawa")||name.Contains("Akabanebashi")))continue;
                                    saved.Add(renderer);renderer.enabled=false;
                                }
                                try{
                                    director.Cut();yield return WaitFrames(5);yield return eof;
                                    var baseline=ScreenCapture.CaptureScreenshotAsTexture();
                                    File.WriteAllBytes(Path.Combine(inspectionOutput,"Without-"+label+".jpg"),baseline.EncodeToJPG(95));
                                    VFX.Drop(baseline);
                                }finally{foreach(var renderer in saved)renderer.enabled=true;}
                                if(count<50&&s==5716)Debug.Log("District comparison masks "+saved.Count);
                            }
                            director.Cut();yield return WaitFrames(5);yield return eof;
                            var tex=ScreenCapture.CaptureScreenshotAsTexture();
                            File.WriteAllBytes(Path.Combine(inspectionOutput,label+".jpg"),tex.EncodeToJPG(95));
                            VFX.Drop(tex);
                            frames.WriteLine(FormattableString.Invariant($"{label},{s},{eye.x:F2},{eye.z:F2},{eye.y:F2},{seg.t.Right.x:F4},{seg.t.Right.z:F4},{route[s].x:F5},{route[s].y:F5},{yaw}"));
                            count++;
                        }
                    }
                }finally{Camera.onPreCull-=Survey;}
                frames.Flush();captureVideo=false;Back();yield return ReturnToClub();
            }
            Verify(count>96,"Tokyo right bank "+count);
        }
    }
}
