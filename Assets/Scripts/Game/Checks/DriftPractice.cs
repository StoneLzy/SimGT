using System;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator SunRangeChecks(){
            var smoke=GameObject.Find("Tyre haze and verge dust").GetComponent<MeshRenderer>();
            DayPart old=plan.period;bool hiddenSmoke=smoke.forceRenderingOff;
            FramePacer.Set(-1);rig.film.fixedMeter=true;captureVideo=true;inspectionDt=1f/60;
            pilot.speedBlur=false;
            try{
                plan.period=DayPart.Morning;
                rig.Conditions(plan.course,Sky.Day,plan.period);
                director.PhotoDefault();director.azimuth=143;director.elevation=36;director.zoom=1.8f;
                SetAngle(Viewpoint.Free);Scrub(3.59f);
                smoke.forceRenderingOff=true;
                foreach(int tier in new[]{3,1}){
                    pilot.quality=tier;rig.SetQuality(tier);
                    foreach(int metres in new[]{30,72,91,110,145,163,181,202,225,269}){
                        director.rangeCheck=metres;
                        foreach(string pass in new[]{"Full","Wide","Static"}){
                            rig.baseShadowRange=pass=="Static";rig.rangeOnlyCheck=pass=="Wide";
                            director.Cut();yield return Expose($"Lens-{tier}-{metres:000}-{pass}",7);
                        }
                        var eye=rig.camera;
                        Verify(Mathf.Abs((eye.transform.position-cars[0].pose.center).magnitude-metres)<1.5f,
                            "constant size at "+metres+"m tier "+tier);
                    }
                }
            }finally{
                director.rangeCheck=0;rig.film.fixedMeter=false;captureVideo=false;plan.period=old;
                smoke.forceRenderingOff=hiddenSmoke;rig.baseShadowRange=rig.rangeOnlyCheck=false;
            }
        }
        IEnumerator SunMotion(){
            FramePacer.Set(-1);inspectionDt=1f/60;pilot.quality=3;rig.SetQuality(3);
            DayPart old=plan.period;
            try{
                foreach(var time in new[]{DayPart.Morning,DayPart.Noon,DayPart.Dusk}){
                    plan.period=time;rig.Conditions(plan.course,Sky.Day,time);
                    director.PhotoDefault();director.azimuth=142;director.elevation=23;director.zoom=1.92f;
                    SetAngle(Viewpoint.Free);
                    yield return Take("Arc-"+time,(int)Viewpoint.Free,.44f,421);
                }
            }finally{plan.period=old;}
        }
        // Hold one real pose while changing only solar time. Project a metre
        // of vertical object height onto the measured road, including banking.
        IEnumerator SunContactChecks(){
            var plume=GameObject.Find("Tyre haze and verge dust").GetComponent<MeshRenderer>();
            bool hiding=plume.forceRenderingOff;
            DayPart previous=plan.period;
            var car=cars[0];var eye=rig.camera;
            using var report=new System.IO.StreamWriter(System.IO.Path.Combine(inspectionOutput,"suncontact.csv"));
            report.WriteLine("frame,azimuth,elevation,localX,localZ,groundN,x0,y0,x1,y1,sunX,sunY,sunZ");
            var casters=car.root.GetComponentsInChildren<Renderer>(true);
            var modes=Array.ConvertAll(casters,r=>r.shadowCastingMode);
            rig.film.fixedMeter=true;FramePacer.Set(-1);captureVideo=true;inspectionDt=1f/60;
            pilot.quality=3;rig.SetQuality(3);
            try{
                foreach(var time in new[]{DayPart.Morning,DayPart.Noon,DayPart.Dusk}){
                    plan.period=time;rig.Conditions(plan.course,Sky.Day,time);
                    foreach(var (sec,name,side) in new[]{(3.59f,"Track",false),(3.59f,"High",true),(5.4f,"Turn",true)}){
                        string tag=time+"-"+name;
                        director.PhotoDefault();director.azimuth=146;director.elevation=31;director.zoom=1.49f;
                        SetAngle(side?Viewpoint.Free:Viewpoint.Trackside);Scrub(sec);
                        yield return WaitFrames(8);
                        foreach(string layer in new[]{"Full","Old","NoGrip","NoCast","Repeat"}){
                            rig.passTest=layer=="NoGrip"?"NoGrip":null;
                            plume.forceRenderingOff=true;
                            for(int i=0;i<casters.Length;i++)if(casters[i])casters[i].shadowCastingMode=layer=="NoCast"?
                                UnityEngine.Rendering.ShadowCastingMode.Off:modes[i];
                            Shader.SetGlobalFloat("_TrialRawContact",layer=="Old"?1:0);
                            director.Cut();yield return Expose(tag+"-"+layer,6);
                            if(layer!="Full")continue;
                            var p=car.pose;var g=car.groundGrade;
                            Vector3 n=(Vector3.up-g.x*p.Right-g.y*p.Forward).normalized;
                            Vector3 sun=Shader.GetGlobalVector("_SunDir");
                            var c=p.center;c.y=g.z;
                            float dot=Vector3.Dot(n,sun);
                            Vector3 ray=Vector3.up-sun*(n.y/Mathf.Max(.001f,dot));
                            Vector3 a=eye.WorldToScreenPoint(c),b=eye.WorldToScreenPoint(c+ray);
                            report.WriteLine(FormattableString.Invariant($"{tag},{Mathf.Atan2(sun.z,sun.x)*Mathf.Rad2Deg},{Mathf.Asin(sun.y)*Mathf.Rad2Deg},{Vector3.Dot(ray,p.Right)},{Vector3.Dot(ray,p.Forward)},{dot},{a.x},{Screen.height-a.y},{b.x},{Screen.height-b.y},{sun.x},{sun.y},{sun.z}"));
                            Verify(dot>0&&a.z>0&&Mathf.Abs(Vector3.Dot(n,ray))<.001f,"sun reaches the road plane "+tag);
                        }
                        if(!side){
                            plume.forceRenderingOff=false;
                            director.Cut();yield return Expose(tag+"-Smoke",7);
                        }
                    }
                }
            }finally{
                for(int i=0;i<casters.Length;i++)if(casters[i])casters[i].shadowCastingMode=modes[i];
                rig.passTest=null;rig.film.fixedMeter=false;plume.forceRenderingOff=hiding;
                Shader.SetGlobalFloat("_TrialRawContact",0);plan.period=previous;captureVideo=false;
            }
        }
        // React to this session's tyre speeds and yaw, using the same
        // quantised 20 Hz stick and 50 ms delay as Tests/DriftBench.cs.
        IEnumerator DriftPractice(){
            int car=Array.FindIndex(Model.All,m=>m.file=="Trueno");
            ChangeCar(car);
            pilot.driftAids=Setup.Sideways(true);
            pilot.view=0;pilot.guide=pilot.brakeArea=pilot.braking=false;
            pilot.plan=new WeekendPlan{course=Array.IndexOf(Tracks.Code,"TC"),mode=Discipline.Free,freeConsumption=true,sky=Sky.Day};
            plan=pilot.plan.Copy();series=null;
            submitted=DriftGarage.Make(car);drySelection=submitted.tyre;entryEnergy=-1;
            holdGuidePose=true;
            Begin(false);yield return WaitPage(Page.Run,1500);
            if(page!=Page.Run){holdGuidePose=false;yield break;}
            var v=Machine;v.Reset(204,-1,16.75f);Player.started=true;Player.BeginLap();
            director.ResetHead();director.Cut();
            Snapshot(last);Snapshot(now);tape.RecordInitial(race);
            int frames=0,outside=0,peakBoxes=0;
            float peak=0,held=0,angle=0,front=0,rear=0;
            var driver=new SlideTestDriver(1,16.75f,25,12,12,1,283,16.75f);
            while(v.s<342&&frames<620){
                Snapshot(last);
                for(int j=0;j<4;j++){
                    race.StepOnce(driver.Sample(v,frames*4+j));
                    tape.Record(race);
                    if(race.ticks%(240/Replay.frames)==0)effects.Record();
                    angle=-Mathf.Atan2(v.vr,v.vf)*Mathf.Rad2Deg;
                    peak=Mathf.Max(peak,Mathf.Abs(angle));outside=Mathf.Max(outside,v.outside);
                    if(angle>=16&&angle<=34&&angle*v.steer<0&&v.Speed>7&&v.handbrake<.05f)held+=SMath.Step;
                    for(int w=0;w<4;w++){
                        var t=v.wheels[w].tread;
                        if(w<2)front=Mathf.Max(front,t.smoke);
                        else rear+=SMath.Step*t.smoke;
                    }
                }
                Snapshot(now);frames++;peakBoxes=Mathf.Max(peakBoxes,effects.haze.Volumes);
                if(frames==144||frames==245||frames==400)yield return Expose("Trueno-"+frames,1);
                else yield return null;
            }
            Debug.Log($"DRIFT TC Trueno controls={frames} peak={peak:F2} deg countersteer={held:F2}s exit={angle:F2} deg outside={outside} walls={v.wallHits} smoke F={front:F3} R={rear:F3} volumes={peakBoxes}");
            Verify(frames>=418&&peak<42&&held>3&&Mathf.Abs(angle)<6&&v.wallHits==0&&outside==0,
                "countersteered through Tsukuba with a clean exit");
            Verify(front<.001f&&rear>1&&peakBoxes>12,"only the sliding driven axle smokes");
            Change(Page.Pause);StartReplay();hidden=true;
            SetAngle(Viewpoint.Trackside);
            foreach(int tenth in new[]{12,24,36,44,53,62,81}){
                Scrub(tenth*.1f);
                yield return Expose("Track-"+tenth,6);
            }
            SetAngle(Viewpoint.Chase);
            Scrub(3.6f);yield return Expose("Replay",10);
            int recorded=effects.haze.Volumes;
            Scrub(tape.End);yield return Expose("Exit",8);
            Verify(effects.haze.Volumes==0,"tyre wake dissipates after exit");
            Scrub(3.6f);yield return Expose("Rewind",10);
            Verify(recorded>0&&effects.haze.Volumes==recorded,"same plume on replay seek");
            if(suite=="suncontact")yield return SunContactChecks();
            if(suite=="sunrange")yield return SunRangeChecks();
            if(suite=="sunfilm")yield return SunMotion();
            if(suite=="photolens")yield return PhotoLensChecks();
            if(suite=="smokefleet")yield return WakeFleetChecks(false);
            if(suite=="driftwake"){
                rig.film.fixedMeter=true;
                SetAngle(Viewpoint.Trackside);
                foreach(int j in new[]{193,206,215,255}){
                    Scrub(.14f+(j+1f)/60f);
                    yield return WakePlates("Smoke"+j,false);
                }
                rig.film.fixedMeter=false;
            }
            if(suite=="driftfilm"){
                SetAngle(Viewpoint.Trackside);
                yield return Take("Slide",(int)Viewpoint.Trackside,.14f,493);
            }
            Back();holdGuidePose=false;yield return ReturnToClub();
        }
    }
}
