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
            display.Pose(pose);
            display.MeterLamp(measuredLamp==0?0:1);
            Vector3 lens=VehicleLights.Projector(pilot.car);
            Vector3 at=display.hull.TransformPoint(lens);
            Vector3 view=measuredLamp==2?new Vector3(.018f,.016f,.805f):new Vector3(.297f,.107f,.708f);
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
            for(int id=0;id<Model.All.Length;id++){
                if(!IncludeTestModel(id))continue;
                ChangeCar(id);director.Cut();
                for(measuredLamp=0;measuredLamp<3;measuredLamp++){
                    rig.film.edges.Cut();
                    yield return Expose("Optic-"+id.ToString("D2")+"-"+measuredLamp,measuredLamp==0?12:7);
                    Verify(display.model==Model.All[id]&&display.Beam>.96f,"upper stop "+Current.file+"/"+measuredLamp);
                }
            }
        }
    }
}
