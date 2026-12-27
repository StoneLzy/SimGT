using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // A stock run and another with changed alignment for each model.
        // The four rim styles share their second recording so the wheel
        // geometry is the only variable between them. No image capture.
        IEnumerator FleetRollChecks(){
            FramePacer.Set(-1);
            const int course=12;
            using var csv=new StreamWriter(Path.Combine(inspectionOutput,"fleet.csv"));
            csv.WriteLine("model,course,fit,phase,start_s,wheel_samples,speed_kmh,steer_deg,bank_deg,hub_mm,tyre_mm,rim_mm,axle_deg,upright_deg,caliper_deg,disc_deg,hub_contact_mm,rotation_deg,rate_error_deg,sign_checks,reversed,tiers,switches,binding_errors,pass");
            for(int k=0;k<Model.All.Length;k++){
                var setup=Setup.Factory(k);
                using(var actor=new RoadCar(transform,setup,false)){
                    actor.LoadDetails();
                    for(int run=0;run<2;run++){
                        if(run==1){
                            setup.rims=1;setup.camberF=32;setup.camberR=24;
                            setup.toeF=-8;setup.toeR=13;setup.ride=-12;
                        }
                        var drive=new Session(courses[course],setup,new Assists(),Discipline.Sprint,Sky.Day,3,3,true,1,DayPart.Morning);
                        var film=new Replay(drive);
                        for(int j=0;j<240*42;j++){drive.StepOnce(default);film.Record(drive);}
                        // A low-powered car may still be releasing its clutch
                        // at 0.95 s. Centre the launch on the first 8 km/h.
                        float launch=.35f;
                        while(launch<film.End-.45f&&film.At(launch,0).pose.speed*3.6f<8)launch+=.025f;
                        float fast=0,bend=0,maxV=0,load=0;
                        for(float s=3;s<film.End-.45f;s+=.05f){
                            var p=film.At(s,0).pose;
                            if(p.speed>maxV){maxV=p.speed;fast=s;}
                            float g=Mathf.Abs(p.wheelTurn.x+p.wheelTurn.y)*p.speed*p.speed;
                            if(g>load&&p.speed>10){load=g;bend=s;}
                        }
                        Verify(fast>0&&bend>0&&launch<film.End-.45f,$"rolling trace {actor.model.file} run={run} peak={maxV:F2} turn={load:F2}");
                        for(int fit=run;fit<=(run==0?0:4);fit++){
                            setup.rims=fit;
                            actor.SelectMesh(true,Vector3.zero,1100);
                            actor.Fit(setup);actor.Pose(CarPose.Static(actor.model));
                            var gauges=new WheelProbe[4];
                            for(int i=0;i<4;i++)gauges[i]=new WheelProbe(actor,i);
                            foreach(var (phase,start) in new[]{("Launch",launch-.35f),("Fast",fast-.35f),("Turn",bend-.35f)}){
                                bool valid=ProbeFleetWindow(csv,actor,gauges,film,Tracks.Code[course],fit,phase,start);
                                Verify(valid,$"fleet {actor.model.file} fit={fit} {phase}");
                            }
                        }
                        csv.Flush();
                    }
                }
                yield return null;
                if(k%8==7)yield return Resources.UnloadUnusedAssets();
            }
        }

        // 120 Hz keeps normal road speeds under half a revolution per
        // sample. Unwrap driven wheelspin using the recorded angular rate.
        // Validate rotation about the upright in addition to the visible
        // wheel's centre. Inspect the primary and mirror bindings in motion.
        static bool ProbeFleetWindow(StreamWriter csv,RoadCar actor,WheelProbe[] gauges,Replay film,string course,int fit,string phase,float start){
            const int half=42,hz=120;
            var model=actor.model;
            Vector3 worst=default;
            float peak=0,steer=0,bank=0,axle=0,upright=0,disc=0,caliper=0,contact=0,rotation=0,rateError=0;
            int tested=0,reverse=0,mask=0,changes=0,errors=0,prevBand=-1;
            CarPose last=default;
            var localUp=new Vector3[4];
            for(int frame=0;frame<=2*half;frame++){
                var p=film.At(start+frame/(float)hz,0).pose;
                actor.Pose(p);
                float distance=.85f+.475f*(half-Math.Abs(half-frame));
                var eye=actor.hull.TransformPoint(new Vector3(.5f*model.width+distance,.45f*model.height,model.BumperBias));
                actor.SelectMesh(false,eye,1100);
                int active=actor.LensBands;
                int band=(active>>4)&3;
                mask|=1<<band;
                if(frame>0&&band!=prevBand)changes++;
                prevBand=band;
                if(frame%14==0){
                    actor.CaptureMesh(eye,35);
                    if(actor.DrawnBands!=255||actor.LensBands!=active||!actor.BindingsCorrect())errors++;
                    actor.PrimaryMesh();
                }
                if(actor.DrawnBands!=active||!actor.BindingsCorrect())errors++;

                // Recover the road frame directly from four sampled heights.
                // Incline, bank and steering rotate the wheel's tangent.
                // Camber and body roll only affect the tilt of its axle.
                float leftRightF=(p.heights.y-p.heights.x)/model.trackF;
                float leftRightR=(p.heights.w-p.heights.z)/model.trackR;
                float tilt=.5f*(leftRightF+leftRightR);
                float slope=(.5f*(p.heights.x+p.heights.y-p.heights.z-p.heights.w)+model.radiusR-model.radiusF)/model.wheelbase;
                Vector3 normal=(Vector3.up-slope*p.Forward-tilt*p.Right).normalized;
                Vector3 fwd=(p.Forward+slope*Vector3.up).normalized;
                Vector3 right=Vector3.Cross(normal,fwd).normalized;
                peak=Mathf.Max(peak,p.speed*3.6f);bank=Mathf.Max(bank,Mathf.Abs(Mathf.Atan(tilt))*Mathf.Rad2Deg);
                for(int i=0;i<4;i++){
                    var roll=actor.rollers[i];var hub=actor.hubs[i];
                    float offset=gauges[i].Observe(actor,i,out var tyre,out var rim,out float axis,out float fixedError,out float discError);
                    worst=Vector3.Max(worst,new Vector3(offset,tyre.magnitude,rim.magnitude));
                    axle=Mathf.Max(axle,axis);
                    disc=Mathf.Max(disc,discError);caliper=Mathf.Max(caliper,fixedError);
                    float turn=p.wheelTurn[i];
                    steer=Mathf.Max(steer,Mathf.Abs(turn)*Mathf.Rad2Deg);
                    var tangent=fwd*Mathf.Cos(turn)+right*Mathf.Sin(turn);
                    upright=Mathf.Max(upright,(hub.forward-tangent).magnitude*Mathf.Rad2Deg);
                    float radius=i<2?model.radiusF:model.radiusR;
                    float track=i<2?model.trackF:model.trackR;
                    float lateral=track*(i%2==0?-.5f:.5f);
                    var patch=p.center+right*lateral+p.Forward*(model.wheelbase*(i<2?.5f:-.5f));
                    patch.y=p.heights[i]-radius+(i<2?leftRightF:leftRightR)*lateral*(Vector3.Dot(right,p.Right)-1);
                    var expected=patch+normal*(radius+.096f*p.lift);
                    contact=Mathf.Max(contact,(expected-hub.position).magnitude*1000);
                    var axisUp=roll.localRotation*Vector3.up;
                    if(frame>0){
                        // SignedAngle loses precision for very small steps.
                        float angle=Mathf.Atan2(Vector3.Cross(localUp[i],axisUp).x,Vector3.Dot(localUp[i],axisUp));
                        float estimate=.5f*(p.wheelRate[i]+last.wheelRate[i])/hz;
                        float delta=SMath.WrapAngle(angle-estimate);
                        float error=SMath.WrapAngle(angle-(p.wheelSpin[i]-last.wheelSpin[i]));
                        rateError=Mathf.Max(rateError,Mathf.Abs(delta)*Mathf.Rad2Deg);
                        rotation=Mathf.Max(rotation,Mathf.Abs(error)*Mathf.Rad2Deg);
                        if(Mathf.Abs(estimate)>.025f){
                            tested++;
                            // Both the stored rate and its interpolation
                            // could be inverted. Independently check the
                            // direction of chassis travel on the straights.
                            float arc=estimate+delta;
                            float travel=Vector3.Dot(p.center-last.center,hub.forward);
                            bool cruising=phase=="Fast"&&p.speed>10&&travel>.02f;
                            if(estimate*arc<=0||cruising&&arc<0)reverse++;
                        }
                    }
                    localUp[i]=axisUp;
                }
                last=p;
            }
            bool pass=worst.x<.02f&&worst.y<.5f&&worst.z<.65f&&axle<.002f&&upright<.002f&&
                disc<.002f&&caliper<.002f&&contact<.35f&&rotation<.002f&&tested>0&&reverse==0&&
                mask==15&&changes==6&&errors==0;
            csv.WriteLine(FormattableString.Invariant($"{model.file},{course},{fit},{phase},{start:F5},{4*(2*half+1)},{peak:F3},{steer:F4},{bank:F4},{worst.x:F6},{worst.y:F6},{worst.z:F6},{axle:F6},{upright:F6},{caliper:F6},{disc:F6},{contact:F6},{rotation:F6},{rateError:F5},{tested},{reverse},{mask},{changes},{errors},{pass}"));
            return pass;
        }
    }
}
