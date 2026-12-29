using UnityEngine;
using System.Collections;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator PassingLens(){
            SetAngle(Viewpoint.Free);
            director.PhotoDefault();
            director.elevation=1;director.azimuth=40;director.zoom=1.03f;
            Scrub(14.23f);
            yield return Expose("Inside",6);
            Debug.Log($"CLEARANCE fixed {director.LastClearance:F4}m");
            for(int lap=0;lap<2;lap++){
                int touches=0,moved=0;
                float prev=0,highest=0,step=0;
                for(int j=0;j<360;j++){
                    if(lap==0)director.azimuth=40+j;
                    else reelTime=11.23f+j/60f;
                    if(j==0){director.azimuth=40;director.Cut();}
                    yield return null;
                    Vector3 eye=rig.camera.transform.position;
                    for(int k=1;k<cars.Length;k++){
                        var pose=cars[k].pose;
                        var model=cars[k].model;
                        Vector3 p=Quaternion.Inverse(pose.Orientation)*(eye-pose.center);
                        if(Mathf.Abs(p.x)<model.width*.5f+.066f&&Mathf.Abs(p.z-model.BumperBias)<model.length*.5f+.066f&&
                           p.y>=0&&p.y<=model.height+.104f)touches++;
                    }
                    float lift=director.LastClearance;
                    if(lift>.01f)moved++;
                    highest=Mathf.Max(highest,lift);
                    if(j>0)step=Mathf.Max(step,Mathf.Abs(lift-prev));
                    prev=lift;
                }
                Debug.Log($"CLEARANCE pass {lap} raised {moved} peak {highest:F4} step {step:F4} contacts {touches}");
                Verify(touches==0&&moved>0&&step<.334f,"lens outside the pack "+lap);
            }
        }
        // Keep every source and the ground wet. Only the suspended droplets
        // are hidden in the clean plate. Do not move exposure between samples.
        IEnumerator WakePlates(string shot,bool wet){
            var body=cars[Watch].wheelhouse;
            var smoke=GameObject.Find("Tyre haze and verge dust")?.GetComponent<MeshRenderer>();
            Verify(body&&(wet||smoke),"found body liner and wake for "+shot);
            if(!body||!wet&&!smoke)yield break;
            var eye=rig.camera;
            var pos=Vector3.zero;
            bool enabled=body.enabled,spray=effects.spray.enabled,muted=smoke&&smoke.forceRenderingOff;
            var film=rig.film;
            var air=effects.spray;
            bool ambient=air.noLighting;
            int samples=air.integration;
            float gain=film.contact;
            bool compare=wet?shot is "Near" or "Axle" or "Chase" or "Long":shot=="Smoke206";
            var captures=wet&&shot=="Long"?
                new[]{"Full","LinerOff","Bare","AirOff","Late","Before","BeforeOff","NoGrip","NoGripOff","NoAO","Ambient","Dense","Repeat"}:
                compare?
                new[]{"Full","LinerOff","Bare","AirOff","Late","Before","BeforeOff","NoGrip","NoGripOff","NoAO","Repeat"}:
                new[]{"Full","LinerOff","Bare","AirOff","Repeat"};
            try{
                foreach(string pass in captures){
                    air.noLighting=ambient||pass=="Ambient";
                    air.integration=pass=="Dense"?48:samples;
                    bool hide=pass is "AirOff" or "Bare" or "NoGripOff" or "BeforeOff";
                    film.lateContactTest=pass is "Late" or "Before" or "BeforeOff";
                    film.contact=pass=="NoAO"?0:gain;
                    rig.passTest=pass.StartsWith("NoGrip")?"NoGrip":null;
                    Shader.SetGlobalFloat("_TrialRawContact",pass.StartsWith("Before")?1:0);
                    body.enabled=enabled&&pass!="LinerOff"&&pass!="Bare";
                    if(!wet)smoke.forceRenderingOff=hide;
                    else effects.spray.enabled=!hide;
                    director.Cut();yield return Expose(shot+"-"+pass,9);
                    if(pass=="Full")pos=eye.transform.position;
                    if(pass is "Full" or "Before" or "Repeat")
                        Verify(film.surfacePrepared==(pass!="Before"),"ambient contact order "+shot+" "+pass);
                    if(pass=="Repeat")Verify((pos-eye.transform.position).sqrMagnitude<.00001f&&
                        (wet?effects.spray.wakes:effects.haze.Volumes)>0,"repeatable wake at "+shot);
                }
            }finally{
                air.noLighting=ambient;air.integration=samples;
                film.contact=gain;film.lateContactTest=false;rig.passTest=null;
                Shader.SetGlobalFloat("_TrialRawContact",0);
                if(smoke)smoke.forceRenderingOff=muted;
                effects.spray.enabled=spray;body.enabled=enabled;
            }
        }
        IEnumerator SprayChecks(){
            bool guard=suite=="lensguard",fleet=suite=="sprayfleet";
            bool coat=suite=="wetcoat"||guard;
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.braking=false;pilot.speedBlur=true;pilot.art=0;
            pilot.mirror=false;pilot.view=0;
            foreach(var item in new[]{
                (3,Sky.Rain,DayPart.Morning,"Fuji"),
                (10,Sky.Storm,DayPart.Night,"City"),
                (3,Sky.Storm,DayPart.Noon,"Squall"),
                (9,Sky.Rain,DayPart.Night,"Marina")}){
                var (venue,sky,period,key)=item;
                if((guard||fleet||suite=="citywake")&&key!="City")continue;
                pilot.plan=new WeekendPlan{laps=3,course=venue,mode=Discipline.Sprint,level=3,sky=sky,period=period};
                int skin=coat&&(venue==10||key=="Squall")?5:2;
                if(suite=="citywake"||fleet)skin=System.Array.FindIndex(Model.All,m=>m.file=="Trueno");
                ChangeCar(skin);pilot.garage[pilot.SlotIndex]=Setup.Factory(skin);
                inspectionDt=.1875f;
                StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started)yield return null;
                while(race.time<36f&&page==Page.Run)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;captureVideo=true;rate=1;
                inspectionDt=1f/60;subject=0;
                rig.film.fixedMeter=true;
                if(fleet)yield return WakeFleetChecks(true);
                else if(suite=="citywake"){
                    foreach(var (angle,yaw,sec,name) in new[]{
                        (Viewpoint.Free,-30f,24.33f,"Quarter"),(Viewpoint.Free,147f,24.33f,"Rear"),
                        (Viewpoint.Free,-150f,22.42f,"Left"),(Viewpoint.Free,166f,11.39f,"Axle"),
                        (Viewpoint.Free,156f,28.39f,"Near"),
                        (Viewpoint.Chase,0f,19.05f,"Chase"),(Viewpoint.Trackside,0f,16.6f,"Long")}){
                        director.PhotoDefault();director.azimuth=yaw;director.elevation=4.1f;director.zoom=name=="Near"?.766f:.918f;
                        SetAngle(angle);Scrub(sec);yield return WakePlates(name,true);
                    }
                }else if(guard)yield return PassingLens();
                else if(coat){
                    int index=0;
                    foreach(var (yaw,pitch,zoom,t,car) in new[]{
                        (-34f,7.1f,.51f,25.04f,0),(13f,14f,.56f,8.01f,0),
                        (146f,6f,.54f,18.71f,0),(-31f,3.1f,.897f,24.33f,0),
                        (-49f,8f,.561f,11.39f,1),(40f,1f,1.03f,14.23f,0)}){
                        subject=car;director.PhotoDefault();
                        director.azimuth=yaw;director.elevation=pitch;director.zoom=zoom;
                        SetAngle(Viewpoint.Free);Scrub(t);
                        string name=$"{key}-{++index:00}";
                        foreach(string suffix in new[]{"","-Dry","-Repeat"}){
                            Shader.SetGlobalFloat("_DryBodyCheck",suffix=="-Dry"?1:0);
                            director.Cut();yield return Expose(name+suffix,5);
                        }
                        var f=frame[subject].pose;
                        Debug.Log($"COAT {name} film {f.screenWater.z:F3} flow {f.screenWater.w:F3} incident {f.wetFeed:F3} speed {f.speed:F2}");
                        Verify(f.screenWater.z>.095f,"recorded wetness "+name);
                    }
                }
                else foreach(var pair in new[]{
                    (Viewpoint.Trackside,9.91f),(Viewpoint.Chase,7.55f),
                    (Viewpoint.Cockpit,13.77f),(Viewpoint.Free,24.33f),
                    (Viewpoint.Trackside,16.6f),(Viewpoint.Chase,31.27f)}){
                    var (position,sec)=pair;
                    director.PhotoDefault();
                    director.azimuth=-31;director.elevation=2.8f;director.zoom=.91f;
                    SetAngle(position);Scrub(sec);
                    string shot=$"{key}-{position}-{(int)sec}";
                    foreach(string suffix in new[]{"","-Plate","-Ambient","-Repeat"}){
                        effects.spray.enabled=suffix!="-Plate";
                        effects.spray.noLighting=suffix=="-Ambient";
                        director.Cut();
                        yield return Expose(shot+suffix,5);
                    }
                    Verify(effects.spray.wakes>0&&frame[0].pose.speed>3,"moving wake "+shot);
                }
                rig.film.fixedMeter=false;
                captureVideo=false;Back();yield return ReturnToClub();
            }
        }
    }
}
