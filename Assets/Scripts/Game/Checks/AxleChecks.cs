using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Sweep a contact gauge around the actual Unity wheel meshes. Pair
        // two opposing diagonal feelers to separate radial eccentricity from
        // axial wobble. Report peak-to-peak harmonics, not a single AABB.
        sealed class Runout {
            public readonly List<Vector3> cloud=new();
            public Vector3 Measure(){
                const int count=72;
                Vector2 vertical=default,side=default,oval=default;
                if(cloud.Count==0)return Vector3.zero;
                for(int t=0;t<count;t++){
                    float a=t*(2*Mathf.PI/count);
                    Vector2 axis=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                    float crown=-100,l=-100,r=-100;
                    foreach(var v in cloud){
                        float h=axis.x*v.y+axis.y*v.z;
                        crown=Mathf.Max(crown,h);
                        l=Mathf.Max(l,.59f*h-v.x);
                        r=Mathf.Max(r,.59f*h+v.x);
                    }
                    vertical+=axis*crown;
                    side+=axis*(.5f*(r-l));
                    oval+=new Vector2(Mathf.Cos(2*a),Mathf.Sin(2*a))*crown;
                }
                return new Vector3(vertical.magnitude,side.magnitude,oval.magnitude)*(4000f/count);
            }
        }
        static Runout[] Gauges(RoadCar car,int i){
            var data=new[]{new Runout(),new Runout()};
            var origin=car.rollers[i];
            foreach(var part in origin.GetComponentsInChildren<MeshFilter>()){
                if(!part.gameObject.activeSelf||!part.sharedMesh||!part.sharedMesh.isReadable)continue;
                string label=part.name;
                int group=label.Contains("Rubber")||label.EndsWith("Tyre",StringComparison.Ordinal)?0:label.Contains("Rim")?1:-1;
                if(group<0)continue;
                Matrix4x4 m=origin.worldToLocalMatrix*part.transform.localToWorldMatrix;
                foreach(var p in part.sharedMesh.vertices)data[group].cloud.Add(m.MultiplyPoint3x4(p));
            }
            return data;
        }
        IEnumerator AxleChecks(){
            FramePacer.Set(-1);rig.film.fixedMeter=true;
            pilot.speedBlur=false;pilot.exposure=100;
            Change(Page.Showcase);detailFrom=Page.Dealer;rotate=false;hidden=true;garageSlide=0;
            using var csv=new StreamWriter(Path.Combine(inspectionOutput,"gauge.csv"));
            csv.WriteLine("car,fit,index,tire_n,tire_radial_mm,tire_side_mm,tire_oval_mm,rim_n,rim_radial_mm,rim_side_mm,rim_oval_mm,hub_shift_mm,axis_error_deg,bottom_error");
            var cam=rig.camera;
            Vector3 eye=default,focusPoint=default;
            void Align(Camera current){
                if(current!=cam)return;
                current.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focusPoint-eye,Vector3.up));
                current.fieldOfView=27;current.ResetProjectionMatrix();
            }
            int tested=0;
            for(int car=0;car<Model.All.Length;car++){
                ChangeCar(car);
                var setup=Setup.Factory(car);
                var model=Current;
                for(int fit=0;fit<=4;fit++){
                    setup.rims=fit;setup.camberF=setup.camberR=setup.toeF=setup.toeR=0;
                    display.Fit(setup);
                    var pose=CarPose.Static(model);display.Pose(pose);
                    var origin=new Vector3[4];var error=new Vector3[4];
                    for(int i=0;i<4;i++)origin[i]=display.hubs[i].position;
                    for(int tick=0;tick<72;tick++){
                        pose.wheelSpin=Vector4.one*(tick*Mathf.PI/36);display.Pose(pose);
                        for(int i=0;i<4;i++){
                            var hub=display.rollers[i];var normal=hub.right;
                            var fromBottom=hub.TransformDirection(Quaternion.AngleAxis(-tick*5,Vector3.right)*Vector3.down);
                            var sample=new Vector3(Vector3.Distance(origin[i],hub.position)*1000,
                                (normal-Vector3.right).magnitude*Mathf.Rad2Deg,
                                Mathf.Abs(1+Vector3.Dot(Vector3.Cross(normal,fromBottom),Vector3.forward)));
                            error[i]=Vector3.Max(error[i],sample);
                        }
                    }
                    pose.wheelSpin=default;display.Pose(pose);
                    for(int i=0;i<4;i++){
                        var readings=Gauges(display,i);
                        var a=readings[0].Measure();var b=readings[1].Measure();var e=error[i];
                        csv.WriteLine(FormattableString.Invariant($"{model.file},{fit},{i},{readings[0].cloud.Count},{a.x:F5},{a.y:F5},{a.z:F5},{readings[1].cloud.Count},{b.x:F5},{b.y:F5},{b.z:F5},{e.x:F6},{e.y:F6},{e.z:F6}"));
                        Verify(readings[0].cloud.Count>=32&&readings[1].cloud.Count>=32&&a.x<1&&a.y<1&&a.z<1&&e.x<.02f&&e.y<.001f&&e.z<.0001f,"rolling "+model.file+"/"+fit+"/"+i);
                        tested+=72;
                    }
                    if(fit!=0||!(model.file is "FD" or "E36" or "E30" or "Savanna" or "MR2"))continue;
                    var centre=display.hubs[0].position;
                    focusPoint=centre+new Vector3(-model.widthF*.5f,.02f,0);
                    eye=focusPoint+new Vector3(-.924f,.217f,1.592f);
                    director.azimuth=-39;director.elevation=6;director.radius=4;director.Cut();
                    Camera.onPreCull+=Align;
                    float angle=cam.fieldOfView;
                    try{
                        for(int j=0;j<8;j++){
                            pose.wheelSpin=Vector4.one*(Mathf.PI*j/4);display.Pose(pose);
                            yield return Expose(model.file+"-"+j,j==0?6:2);
                        }
                    }finally{Camera.onPreCull-=Align;cam.fieldOfView=angle;cam.ResetProjectionMatrix();}
                }
                yield return null;
                if((car+1)%8==0)yield return Resources.UnloadUnusedAssets();
            }
            Debug.Log("AXLE: "+tested+" rotation poses");rig.film.fixedMeter=false;
        }
    }
}
