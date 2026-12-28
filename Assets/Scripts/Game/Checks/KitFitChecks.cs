using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Three independent contact gauges in the wheel's local frame.
        // Raw ranges include the polygon chords and any moulded markings.
        // Fourier peaks separate axis and oval errors from those features.
        static void ContactScan(StreamWriter file,RoadCar car,int i){
            var pair=Gauges(car,i);
            var brake=new Runout();
            var upright=car.hubs[i];
            foreach(var part in upright.GetComponentsInChildren<MeshFilter>()){
                if(part.transform.parent.name!="Brake assembly"||!part.sharedMesh||!part.sharedMesh.isReadable)continue;
                var m=upright.worldToLocalMatrix*part.transform.localToWorldMatrix;
                foreach(var v in part.sharedMesh.vertices)brake.cloud.Add(m.MultiplyPoint3x4(v));
            }
            void Scan(string name,Runout points){
                const int samples=180;
                float minR=float.MaxValue,maxR=float.MinValue,minA=float.MaxValue,maxA=float.MinValue;
                Vector2 eccentric=default,axial=default,oval=default;
                float width=upright.localScale.x;
                for(int t=0;t<samples;t++){
                    float phase=t*(2*Mathf.PI/samples);
                    Vector2 d=new Vector2(Mathf.Cos(phase),Mathf.Sin(phase));
                    float h=-100,a=-100,b=-100;
                    foreach(var v in points.cloud){
                        float r=d.x*v.y+d.y*v.z;
                        h=Mathf.Max(h,r);
                        a=Mathf.Max(a,.59f*r+width*v.x);b=Mathf.Max(b,.59f*r-width*v.x);
                    }
                    float mid=.5f*(a-b);
                    minR=Mathf.Min(minR,h);maxR=Mathf.Max(maxR,h);
                    minA=Mathf.Min(minA,mid);maxA=Mathf.Max(maxA,mid);
                    eccentric+=d*h;axial+=d*mid;oval+=new Vector2(Mathf.Cos(2*phase),Mathf.Sin(2*phase))*h;
                }
                const float mm=4000f/samples;
                file.WriteLine(FormattableString.Invariant($"{car.model.file},{car.setup.rims},{i},{name},{points.cloud.Count},{width:F5},{eccentric.magnitude*mm:F5},{axial.magnitude*mm:F5},{oval.magnitude*mm:F5},{(maxR-minR)*1000:F5},{(maxA-minA)*1000:F5}"));
            }
            Scan("Tyre",pair[0]);Scan("Rim",pair[1]);Scan("Rotor",brake);
        }

        // Hold both the upright and spring fixed while completing two
        // revolutions, one forward and one in reverse. Then independently
        // add left/right steering lock, suspension travel and body roll.
        static bool CheckStance(StreamWriter file,RoadCar car,Setup a,int scenario){
            var m=car.model;var fit=new BodyFit(a);
            var p=CarPose.Static(m);
            p.yaw=.217f;
            var probes=new WheelProbe[4];
            bool reverse=scenario==1,loaded=scenario==2;
            float shift=0,hub=0,camber=0,spin=0,disc=0,caliper=0,tyre=0,rim=0,axis=0,track=0;
            var before=new Vector3[4];
            var rest=new Vector3[4];
            int signs=0,flipped=0;
            const int n=36;
            for(int frame=0;frame<=n;frame++){
                float arc=2*Mathf.PI*frame/n;
                float load=loaded?Mathf.Sin(arc):0;
                float turn=loaded?load*.535f:reverse?.39f:0;
                p.wheelTurn=new Vector4(turn,turn*.92f,.0027f,-.0027f);
                p.travel=load*new Vector4(fit.bumpF,-fit.bumpF,-fit.bumpR,fit.bumpR);
                p.roll=load*.043f;p.wheelSpin=Vector4.one*(reverse?-arc:arc);
                car.Pose(p);
                for(int i=0;i<4;i++){
                    var upright=car.hubs[i];var roll=car.rollers[i];
                    if(frame==0){probes[i]=new WheelProbe(car,i);rest[i]=upright.position;}
                    float offset=probes[i].Observe(car,i,out var t,out var r,out float e,out float fixedError,out float discError);
                    axis=Mathf.Max(axis,e);caliper=Mathf.Max(caliper,fixedError);disc=Mathf.Max(disc,discError);
                    shift=Mathf.Max(shift,(upright.position-rest[i]).magnitude*1000);hub=Mathf.Max(hub,offset);
                    tyre=Mathf.Max(tyre,2*t.magnitude);rim=Mathf.Max(rim,2*r.magnitude);
                    float dir=i%2==0?-1:1;
                    float expected=dir*((i<2?a.camberF:a.camberR)*.1f+p.travel[i]*13f)+.55f*Mathf.Atan(p.roll)*Mathf.Rad2Deg;
                    float angle=Mathf.Asin(Mathf.Clamp(upright.right.y,-1,1))*Mathf.Rad2Deg;
                    camber=Mathf.Max(camber,Mathf.Abs(angle-expected));
                    float lateral=Vector3.Dot(upright.position-p.center,p.Right);
                    track=Mathf.Max(track,Mathf.Abs(2*lateral-dir*(i<2?fit.trackF:fit.trackR))*1000);
                    var now=upright.InverseTransformDirection(roll.up);
                    if(frame!=0){
                        float actual=Vector3.SignedAngle(before[i],now,Vector3.right);
                        float delta=(reverse?-360f:360f)/n;
                        if(delta*actual<=0)flipped++;
                        spin=Mathf.Max(spin,Mathf.Abs(actual-delta));signs++;
                    }
                    before[i]=now;
                }
            }
            bool valid=signs==4*n&&flipped==0&&shift<.02f&&hub<.02f&&axis<.002f&&camber<.002f&&
                track<.02f&&disc<.002f&&caliper<.002f&&spin<.004f&&tyre<1&&rim<1.3f;
            string phase=loaded?"Loaded":reverse?"ReverseTurn":"Fixed";
            file.WriteLine(FormattableString.Invariant($"{m.file},{a.rims},{phase},{a.camberF*.1f:F1},{a.camberR*.1f:F1},{a.ride},{a.arches},{shift:F5},{track:F5},{hub:F5},{axis:F5},{camber:F5},{spin:F5},{disc:F5},{caliper:F5},{tyre:F5},{rim:F5},{signs},{flipped},{valid}"));
            return valid;
        }

        IEnumerator KitFitChecks(){
            FramePacer.Set(-1);
            pilot.quality=3;rig.SetQuality(3);rig.film.fixedMeter=true;
            pilot.speedBlur=false;pilot.exposure=100;
            Change(Page.Showcase);detailFrom=Page.Dealer;rotate=false;hidden=true;garageSlide=0;
            using var kit=new StreamWriter(Path.Combine(inspectionOutput,"aero.csv"));
            using var roll=new StreamWriter(Path.Combine(inspectionOutput,"stance.csv"));
            using var gauge=new StreamWriter(Path.Combine(inspectionOutput,"runout.csv"));
            kit.WriteLine("model,splitter,skirts,diffuser,expected_triangles,draw_triangles,submeshes,same_after_lod,pass");
            roll.WriteLine("model,rims,phase,front_deg,rear_deg,ride_mm,arches,upright_shift_mm,track_mm,axle_shift_mm,axis_deg,camber_error_deg,spin_error_deg,rotor_deg,caliper_deg,tyre_centre_pp_mm,rim_centre_pp_mm,sign_checks,flipped,pass");
            gauge.WriteLine("model,rims,wheel,part,points,width_ratio,radial_1_pp_mm,axial_1_pp_mm,radial_2_pp_mm,radial_range_mm,axial_range_mm");
            var package=VFX.Package("RoadKits");
            for(int id=0;id<Model.All.Length;id++){
                ChangeCar(id);
                var m=display.model;
                var a=Setup.Factory(id);
                display.LoadDetails();
                var triangles=new int[7];
                string prefix=m.file+"-";
                foreach(var part in package.parts){
                    if(!part.name.StartsWith(prefix,StringComparison.Ordinal))continue;
                    triangles[part.name[prefix.Length]-'0']=(int)part.mesh.GetIndexCount(0)/3;
                }
                int found=0;
                foreach(int x in triangles)if(x>0)found++;
                Verify(found==6,"aero options "+m.file);
                var filter=display.lip.GetComponent<MeshFilter>();
                for(int code=0;code<27;code++){
                    a.splitter=code%3;a.skirts=(code/3)%3;a.diffuser=code/9;
                    display.Fit(a);
                    var mesh=filter.sharedMesh;
                    int count=triangles[a.splitter]+(a.skirts>0?triangles[a.skirts+2]:0)+(a.diffuser>0?triangles[a.diffuser+4]:0);
                    bool show=display.lip.gameObject.activeSelf;
                    int drawn=show&&mesh?(int)mesh.GetIndexCount(0)/3:0;
                    int passes=show&&mesh?mesh.subMeshCount:0;
                    display.CaptureMesh(Vector3.right*21,55);
                    bool same=mesh==filter.sharedMesh;
                    display.PrimaryMesh();same&=mesh==filter.sharedMesh;
                    bool pass=drawn==count&&show==(code>0)&&passes==(show?1:0)&&same;
                    kit.WriteLine($"{m.file},{a.splitter},{a.skirts},{a.diffuser},{count},{drawn},{passes},{same},{pass}");
                    Verify(pass,"aero slot "+m.file+"/"+code);
                }
                display.SelectMesh(true,Vector3.zero,1100);
                a.SelectStrut(2);a.SelectArches(0);
                for(int style=0;style<WheelDesign.All.Length;style++){
                    // Every design uses one shared centre. Test all styles
                    // on the first model, each car with its own and one
                    // aftermarket style, rotating designs across the fleet.
                    if(id!=0&&style!=0&&style!=1+id%(WheelDesign.All.Length-1))continue;
                    a.rims=style;
                    for(int pass=0;pass<3;pass++){
                        if(pass==0){a.SelectStrut(2);a.SelectArches(0);}
                        if(pass==1){
                            a.SelectArches(3);a.sectionF=a.MaxSection(true);a.sectionR=a.MaxSection(false);
                            a.seatF=a.MaxSeat(true);a.seatR=a.MaxSeat(false);
                            a.ride=a.MinRide;a.camberF=a.camberR=a.MaxCamber;
                        }
                        display.Fit(a);display.Pose(CarPose.Static(m));
                        if(pass==0)for(int i=0;i<4;i++)ContactScan(gauge,display,i);
                        Verify(CheckStance(roll,display,a,pass),"stance "+m.file+"/"+style+"/"+pass);
                    }
                }
                a.SelectStrut(2);a.SelectArches(3);
                a.rims=0;display.Fit(a);display.Pose(CarPose.Static(m));
                if(IncludeTestModel(id)){
                    director.radius=6.85f;director.elevation=6;
                    director.azimuth=37;director.Cut();
                    yield return Expose("Stance-"+m.file+"-OEM",10);
                    a.rims=1+id%(WheelDesign.All.Length-1);
                    display.Fit(a);display.Pose(CarPose.Static(m));
                    director.azimuth=-146;director.Cut();
                    yield return Expose("Stance-"+m.file+"-Rear",10);
                }
                roll.Flush();gauge.Flush();kit.Flush();
                yield return null;
                if(id%6==5)yield return Resources.UnloadUnusedAssets();
            }
            rig.film.fixedMeter=false;
        }
    }
}
