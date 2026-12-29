using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class RoadCar
    {
        internal void MeterLamp(float energy){
            // Hold the bucket up while metering the unpowered optical stack.
            // Called only by the isolated macro photography check.
            materials.Headlight(energy);
        }
    }
    public sealed partial class ClubGame
    {
        int measuredLamp;
        void LampStudyView(){
            var pose=CarPose.Static(Current);pose.recordedLamps=true;pose.lampTravel=1;
            pose.stopLight=measuredLamp==5?1:0;
            display.Pose(pose);
            display.MeterLamp(measuredLamp is 1 or 2 or 4 or 5 or 9 or 12 or 14 or 17 or 18?1:0);
            Vector3 lens=VehicleLights.Projector(pilot.car);
            Vector3 at;
            bool front=measuredLamp is 6 or 8 or 9;
            Vector3 view=measuredLamp==2?new Vector3(.018f,.016f,.805f):new Vector3(.297f,.107f,.708f);
            if(measuredLamp>=3&&measuredLamp<=5){
                lens=VehicleLights.BrakeCentre(pilot.car);
                view=new Vector3(.23f,.105f,-1.03f);
            }
            if(measuredLamp>=11){
                bool nose=measuredLamp is 11 or 12 or 15 or 17;
                float side=measuredLamp>=15?-1:1;
                lens=nose?new Vector3(.639f*side,.753f,1.865f):new Vector3(.687f*side,.959f,-1.923f);
                view=nose?new Vector3(.799f*side,.33f,.689f):new Vector3(.982f*side,.285f,-1.162f);
                if(measuredLamp is 15 or 17)view=new Vector3(-.738f,.221f,.392f);
                if(measuredLamp is 16 or 18)view=new Vector3(-.431f,.12f,-.649f);
            }else if(measuredLamp>=6){
                float facing=front?1:-1;
                float height=front?lens.y:VehicleLights.BrakeCentre(pilot.car).y+.05f;
                lens=new Vector3(0,height,Current.BumperBias+facing*Current.length*.5f);
                if(measuredLamp<=7&&Current.file=="Prius"){
                    lens.y=front?.671f:.957f;lens.z=front?2.2147f:-2.0945f;
                }
                view=measuredLamp<=7?new Vector3(.145f,.088f,.863f*facing)
                    :new Vector3(1.3f,.665f,4.93f*facing);
            }
            at=display.hull.TransformPoint(lens);
            var camera=rig.camera;
            camera.transform.position=at+display.hull.TransformDirection(view);
            camera.transform.LookAt(at,display.hull.up);
            camera.ResetProjectionMatrix();camera.fieldOfView=18.1f;
            rig.film.aperture=0;
        }
        IEnumerator LampStudy(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);rig.film.fixedMeter=true;
            detailFrom=Page.Garage;Change(Page.Showcase);
            hidden=true;rotate=false;garageSlide=0;
            // Optional native-res close-ups. Leave the original, fast
            // cross-fleet checks unchanged when the flag is absent.
            bool extension=System.Environment.GetEnvironmentVariable("SIMGT_LENS_TRIM")=="1";
            for(int id=0;id<Model.All.Length;id++){
                if(!IncludeTestModel(id))continue;
                ChangeCar(id);director.Cut();
                if(extension){
                    var tune=Setup.Factory(id);
                    if(Current.file=="FerrariGT3")tune.SelectTeamWrap(true);
                    if(Current.file=="Evo9Wide")tune=Edition.For(id,false).build.Copy();
                    display.Fit(tune);
                }
                int count=extension?Current.file=="Prius"?19:11:3;
                for(measuredLamp=0;measuredLamp<count;measuredLamp++){
                    rig.film.edges.Cut();
                    yield return Expose("Optic-"+id.ToString("D2")+"-"+measuredLamp,measuredLamp==0?12:7);
                    Verify(display.model==Model.All[id]&&display.Beam>.96f,"upper stop "+Current.file+"/"+measuredLamp);
                }
            }
            if(System.Environment.GetEnvironmentVariable("SIMGT_LENS_FORMATION")!="1")yield break;
            // Repeat the Fuji 3rd-place rolling start in morning backlight.
            rig.film.fixedMeter=false;
            Change(Page.Races,1);
            pilot.guide=false;pilot.braking=false;pilot.mirror=true;pilot.view=0;
            int ix=System.Array.FindIndex(Model.All,m=>m.file=="Evo9");
            ChangeCar(ix);pilot.garage[pilot.SlotIndex]=Setup.Factory(ix);
            pilot.plan=new WeekendPlan{course=3,startMode=1,startPosition=3,grid=8,laps=3,
                level=System.Math.Min(4,Session.Levels-1),noContact=true,
                mode=Discipline.Sprint,sky=Sky.Day,period=DayPart.Morning};
            pilot.art=0;pilot.exposure=100;pilot.speedBlur=true;
            inspectionDt=1f/60;StartWeekend();
            yield return WaitPage(Page.Run,1800);
            if(page!=Page.Run)yield break;
            hidden=true;
            for(int j=0;j<365&&!started;j++){
                if(j is 49 or 122 or 212 or 250)yield return Expose("Formation-"+j,2);
                yield return null;
            }
            yield return Expose("Formation-Go",5);
            Verify(started&&race.rolling&&Player.startPosition==3&&Player.car.spec.model.file=="Evo9",
                "daylight roll-up and release");
        }
    }
}
