using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Read the actual Unity screen-space shadow, the metric solar map
        // and their composition at the same visible receiver. Keep buildings
        // separate from stands and asphalt. Only requested in standalone QA.
        static int ReceiverGroup(MeshRenderer r){
            string kind=r.sharedMaterial.name;
            if(kind=="World 1"||kind=="World 5"||kind=="World 6")return 1;
            if(!kind.StartsWith("World ",StringComparison.Ordinal)||r.gameObject.layer==VFX.Floor)return 0;
            string label=r.name.ToLowerInvariant();
            if(label.Contains("seating")||label.Contains("grandstand")||label.Contains("roof steel")||
                label.Contains("spectator")||label.Contains("tribune")||label.Contains("mast-supported")||
                label.Contains("terrace")||label.Contains("tri-oval")||label.Contains("stadium"))return 2;
            return kind=="World 10"?4:3;
        }
        static void ReadReceivers(RenderTexture[] targets,Texture2D[] pixels){
            var before=RenderTexture.active;
            try{
                for(int i=0;i<targets.Length;i++){
                    RenderTexture.active=targets[i];
                    pixels[i].ReadPixels(new Rect(0,0,targets[i].width,targets[i].height),0,0,false);
                }
            }finally{RenderTexture.active=before;}
        }
        static int SaveReceivers(Texture2D[] pixels,BinaryWriter data){
            var p=pixels[0].GetRawTextureData<Color>();
            var n=pixels[1].GetRawTextureData<Color>();
            var e=pixels[2].GetRawTextureData<Color>();
            var b=pixels[3].GetRawTextureData<Color>();
            void Write(Color x){data.Write(x.r);data.Write(x.g);data.Write(x.b);data.Write(x.a);}
            int count=0;
            for(int i=0;i<p.Length;i++){
                var pos=p[i];float d=n[i].a;
                if(pos.a<.5f||d<28||d>505)continue;
                if(pos.a>1.5f&&(i*17209+3*(i/pixels[0].width))%9!=0)continue;
                if(pos.a<1.5f&&d<105&&i%5!=0)continue;
                Write(pos);Write(n[i]);Write(e[i]);Write(b[i]);count++;
            }
            return count;
        }
        IEnumerator GrandLightChecks(){
            FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            var cam=rig.camera;
            const int w=768,h=432;
            var targets=new RenderTexture[4];
            var ids=new RenderTargetIdentifier[4];
            var pixels=new Texture2D[4];
            var test=VFX.Paint("GrandLight");
            using var commands=new CommandBuffer{name="Measure grandstand shadows"};
            using var csv=new StreamWriter(Path.Combine(inspectionOutput,"receivers.csv"));
            csv.WriteLine("frame,venue,period,quality,station,range,x,y,z,strength,samples");
            int groupId=Shader.PropertyToID("_ReceiverGroup");
            int serial=0;
            var end=new WaitForEndOfFrame();
            for(int i=0;i<4;i++){
                targets[i]=RenderTexture.GetTemporary(w,h,i==0?24:0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
                ids[i]=new RenderTargetIdentifier(targets[i]);
                pixels[i]=new Texture2D(w,h,TextureFormat.RGBAFloat,false,true);
            }
            Vector3 eye=default;
            Quaternion facing=Quaternion.identity;
            void Survey(Camera current){
                if(current!=cam)return;
                cam.transform.SetPositionAndRotation(eye,facing);
                cam.fieldOfView=27.5f;cam.ResetProjectionMatrix();
                cam.cullingMask=VFX.SceneryMask;
            }
            try{
                foreach(var (course,sun,offset) in new[]{
                    (3,DayPart.Noon,0),(12,DayPart.Dusk,0),(5,DayPart.Morning,100),
                    (2,DayPart.Morning,0),(9,DayPart.Dusk,0)}){
                    pilot.quality=3;rig.SetQuality(3);
                    ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
                    pilot.plan=new WeekendPlan{laps=2,course=course,mode=Discipline.Sprint,level=3,
                        grid=4,sky=Sky.Day,period=sun};
                    inspectionDt=.32f;StartWeekend(true);
                    yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                    while(!started||race.time<7.1f)yield return null;
                    Change(Page.Pause);StartReplay();
                    hidden=true;play=false;rate=1;inspectionDt=1f/60;captureVideo=true;
                    SetAngle(Viewpoint.Chase);Scrub(3.47f);rig.film.fixedMeter=true;
                    var road=race.road;
                    var parts=stage.root.GetComponentsInChildren<MeshRenderer>();
                    Camera.onPreCull+=Survey;
                    foreach(int grade in (course==3||course==12?new[]{3,2,1,0}:new[]{3})){
                        pilot.quality=grade;rig.SetQuality(grade);
                        foreach(int at in (grade==3?new[]{-245,-175,-105,-35,35,105}:new[]{-175,-35})){
                            int station=at+offset;
                            eye=road.At(station).Point3(0,4.47f);
                            facing=Quaternion.LookRotation(road.At(station+136).Point3(0,1.6f)-eye);
                            director.Cut();yield return WaitFrames(3);
                            // The replay director restores its own camera in
                            // Update before this coroutine resumes. Cull from
                            // the same survey pose that will render below.
                            Survey(cam);
                            var planes=GeometryUtility.CalculateFrustumPlanes(cam);
                            commands.Clear();commands.SetRenderTarget(ids,ids[0]);
                            commands.ClearRenderTarget(true,true,Color.clear);
                            foreach(var r in parts){
                                if(!r||!r.enabled||!GeometryUtility.TestPlanesAABB(planes,r.bounds)||
                                   r.bounds.SqrDistance(eye)>510*510)continue;
                                int group=ReceiverGroup(r);
                                if(group==0)continue;
                                commands.SetGlobalFloat(groupId,group);
                                commands.DrawRenderer(r,test,0,0);
                            }
                            commands.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
                            cam.AddCommandBuffer(CameraEvent.AfterForwardOpaque,commands);
                            yield return null;yield return end;
                            cam.RemoveCommandBuffer(CameraEvent.AfterForwardOpaque,commands);
                            ReadReceivers(targets,pixels);
                            string tag=$"{serial++:000}-{Tracks.Code[course]}-{sun}-Q{grade}";
                            int count;
                            using(var file=new BinaryWriter(File.Create(Path.Combine(inspectionOutput,tag+".bin"))))
                                count=SaveReceivers(pixels,file);
                            var v=Shader.GetGlobalVector("_SunDir");
                            var mix=Shader.GetGlobalVector("_SunCoverage");
                            float range=Shader.GetGlobalFloat("_CascadeExtent");
                            Verify(count>75&&range>0,"receivers "+tag+" n="+count);
                            csv.WriteLine(FormattableString.Invariant($"{tag},{Tracks.Code[course]},{sun},{grade},{station},{range:F3},{v.x:F7},{v.y:F7},{v.z:F7},{mix.z:F7},{count}"));
                            csv.Flush();
                            if(at==-175||at==-35){
                                var image=ScreenCapture.CaptureScreenshotAsTexture();
                                File.WriteAllBytes(Path.Combine(inspectionOutput,tag+".png"),image.EncodeToPNG());
                                VFX.Drop(image);
                            }
                        }
                    }
                    Camera.onPreCull-=Survey;
                    rig.film.fixedMeter=false;captureVideo=false;
                    Back();yield return ReturnToClub();
                }
            }finally{
                Camera.onPreCull-=Survey;
                cam.RemoveCommandBuffer(CameraEvent.AfterForwardOpaque,commands);
                for(int i=0;i<4;i++){RenderTexture.ReleaseTemporary(targets[i]);VFX.Drop(pixels[i]);}
                VFX.Drop(test);
            }
        }
    }
}
