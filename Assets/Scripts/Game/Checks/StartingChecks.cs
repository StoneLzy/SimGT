using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // This is a driver's scripted trigger for the demonstration only.
        // Start at idle, blip and release, then feed in the launch throttle.
        static Command FilmTrigger(float seconds,int take){
            float blip=(take==0?.35f:.255f)*Smooth01((seconds-.462f)/.121f)*
                (1-Smooth01((seconds-.826f)/.134f));
            float squeeze=(take==0?1f:.79f)*Smooth01((seconds-1.364f)/1.103f);
            float drive=Mathf.Lerp(blip+squeeze,1,Smooth01((seconds-Director.GridSeconds)/.352f));
            return new Command{throttle=drive,analog=true,directThrottle=true};
        }
        // Drive the live countdown, not a replay. There is intentionally
        // no movement of the lap or replay clock until the start cue.
        IEnumerator StartingChecks(bool film)
        {
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);
            if(film)pilot.audio.music=0;
            var ready=new WaitForEndOfFrame();
            var cases=new[]{
                ("R35",2,Sky.Day,DayPart.Morning,0,8),
                ("Trueno",10,Sky.Storm,DayPart.Night,3,8),
                ("LeMans",12,Sky.Day,DayPart.Dusk,1,8),
                ("Abarth",0,Sky.Cloudy,DayPart.Noon,2,4),
                ("R34",9,Sky.Rain,DayPart.Night,4,2)
            };
            for(int test=0;test<(film?2:cases.Length);test++){
                var (file,venue,sky,period,view,count)=cases[test];
                int id=Array.FindIndex(Model.All,m=>m.file==file);
                if(id<0)throw new InvalidOperationException("Unknown starting car "+file);
                ChangeCar(id);pilot.view=view;pilot.guide=false;pilot.mirror=test==3;
                pilot.plan=new WeekendPlan{course=venue,grid=count,laps=2,mode=Discipline.Sprint,sky=sky,period=period};
                testDrive=FilmTrigger(0,test);
                inspectionDt=film?1f/60:1f/30;
                // Switch only the isolated QA profile to the print DSP.
                // It must already be present for the first countdown cue.
                if(film){
                    sound.FilmPrint(true);
                    sound.Balance(pilot.audio,false);
                    mixCapture.FilmStart();
                }
                StartWeekend();yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                Verify(gridCameras&&Chassis==id,file+" unobstructed start plan");
                var cam=rig.camera;
                var first=frame[0].pose;
                int firstCue=sound.motor.beepId,badCue=0;
                int printedCue=firstCue-1;
                int mask=0,shot0=-1,j=0,fail=0,wrongAge=0,wrongStep=0;
                bool ownView=false,water=false;
                float floor=float.MaxValue,other=float.MaxValue,own=float.MaxValue,edge=float.MaxValue;
                float previous=-countdown;
                Vector3 lastEye=default;
                float maxMove=0,maxTurn=0;
                Quaternion lastAim=Quaternion.identity;
                string folder=Path.Combine(inspectionOutput,file);
                if(film)Directory.CreateDirectory(folder);
                using(var log=new StreamWriter(Path.Combine(inspectionOutput,file+".csv"))){
                    log.WriteLine("frame,time,shot,eyeX,eyeY,eyeZ,verticalFov,focus,aperture,history,clearance,other,ground,paved");
                    for(;j<(film?258:135);j++){
                        yield return null;
                        yield return ready;
                        float clock=started?race.time:-countdown;
                        int shot=StartView?Director.GridShot(countdown,DrivingLens):0;
                        int age=rig.film.edges.Age;
                        Vector3 eye=cam.transform.position;
                        Quaternion rot=cam.transform.rotation;
                        if(!started||clock<.05f){
                            int n=StartCount;
                            if((shot>0&&shot!=n)||sound.motor.beepId!=firstCue+3-n||sound.motor.LastCue!=MotorDSP.Digit(n))badCue++;
                        }
                        if(!started&&(race.ticks!=0||race.time!=0))fail++;
                        if(j>0&&Mathf.Abs(clock-previous-inspectionDt)>.011f)wrongStep++;
                        if(shot0!=shot){
                            Debug.Log($"START {file} frame {j} shot {shot} clock {clock:F4} history {age} fov {cam.fieldOfView:F2}");
                            if(shot0>0&&rig.film.edges.TemporalFrame){
                                bool cut=shot>0||!DrivingLens.Orbits();
                                if(cut?age!=1:age<=1)wrongAge++;
                            }
                        }else if(shot!=0){
                            maxMove=Mathf.Max(maxMove,Vector3.Distance(eye,lastEye));
                            maxTurn=Mathf.Max(maxTurn,Quaternion.Angle(rot,lastAim));
                        }
                        if(shot!=0){
                            var p=frame[0].pose;
                            var local=Quaternion.Inverse(p.Orientation)*(eye-p.center);
                            float gap=Mathf.Sqrt(cars[0].MotionBounds.SqrDistance(local));
                            float traffic=100;
                            for(int k=1;k<cars.Length;k++){
                                var o=frame[k].pose;
                                float d=cars[k].MotionBounds.SqrDistance(Quaternion.Inverse(o.Orientation)*(eye-o.center));
                                traffic=Mathf.Min(traffic,Mathf.Sqrt(d));
                            }
                            race.road.Project(new V2(eye.x,eye.z),frame[0].station,out float off,out Sample patch);
                            float height=eye.y-patch.Elevation(off),margin=Mathf.Min(patch.width,off<0?patch.left:patch.right)-Mathf.Abs(off);
                            own=Mathf.Min(own,gap);other=Mathf.Min(other,traffic);floor=Mathf.Min(floor,height);edge=Mathf.Min(edge,margin);
                            if(!(rig.film.focalDistance>.15f&&cam.fieldOfView>12&&cam.fieldOfView<95&&cam.nearClipPlane>.08f))fail++;
                            log.WriteLine(FormattableString.Invariant($"{j},{clock:F4},{shot},{local.x:F4},{local.y:F4},{local.z:F4},{cam.fieldOfView:F3},{rig.film.focalDistance:F3},{rig.film.aperture:F3},{age},{gap:F3},{traffic:F3},{height:F3},{margin:F3}"));
                        }else if(!started){
                            ownView|=pilot.view==view&&rig.film.aperture==0&&(!DrivingLens.InCar()||cam.nearClipPlane<.05f);
                            if(cars[0].WetGlass&&first.screenWater.x!=frame[0].pose.screenWater.x)water=true;
                        }
                        mask|=1<<shot;
                        if(film){
                            if(printedCue!=sound.motor.beepId){
                                Debug.Log($"START CUE {file} frame {j} sample {mixCapture.Count/2} cue {sound.motor.LastCue} digit {StartCount} engine {frame[0].pose.rpm:F0} mic {sound.motor.rpm:F0}");
                                printedCue=sound.motor.beepId;
                            }
                            mixCapture.Print(sound.motor);
                            var image=ScreenCapture.CaptureScreenshotAsTexture();
                            File.WriteAllBytes(Path.Combine(folder,j.ToString("D5")+".jpg"),image.EncodeToJPG(94));
                            VFX.Drop(image);
                        }else if(j==5||j==27||j==36||j==56||j==68||j==79||j==95||j==108){
                            EdgeShot($"Start-{test}-{file}-{j:D3}");
                        }
                        previous=clock;shot0=shot;lastEye=eye;lastAim=rot;
                        testDrive=FilmTrigger((j+1)*inspectionDt,test);
                    }
                }
                if(film){
                    sound.FilmPrint(false);
                    Verify(mixCapture.Count==j*1600&&mixCapture.Finish(inspectionOutput,file),file+" 800 stereo pairs per rendered frame");
                }
                Debug.Log($"START {file} {j} frames clearance {own:F3} traffic {other:F3} floor {floor:F3} paved {edge:F3} maximum translation {maxMove:F3} turn {maxTurn:F3} badAge {wrongAge} badStep {wrongStep}");
                Verify(mask==15&&fail==0&&wrongStep==0&&started&&race.ticks>0,file+" three moves then green, uninterrupted clocks");
                Verify(badCue==0,file+" engine mixer receives one cue per digit and green");
                Verify(own>.27f&&other>.38f&&edge>.22f&&floor>.19f,file+" clear of traffic, fencing and pavement");
                Verify(maxMove<.197f&&maxTurn<3.5f&&wrongAge==0,file+" continuous travel, temporal history only resets on a cut");
                Verify(ownView&&pilot.view==view,file+" preferred camera active before green");
                if(test==1)Verify(water&&first.lampTravel>.9f,file+" open popups then moving wet windscreen");
                Change(Page.Pause);yield return ReturnToClub();
            }
            if(!film){
                testDrive=default;
                pilot.plan=new WeekendPlan{course=0,mode=Discipline.Sprint,grid=4};
                pilot.view=3;StartWeekend();yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                yield return WaitFrames(8);Change(Page.Pause);
                yield return WaitFrames(2);
                Vector3 frozen=rig.camera.transform.position;
                float before=countdown;
                yield return WaitFrames(5);
                Verify(before==countdown&&frozen==rig.camera.transform.position,"pause holds live grid lens");
                Change(Page.Run);controls.camera=true;RaceKeys();controls.camera=false;
                yield return WaitFrames(2);
                Verify(!StartView&&pilot.view==3&&rig.camera.nearClipPlane<.05f&&race.ticks==0,"skip to driver's selected camera only");
                yield return Expose("Countdown-SkipSeat",5);
                int atSkip=sound.motor.beepId+StartCount;
                bool matched=true;
                while(!started){
                    yield return null;
                    matched&=sound.motor.beepId+StartCount==atSkip&&sound.motor.LastCue==MotorDSP.Digit(started?0:StartCount);
                }
                Verify(matched,"skipping leaves digit and sound in step through green");
                pilot.view=0;inspectionDt=.1f;
                Restart();yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started&&countdown>.85f)yield return null;
                Verify(StartView&&StartCount==1,"chase camera in final dolly");
                controls.camera=true;RaceKeys();controls.camera=false;
                yield return null;yield return ready;
                Verify(!StartView&&pilot.view==0&&rig.film.aperture==0&&rig.film.edges.Age==1,
                    "manual skip during continuous chase resets film history");
                EdgeShot("Countdown-SkipChase");
                Change(Page.Pause);yield return ReturnToClub();
                inspectionDt=1f/30;
                pilot.plan=new WeekendPlan{course=0,mode=Discipline.Sprint,grid=4,directing=true};
                StartWeekend();yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                Verify(!gridCameras&&race.directing,"team countdown preserves manager camera");
                yield return Expose("Countdown-Team",21);
                inspectionDt=.1f;while(!started)yield return null;
                inspectionDt=1f/30;yield return Expose("Countdown-TeamGo",5);
                Change(Page.Pause);yield return ReturnToClub();
                pilot.plan=new WeekendPlan{course=0,mode=Discipline.TimeTrial};
                StartWeekend();yield return WaitPage(Page.Run,1800);yield return WaitFrames(3);
                Verify(!gridCameras&&!started&&countdown<1.86f,"flying time trial bypasses standing launch");
                Change(Page.Pause);yield return ReturnToClub();
            }
        }
    }
}
