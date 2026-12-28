using System;
using System.Collections;
using System.IO;
using UnityEngine;
namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Fixed poses at full showroom quality. Do not depend on menu
        // animation speed when comparing a re-imported car to its source.
        IEnumerator PanelStudy(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.exposure=100;pilot.speedBlur=false;pilot.art=0;
            detailFrom=Page.Dealer;Change(Page.Showcase);rotate=false;hidden=true;
            garageSlide=0;rig.film.fixedMeter=true;
            foreach(string name in new[]{"Supra","Altezza","AMGGT","Yaris","GRYaris","SLS","AMGGT16","GRSupra"}){
                int id=Array.FindIndex(Model.All,m=>m.file==name);
                ChangeCar(id);display.Fit(Setup.Factory(id));display.Pose(CarPose.Static(Current));
                foreach(var shot in new[]{"Nose","Tail","Side","Back","Window","Lamp","Apron","Door","Arch","Bay"}){
                    director.feature=Vector3.zero;
                    director.azimuth=shot switch{"Nose"=>36,"Tail"=>-146,"Side"=>89,"Back"=>180,"Lamp"=>32,"Apron"=>-22,_=>64};
                    director.elevation=shot=="Window"?11:shot=="Back"?3:shot=="Side"?1:6.2f;
                    director.radius=(shot=="Nose"||shot=="Tail"||shot=="Side"?1.48f:1.21f)*Current.length;
                    if(shot=="Window"){director.radius=3.5f;director.feature=new Vector3(.48f,.284f,.205f);}
                    if(shot=="Door"){director.radius=3.65f;director.azimuth=103;director.feature=new Vector3(Current.width*.429f,-.046f,-Current.BumperBias);}
                    if(shot=="Arch"){director.radius=2.85f;director.azimuth=108;director.feature=new Vector3(Current.width*.444f,-.246f,-Current.wheelbase*.5f-Current.BumperBias);}
                    if(shot=="Lamp"||shot=="Apron"){
                        float sign=shot=="Lamp"?1:-1;
                        director.feature=new Vector3(sign*Current.width*.265f,-.127f,Current.length*.431f);
                        director.radius=2.04f;
                    }
                    detailFrom=shot=="Bay"?Page.Garage:Page.Dealer;
                    director.Cut();director.Studio(display,0,0,false,true);
                    yield return Expose(name+"-"+shot,shot=="Bay"||shot=="Nose"?18:10);
                    Verify(stage.venue==(shot=="Bay"?-1:-2),"review environment "+name+" "+shot);
                }
            }
            director.feature=Vector3.zero;rig.film.fixedMeter=false;
        }
        IEnumerator RearFinChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.braking=false;pilot.art=0;pilot.speedBlur=false;
            pilot.mirror=false;pilot.view=0;pilot.exposure=100;
            foreach(string name in new[]{"M4GT3","AMGGT3","SupraGT300","AMGGT","Altezza","LC500"}){
                int id=Array.FindIndex(Model.All,m=>m.file==name);
                if(id<0)continue;
                pilot.plan=new WeekendPlan{laps=3,course=9,mode=Discipline.Sprint,level=3,sky=Sky.Day,period=DayPart.Morning};
                ChangeCar(id);pilot.garage[pilot.SlotIndex]=Setup.Factory(id);
                inspectionDt=.1875f;StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started||race.time<14f)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;play=false;captureVideo=true;rate=1;
                inspectionDt=1f/60;subject=0;rig.film.fixedMeter=true;
                try{
                    foreach(int angle in new[]{179,166,198}){
                        director.PhotoDefault();director.azimuth=angle;director.elevation=1.7f;director.zoom=.87f;
                        SetAngle(Viewpoint.Free);Scrub(10.76f);
                        var cam=rig.camera;
                        Vector3 eye=default;
                        foreach(string mode in new[]{"Full","Original","Repeat"}){
                            Shader.SetGlobalVector("_AeroStudy",new Vector4(0,0,0,mode=="Original"?1:0));
                            director.Cut();yield return Expose(name+"-"+angle+"-"+mode,8);
                            if(mode=="Full")eye=cam.transform.position;
                            Verify((eye-cam.transform.position).sqrMagnitude<.00001f,"same rear viewpoint "+name+" "+mode);
                        }
                    }
                }finally{Shader.SetGlobalVector("_AeroStudy",Vector4.zero);rig.film.fixedMeter=false;}
                captureVideo=false;Back();yield return ReturnToClub();
            }
        }
        // Freeze the exact fleet and exposure. Disabling the *projection*
        // leaves the visible glass lit, isolating its effect on the scene.
        IEnumerator NightBeamDrive(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.braking=false;pilot.art=0;
            pilot.mirror=false;pilot.view=0;pilot.exposure=100;
            for(int pass=0;pass<Tracks.Code.Length;pass++){
                int course=(pass+10)%Tracks.Code.Length;
                if(pass==1)course=3;else if(course==3)course=11;
                int id=course==10?Array.FindIndex(Model.All,m=>m.file=="Trueno"):2;
                string track=Tracks.Code[course];
                bool dusk=suite=="duskdrive";
                pilot.plan=new WeekendPlan{laps=3,course=course,mode=Discipline.Sprint,level=3,sky=dusk?Sky.Sunset:Sky.Day,period=dusk?DayPart.Dusk:DayPart.Night};
                ChangeCar(id);pilot.garage[pilot.SlotIndex]=Setup.Factory(id);
                inspectionDt=.1875f;
                StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started)yield return null;
                while(race.time<16f&&page==Page.Run)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;captureVideo=true;rate=1;
                inspectionDt=1f/60;subject=0;
                rig.film.fixedMeter=true;
                try{
                    foreach(var view in new[]{Viewpoint.Free,Viewpoint.Chase,Viewpoint.Cockpit}){
                        if(pass>2&&view!=Viewpoint.Chase)continue;
                        director.PhotoDefault();director.azimuth=-33;director.elevation=5.4f;director.zoom=1.42f;
                        SetAngle(view);Scrub(11.68f);
                        string prefix=track+"-"+view;
                        Vector3 eye=default;
                        foreach(var mode in new[]{"On","Off","Again"}){
                            if(pass>2&&mode=="Again")continue;
                            rig.lightTest=mode=="Off";
                            director.Cut();yield return Expose(prefix+"-"+mode,8);
                            var pos=rig.camera.transform.position;
                            if(mode=="On")eye=pos;
                            Verify((pos-eye).sqrMagnitude<.00001f,"same viewpoint "+prefix+" "+mode);
                            Verify((Shader.GetGlobalInt("_LightCount")>0)==!rig.lightTest,"live beams "+prefix+" "+mode);
                            if(mode=="On")Verify(rig.film.rainAir.Active,"aperture scattering "+prefix);
                        }
                    }
                }finally{rig.lightTest=false;rig.film.fixedMeter=false;}
                captureVideo=false;Back();yield return ReturnToClub();
            }
        }
        // Alternate ABBA and BAAB. Drop the complete draw from the recorded
        // command buffer, never the weather, source grid or road reflection.
        IEnumerator LampCosts(RainVolume volume){
            const int frames=96;
            foreach(var (name,angle,start,yaw,order) in new[]{
                ("Long",Viewpoint.Trackside,15.37f,0f,"ABBA"),
                ("Chase",Viewpoint.Chase,17.92f,0f,"BAAB"),
                ("Front",Viewpoint.Free,12.54f,-3f,"ABBA")}){
                director.PhotoDefault();director.azimuth=yaw;
                director.elevation=name=="Front"?.3f:4.1f;director.zoom=name=="Front"?.949f:.918f;
                SetAngle(angle);
                for(int i=0;i<order.Length;i++){
                    bool off=order[i]=='B';
                    volume.hidePorts=off;
                    Scrub(start);play=true;
                    string segment=$"{name}-{i}-{(off?"Off":"On")}";
                    yield return TestInterval(segment,frames);
                    play=false;
                    Verify(Mathf.Abs((reelTime-start)*60-(42+frames))<1.2f&&volume.Active&&
                           FramePacer.Rate<0&&rig.quality==3&&cars.Length==8,"same drive "+segment);
                }
            }
        }

        // Pair the exact instant replay view with the same lights and coarse
        // rain field but no aperture integral. Keep exposure, wet road, spray,
        // focus, temporal sample pattern and camera cut history unchanged.
        IEnumerator BeamOriginChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.braking=false;pilot.speedBlur=true;pilot.art=0;
            pilot.mirror=false;pilot.view=0;pilot.exposure=100;
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"lamp-ports.csv"));
            using var extents=new StreamWriter(Path.Combine(inspectionOutput,"lamp-bounds.csv"));
            extents.WriteLine("shot,slot,side,corner,px,py,depth");
            log.WriteLine("shot,slot,file,side,power,px,py,pz,pixelsPerMetre,viewCos,rain,exposure,port,shelter,x25,y25,x100,y100,x250,y250,x500,y500,nearBlock");
            int id=Array.FindIndex(Model.All,m=>m.file=="Trueno");
            var volume=rig.film.rainAir;
            foreach(var weather in new[]{Sky.Storm,Sky.Rain,Sky.Day,Sky.Sunset}){
                if(suite=="beamload"&&weather!=Sky.Storm)break;
                pilot.plan=new WeekendPlan{laps=3,course=10,mode=Discipline.Sprint,level=3,sky=weather,
                    period=weather==Sky.Sunset?DayPart.Dusk:DayPart.Night};
                ChangeCar(id);pilot.garage[pilot.SlotIndex]=Setup.Factory(id);
                inspectionDt=.1875f;
                StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started)yield return null;
                while(race.time<36f&&page==Page.Run)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;captureVideo=true;rate=1;
                inspectionDt=1f/60;subject=0;
                rig.film.fixedMeter=true;
                try{
                    if(suite=="beamload")yield return LampCosts(volume);
                    else foreach(var (name,angle,time,yaw,pitch,distance) in new[]{
                        ("Long",Viewpoint.Trackside,16.6f,0f,4.1f,.918f),
                        ("Quarter",Viewpoint.Free,24.33f,-30f,4.1f,.918f),
                        ("Glass",Viewpoint.Free,24.33f,32f,6f,.607f),
                        ("Cross",Viewpoint.Free,24.33f,65f,2.1f,1.1f),
                        ("Near",Viewpoint.Free,28.39f,156f,4.1f,.766f),
                        ("Axle",Viewpoint.Free,11.39f,166f,4.1f,.918f),
                        ("Chase",Viewpoint.Chase,19.05f,0f,4.1f,.918f),
                        ("Pack",Viewpoint.Trackside,5.95f,0f,4.1f,.918f),
                        ("Forward",Viewpoint.Free,13.7f,-3f,.3f,.949f)}){
                        if(weather!=Sky.Storm&&name!="Long"&&name!="Quarter"&&name!="Glass"&&name!="Forward"&&
                            !(weather!=Sky.Rain&&name is "Cross" or "Chase"))continue;
                        director.PhotoDefault();director.azimuth=yaw;director.elevation=pitch;director.zoom=distance;
                        SetAngle(angle);Scrub(time);
                        string shot=weather+"-"+name;
                        Vector3 eye=default;
                        foreach(var mode in new[]{"On","Off","Again"}){
                            if(mode=="Again"&&!(weather!=Sky.Rain&&name is "Long" or "Quarter" or "Chase"))continue;
                            volume.hidePorts=mode=="Off";
                            director.Cut();yield return Expose(shot+"-"+mode,9);
                            if(mode=="On")eye=rig.camera.transform.position;
                            else Verify((eye-rig.camera.transform.position).sqrMagnitude<.00001f,"fixed lens "+shot+" "+mode);
                        }
                        var cam=rig.camera;
                        var n=Shader.GetGlobalInt("_LightCount");
                        var lights=Shader.GetGlobalVectorArray("_RoadLights");
                        var axes=Shader.GetGlobalVectorArray("_LightAxis");
                        var sides=Shader.GetGlobalVectorArray("_LightAcross");
                        var ports=Shader.GetGlobalVectorArray("_BeamPort");
                        int paired=0;
                        for(int i=0;i<n;i++){
                            Vector3 axis=axes[i],side=sides[i],centre=lights[i];
                            Vector3 up=Vector3.Cross(axis,side);
                            foreach(var c in cars){
                                Vector3 local=c.HeadlampCenter(VehicleLights.Projector(c.setup.car));
                                if((centre-c.hull.TransformPoint(0,local.y,local.z)).sqrMagnitude>1e-5f)continue;
                                paired++;
                                foreach(int sign in new[]{-1,1}){
                                    float exit=ports[8+(i>>2)][i&3];
                                    Vector3 source=centre+side*(axes[i].w*sign)+axis*(sign*exit);
                                    var face=VehicleLights.LitWindow(c.setup.car);
                                    float halfX=Mathf.Max(.339f*ports[i].x,1.17f*Mathf.Abs(face.x)+Mathf.Abs(face.z));
                                    float halfY=Mathf.Max(.195f*ports[i].x,1.17f*face.y+Mathf.Abs(face.w));
                                    // Project the physical bounds independently of the shader.
                                    // Use the same near clipping plane as the ray integral.
                                    for(int corner=0;corner<8;corner++){
                                        float z=corner<4?0:9.25f;
                                        float x=((corner&1)==0?-1:1)*(halfX+.339f*z);
                                        float y=((corner&2)==0?-1:1)*(halfY+.267f*z)-z*(.091f+ports[i].y);
                                        var edge=cam.WorldToScreenPoint(source+z*axis+x*side+y*up);
                                        extents.WriteLine(FormattableString.Invariant($"{shot},{i},{sign},{corner},{edge.x:F4},{Screen.height-edge.y:F4},{edge.z:F5}"));
                                    }
                                    Vector3 p=cam.WorldToScreenPoint(source);
                                    float ppm=cam.pixelHeight*.5f/Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f)/Mathf.Max(.01f,p.z);
                                    float mu=Vector3.Dot((eye-source).normalized,axis);
                                    Vector3 At(float f)=>cam.WorldToScreenPoint(source+f*(axis-up*(.051f+ports[i].y)));
                                    Vector3 a=At(.25f),b=At(1),d=At(2.5f),e=At(5);
                                    log.WriteLine(FormattableString.Invariant($"{shot},{i},{c.model.file},{sign},{lights[i].w:F5},{p.x:F4},{Screen.height-p.y:F4},{p.z:F5},{ppm:F3},{mu:F5},{rig.climate.rainfall:F4},{rig.film.exposure:F5},{ports[i].x:F4},{rig.shelter:F4},{a.x:F4},{Screen.height-a.y:F4},{b.x:F4},{Screen.height-b.y:F4},{d.x:F4},{Screen.height-d.y:F4},{e.x:F4},{Screen.height-e.y:F4},{ports[i].z:F5}"));
                                }
                                break;
                            }
                        }
                        log.Flush();extents.Flush();
                        Verify(n>0&&n==paired&&volume.Active,$"paired light ports {shot} {paired}/{n}");
                    }
                }finally{volume.hidePorts=false;rig.film.fixedMeter=false;}
                captureVideo=false;Back();yield return ReturnToClub();
            }
        }
    }
}
