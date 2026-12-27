using System;
using System.Collections;
using System.IO;
using UnityEngine;
namespace SimGT
{
    public sealed partial class ClubGame
    {
        float inspectionLamp;
        int lampSide;
        void InspectHinge(){
            var p=CarPose.Static(Current);p.recordedLamps=true;p.lampTravel=inspectionLamp;display.Pose(p);
            var cam=rig.camera;
            bool front=lampSide==0;
            var c=new Vector3(front?0:.546f,Current.height*.466f,Current.BumperBias+Current.length*.405f);
            Vector3 offset=front?new Vector3(-1.18f,.779f,3.83f):new Vector3(1.225f,.469f,.755f);
            if(lampSide==1){c.y=.734f;offset=new Vector3(1.288f,.462f,1.123f);}
            if(lampSide==2){c.x=0;c.y=.697f;offset=new Vector3(0,.273f,4.12f);}
            if(lampSide>=3){
                int j=Current==Model.All[0]?-1:pilot.car-MotorPool.First;
                c=j<0?new Vector3(.593f,.671f,1.802f):new Vector3(MotorPool.BeamX[j],MotorPool.BeamY[j],MotorPool.BeamZ[j]);
                offset=lampSide==3?new Vector3(.224f,.108f,.784f):new Vector3(-.018f,.016f,.835f);
            }
            if(lampSide>=5){
                c+=new Vector3(0,-.044f,-.071f);
                offset=lampSide==5?new Vector3(.52f,-.042f,.7f):
                      lampSide==6?new Vector3(.643f,.269f,.229f):
                      lampSide==7?new Vector3(-.47f,.129f,.677f):new Vector3(.144f,.725f,.51f);
            }
            cam.transform.position=c+offset;
            cam.transform.LookAt(c);
            cam.ResetProjectionMatrix();cam.fieldOfView=front?20.6f:lampSide==2?19:lampSide>=5?29:lampSide>2?21:24;
            rig.film.aperture=0;
        }
        IEnumerator LampMontage(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);
            detailFrom=Page.Garage;Change(Page.Showcase);hidden=true;
            int frameId=0;
            string folder=Path.Combine(inspectionOutput,"Raised");Directory.CreateDirectory(folder);
            foreach(int id in new[]{6,0,7,25,8,36}){
                ChangeCar(id);rotate=false;
                inspectionLamp=0;lampSide=0;
                yield return WaitFrames(14);
                for(int j=0;j<180;j++){
                    lampSide=j<78?0:j<126?3:1;
                    float at=j/60f;
                    float drive=Mathf.Clamp01(Mathf.Min(at-.244f,2.831f-at)*HeadlampLinkage.Speed(id));
                    inspectionLamp=drive;
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    var im=ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(folder,(frameId++).ToString("D5")+".jpg"),im.EncodeToJPG(94));
                    VFX.Drop(im);
                }
            }
        }
        IEnumerator Hinges(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);
            detailFrom=Page.Garage;Change(Page.Showcase);hidden=true;
            for(int i=0;i<Model.All.Length;i++){
                if(!MotorPool.Retractable(i)||!IncludeTestModel(i))continue;
                ChangeCar(i);rotate=false;
                for(lampSide=0;lampSide<9;lampSide++){
                    foreach(int k in lampSide>=5?new[]{5,8,10}:lampSide>=2?new[]{8,10}:new[]{0,5,10,8,0}){
                        inspectionLamp=k*.1f;
                        yield return Expose("Hinge-"+Current.file+"-"+lampSide+"-"+k,6);
                        Verify(k==10?display.Beam>.995f:k<=5?display.Beam<.01f:display.Beam>0,Current.code+" beam "+k+" step");
                    }
                }
            }
        }
        IEnumerator LampChecks(){
            pilot.quality=3;rig.SetQuality(3);pilot.mirror=false;
            foreach(int id in new[]{2,0,5,3,1,4}){
                pilot.plan=new WeekendPlan{sky=id==0?Sky.Day:Sky.Rain,mode=Discipline.TimeTrial};
                ChangeCar(id);pilot.view=1;pilot.guide=false;pilot.aids.abs=true;
                inspectionDt=1/60f;
                StartWeekend();yield return WaitPage(Page.Run);
                Machine.Reset(-34,0,105/3.6f);
                started=true;countdown=0;hud=false;
                testDrive=default;
                director.Cut();Snapshot(last);Snapshot(now);tape.RecordInitial(race);
                for(int j=0;j<126;j++){
                    if(id==0)Player.lowBeam=j>=13&&j<78;
                    testDrive.brake=j>28&&j<78?.44f:0;
                    yield return null;
                }
                Verify(Machine.outside==0&&effects.Emitted==0&&effects.Dust==0,"light controls on clean road "+id);
                Change(Page.Pause);StartReplay();hidden=true;
                playAngle=id==0?5:1;
                string code=Machine.spec.model.code;
                foreach(int k in new[]{16,43,54,107,141,191,107}){
                    Scrub(k*.01f);
                    if(id!=0&&k!=16&&k!=107&&k!=191){yield return WaitFrames(4);}
                    else yield return Expose("Lamp-"+code+"-"+k,4);
                    var pose=frame[0].pose;
                    if(k==107)Verify(pose.stopLight>.98f,"steady stop "+code);
                    if(k==16||k==191)Verify(pose.stopLight==0,"pedal released "+code);
                    if(id==0&&k==43)Verify(pose.lampTravel>.31f&&pose.lampTravel<.69f,"hinged covers half raised");
                    if(id==0&&(k==16||k==191))Verify(cars[0].Beam==0,"retracted lights in recording");
                    if(k==107)Verify(cars[0].Beam>.99f,"illuminated headlights "+code);
                }
                testDrive=default;
                Back();yield return ReturnToClub();
            }
        }
        // Same straight and sun angle for a gentle stop, ABS, a shift of
        // braking bias with ABS disabled, and an intentional rear slide.
        IEnumerator BrakeCheck(){
            pilot.quality=3;rig.SetQuality(3);pilot.mirror=false;
            foreach(string label in new[]{"Normal","ABS","Locked","Rear","Trail"}){
                if(suite=="stops"&&label!="ABS"&&label!="Locked")continue;
                pilot.plan=new WeekendPlan{sky=Sky.Day,mode=Discipline.TimeTrial};
                ChangeCar(2);pilot.view=1;pilot.guide=false;
                bool severe=label=="Locked";
                pilot.aids.abs=!severe;
                Tune.brakes=label=="Normal"?0:3;
                Tune.bias=severe?73:64;
                inspectionDt=1/60f;
                StartWeekend();yield return WaitPage(Page.Run);
                Machine.Reset(-34,.45f,141/3.6f);
                started=true;countdown=0;hud=false;
                testDrive=label=="Rear"?new Command{handbrake=1}:new Command{brake=label=="Normal"?.31f:1};
                director.Cut();Snapshot(last);Snapshot(now);tape.RecordInitial(race);
                int intervention=0,offroad=0;float minSlip=0;
                for(int j=0;j<146;j++){
                    if(label=="Rear"&&j==47)testDrive=default;
                    if(label=="Trail")testDrive.steer=j>35&&j<54?.28f:j>=54&&j<75?-.28f:0;
                    yield return null;
                    if(Machine.outside>0)offroad++;
                    if(Machine.absActive)intervention++;
                    foreach(var w in Machine.wheels)minSlip=Mathf.Min(minSlip,w.slip);
                }
                Debug.Log($"BRAKE {label} ABS {intervention} slip {minSlip:F3} smokeSamples {effects.Emitted} dustSamples {effects.Dust} offroad {offroad} at {race.time:F3}");
                Verify(label=="Rear"?Machine.stopLight==0:Machine.stopLight>.995f,label+" service brake lamps");
                Verify(offroad==0&&effects.Dust==0,label+" remained on clean tarmac");
                Verify(severe||label=="Rear"?effects.Emitted>0:effects.Emitted==0,label+" tyre emission");
                if(label=="ABS"||label=="Trail")Verify(intervention>60,label+" exercised ABS");
                Change(Page.Pause);StartReplay();hidden=true;
                if(suite=="stops"){
                    yield return Take(label,1,.01f,142);
                    yield return Take(label+"Side",5,.01f,142);
                    testDrive=default;
                    Back();yield return ReturnToClub();
                    continue;
                }
                foreach(int view in new[]{1,5}){
                    playAngle=view;
                    foreach(int stamp in new[]{10,44,86,134,192,242}){
                        Scrub(stamp*.01f);
                        yield return Expose(label+"-"+view+"-"+stamp,3);
                        bool clear=!severe&&label!="Rear"||stamp==10||label=="Rear"&&stamp==242;
                        if(clear&&effects.haze.Volumes!=0)Verify(false,label+" unexpected replay haze "+stamp);
                        if(!clear&&stamp==86)Verify(effects.haze.Volumes>0,label+" reads recorded lock-up "+view);
                    }
                }
                testDrive=default;
                Back();yield return ReturnToClub();
            }
        }
    }
}
