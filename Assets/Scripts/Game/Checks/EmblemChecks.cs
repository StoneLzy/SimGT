using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class RoadCar
    {
        internal void InspectFittings(bool visible){
            ShowEmblems(visible);
            if(!fixedDish)return;
            Mesh requested=visible?formedDish:originalDish;
            if(fixedDish.sharedMesh!=requested)fixedDish.sharedMesh=requested;
        }
        internal bool GlassMounted=>fixedDish&&formedDish!=originalDish&&fixedDish.sharedMesh==formedDish;
        internal bool FittingsMounted(bool lift){
            return lift?retainer&&retainer.enabled==(lampTravel>.02f)&&lamps.Count>0&&retainer.transform.parent==lamps[0]&&
                retainer.transform.localPosition.sqrMagnitude<1e-8f&&retainer.transform.localRotation==Quaternion.identity:
                emblems&&emblems.enabled&&emblems.transform.parent==hull;
        }
        internal bool FittingsDistance(){
            CaptureMesh(hull.position+Vector3.forward*160,678);
            bool hidden=(!emblems||!emblems.enabled)&&(!retainer||!retainer.enabled);
            PrimaryMesh();
            return hidden&&(!emblems||emblems.enabled)&&(!retainer||retainer.enabled);
        }
    }

    public sealed partial class ClubGame
    {
        Vector3 stampTarget;
        bool stampVisible;
        void InspectEmblem(){
            if(stampTarget==default)InspectHinge();
            else{
                var c=display.hull.TransformPoint(stampTarget);
                var camera=rig.camera;
                camera.transform.position=c+new Vector3(.081f,.042f,Mathf.Sign(c.z)*.6f);
                camera.transform.LookAt(c);
                camera.ResetProjectionMatrix();camera.fieldOfView=16;
                rig.film.aperture=0;
            }
            display.InspectFittings(stampVisible);
        }

        IEnumerator CompareFittings(string title){
            foreach(bool on in new[]{false,true}){
                stampVisible=on;
                rig.film.edges.Cut();
                yield return Expose(title+(on?"-formed":"-stock"),9);
            }
        }

        IEnumerator EmblemChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);rig.film.fixedMeter=true;
            detailFrom=Page.Garage;Change(Page.Showcase);
            hidden=true;rotate=false;garageSlide=0;stampVisible=true;
            for(int i=0;i<Model.All.Length;i++){
                string name=Model.All[i].file;
                bool lift=MotorPool.Retractable(i);
                if(name=="AMGGT"||name=="AMGGT3"){
                    if(!IncludeTestModel(i))continue;
                    stampVisible=true;
                    stampTarget=name=="AMGGT"?new Vector3(0,.462f,2.213f):new Vector3(0,.406f,2.217f);
                    ChangeCar(i);director.Cut();
                    yield return WaitFrames(6);
                    Verify(display.FittingsMounted(false),name+" grille casting");
                    Verify(display.FittingsDistance(),name+" fittings culling and restoration");
                    yield return CompareFittings(name+"-stamp");
                    if(name=="AMGGT"){
                        stampTarget=new Vector3(0,.814f,-2.243f);
                        yield return CompareFittings(name+"-rear");
                    }
                    continue;
                }
                if(!(lift||name=="Corolla"||name=="Golf")||!IncludeTestModel(i))continue;
                ChangeCar(i);director.Cut();inspectionLamp=1;lampSide=3;
                stampTarget=default;
                yield return WaitFrames(6);
                Verify(display.FittingsMounted(lift),name+" retainer registration");
                if(!lift)Verify(display.GlassMounted,name+" separate moulded caps");
                Verify(display.FittingsDistance(),name+" fittings culling and restoration");
                yield return CompareFittings(name+"-lens");
                if(lift){
                    lampSide=5;
                    foreach(int travel in new[]{5,0}){
                        inspectionLamp=.1f*travel;
                        rig.film.edges.Cut();
                        yield return Expose(name+"-travel-"+travel,6);
                        Verify(display.FittingsMounted(true)&&display.Beam<.01f,name+" closed housing and beam "+travel);
                    }
                }
                stampTarget=name switch{
                    "Trueno"=>new Vector3(0,.497f,2.034f),
                    "NSX"=>new Vector3(0,.746f,-2.155f),
                    "MR2"=>new Vector3(0,.699f,-2.019f),
                    "Savanna"=>new Vector3(-.287f,.548f,2.114f),
                    _=>default};
                if(stampTarget==default)continue;
                Verify(display.FittingsMounted(false),name+" factory nameplate");
                yield return CompareFittings(name+"-stamp");
                if(name=="Trueno"){
                    stampTarget=new Vector3(0,.802f,-2.059f);
                    yield return CompareFittings(name+"-rear");
                }
            }
            rig.film.fixedMeter=false;
        }
    }
}
