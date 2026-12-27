using System.Collections;
using UnityEngine;
namespace SimGT
{
    public sealed partial class ClubGame
    {
        int glassSide;
        void InspectGlass(){
            var p=CarPose.Static(Current);
            p.recordedLamps=true;
            // Show the raised lens with the bulb still dark.
            p.lampTravel=glassSide==0?(MotorPool.Retractable(pilot.car)?.78f:0):1;
            display.Pose(p);
            var cam=rig.camera;
            Vector3 spot=VehicleLights.Projector(pilot.car);
            Vector3 offset=new Vector3(.487f,.198f,1.079f);
            if(glassSide==2)offset=new Vector3(-.118f,.03f,1.109f);
            cam.transform.position=spot+offset;
            cam.transform.LookAt(spot);
            cam.ResetProjectionMatrix();cam.fieldOfView=21.5f;
            rig.film.aperture=0;
        }
        IEnumerator GlassBank(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);rig.film.fixedMeter=true;
            detailFrom=Page.Garage;Change(Page.Showcase);hidden=true;
            for(int i=0;i<Model.All.Length;i++){
                if(!IncludeTestModel(i))continue;
                ChangeCar(i);rotate=false;
                for(glassSide=0;glassSide<3;glassSide++){
                    yield return Expose($"Lens-{i}-{glassSide}",6);
                    Verify(glassSide==0?display.Beam<.001f:display.Beam>.99f,Current.file+" optics "+glassSide);
                }
            }
        }
    }
}
