using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        void SunVolumeRead(SunColumns air,string label){
            var volume=air.Grid;
            if(!volume)return;
            var req=AsyncGPUReadback.Request(volume,0,TextureFormat.RFloat);
            req.WaitForCompletion();
            Verify(!req.hasError,"sun volume readback "+label);
            if(req.hasError)return;
            float max=0,near=0;
            int bad=0,down=0;
            float[] before=new float[volume.height*volume.width];
            double total=0;
            int layers=0;
            for(int k=0;k<req.layerCount;k++){
                var slice=req.GetData<float>(k);
                for(int i=0;i<slice.Length;i++){
                    int j=i%before.Length;
                    float v=slice[i];
                    if(!(v>=0&&v<1))bad++;
                    if(v<before[j])down++;
                    if(layers<2)near=Mathf.Max(near,v);
                    before[j]=v;
                    total+=v;max=Mathf.Max(max,v);
                    if(j==before.Length-1)layers++;
                }
            }
            Debug.Log($"SUNPATH {label} grid {volume.width}x{volume.height}x{layers} max {max:F8} near {near:F8} energy {total:F8} invalid {bad} drops {down}");
            Verify(layers==volume.volumeDepth&&bad==0&&down==0&&near==0,"finite monotone sun path "+label);
        }

        double ReadDome(string label){
            var field=rig.bounce.Field;
            var req=AsyncGPUReadback.Request(field,0,TextureFormat.RGBAFloat);
            req.WaitForCompletion();
            Verify(!req.hasError,"dome readback "+label);
            if(req.hasError)return 0;
            double total=0;
            int bad=0,active=0;
            for(int k=0;k<req.layerCount;k++){
                var row=req.GetData<Vector4>(k);
                for(int i=0;i<row.Length;i+=7){
                    var q=row[i];
                    if(!(q.w>=0&&q.w<=1&&q.x>=0&&q.y>=0&&q.z>=0&&q.x<32&&q.y<32&&q.z<32))bad++;
                    if(q.w>0)active++;
                    total+=q.x*.2126+q.y*.7152+q.z*.0722;
                }
            }
            Debug.Log($"CLOUDGI {label} sites {active} radiance {total:F7} invalid {bad}");
            Verify(bad==0&&active>0&&total>0,"finite dome transfer "+label);
            return total;
        }

        IEnumerator ColumnChecks(bool hours){
            FramePacer.Set(-1);
            pilot.quality=3;rig.SetQuality(3);pilot.mirror=false;pilot.braking=false;pilot.guide=false;
            pilot.speedBlur=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            var skyAir=rig.film.sunlight;
            var cam=rig.camera;
            Vector3 eye=Vector3.zero,target=Vector3.forward;
            bool registered=false;
            void Look(Camera c){
                if(c!=cam)return;
                c.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
                c.fieldOfView=52f;c.ResetProjectionMatrix();
                c.cullingMask=VFX.SceneryMask;
            }
            using var table=new StreamWriter(Path.Combine(inspectionOutput,"light.csv"));
            table.WriteLine("shot,sky,part,metres,azimuth,altitude,dome_r,dome_g,dome_b,key_r,key_g,key_b,mist,night,wet,active");
            var marker=new Texture3D(16,16,2,TextureFormat.RGBA32,false);
            var swatch=new Color32[512];
            for(int z=0;z<2;z++)for(int y=10;y<14;y++)for(int x=2;x<6;x++)swatch[z*256+y*16+x]=new Color32(255,0,0,0);
            marker.SetPixels32(swatch);marker.Apply();
            try{
                foreach(var (course,sky) in (hours?
                    new[]{(6,Sky.Rain),(10,Sky.Storm),(9,Sky.Rain)}:
                    new[]{(10,Sky.Day),(9,Sky.Day),(6,Sky.Day),(5,Sky.Cloudy),(2,Sky.Day),(7,Sky.Day)})){
                    foreach(var period in (hours?new[]{DayPart.Dawn,DayPart.Morning,DayPart.Noon,DayPart.Dusk,DayPart.Night}:
                        course==5?new[]{DayPart.Morning,DayPart.Noon}:new[]{DayPart.Dawn,DayPart.Dusk})){
                        ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
                        pilot.plan=new WeekendPlan{laps=2,course=course,mode=Discipline.Sprint,level=3,grid=4,sky=sky,period=period};
                        inspectionDt=.34f;StartWeekend(true);
                        yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                        while(!started||race.time<6f)yield return null;
                        Change(Page.Pause);StartReplay();hidden=true;play=false;rate=1;inspectionDt=1f/60;captureVideo=true;
                        SetAngle(Viewpoint.Chase);Scrub(4.2f);rig.film.fixedMeter=true;
                        yield return WaitFrames(3);
                        var road=race.road;Vector3 sun=Shader.GetGlobalVector("_SunDir");
                        float best=-2;int station=0;
                        for(int m=0;m<road.length;m+=9){
                            var heading=road.At(m+54).Point3(0,1.6f)-road.At(m).Point3(0,1.6f);
                            float dot=Vector3.Dot(heading.normalized,sun);
                            if(dot>best){best=dot;station=m;}
                        }
                        Camera.onPreCull+=Look;
                        foreach(int at in hours?new[]{course==6?193:course==10?686:66}:new[]{station,station-59,station+39}){
                            eye=road.At(at).Point3(0,1.53f);
                            target=road.At(at+54).Point3(0,1.47f);
                            var key=$"{Tracks.Code[course]}-{sky}-{period}-{at}";
                            skyAir.disabled=false;director.Cut();yield return Expose(key+"-Full",6);
                            Vector3 dome=Shader.GetGlobalVector("_SkyEnergy"),direct=Shader.GetGlobalVector("_SunEnergy");
                            float mist=Shader.GetGlobalVector("_Mist").w;
                            var w=rig.climate;
                            table.WriteLine(System.FormattableString.Invariant($"{key},{sky},{period},{at},{w.azimuth:F5},{w.altitude:F5},{dome.x:F7},{dome.y:F7},{dome.z:F7},{direct.x:F7},{direct.y:F7},{direct.z:F7},{mist:F7},{w.night:F3},{w.shower:F3},{(skyAir.Active?1:0)}"));
                            if(hours){
                                Verify(!skyAir.Active&&dome.y>0,"solid overcast "+key);
                                continue;
                            }
                            Verify(skyAir.Active,"sun path attached "+key);
                            SunVolumeRead(skyAir,key);
                            if(!registered&&skyAir.Active){
                                skyAir.registration=marker;director.Cut();yield return Expose(key+"-Marker",6);
                                skyAir.registration=null;registered=true;
                            }
                            skyAir.disabled=true;director.Cut();yield return Expose(key+"-Clear",6);
                            Verify(!skyAir.Active,"sun path off "+key);
                            skyAir.disabled=false;director.Cut();yield return Expose(key+"-Repeat",6);
                            if(at==station){
                                Verify(rig.bounce.Projected,"moving cloud shadows "+key);
                                double full=ReadDome(key+"-Full");
                                rig.bounce.uniformCloud=true;director.Cut();
                                yield return Expose(key+"-Average",6);
                                double flat=ReadDome(key+"-Average");
                                rig.bounce.uniformCloud=false;director.Cut();
                                yield return Expose(key+"-Restore",6);
                                double repeat=ReadDome(key+"-Restore");
                                Verify(System.Math.Abs(full-repeat)<.00001&&System.Math.Abs(full-flat)>.00001,"projected cloud repeat "+key);
                            }
                        }
                        Camera.onPreCull-=Look;
                        rig.film.fixedMeter=false;captureVideo=false;Back();yield return ReturnToClub();
                    }
                }
            }finally{
                Camera.onPreCull-=Look;rig.film.fixedMeter=false;rig.bounce.uniformCloud=false;
                skyAir.disabled=false;skyAir.registration=null;VFX.Drop(marker);
            }
        }
    }
}
