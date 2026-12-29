using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Geometry for a row of whole trees, with the actual venue's
        // vertex colours, UVs and two or three intersecting planes. A
        // colour target with a black background integrates radiant energy
        // over all MSAA samples, including partly covered pixels.
        static Mesh SampleOrchard(Mesh source,int planes,float degrees,int count=32){
            var v=new Vector3[count*4*planes];var normals=new Vector3[v.Length];
            var colours=new Color32[v.Length];var uv=new Vector2[v.Length];
            var faces=new int[count*6*planes];
            var palette=source.colors32;var coord=source.uv;
            for(int j=0;j<count;j++){
                var origin=new Vector3(j%8-3.5f,j/8-1.5f,.037f+j*.0049f);
                int pick=4*((13*j)%(palette.Length/4));
                float u=Mathf.Floor(coord[pick].x*4)*.25f;
                for(int k=0;k<planes;k++){
                    float t=degrees*Mathf.Deg2Rad+Mathf.PI*k/planes;
                    var right=new Vector3(Mathf.Cos(t),0,-Mathf.Sin(t));
                    int i=(j*planes+k)*4;
                    for(int a=0;a<4;a++){
                        bool end=a==1||a==2;
                        v[i+a]=origin+right*(end?.5f:-.5f)+Vector3.up*(a>1?.5f:-.5f);
                        normals[i+a]=Vector3.Cross(Vector3.up,right);colours[i+a]=palette[pick];
                        uv[i+a]=new Vector2(u+(end?.2496f:.0004f),a>1?.999f:.502f);
                    }
                    int n=(j*planes+k)*6;
                    faces[n]=i;faces[n+1]=i+2;faces[n+2]=i+1;
                    faces[n+3]=i;faces[n+4]=i+3;faces[n+5]=i+2;
                }
            }
            var m=new Mesh{name="Canopy meter",vertices=v,normals=normals,uv=uv,colors32=colours,triangles=faces};
            return m;
        }
        // Keep source colours and the 3x3 layout of a spray while
        // projecting it onto a unit square. Eight examples per variant.
        static Mesh SampleSprays(Mesh source){
            var v=new Vector3[32*9];var normals=new Vector3[v.Length];
            var colours=new Color32[v.Length];var uv=new Vector2[v.Length];
            var faces=new int[32*24];
            var palette=source.colors32;
            for(int j=0;j<32;j++){
                int pick=9*(j*17%(palette.Length/9));
                var origin=new Vector3(j%8-4,j/8-2,.037f+j*.0049f);
                for(int a=0;a<9;a++){
                    int i=j*9+a,x=a%3,y=a/3;
                    v[i]=origin+new Vector3(x*.5f,y*.5f,0);
                    normals[i]=Vector3.back;colours[i]=palette[pick+a];
                    uv[i]=new Vector2(j%4*.25f+.002f+x*.123f,y*.25f);
                    if(x==2||y==2)continue;
                    int n=(j*4+y*2+x)*6;
                    faces[n]=i;faces[n+1]=i+4;faces[n+2]=i+1;
                    faces[n+3]=i;faces[n+4]=i+3;faces[n+5]=i+4;
                }
            }
            return new Mesh{name="Spray meter",vertices=v,normals=normals,uv=uv,colors32=colours,triangles=faces};
        }

        // Sweep one real specimen at 24 metres. At crown height a horizontal
        // mirror must reproduce the same coverage upside down. Use a single
        // sample for all three views here so a rough reflection's lack of
        // MSAA cannot be mistaken for a geometric discrepancy.
        void CrownOrbit(Camera eye,Mesh source,MeshRenderer target){
            using var report=new StreamWriter(Path.Combine(inspectionOutput,"treeorbit.csv"));
            report.WriteLine("angle,coverage,mask_difference,mirror_disagreement,probe_disagreement");
            var row=SampleOrchard(source,3,0,1);
            var v=row.vertices;var centre=.5f*(v[0]+v[2]);
            for(int i=0;i<v.Length;i++)v[i]=(v[i]-centre)*12;
            row.vertices=v;
            var tree=Canopy.Orient(row);
            var filter=target.GetComponent<MeshFilter>();
            filter.sharedMesh=tree;target.localBounds=tree.bounds;
            const int n=192;
            var rt=RenderTexture.GetTemporary(n,n,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
            var image=new Texture2D(n,n,TextureFormat.RGBAFloat,false,true);
            var grade=Shader.GetGlobalFloat("_LensGrade");
            var active=RenderTexture.active;
            var inv=GL.invertCulling;
            var normal=new bool[n*n];var previous=new bool[n*n];
            int pixels=0;
            int Capture(int pass){
                Shader.SetGlobalFloat("_ReflectPass",pass==1?1:0);
                Shader.SetGlobalFloat("_EnvPass",pass==2?1:0);
                GL.invertCulling=pass==1?!inv:inv;
                eye.ResetWorldToCameraMatrix();
                if(pass==1)eye.worldToCameraMatrix=eye.worldToCameraMatrix*Matrix4x4.Scale(new Vector3(1,-1,1));
                eye.Render();RenderTexture.active=rt;
                image.ReadPixels(new Rect(0,0,n,n),0,0,false);
                var data=image.GetRawTextureData<float>();
                int different=0;
                for(int j=0;j<n*n;j++){
                    int index=pass==1?n*(n-1-j/n)+j%n:j;
                    bool covered=data[4*index+3]>.1f;
                    if(covered!=(pass==0?previous[j]:normal[j]))different++;
                    if(pass==0){normal[j]=covered;if(covered)pixels++;}
                }
                return different;
            }
            try{
                Shader.SetGlobalFloat("_LensGrade",0);
                eye.orthographic=false;eye.nearClipPlane=1;eye.farClipPlane=48;
                eye.fieldOfView=31;eye.aspect=1;eye.targetTexture=rt;
                int smallest=n*n,maxStep=0,mirror=0,probe=0;
                for(int a=0;a<=360;a++){
                    var rot=Quaternion.Euler(0,a,0);
                    eye.transform.SetPositionAndRotation(rot*Vector3.back*24,rot);
                    pixels=0;
                    int change=Capture(0),m=-1,p=-1;
                    if(a%15==0){
                        m=Capture(1);p=Capture(2);
                        mirror=Math.Max(mirror,m);probe=Math.Max(probe,p);
                    }
                    if(a>0)maxStep=Math.Max(maxStep,change);
                    smallest=Math.Min(smallest,pixels);
                    report.WriteLine($"{a},{pixels},{change},{m},{p}");
                    (normal,previous)=(previous,normal);
                }
                Verify(smallest>660&&maxStep<.085f*smallest&&mirror<.04f*smallest&&probe<.04f*smallest,
                    $"tree orbit min {smallest} step {maxStep} mirror {mirror} probe {probe}");

                // Project a curved near tree from road level up to a
                // nearly vertical sightline. A flat upright billboard
                // collapses into a line and disappears in this sweep.
                var crown=Canopy.Orient(row,true);
                try{
                    Verify(crown&&crown.vertexCount==6&&crown.GetIndexCount(0)==18,"six-face crown");
                    filter.sharedMesh=crown;target.localBounds=crown.bounds;
                    using var elevations=new StreamWriter(Path.Combine(inspectionOutput,"treeroof.csv"));
                    elevations.WriteLine("elevation,coverage");
                    int horizontal=0,minimum=n*n;
                    for(int a=0;a<=89;a++){
                        var rot=Quaternion.Euler(a,0,0);
                        eye.transform.SetPositionAndRotation(rot*Vector3.back*24,rot);
                        pixels=0;Capture(0);
                        if(a==0)horizontal=pixels;
                        minimum=Math.Min(minimum,pixels);
                        elevations.WriteLine($"{a},{pixels}");
                    }
                    Verify(horizontal>660&&minimum>horizontal*.40f,
                        $"crown overhead min {minimum} at horizontal coverage {horizontal}");
                }finally{filter.sharedMesh=null;VFX.Drop(crown);}
            }finally{
                Shader.SetGlobalFloat("_ReflectPass",0);Shader.SetGlobalFloat("_EnvPass",0);
                Shader.SetGlobalFloat("_LensGrade",grade);GL.invertCulling=inv;
                eye.targetTexture=null;RenderTexture.active=active;filter.sharedMesh=null;
                RenderTexture.ReleaseTemporary(rt);VFX.Drop(image);VFX.Drop(tree);VFX.Drop(row);
            }
        }

        IEnumerator CanopyMeter(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"canopy.csv"));
            log.WriteLine("track,test,planes,pixels,angle,light,coverage,green");
            const int layer=27;
            var holder=VFX.Group("Canopy tests",null,layer);
            var eye=holder.AddComponent<Camera>();
            eye.enabled=false;eye.orthographic=true;
            eye.cullingMask=1<<layer;eye.backgroundColor=Color.clear;
            eye.clearFlags=CameraClearFlags.SolidColor;eye.useOcclusionCulling=false;
            eye.allowHDR=true;eye.allowMSAA=true;eye.renderingPath=RenderingPath.Forward;
            eye.transform.position=new Vector3(0,0,-800);
            eye.nearClipPlane=720;eye.farClipPlane=880;
            eye.orthographicSize=24;eye.aspect=2;
            // Let Unity register the new off-screen camera before asking
            // it to render at an exact axis-aligned orientation.
            yield return null;
            var before=RenderTexture.active;
            var shadows=QualitySettings.shadows;
            QualitySettings.shadows=ShadowQuality.Disable;
            foreach(int venue in new[]{6,7,3,1,8,11}){
                using var stand=new Scenery(null,venue);
                stand.root.SetActive(false);
                var rain=venue==11;
                rig.Conditions(venue,rain?Sky.Storm:Sky.Day,venue==8?DayPart.Dusk:DayPart.Noon);
                // Isolate colour and coverage from haze and the ground below.
                Shader.SetGlobalFloat("_InStudio",1);
                Shader.SetGlobalFloat("_ReflectPass",0);
                Shader.SetGlobalFloat("_EnvPass",0);
                Shader.SetGlobalFloat("_RaceClock",0);
                Shader.SetGlobalFloat("_VenuePower",0);
                var group=Array.Find(VFX.Package(Tracks.Asset[venue]).parts,p=>p.surface=="Grove"&&p.mesh.vertexCount>180);
                var tips=Array.Find(VFX.Package(Tracks.Asset[venue]).parts,p=>p.surface=="Branch"&&p.mesh.vertexCount>90);
                var detail=stand.root.transform.Find(tips.name).GetComponent<MeshRenderer>().sharedMaterial;
                Verify(detail.mainTexture.name=="CanopyGroveTips"&&detail.mainTexture.width==4096,"branch atlas "+venue);
                var rec=stand.root.transform.Find(group.name);
                var mat=rec.GetComponent<MeshRenderer>().sharedMaterial;
                var visible=rec.GetComponent<MeshFilter>().sharedMesh;
                Verify(visible!=group.mesh&&visible.vertexCount*2<=group.mesh.vertexCount,"single crown "+venue);
                var target=VFX.Draw(null,"Canopy sample",group.mesh,mat,layer,false,false);
                var filter=target.GetComponent<MeshFilter>();
                void Measure(string label,int side,int planes,int angle){
                    bool spray=label=="spray";
                    var grove=spray?SampleSprays(tips.mesh):SampleOrchard(group.mesh,planes,angle);
                    // The authoring scale is metres. Use twelve-metre
                    // specimens so the authored wind amplitude is unchanged.
                    var vertices=grove.vertices;
                    for(int i=0;i<vertices.Length;i++)vertices[i]*=12;
                    grove.vertices=vertices;
                    // Enclose the wind-displaced vertices on every axis.
                    // A flat, exactly head-on card has zero depth otherwise.
                    grove.bounds=new Bounds(Vector3.zero,new Vector3(98,51,15));
                    var displayed=spray?grove:Canopy.Orient(grove);
                    if(!displayed||displayed.vertexCount!=(spray?288:128))
                        throw new InvalidOperationException("Unknown canopy test layout");
                    filter.sharedMesh=displayed;target.localBounds=displayed.bounds;
                    int width=8*side,height=4*side;
                    var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear,4);
                    // Make the multisample resolve and destination store
                    // explicit. Metal's first readback at each new size
                    // can otherwise see an uninitialised pooled target.
                    var flat=RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
                    if(!rt.IsCreated())rt.Create();
                    if(!flat.IsCreated())flat.Create();
                    eye.targetTexture=rt;
                    eye.Render();
                    UnityEngine.Graphics.Blit(rt,flat);
                    RenderTexture.active=flat;
                    var raw=new Texture2D(width,height,TextureFormat.RGBAFloat,false,true);
                    raw.ReadPixels(new Rect(0,0,width,height),0,0,false);
                    var q=raw.GetRawTextureData<float>();
                    double light=0,alpha=0,green=0;
                    for(int j=0;j<q.Length;j+=4){
                        light+=.2126*q[j]+.7152*q[j+1]+.0722*q[j+2];
                        alpha+=q[j+3];green+=q[j+1];
                    }
                    double area=width*height;
                    log.WriteLine(FormattableString.Invariant($"{Tracks.Code[venue]},{label},{planes},{side},{angle},{light/area:F8},{alpha/area:F8},{green/area:F8}"));
                    if(light<=0||alpha<=0||green<=0||!double.IsFinite(light))Verify(false,"tree probe "+venue+" "+label+" "+side+" "+angle);
                    eye.targetTexture=null;RenderTexture.active=before;filter.sharedMesh=null;
                    RenderTexture.ReleaseTemporary(flat);RenderTexture.ReleaseTemporary(rt);
                    VFX.Drop(raw);VFX.Drop(grove);if(!spray)VFX.Drop(displayed);
                }
                foreach(int cards in new[]{1,2,3}){
                    foreach(int n in new[]{128,112,96,80,64,56,48,40,36,32,28,24,20,16,14,12,10,8})
                        Measure("size",n,cards,cards==1?0:21);
                }
                if(venue==6||venue==1)foreach(int cards in new[]{2,3}){
                    for(int a=0;a<=90;a++)Measure("turn",52,cards,a);
                    Measure("repeat",52,cards,21);
                }
                target.sharedMaterial=detail;
                foreach(int n in new[]{128,112,96,80,64,56,48,40,36,32,28,24,20,16,14,12,10,8})
                    Measure("spray",n,1,0);
                target.sharedMaterial=mat;
                if(venue==11)CrownOrbit(eye,group.mesh,target);
                log.Flush();VFX.Drop(target.gameObject);
                Debug.Log("CANOPY "+Tracks.Code[venue]+" "+mat.mainTexture.name+" "+mat.mainTexture.width+" "+group.mesh.vertexCount);
                yield return null;
            }
            VFX.Drop(holder);QualitySettings.shadows=shadows;
            rig.Conditions(-1,Sky.Day);
        }

        IEnumerator TreeShade(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
            pilot.garage[pilot.SlotIndex].paint=7;
            pilot.plan=new WeekendPlan{laps=3,course=3,mode=Discipline.Sprint,level=3,sky=Sky.Day,period=DayPart.Morning};
            inspectionDt=.35f;StartWeekend(true);
            yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
            while(!started||race.time<41)yield return null;
            Change(Page.Pause);StartReplay();
            hidden=true;play=false;rate=1;inspectionDt=1f/60;subject=0;captureVideo=true;
            SetAngle(Viewpoint.Free);director.PhotoDefault();rig.film.fixedMeter=true;
            director.azimuth=-46;director.elevation=1;director.zoom=1.083f;
            director.offset=new Vector2(-.24f,.172f);
            var uv=Shader.GetGlobalVector("_VaultUV");
            foreach(float sec in new[]{33.52f,34.21f}){
                Scrub(sec);
                float contact=rig.film.contact;
                foreach(var test in new[]{"Trees","Solar","Vault","Open","Ambient","Repeat"}){
                    rig.film.contact=test=="Ambient"?0:contact;
                    var sample=uv;
                    if(test=="Vault"||test=="Open")sample.w=0;
                    Shader.SetGlobalVector("_VaultUV",sample);
                    rig.passTest=test=="Solar"||test=="Open"?"Shadow":null;
                    director.Cut();yield return Expose($"{test}-{(int)sec}",8);
                }
            }
            Shader.SetGlobalVector("_VaultUV",uv);rig.passTest=null;
            rig.film.fixedMeter=false;captureVideo=false;Back();yield return ReturnToClub();
        }

        // Follow fixed points inside real crowns as they approach the
        // camera. This measures resolved screen colour; weather, exposure,
        // intervening trees and partial occlusion are intentionally present.
        IEnumerator TreeSpeed(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=true;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"treepath.csv"));
            log.WriteLine("run,frame,id,kmh,distance,x,y,size,r,g,b");
            var end=new WaitForEndOfFrame();
            int w=Screen.width,h=Screen.height,y0=h/3;
            var image=new Texture2D(w,h-y0,TextureFormat.RGBA32,false);
            foreach(var (venue,station,time,sky) in new[]{
                (6,1370,DayPart.Noon,Sky.Day),(7,545,DayPart.Morning,Sky.Day),
                (3,147,DayPart.Noon,Sky.Day),(5,270,DayPart.Noon,Sky.Day),
                (1,2140,DayPart.Dusk,Sky.Day),(6,1370,DayPart.Night,Sky.Day),
                (3,217,DayPart.Morning,Sky.Storm)
            }){
                int car=Array.FindIndex(Model.All,m=>m.file=="LMP");
                ChangeCar(car);pilot.garage[pilot.SlotIndex]=Setup.Factory(car);
                pilot.plan=new WeekendPlan{laps=3,course=venue,mode=Discipline.Sprint,level=3,
                    grid=8,sky=sky,period=time};
                inspectionDt=.35f;StartWeekend(true);
                yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                while(!started)yield return null;
                while(page==Page.Run&&Player.car.s<station+549&&race.time<190)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;play=false;rate=1;
                inspectionDt=1/60f;subject=0;captureVideo=true;
                var start=OnTape(station);
                string title=Tracks.Code[venue]+sky+time;
                Verify(start+4.7f<tape.End,title+" replay");
                SetAngle(Viewpoint.Chase);Scrub(start-.25f);director.Cut();
                var crowns=new System.Collections.Generic.List<(Vector3 centre,float height)>();
                var field=tape.At(start,0).pose.center;
                foreach(var part in VFX.Package(Tracks.Asset[venue]).parts){
                    if(part.surface!="Grove")continue;
                    var points=part.mesh.vertices;
                    Vector3 last=Vector3.one*30000;
                    for(int j=0;j+3<points.Length;j+=4){
                        Vector3 at=.25f*(points[j]+points[j+1]+points[j+2]+points[j+3])+part.pivot;
                        if((at-last).sqrMagnitude<.05f)continue;
                        last=at;
                        if((field-at).sqrMagnitude>1030*1030)continue;
                        float span=Vector3.Distance(points[j],points[j+3]);
                        crowns.Add((at+Vector3.up*(span*.106f),span));
                    }
                }
                play=true;yield return WaitFrames(15);
                float top=0;int rows=0;
                int stride=Mathf.Max(1,crowns.Count/1330);
                for(int index=0;index<270;index++){
                    yield return end;
                    float speed=cars[0].pose.speed*3.6f;top=Mathf.Max(top,speed);
                    image.ReadPixels(new Rect(0,y0,w,h-y0),0,0,false);
                    var pixels=image.GetRawTextureData<Color32>();
                    var cam=rig.camera;
                    var view=cam.projectionMatrix*cam.worldToCameraMatrix;
                    float scale=.5f*h*cam.projectionMatrix.m11;
                    for(int id=0;id<crowns.Count;id+=stride){
                        var (pt,size)=crowns[id];
                        var q=view*new Vector4(pt.x,pt.y,pt.z,1);
                        if(q.w<37||q.w>502||Mathf.Abs(q.x)>.962f*q.w)continue;
                        float x=w*(q.x/q.w+1)*.5f;
                        float y=h*(q.y/q.w+1)*.5f;
                        float diameter=scale*size/q.w;
                        int r=Mathf.Clamp(Mathf.RoundToInt(diameter*.021f),1,7);
                        if(x<2*r||x+2*r>=w||y<y0+2*r||y+2*r>=h||diameter<11)continue;
                        int red=0,green=0,blue=0;
                        for(int yy=-2;yy<=2;yy++)for(int xx=-2;xx<=2;xx++){
                            var px=pixels[((int)y+yy*r-y0)*w+(int)x+xx*r];
                            red+=px.r;green+=px.g;blue+=px.b;
                        }
                        float distance=Vector3.Distance(cam.transform.position,pt);
                        log.WriteLine(FormattableString.Invariant($"{title},{index},{id},{speed:F1},{distance:F2},{x:F1},{y:F1},{diameter:F2},{red/25f:F2},{green/25f:F2},{blue/25f:F2}"));
                        rows++;
                    }
                    if(index==0||index==132||index==269){
                        var shot=ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(inspectionOutput,$"{title}-{index:000}.png"),shot.EncodeToPNG());
                        VFX.Drop(shot);
                    }
                }
                play=false;log.Flush();
                // A trackside sightline in every run passes a modelled
                // branch within 12–23 metres of the racing line. Retain
                // the normal replay lens, then inspect the foliage itself.
                int side=venue==1?-1:1;
                int close=venue switch{6=>1636,7=>700,3=>667,5=>552,_=>2169};
                SetAngle(Viewpoint.Free);director.PhotoDefault();
                director.azimuth=-67*side;director.elevation=1;
                director.zoom=.916f;director.offset=new Vector2(0,.98f);
                Scrub(OnTape(close));director.Cut();yield return Expose("Branch-"+title,7);
                rig.film.defocusTest=true;director.offset=new Vector2(0,1.84f);
                director.Cut();yield return Expose("Detail-"+title,7);
                rig.film.defocusTest=false;
                Verify(rows>270&&top>54,$"{title} {rows} crown probes at up to {top:F1} km/h");
                captureVideo=false;Back();yield return ReturnToClub();
            }
            VFX.Drop(image);
        }
    }
}
