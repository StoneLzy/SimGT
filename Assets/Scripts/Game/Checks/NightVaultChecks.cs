using System;
using System.IO;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator VaultChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            using var writer=new StreamWriter(Path.Combine(inspectionOutput,"directions.csv"));
            writer.WriteLine("venue,weather,zone,longitude,latitude,time,ex,ey,ez,fx,fy,fz,gx,gy,gz,cloud,town");
            var cam=rig.camera;
            Vector3 eye=default;
            Quaternion aim=default;
            bool noStars=false;
            void Skyward(Camera current){
                if(current!=cam)return;
                current.transform.SetPositionAndRotation(eye,aim);
                current.fieldOfView=56;current.ResetProjectionMatrix();
                if(noStars)Shader.SetGlobalTexture("_StarCells",Texture2D.blackTexture);
            }
            foreach(var (venue,sky) in new[]{(6,Sky.Day),(6,Sky.Cloudy),(6,Sky.Storm),(10,Sky.Day),(11,Sky.Day),(12,Sky.Day)}){
                ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
                pilot.plan=new WeekendPlan{laps=2,course=venue,mode=Discipline.Sprint,level=3,
                    grid=4,sky=sky,period=DayPart.Night};
                inspectionDt=.25f;StartWeekend(true);
                yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                while(!started||race.time<16)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;captureVideo=true;play=false;rate=1;
                rig.film.fixedMeter=true;inspectionDt=1f/60;subject=0;
                SetAngle(Viewpoint.Free);Scrub(12);director.Cut();yield return WaitFrames(8);
                eye=frame[0].pose.center+Vector3.up*39;
                string tag=Tracks.Code[venue]+"-"+sky;
                float lens=cam.fieldOfView;
                var stars=Shader.GetGlobalTexture("_StarCells");
                Verify(stars&&stars.width==512,"stellar resource "+tag);
                Camera.onPreCull+=Skyward;
                try{
                    for(int j=0;j<3;j++){
                        aim=Quaternion.Euler(j==2?-62:-26,162*j,0);
                        noStars=false;Shader.SetGlobalTexture("_StarCells",stars);
                        director.Cut();yield return Expose(tag+"-"+j,7);
                        noStars=true;director.Cut();yield return Expose(tag+"-"+j+"-Base",7);
                    }
                }finally{
                    noStars=false;Shader.SetGlobalTexture("_StarCells",stars);
                    Camera.onPreCull-=Skyward;cam.fieldOfView=lens;cam.ResetProjectionMatrix();
                }
                Vector3 x=Shader.GetGlobalVector("_EquinoxX"),y=Shader.GetGlobalVector("_EquinoxY"),z=Shader.GetGlobalVector("_EquinoxZ");
                var site=SkySite(venue);
                float hour=Weather.LocalHour(DayPart.Night,Shader.GetGlobalFloat("_RaceClock"));
                float humid=Shader.GetGlobalVector("_SkyState").x,town=Shader.GetGlobalFloat("_SkyTown");
                Verify((Vector3.Cross(x,y)+z).magnitude<.0001f&&Mathf.Abs(x.magnitude-1)<.0001f,"star orientation "+tag);
                writer.WriteLine(FormattableString.Invariant($"{Tracks.Code[venue]},{sky},{venue},{site.x:F5},{site.y:F5},{hour:F6},{x.x:F7},{x.y:F7},{x.z:F7},{y.x:F7},{y.y:F7},{y.z:F7},{z.x:F7},{z.y:F7},{z.z:F7},{humid:F5},{town:F5}"));
                rig.film.fixedMeter=false;captureVideo=false;Back();yield return ReturnToClub();
            }
        }
    }
}
