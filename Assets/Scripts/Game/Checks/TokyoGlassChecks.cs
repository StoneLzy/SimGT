using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Match street, rail, garden, commercial and park views while
        // keeping the probe and sky rooted at the actual replay position.
        IEnumerator TokyoWardChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.speedBlur=false;pilot.mirror=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            int course=Array.IndexOf(Tracks.Code,"TK");
            var cam=rig.camera;
            Vector3 eye=default;
            Quaternion aim=Quaternion.identity;
            float fov=48;
            void Survey(Camera lens){
                if(cam!=lens)return;
                lens.transform.SetPositionAndRotation(eye,aim);
                lens.fieldOfView=fov;lens.ResetProjectionMatrix();
                lens.cullingMask=VFX.SceneryMask;
                effects.verge.Show(cam,3);
            }
            var views=new (int s,int yaw)[]{
                (367,0),(702,17),(1119,-28),(1490,0),(1784,33),
                (2344,0),(2728,18),(3105,0),(3446,-23),(3900,0),(4288,18),
                (4777,0),(5310,0),(5716,57),(6198,-14),(6549,0)};
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"sightlines.csv"));
            log.WriteLine("label,site,station,x,y,z,lens,yaw,tapeStation,exposure");
            int count=0;
            foreach(var period in new[]{DayPart.Noon,DayPart.Night}){
                ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
                pilot.plan=new WeekendPlan{laps=2,course=course,mode=Discipline.Sprint,level=3,
                    grid=4,sky=Sky.Day,period=period};
                inspectionDt=.46f;StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(page==Page.Run&&(!started||Player.car.s<6610&&race.time<295))yield return null;
                Verify(page==Page.Run&&Player.car.s>6550,"Tokyo panorama lap "+period);
                if(page!=Page.Run)yield break;
                Change(Page.Pause);StartReplay();hidden=true;play=false;rate=1;
                inspectionDt=1f/60;captureVideo=true;subject=0;SetAngle(Viewpoint.Chase);
                Camera.onPreCull+=Survey;
                try{
                    foreach(var view in views){
                        int s=view.s,yaw=view.yaw;
                        float t=OnTape(s),actual=tape.At(t,0).station;
                        Verify(Mathf.Abs(actual-s)<.65f,"Tokyo field "+period+" "+s);
                        Scrub(t);director.Cut();
                        float lateral=yaw==0?0:Mathf.Sign(yaw)*1.34f;
                        float level=yaw==0?1.62f:2.38f;
                        var road=race.road;
                        eye=road.At(s).Point3(lateral,level);
                        Vector3 forward=road.At(s+(yaw==0?18:7)).Point3(lateral,level)-eye;
                        aim=Quaternion.AngleAxis(yaw,Vector3.up)*Quaternion.LookRotation(forward)*
                            Quaternion.Euler(yaw==0?-3f:-6f,0,0);
                        fov=yaw==0?46:52;
                        string label=$"TK-{period}-{s:D4}";
                        yield return Expose(label,10);
                        log.WriteLine(FormattableString.Invariant($"{label},TK,{s},{eye.x:F3},{eye.y:F3},{eye.z:F3},{fov:F1},{yaw},{actual:F3},{rig.film.exposure:F4}"));
                        count++;
                    }
                    log.Flush();
                }finally{Camera.onPreCull-=Survey;}
                captureVideo=false;Back();yield return ReturnToClub();
            }
            Verify(count==2*views.Length,"Tokyo matched frames "+count);
        }

        // Compare linear light buffers at the actual mirror, cube and wet
        // tarmac passes. A fixed replay tick keeps traffic and weather
        // identical across the disabled / enabled / disabled sequence.
        IEnumerator TokyoGlassChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.speedBlur=false;pilot.mirror=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            ChangeCar(0);pilot.garage[pilot.SlotIndex]=Setup.Factory(0);
            int course=Array.IndexOf(Tracks.Code,"TK");
            using var lines=new StreamWriter(Path.Combine(inspectionOutput,"glass.csv"));
            lines.WriteLine("period,station,buffer,samples,invalid,noise,changed,meanAbsLightDelta");
            foreach(var period in new[]{DayPart.Noon,DayPart.Night}){
                pilot.plan=new WeekendPlan{laps=2,course=course,mode=Discipline.Sprint,level=3,
                    grid=4,sky=Sky.Rain,period=period};
                inspectionDt=.3f;StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started||race.time<4)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;play=false;rate=1;
                inspectionDt=1f/60;captureVideo=true;subject=0;
                SetAngle(Viewpoint.Chase);Scrub(3.12f);
                yield return WaitFrames(5);
                var district=new List<Renderer>();
                foreach(var renderer in stage.root.GetComponentsInChildren<Renderer>()){
                    string name=renderer.gameObject.name;
                    if(renderer.enabled&&(name.Contains("Azabu")||name.Contains("Furukawa")||name.Contains("Akabanebashi")))
                        district.Add(renderer);
                }
                Verify(district.Count>8&&rig.roadFilm>.032f,"wet district "+district.Count+" film "+rig.roadFilm);
                var lens=rig.camera;
                var sums=new int[3];
                foreach(int s in new[]{5625,5716,5775}){
                    yield return new WaitForEndOfFrame();
                    var seg=race.road.At(s);
                    var anchor=seg.Point3();
                    var heading=race.road.At(s+1).Point3()-anchor;
                    var normal=Vector3.Cross(heading,seg.Point3(1)-anchor).normalized;
                    var rotation=Quaternion.LookRotation(heading,normal);
                    lens.transform.SetPositionAndRotation(anchor+normal*1.92f,
                        rotation*Quaternion.Euler(3,68,0));
                    lens.fieldOfView=50;lens.ResetProjectionMatrix();
                    rig.Behind(anchor+normal*1.22f,rotation*Quaternion.Euler(0,180,0));
                    var values=new float[3][][];
                    try{
                        for(int pass=0;pass<3;pass++){
                            foreach(var r in district)r.enabled=pass==1;
                            rig.Capture(anchor,normal,true);
                            values[pass]=new[]{
                                LightSample(Shader.GetGlobalTexture("_Environment") as RenderTexture,CubemapFace.NegativeX),
                                LightSample(rig.RearView,CubemapFace.Unknown),
                                LightSample(Shader.GetGlobalTexture("_FloorMirror") as RenderTexture,CubemapFace.Unknown)};
                        }
                    }finally{
                        rig.seeBehind=false;
                        foreach(var r in district)r.enabled=true;
                    }
                    for(int k=0;k<3;k++){
                        string name=k==0?"west":k==1?"rear":"road";
                        var a=values[0][k];var b=values[1][k];var c=values[2][k];
                        int bad=0,noise=0,delta=0;
                        double diff=0;
                        for(int i=0;i<a.Length;i++){
                            if(!float.IsFinite(a[i]+b[i]+c[i])){bad++;continue;}
                            float tol=.00005f+.015f*Mathf.Max(a[i],c[i]);
                            float jitter=Mathf.Abs(a[i]-c[i]);
                            if(jitter>tol)noise++;
                            float span=Mathf.Abs(a[i]-b[i]);diff+=span;
                            if(span>tol+2*jitter)delta++;
                        }
                        sums[k]+=delta;
                        lines.WriteLine(FormattableString.Invariant($"{period},{s},{name},{a.Length},{bad},{noise},{delta},{diff/a.Length:F6}"));
                        Verify(bad==0&&a.Length>256&&noise<a.Length*.01f,$"{period} {s} {name} {bad} invalid {noise} noise");
                    }
                }
                for(int i=0;i<3;i++)Verify(sums[i]>64,$"{period} reflection {i} new sites {sums[i]}");
                lines.Flush();captureVideo=false;Back();yield return ReturnToClub();
            }
        }
        static float[] LightSample(RenderTexture target,CubemapFace face){
            if(!target)return Array.Empty<float>();
            var old=RenderTexture.active;
            var read=new Texture2D(target.width,target.height,TextureFormat.RGBAFloat,false,true);
            try{
                if(face==CubemapFace.Unknown)RenderTexture.active=target;
                else UnityEngine.Graphics.SetRenderTarget(target,0,face);
                read.ReadPixels(new Rect(0,0,read.width,read.height),0,0,false);
                var rgb=read.GetRawTextureData<Color>();
                var result=new float[rgb.Length];
                for(int i=0;i<rgb.Length;i++){
                    Color c=rgb[i];result[i]=c.r*.2126f+c.g*.7152f+c.b*.0722f;
                }
                return result;
            }finally{
                RenderTexture.active=old;VFX.Drop(read);
            }
        }
    }
}
