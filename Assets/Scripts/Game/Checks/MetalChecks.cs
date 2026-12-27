using System.Collections;
using UnityEngine;
namespace SimGT
{
    public sealed partial class ClubGame
    {
        int inspectionMetal;
        void MetalView(){
            var camera=rig.camera;
            var target=display.hubs[1].position;
            Vector3 offset=new Vector3(1.57f,.366f,.893f);
            if(inspectionMetal==1)offset=new Vector3(1.248f,.196f,-1.426f);
            if(inspectionMetal==2){
                target=new Vector3(0,.337f,Current.BumperBias-Current.length*.486f);
                offset=new Vector3(.37f,.038f,-2.41f);
            }
            if(inspectionMetal==3)offset=new Vector3(1.965f,.10f,-.104f);
            camera.transform.position=target+offset;
            camera.transform.LookAt(target);
            rig.film.aperture=0;
            camera.ResetProjectionMatrix();
            camera.fieldOfView=inspectionMetal==2?28.4f:27.3f;
        }
        IEnumerator MetalChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);rig.film.fixedMeter=true;
            Change(Page.Showcase);detailFrom=Page.Dealer;rotate=false;hidden=true;garageSlide=0;
            for(int i=0;i<Model.All.Length;i++){
                if(!IncludeTestModel(i))continue;
                ChangeCar(i);
                for(int j=0;j<(i==2||i==5?7:3);j++){
                    var t=Setup.Factory(i);
                    inspectionMetal=j;
                    if(j==3){t.rims=2;t.rimPaint=1;}
                    if(j==4){t.rims=3;t.rimPaint=3;}
                    if(j==5){t.rims=4;t.rimPaint=0;}
                    if(j==6){t.rims=1;t.rimPaint=6;}
                    display.Fit(t);display.Pose(CarPose.Static(Current));
                    director.Cut();yield return Expose("Metal-"+Current.file+"-"+j,j==0?12:5);
                }
            }
        }
        IEnumerator CardChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);
            pilot.credits=5000000;
            ChangeCar(2);OpenDealer();PreviewStock(35,1);
            yield return Expose("Stock-Cards",59);
            string original=CardRating(true,35);
            Verify(original==new Spec(Setup.Factory(35)).PP.ToString("F2"),"delivery card rating");
            Change(Page.Garage);collectionMode=1;ChangeCar(35);
            Verify(CardRating(false,pilot.Parked)==original,"unmodified card");
            var w=new WorkshopSession(pilot);var draft=w.Edit.Copy();draft.tyre=2;draft.ecu=2;
            w.Set(draft);Verify(w.Store(),"sport setup stored");
            Refresh();yield return Expose("Garage-Cards",60);
            Verify(CardRating(false,pilot.Parked)==new Spec(pilot.Tune).PP.ToString("F2")&&
                CardRating(false,pilot.Parked)!=original&&CardRating(true,35)==original,"tuned PP independent of dealership");
            pilot.Order(Setup.Factory(35));pilot.Order(Setup.Factory(35));
            Verify(CardRating(false,pilot.Parked)==original,"different serial");
            ChangeCar(35);pilot.plan=new WeekendPlan{course=2,sky=Sky.Day};
            Change(Page.Races);yield return Expose("Race-Car",70);
            OpenGrid();yield return Expose("Grid-Car",55);
            Verify(gridSpecs!=null&&CardRating(false,pilot.Parked)==gridSpecs.PP.ToString("F2"),"same PP on grid");
            PickGridTyre(4);yield return Expose("Grid-Wet",36);
            Verify(gridSpecs.setup.tyre==4&&pilot.Tune.tyre==2,"PP reflects race-only tyre change");
            BackFromGrid();Change(Page.Cup);FocusCup(12);yield return Expose("Cup-Card",60);
        }
    }
}
