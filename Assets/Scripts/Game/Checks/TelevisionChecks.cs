using UnityEngine;
using System;
using System.Collections;
using System.IO;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        int isolation;
        void IsolateLens(){
            if(isolation==1||isolation==5){
                Vector4 air=Shader.GetGlobalVector("_Mist");
                air.w=0;
                Shader.SetGlobalVector("_Mist",air);
            }
            if(isolation==2||isolation==5)rig.film.bloom=0;
            if(isolation==3||isolation==5)rig.film.aperture=0;
            if(isolation==4||isolation==5)rig.film.adaptation=0;
            else rig.film.adaptation=1;
            if(isolation==6||isolation==8)Shader.SetGlobalFloat("_LightCount",0);
            if(isolation==7||isolation==8)Shader.SetGlobalFloat("_VenuePower",0);
            if(isolation==10)Shader.SetGlobalVector("_LightGrid",new Vector4(0,0,0,255));
            rig.film.contact=isolation==11?0:1.083f;
            if(isolation==9){
                for(int j=0;j<cars.Length;j++){
                    var pose=frame[j].pose;
                    pose.lampTravel=0;pose.stopLight=0;pose.recordedLamps=true;
                    cars[j].Pose(pose);
                }
            }
        }
        IEnumerator ContrastCheck(){
            pilot.quality=3;rig.SetQuality(3);rig.film.fixedMeter=true;
            pilot.view=0;pilot.guide=false;pilot.braking=false;
            for(int v=0;v<(suite=="beamcheck"?1:4);v++){
                bool wet=v==1||v==3;
                ChangeCar(2);
                pilot.plan=new WeekendPlan{course=2,sky=wet?Sky.Storm:Sky.Day,period=v<2?DayPart.Night:DayPart.Noon,grid=8,laps=2};
                StartWeekend(true);yield return WaitPage(Page.Run);
                inspectionDt=.32f;while(!started||race.time<39)yield return null;
                inspectionDt=1/60f;
                Change(Page.Pause);StartReplay();hidden=true;
                int example=0;
                foreach(float t in new[]{3.25f,10.33f,16.71f,19.37f,23.69f,28.3f,34.68f}){
                    Scrub(t);
                    isolation=0;
                    yield return WaitFrames(5);
                    float distance=Vector3.Distance(rig.camera.transform.position,frame[0].pose.center);
                    Debug.Log($"LENSCHECK {v} {example} t={t} distance {distance:F2} fov {rig.camera.fieldOfView:F2} mist {Shader.GetGlobalVector("_Mist").w:F6} lights {Shader.GetGlobalFloat("_LightCount")}");
                    int tests=suite=="contrast"&&(example==1||example==2||example==4)?6:1;
                    for(isolation=0;isolation<tests;isolation++)
                        yield return Expose($"Optic-{v}-{example}-{isolation}",4);
                    if(suite=="beamcheck"&&example!=6){
                        foreach(int mode in example==0?new[]{2,6,7,8,9,10,11}:new[]{2,6,7,8,9}){
                            isolation=mode;
                            yield return Expose($"Optic-{v}-{example}-{mode}",4);
                        }
                    }
                    isolation=0;example++;
                }
                SetAngle(Viewpoint.Chase);Scrub(19.37f);yield return Expose($"Optic-{v}-near",7);
                Back();yield return ReturnToClub();
            }
        }
        int lampAngle;
        CarPose LampPose(CarPose pose){
            pose.stopLight=lampAngle==4?1:0;
            pose.gear=lampAngle==5?0:1;
            pose.lampTravel=lampAngle==6||lampAngle==8||lampAngle==9?0:1;
            pose.recordedLamps=true;return pose;
        }
        void InspectLamp(){
            var cam=rig.camera;var tr=cars[0].hull;
            if(lampAngle==7||lampAngle==8){
                Vector3 point=tr.TransformPoint(0,.07f,17);
                Vector3 mount=tr.TransformPoint(0,2.43f,1.37f);
                cam.transform.SetPositionAndRotation(mount,Quaternion.LookRotation(point-mount,tr.up));
                cam.fieldOfView=28;rig.film.aperture=0;return;
            }
            float end=cars[0].model.length*.5f;
            bool front=lampAngle==1||lampAngle==2||lampAngle==6;
            float sign=front?1:-1;
            Vector3 at=tr.TransformPoint(0,.704f,sign*end*.725f);
            Vector3 eye=tr.TransformPoint(lampAngle==2?3.81f:.51f,lampAngle==2?1.92f:1.03f,sign*(end+6.1f));
            cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(at-eye,tr.up));
            cam.fieldOfView=lampAngle==2?18:11.6f;
            rig.film.aperture=0;
        }
        IEnumerator LampCheck(){
            pilot.quality=3;rig.SetQuality(3);rig.film.fixedMeter=true;
            pilot.view=0;pilot.guide=false;pilot.braking=false;
            for(int id=0;id<Model.All.Length;id++){
                if(!IncludeTestModel(id))continue;
                ChangeCar(id);
                pilot.plan=new WeekendPlan{course=2,sky=Sky.Day,period=DayPart.Night,grid=1,laps=2};
                StartWeekend(true);yield return WaitPage(Page.Run);
                inspectionDt=.27f;while(!started||race.time<8)yield return null;
                inspectionDt=1/60f;
                Change(Page.Pause);StartReplay();hidden=true;
                SetAngle(Viewpoint.Chase);Scrub(5.1f);
                if(suite=="beamroad"){
                    foreach(int view in new[]{1,6,7,8}){
                        lampAngle=view;
                        yield return Expose($"Lamp-{id}-{view}",6);
                    }
                }else{
                    foreach(int view in new[]{1,2,3,4,5,6,9}){
                        lampAngle=view;
                        yield return Expose($"Lamp-{id}-{lampAngle}",6);
                    }
                }
                lampAngle=0;
                Back();yield return ReturnToClub();
            }
        }
        void AuditShots(int id){
            director.PlanShots(race.road,tape,id);
            var model=cars[id].model;
            int cuts=0,n=0,clips=0;float total=0,shortest=1000,maxPan=0,peakZoom=0,worst=0,badAt=-1,panAt=0;
            string code=race.road.code;
            foreach(var shot in director.shots){
                float duration=shot.end-shot.start;
                if(shot.start==director.shots[0].start||shot.end==tape.End)continue;
                shortest=Mathf.Min(shortest,duration);total+=duration;cuts++;
            }
            Vector3 prior=Vector3.zero;float angle=1;
            const float aspect=1.77778f;
            for(int tick=Mathf.RoundToInt(tape.Start*40);tick<tape.written;tick+=2){
                float clock=tick/40f;
                Motion state=tape.At(clock,id);
                var p=state.pose;
                bool jump=false;
                director.Compose(race.road,state,model,aspect,tape,id,clock,out Vector3 eye,out Vector3 aim,out float fov,ref jump);
                float half=Mathf.Tan(fov*.5f*Mathf.Deg2Rad);
                Vector3 ray=(aim-eye).normalized;
                if(n>0&&!jump){
                    float speed=Vector3.Angle(ray,prior)*20;
                    if(speed>maxPan){maxPan=speed;panAt=state.station;}
                    peakZoom=Mathf.Max(peakZoom,Mathf.Abs(Mathf.Log(half/angle))*20);
                }
                prior=ray;angle=half;n++;
                var inv=Quaternion.Inverse(Quaternion.LookRotation(ray,Vector3.up));
                float bound=0;
                for(int j=0;j<8;j++){
                    Vector3 offset=new Vector3(model.width*((j&1)-.5f),model.height*((j>>1)&1),
                        model.BumperBias+model.length*((j>>2)-.5f));
                    Vector3 ndc=inv*(p.center-eye+p.Orientation*offset);
                    float q=Mathf.Max(Mathf.Abs(ndc.x)/aspect,Mathf.Abs(ndc.y))/(ndc.z*half);
                    bound=Mathf.Max(bound,q);
                }
                if(bound>worst){worst=bound;badAt=clock;}
                if(bound>1)clips++;
            }
            Debug.Log($"TVTEST {code} #{id} {cuts} avg {total/Mathf.Max(1,cuts):F2} min {shortest:F2}, occlusion {director.PrimaryBlocks}->{director.FinalBlocks} alt {director.CoverShots}, pan {maxPan:F1} s{panAt:F0} zoom {peakZoom:F2} crop {clips}/{n} worst {worst:F3} @{badAt:F2}");
            Verify(clips==0&&director.PrimaryBlocks>=director.FinalBlocks&&shortest>2.85f&&cuts>3,"complete pan "+code+" "+id);
        }
        IEnumerator BroadcastChecks(){
            bool film=suite!="broadcast";
            pilot.view=0;pilot.guide=false;pilot.braking=false;
            for(int course=0;course<Tracks.Count;course++){
                if(film&&course!=2)continue;
                bool night=suite=="nightfilm";
                ChangeCar(night?2:5);
                pilot.plan=new WeekendPlan{course=course,grid=8,laps=2,period=night?DayPart.Night:DayPart.Morning};
                StartWeekend(true);yield return WaitPage(Page.Run);
                inspectionDt=.458f;
                while(!started||(film?race.time<42:Player.completed<1)&&race.time<228)yield return null;
                inspectionDt=1/60f;
                Change(Page.Pause);StartReplay();
                if(night){
                    yield return Take("Night",5,.16f,1836);
                }else if(suite=="reelfilm"){
                    yield return Take("Reel",5,.13f,1556);
                }else if(suite=="ridefilm"){
                    yield return Take("Driver",3,10,239);
                    yield return Take("Guest",6,14,399);
                    director.ResetHead();
                    yield return Take("Rig",7,21,244);
                }else{
                    for(int id=0;id<tape.cars;id++){AuditShots(id);yield return null;}
                    director.PlanShots(race.road,tape,0);
                    SetAngle(Viewpoint.Trackside);
                    int j=0;hidden=true;
                    foreach(var take in director.shots){
                        if(j>=4)break;
                        Scrub((take.start+take.end)*.5f);
                        yield return Expose("TV-"+course+"-"+(j++),7);
                    }
                    float t=reelTime;var eye=rig.camera.transform.position;
                    var aim=rig.camera.transform.rotation;
                    Scrub(tape.Start+1f);yield return WaitFrames(2);
                    Scrub(t);yield return WaitFrames(2);
                    Verify((eye-rig.camera.transform.position).sqrMagnitude<1e-6f&&
                        Quaternion.Angle(aim,rig.camera.transform.rotation)<.12f,"repeat aim after seek");
                }
                Back();yield return ReturnToClub();
            }
        }
        IEnumerator InsideChecks(){
            inspectionDt=1/60f;
            pilot.view=3;
            bool wet=suite=="passenger";
            for(int i=suite=="spider"?3:0;i<(suite=="spider"?4:Model.All.Length);i++){
                if(!IncludeTestModel(i))continue;
                ChangeCar(i);
                pilot.plan=new WeekendPlan{course=2,sky=wet?Sky.Storm:Sky.Day,grid=wet?8:3};
                StartWeekend(true);
                yield return WaitPage(Page.Run);
                inspectionDt=.198f;
                while(!started||race.time<13f)yield return null;
                inspectionDt=1/60f;
                Change(Page.Pause);StartReplay();Scrub(8.6f);
                hidden=true;
                foreach(var mode in new[]{Viewpoint.Cockpit,Viewpoint.Passenger,Viewpoint.Centre}){
                    if(mode==Viewpoint.Passenger&&!ReplayPassenger){
                        SetAngle(Viewpoint.Passenger);
                        Verify(Lens==Viewpoint.Cockpit,"single-seater fallback "+i);
                        pilot.view=4;StepDriveAngle(1);Verify(pilot.view==6,"skip passenger on track");
                        StepDriveAngle(-1);Verify(pilot.view==4,"backward camera step");
                        pilot.view=5;Verify(DrivingLens==Viewpoint.Cockpit,"restore preference in single-seater");
                        pilot.view=0;continue;
                    }
                    SetAngle(mode);
                    yield return Expose("Seat-"+i+"-"+mode,9);
                    if(i==3)Verify(cars[0].setup.Hardtop==wet,"roof setting");
                    // A fully blocked lens can pass the camera-state checks.
                    yield return new WaitForEndOfFrame();
                    var proof=ScreenCapture.CaptureScreenshotAsTexture();
                    int lit=0;
                    for(int u=3;u<23;u++)for(int v=2;v<15;v++)
                        if(proof.GetPixel(proof.width*u/26,proof.height*v/17).grayscale>.274f)lit++;
                    VFX.Drop(proof);
                    Verify(lit>11,"cabin view open "+i+" "+mode+" "+lit);
                    Verify(cars[0].Cockpit&&Lens==mode,$"inside {i} {mode}");
                    if(mode==Viewpoint.Passenger){
                        director.LookAt(new Vector2(61*Mathf.Sign(cars[0].model.driverX),4));
                        yield return Expose("Seat-"+i+"-Pilot",46);
                    }
                }
                SetAngle(Viewpoint.Trackside);
                var validSeats=ReplayPassenger?SeatOrder:Array.FindAll(SeatOrder,m=>m!=Viewpoint.Passenger);
                for(int j=0;j<validSeats.Length;j++){
                    SelectAngle(1);
                    yield return null;
                    Verify(Lens==validSeats[(j+1)%validSeats.Length],"cycle to "+Lens);
                }
                for(int j=validSeats.Length-1;j>=0;j--){
                    SelectAngle(-1);Verify(Lens==validSeats[j],"reverse cycle "+Lens);
                }
                SetAngle(Viewpoint.Passenger);
                hidden=false;
                SelectSubject(1);
                yield return Expose("Seat-"+i+"-Rival",9);
                Verify(cars[1].Cockpit&&!cars[0].Cockpit&&Mathf.Abs(reelTime-8.6f)<.01f,"swap driver while paused");
                SetAngle(Viewpoint.Passenger);
                SelectSubject(-1);
                Verify(ReplayPassenger||Lens==Viewpoint.Cockpit,"swap into a single-seater");
                SetAngle(Viewpoint.Trackside);
                yield return WaitFrames(2);
                Verify(!cars[1].Cockpit,"restore helmet and glass");
                Back();yield return ReturnToClub();
            }
        }
    }
}
