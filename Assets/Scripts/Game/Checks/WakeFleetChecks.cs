using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Re-use ONE trajectory and ONE lighting state for every shell.
        // Only the parked replay is rebound. The real drive, profile, replay
        // and physics are never modified by the diagnostic substitutions.
        IEnumerator WakeFleetChecks(bool wet){
            if(!Pilot.Trial||!inspecting||!ReplayView)throw new InvalidOperationException();
            var original=cars[0];var entry=race.field[0];var recording=tape;
            var smoke=GameObject.Find("Tyre haze and verge dust")?.GetComponent<MeshRenderer>();
            bool spray=effects.spray.enabled;
            bool meter=rig.film.fixedMeter;
            Verify(wet||smoke,"smoke emitter for fleet comparison");
            if(!wet&&!smoke)yield break;
            rig.film.fixedMeter=true;
            FramePacer.Set(-1);pilot.quality=3;rig.SetQuality(3);
            pilot.antialiasing=EdgeResolve.Hardware;pilot.speedBlur=false;ApplySampling();
            captureVideo=true;inspectionDt=1f/60;
            SetAngle(Viewpoint.Free);
            float at=wet?24.33f:3.59f;
            Scrub(at);director.PhotoDefault();director.azimuth=147;director.elevation=5.8f;
            director.zoom=1.14f;
            int first=Mathf.Max(0,(int)(at*Replay.frames)-85),lastFrame=(int)(at*Replay.frames)+2;
            var end=new WaitForEndOfFrame();
            int w=Screen.width*4/5,h=Screen.height*3/4,x=(Screen.width-w)/2,y=(Screen.height-h)/2;
            var crop=new Texture2D(w,h,TextureFormat.RGB24,false);
            var source=CarPose.Static(entry.car.spec.model);
            int tested=0;
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"wakes.csv"));
            log.WriteLine("car,sample,wake,screenX,screenY,diameter,depth,mmPerPx,bands");
            try{
                tape=recording.Protect();
                original.root.SetActive(false);
                for(int id=0;id<Model.All.Length;id++){
                    if(!IncludeTestModel(id))continue;
                    var t=Setup.Factory(id);
                    var vehicle=new Vehicle(race.road,t,pilot.aids);
                    var spec=vehicle.spec;var m=spec.model;
                    race.field[0]=new Entrant(0,entry.name,vehicle,1);
                    using var shell=new RoadCar(transform,t,true,false,wet?1:0);
                    shell.LoadDetails();shell.Register(Registration.ForCar(pilot.card,id,0));
                    cars[0]=shell;
                    var height=CarPose.Static(m).heights-source.heights;
                    for(int j=first;j<=lastFrame;j++){
                        int k=j*recording.cars;
                        var key=recording.samples[k];var p=key.pose;
                        p.heights+=height;
                        tape.samples[k]=new Motion(p,key.station,key.pit,key.serviceLane);
                    }
                    bool valid=shell.wheelhouse;
                    bool fitted=shell.wheelhouse.enabled;
                    Vector3 fixedEye=default;
                    foreach(string layer in new[]{"Full","LinerOff","Bare","AirOff","Repeat"}){
                        bool noAir=layer=="Bare"||layer=="AirOff";
                        shell.wheelhouse.enabled=fitted&&layer!="LinerOff"&&layer!="Bare";
                        if(wet)effects.spray.enabled=!noAir;
                        else smoke.forceRenderingOff=noAir;
                        director.Cut();
                        yield return WaitFrames(layer=="Full"?7:4);
                        yield return end;
                        var cam=rig.camera;
                        var p=shell.pose;
                        var axle=p.center+p.Heading*new Vector3(spec.fit.trackR*.5f,0,-m.wheelbase*.5f);
                        axle.y=p.heights.w;
                        var px=cam.WorldToScreenPoint(axle);
                        float mm=2000*px.z*Mathf.Tan(.5f*Mathf.Deg2Rad*cam.fieldOfView)/Screen.height;
                        float radius=m.radiusR*1000/mm;
                        if(layer=="Full")fixedEye=cam.transform.position;
                        int wake=wet?effects.spray.wakes:effects.haze.Volumes;
                        valid&=px.z>0&&px.x>x&&px.x<x+w&&px.y>y&&px.y<y+h&&
                            (cam.transform.position-fixedEye).sqrMagnitude<1e-5f&&(noAir||wake>0);
                        log.WriteLine(FormattableString.Invariant($"{m.file},{layer},{wake},{px.x-x:F2},{h-px.y+y:F2},{2*radius:F2},{px.z:F3},{mm:F3},{shell.DrawnMesh}"));
                        crop.ReadPixels(new Rect(x,y,w,h),0,0,false);
                        File.WriteAllBytes(Path.Combine(inspectionOutput,m.file+"-"+layer+".png"),crop.EncodeToPNG());
                    }
                    Verify(valid,"fixed rear-axle and layer pairs "+m.file);
                    log.Flush();
                    shell.root.SetActive(false);tested++;
                }
                Verify(tested>0,"wake fleet "+tested+" models");
            }finally{
                VFX.Drop(crop);
                tape=recording;cars[0]=original;race.field[0]=entry;original.root.SetActive(true);
                if(smoke)smoke.forceRenderingOff=false;
                effects.spray.enabled=spray;rig.film.fixedMeter=meter;
                rig.FocusCar(original);captureVideo=false;director.Cut();
            }
            yield return null;
        }
    }
}
