using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class RoadCar
    {
        static bool Bound(List<Detail> set,int band){
            foreach(var part in set)
                if(!part.filter||part.filter.sharedMesh!=part.At(band))return false;
            return true;
        }
        internal bool BindingsCorrect()=>Bound(panels,applied.shell)&&Bound(fixtures,applied.trim)&&
            Bound(rims,applied.wheel)&&Bound(cabin,applied.cabin);

        // Exercise the same registered filters, inherited meshes, hysteresis
        // and mirror restoration as the game without depending on a race grid.
        internal bool SweepDetails(StreamWriter log,bool side){
            LoadDetails();
            bool valid=detailLoaded&&panels.Count+fixtures.Count+rims.Count+cabin.Count>0;
            float bound=0;
            var triangles=new long[4];
            foreach(var set in new[]{panels,fixtures,rims,cabin}){
                foreach(var part in set){
                    var full=part.At(0).bounds;
                    for(int k=0;k<4;k++){
                        var mesh=part.At(k);
                        var b=mesh.bounds;
                        bound=Mathf.Max(bound,(b.min-full.min).magnitude,(b.max-full.max).magnitude);
                        triangles[k]+=mesh.GetIndexCount(0)/3;
                    }
                }
            }
            valid&=bound<.00005f;
            const float focal=1100;
            Vector3 Eye(float d)=>hull.TransformPoint(side
                ?new Vector3(.5f*model.width+d,.45f*model.height,model.BumperBias)
                :new Vector3(0,.45f*model.height,model.BumperBias-.5f*model.length-d));
            SelectMesh(true,Eye(1),focal);
            int switches=0,frames=0,mirrors=0;
            for(int step=0;step<=100;step++){
                // Relative speed of 205 km/h at 60 Hz across every threshold.
                float d=.81f+(50-Mathf.Abs(50-step))*.95f;
                int last=LensBands;
                var eye=Eye(d);
                SelectMesh(false,eye,focal);
                int active=LensBands;
                valid&=DrawnBands==active&&BindingsCorrect();
                for(int group=0;group<8;group+=2){
                    int before=(last>>group)&3,now=(active>>group)&3;
                    valid&=step<=50?now>=before:now<=before;
                    if(now!=before)switches++;
                }
                if(step==50)valid&=active==255;
                CaptureMesh(eye,35);
                if(active!=DrawnBands)mirrors++;
                valid&=DrawnBands==255&&LensBands==active&&BindingsCorrect();
                PrimaryMesh();
                valid&=DrawnBands==active&&BindingsCorrect();
                frames++;
            }
            valid&=LensBands==0&&switches==24&&mirrors>0;
            // A chase preset must survive a camera swing and still restore
            // the original showroom mesh, including every trim and rim.
            SelectMesh(true,Eye(4.2f),focal,true,false,true);
            int chase=LensBands;
            valid&=(chase&0xaa)==0&&BindingsCorrect();
            for(int step=0;step<12;step++){
                SelectMesh(true,Eye(2.1f+.4f*step),focal*(.6f+.07f*step),true,false,true);
                valid&=LensBands==chase&&BindingsCorrect();
            }
            SelectMesh(true,Vector3.zero,0);
            valid&=DrawnBands==0&&LensBands==0&&BindingsCorrect();
            int toggles=0;
            foreach(float threshold in new[]{614,183,67,747,241,93,688,217,82,852,309,127}){
                int index=toggles/3;
                int band=toggles%3;
                int Group()=>(LensBands>>(index*2))&3;
                SelectMesh(true,Eye(1),focal);
                // A 1% zoom oscillation at either end of the hysteresis
                // interval must not oscillate between two representations.
                void Sample(float fraction)=>SelectMesh(false,Eye(focal/(threshold*fraction)),focal);
                Sample(1.01f);valid&=Group()==band;
                for(int i=0;i<8;i++){
                    Sample(i%2==0?.99f:1.01f);
                    valid&=Group()==band;
                }
                Sample(.81f);valid&=Group()==band+1;
                for(int i=0;i<8;i++){
                    Sample(i%2==0?.845f:.825f);
                    valid&=Group()==band+1;
                }
                Sample(1.01f);valid&=Group()==band&&BindingsCorrect();
                toggles++;
            }
            SelectMesh(true,Eye(1),focal);
            valid&=DrawnBands==0&&BindingsCorrect();
            log.WriteLine(FormattableString.Invariant($"{model.file},{(side?"side":"rear")},{panels.Count},{fixtures.Count},{rims.Count},{cabin.Count},{triangles[0]},{triangles[1]},{triangles[2]},{triangles[3]},{bound*1000:F5},{frames},{switches},{mirrors},{toggles},{valid}"));
            return valid;
        }
    }
    public sealed partial class ClubGame
    {
        IEnumerator CoachFlowChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=true;pilot.speedBlur=true;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            using(var sweep=new StreamWriter(Path.Combine(inspectionOutput,"sweep.csv"))){
                sweep.WriteLine("model,axis,panels,fixtures,wheels,cabin,full,close,tour,field,bounds_mm,frames,switches,mirror_overrides,boundaries,pass");
                for(int k=0;k<Model.All.Length;k++){
                    using(var actor=new RoadCar(transform,Setup.Factory(k),false)){
                        actor.Pose(CarPose.Static(Model.All[k]));
                        bool rear=actor.SweepDetails(sweep,false),side=actor.SweepDetails(sweep,true);
                        Verify(rear&&side,"crossing and mirror "+actor.model.file);
                    }
                    yield return null;
                    if(k%8==7)yield return Resources.UnloadUnusedAssets();
                }
            }
            ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
            pilot.plan=new WeekendPlan{laps=3,course=12,mode=Discipline.Sprint,level=3,
                grid=8,sky=Sky.Day,period=DayPart.Morning};
            inspectionDt=.35f;StartWeekend(true);
            yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
            while(!started||race.time<31)yield return null;
            Change(Page.Pause);StartReplay();
            hidden=true;play=false;rate=1;inspectionDt=1f/60;captureVideo=true;
            var end=new WaitForEndOfFrame();
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"replay.csv"));
            log.WriteLine("view,frame,time,slot,model,subject,speed_kmh,metres,px_per_m,shell,trim,wheels,cabin,applied,primary,restored,mirror");
            int[] previous=new int[cars.Length];
            int changes=0;
            foreach(var view in new[]{Viewpoint.Chase,Viewpoint.Cockpit,Viewpoint.Trackside}){
                if(view!=Viewpoint.Chase)SelectSubject(1);
                SetAngle(view);Scrub(tape.End-3.65f);play=true;
                int mismatches=0,mirrors=0;float peak=0;
                for(int frameId=0;frameId<192;frameId++){
                    yield return null;yield return end;
                    var cam=rig.camera;
                    bool mirror=rig.seeBehind&&rig.RearView;
                    if(mirror)mirrors++;
                    float size=Mathf.Min(1540,cam.pixelHeight)*.5f/Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f);
                    for(int slot=0;slot<cars.Length;slot++){
                        var actor=cars[slot];
                        int code=actor.DrawnBands;
                        bool restored=code==actor.LensBands&&actor.BindingsCorrect();
                        if(!restored)mismatches++;
                        if(frameId>0&&code!=previous[slot])changes++;
                        previous[slot]=code;
                        float d=Vector3.Distance(cam.transform.position,actor.pose.center);
                        float speed=actor.pose.speed*3.6f;
                        peak=Mathf.Max(peak,speed);
                        log.WriteLine(FormattableString.Invariant($"{view},{frameId},{reelTime:F5},{slot},{actor.model.file},{slot==subject},{speed:F2},{d:F3},{size/Mathf.Max(1,d):F2},{code&3},{(code>>2)&3},{(code>>4)&3},{(code>>6)&3},{code},{actor.LensBands},{restored},{mirror}"));
                    }
                    if(frameId==20||frameId==91||frameId==176){
                        var photo=ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(inspectionOutput,$"{view}-{frameId}.jpg"),photo.EncodeToJPG(96));
                        VFX.Drop(photo);
                    }
                }
                log.Flush();
                Verify(mismatches==0&&peak>180&&(view==Viewpoint.Trackside||mirrors>180),
                       $"{view} peak={peak:F1} binding errors={mismatches} mirrors={mirrors}");
            }
            Verify(changes>0,"active tier changes "+changes);
            captureVideo=false;Back();yield return ReturnToClub();
        }
    }
}
