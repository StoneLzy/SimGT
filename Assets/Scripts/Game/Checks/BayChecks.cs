using System.Collections;
using UnityEngine;
namespace SimGT
{
    public sealed partial class RoadCar
    {
        internal bool RimFit(int id){
            if(setup.rims!=id)return false;
            if(id==0)return fromWorks.Count>0&&fromWorks.TrueForAll(a=>a.activeSelf)&&spokes.TrueForAll(a=>!a.gameObject.activeSelf);
            if(!fromWorks.TrueForAll(a=>!a.activeSelf)||rimCentres==null||rimCentres.Length!=4)return false;
            for(int j=0;j<3;j++){
                if(!designs[id-1,j]||designs[id-1,j].vertexCount<80)return false;
                if(j>0&&designs[id-1,j].vertexCount>=designs[id-1,j-1].vertexCount)return false;
            }
            foreach(var tr in rimCentres)if(!tr.gameObject.activeSelf||tr.sharedMesh!=designs[id-1,Mathf.Max(0,applied.wheel-1)])return false;
            return true;
        }
    }
    public sealed partial class ClubGame
    {
        IEnumerator WheelCatalogueChecks(){
            if(!Pilot.Trial)yield break;
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);
            ChangeCar(5);Change(Page.Parts);ChangePart(5);rotate=false;
            yield return WaitFrames(42);
            for(int j=0;j<WheelDesign.All.Length;j++){
                var a=bench.Edit.Copy();
                a.rims=j;a.rimPaint=1;a.SelectArches(1);a.SelectStrut(1);
                bench.Set(a);
                director.azimuth=76;director.elevation=6;director.radius=3.71f;
                yield return Expose("Circle-"+j,15);
                Verify(display.RimFit(j)&&spec.setup.rims==j,"fitted wheel "+j);
            }
            ChangePart(4);var t=bench.Edit.Copy();
            t.skirts=2;t.diffuser=2;t.wing=2;t.splitter=2;
            bench.Set(t);director.azimuth=145;director.elevation=5;director.radius=7.6f;
            yield return Expose("Aero",20);
            Verify(spec.setup.diffuser==2&&spec.setup.BodyOptions==169,"independent rear aero and hardtop bits");
            CloseWorkshop();yield return WaitFrames(5);
        }
        IEnumerator BayChecks(){
            if(!Pilot.Trial)yield break;
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);
            ChangeCar(5);Change(Page.Parts);ChangePart(5);rotate=false;
            var kit=bench.Edit.Copy();kit.SelectArches(3);kit.SelectStrut(2);kit.rims=2;
            bench.Set(kit);yield return WaitFrames(45);
            var cam=rig.camera;
            bool safe=true;float minGap=9,maxAngle=0;
            foreach(int lens in new[]{1,0,2}){
                ChangePart(lens==1?5:lens==0?4:9);
                director.radius=lens==2?12.61f:3.11f;
                director.elevation=lens==1?3:lens==2?31.5f:7.8f;
                director.azimuth=0;director.Studio(display,.177f,0,false,false);
                yield return WaitFrames(5);
                for(int az=0;az<360;az+=5){
                    director.azimuth=az;
                    director.Studio(display,.177f,0,false,false);
                    var eye=cam.transform.position;
                    var local=display.hull.InverseTransformPoint(eye);
                    float gap=Mathf.Sqrt(display.MotionBounds.SqrDistance(local));
                    minGap=Mathf.Min(minGap,gap);
                    safe&=gap>1.41f&&eye.y>.05f;
                    var axis=cam.transform.forward;
                    var target=new Vector3(0,.692f,Current.BumperBias)+director.feature;
                    maxAngle=Mathf.Max(maxAngle,Vector3.Angle(target-eye,axis));
                    if(az%90==0||az==225)yield return Expose("Spin-"+lens+"-"+az,4);
                }
            }
            Verify(safe&&maxAngle<2.2f,$"216 studio views clear of car, min gap {minGap:F2}, max framing drift {maxAngle:F2}");
            ChangePart(7);
            for(int i=0;i<5;i++)kit.AddMark(Mark.New(i,Stencil.Plate,30+i,0xebd49b));
            bench.Set(kit);OpenMarks(kit);
            for(int j=0;j<5;j++){
                SelectMark(kit,j);yield return Expose("Plane-"+j,12);
                Verify(cam.orthographic&&cam.cullingMask==VFX.CarMask&&cam.clearFlags==CameraClearFlags.SolidColor,
                    "paint isolated from set "+j);
            }
            DeskChange(Desk.None);yield return WaitFrames(8);
            Verify(!cam.orthographic&&cam.cullingMask==VFX.AllMask&&cam.clearFlags==CameraClearFlags.Skybox,
                "regular perspective restored");
            CloseWorkshop();yield return WaitFrames(5);
        }
    }
}
