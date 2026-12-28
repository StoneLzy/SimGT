using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        static float TVBounds(CarPose p,Bounds body,Vector3 eye,Vector3 aim,float aspect,float half){
            var frame=Quaternion.Inverse(Quaternion.LookRotation(aim-eye));
            var center=frame*(p.center+p.Orientation*body.center-eye);
            var basis=frame*p.Orientation;
            float maximum=0;
            for(int index=0;index<8;index++){
                Vector3 delta=body.extents;
                if((index&1)==0)delta.x*=-1;
                if((index&2)==0)delta.y*=-1;
                if((index&4)==0)delta.z*=-1;
                Vector3 q=center+basis*delta;
                float radius=Mathf.Max(Mathf.Abs(q.x)/aspect,Mathf.Abs(q.y));
                maximum=Mathf.Max(maximum,radius/(Mathf.Max(.01f,q.z)*half));
            }
            return maximum;
        }
        // Inspect real live poses, not just hash values or a synthetic seed.
        // Reuse the same observed car at matching stations in both events.
        Vector4[] LiveComposition(Motion[] recorded){
            var stamp=new Vector4[recorded.Length];
            for(int i=0;i<stamp.Length;i++){
                bool jump=false;
                director.Compose(race.road,recorded[i],cars[0].model,16/9f,null,0,i*.5f,
                    out Vector3 eye,out _,out float angle,ref jump);
                stamp[i]=new Vector4(eye.x,eye.y,eye.z,angle);
            }
            return stamp;
        }
        static int EditedFrames(Vector4[] original,Vector4[] other){
            int n=0;
            for(int i=0;i<original.Length;i++)if(original[i]!=other[i])n++;
            return n;
        }

        IEnumerator TelephotoChecks(){
            if(!Pilot.Trial)yield break;
            var saved=director.BroadcastSeed;
            FramePacer.Set(-1);
            pilot.quality=3;rig.SetQuality(3);pilot.view=0;pilot.speedBlur=true;
            pilot.mirror=false;pilot.braking=false;pilot.guide=false;pilot.ghost=false;
            pilot.exposure=100;pilot.art=0;
            using var report=new StreamWriter(Path.Combine(inspectionOutput,"lenses.csv"));
            report.WriteLine("circuit,seed,lens,subject,start,end,framing,partner,remote,high,old_block,new_block,min_fov,max_fov,peak_mm,near,far,body_frame,max_pan,max_zoom_rate");
            int[] seeds={0,0x3167,1021,2813};
            float[] aspects={1.7777778f,1.3333333f,2.37f};
            int sightings=0,remote=0,tight=0,team=0;
            int locked=0,passes=0,duels=0,trios=0;
            try{
                // Only the QA override is withdrawn. Saves stay isolated.
                director.BroadcastSeed=Director.AutoBroadcast;
                Vector4[] firstField=null;
                var samples=new Motion[121];
                int firstSeed=0;
                ChangeCar(2);
                for(int eventIndex=0;eventIndex<2;eventIndex++){
                    pilot.plan=new WeekendPlan{mode=Discipline.Sprint,grid=8,laps=3,course=3,
                        sky=Sky.Day,period=DayPart.Dusk,directing=true};
                    inspectionDt=.457f;StartWeekend();yield return WaitPage(Page.Run,1800);
                    if(page!=Page.Run)yield break;
                    while(!started||race.time<60.1f)yield return null;
                    if(eventIndex==0)for(int j=0;j<samples.Length;j++)samples[j]=tape.At(.5f*j,0);
                    var field=LiveComposition(samples);
                    int seed=director.ProgrammeSeed;
                    Change(Page.Pause);StartReplay();Scrub(1.5f);yield return WaitFrames(3);
                    Verify(seed==director.ProgrammeSeed&&EditedFrames(field,LiveComposition(samples))==0,
                        "automatic production camera stable after replay "+eventIndex);
                    if(eventIndex==0){firstField=field;firstSeed=seed;}
                    else{
                        int changed=EditedFrames(firstField,field);
                        Verify(seed!=firstSeed&&changed>0,"automatic production camera variety "+changed+"/"+field.Length);
                    }
                    Back();yield return ReturnToClub();
                }
                foreach(int course in new[]{3,10,12}){
                    string code=Tracks.Code[course];
                    bool night=code=="TK";
                    ChangeCar(night?5:2);
                    pilot.plan=new WeekendPlan{mode=Discipline.Sprint,grid=8,laps=3,level=3,course=course,
                        period=night?DayPart.Night:course==3?DayPart.Dusk:DayPart.Morning,
                        sky=night?Sky.Rain:Sky.Day,directing=course==3};
                    director.BroadcastSeed=seeds[1];
                    inspectionDt=.431f;
                    StartWeekend(course!=3);yield return WaitPage(Page.Run,1800);
                    if(page!=Page.Run)yield break;
                    while(!started||race.time<22f)yield return null;
                    if(course==3){
                        Verify(race.directing&&Lens==Viewpoint.Trackside,"live driver uses trackside camera");
                        inspectionDt=1f/60;yield return Expose(code+"-Live",8);
                    }
                    inspectionDt=.457f;
                    while(race.time<(night?51:75))yield return null;
                    inspectionDt=1f/60;
                    Change(Page.Pause);yield return WaitFrames(3);StartReplay();hidden=true;
                    play=false;captureVideo=true;
                    Verify(playFrom==Page.Pause&&Lens==Viewpoint.Trackside,code+" opens instant replay");
                    int before=sightings;
                    var road=race.road;
                    float selectedTime=-1,pairTime=-1,portraitTime=-1;
                    int selectedSeed=0,pairSeed=0,portraitSeed=0;
                    float tripodTime=-1;
                    int tripodSeed=0;
                    float best=0;
                    foreach(int id in new[]{0,1,Mathf.Min(5,tape.cars-1)}){
                        Director.Shot[] original=null;
                        bool durations=true,steady=true,unblocked=true;
                        int changed=0;
                        float worst=0;
                        foreach(int seed in seeds){
                            director.BroadcastSeed=seed;director.PlanShots(road,tape,id);
                            if(seed==0)original=director.shots.ToArray();
                            durations&=original.Length==director.shots.Count;
                            for(int i=0;i<director.shots.Count;i++){
                                var shot=director.shots[i];
                                durations&=i<original.Length&&shot.start==original[i].start&&shot.end==original[i].end;
                                if(seed!=0){
                                    unblocked&=shot.hidden<=shot.blocked;
                                    if(shot.lens!=original[i].lens||shot.framing!=Director.Framing.Standard)changed++;
                                    if(shot.telephoto)remote++;
                                    if(shot.partner>=0)team++;
                                    if(shot.framing==Director.Framing.Tripod)locked++;
                                    if(shot.framing==Director.Framing.Pass)passes++;
                                }
                                float low=180,high=0,mm=0,near=float.MaxValue,far=0,maxBox=0,pan=0,slope=0;
                                for(int f=0;f<aspects.Length;f++){
                                    float aspect=aspects[f],previous=0;
                                    Vector3 last=Vector3.zero;
                                    for(float t=shot.start+.014f;t<shot.end;t+=.05f){
                                        var state=tape.At(t,id);bool cut=false;
                                        director.Compose(road,state,cars[id].model,aspect,tape,id,t,out var eye,out var aim,out var angle,ref cut);
                                        steady&=(eye-(Vector3)shot.lens).sqrMagnitude<1e-8f&&(previous==0||!cut);
                                        float half=Mathf.Tan(angle*.5f*Mathf.Deg2Rad);
                                        if(shot.framing==Director.Framing.Tripod){
                                            steady&=(aim-shot.fixedAim).sqrMagnitude<1e-8f&&
                                                Mathf.Abs(half-Mathf.Max(shot.aperture.y,shot.aperture.x/aspect))<1e-5f;
                                        }
                                        maxBox=Mathf.Max(maxBox,TVBounds(state.pose,cars[id].MotionBounds,eye,aim,aspect,half));
                                        sightings++;
                                        if(f!=0)continue;
                                        if(previous!=0){
                                            pan=Mathf.Max(pan,Vector3.Angle(last,aim-eye)*20);
                                            slope=Mathf.Max(slope,Mathf.Abs(Mathf.Log(half/previous))*20);
                                        }
                                        previous=half;last=aim-eye;
                                        float focal=18/(aspect*half),distance=Vector3.Distance(eye,state.pose.center);
                                        low=Mathf.Min(low,angle);high=Mathf.Max(high,angle);mm=Mathf.Max(mm,focal);
                                        near=Mathf.Min(near,distance);far=Mathf.Max(far,distance);
                                        if(seed==0)continue;
                                        bool together=shot.partner>=0&&TVBounds(tape.At(t,shot.partner).pose,
                                            cars[shot.partner].MotionBounds,eye,aim,aspect,half)<=1;
                                        if(together){
                                            duels++;
                                            if(shot.flank>=0&&TVBounds(tape.At(t,shot.flank).pose,
                                                cars[shot.flank].MotionBounds,eye,aim,aspect,half)<=1)trios++;
                                        }
                                        if(angle<1.32f)tight++;
                                        if(id!=0||t<shot.start+.8f||t>shot.end-.8f)continue;
                                        float mark=Mathf.Min(focal,880f)-Mathf.Abs(distance-125)*1.1f;
                                        if(shot.telephoto&&mark>best){best=mark;selectedTime=t;selectedSeed=seed;}
                                        if(together&&pairTime<0){pairTime=t;pairSeed=seed;}
                                        if(shot.framing==Director.Framing.Tripod&&tripodTime<0){tripodTime=t;tripodSeed=seed;}
                                        if(shot.framing==Director.Framing.Portrait&&distance>45&&distance<115&&portraitTime<0){
                                            portraitTime=t;portraitSeed=seed;
                                        }
                                    }
                                }
                                if(seed!=0)worst=Mathf.Max(worst,maxBox);
                                report.WriteLine(FormattableString.Invariant($"{code},{seed},{i},{id},{shot.start:F3},{shot.end:F3},{shot.framing},{shot.partner},{shot.telephoto},{shot.high},{shot.blocked},{shot.hidden},{low:F3},{high:F3},{mm:F1},{near:F1},{far:F1},{maxBox:F4},{pan:F2},{slope:F3}"));
                            }
                            yield return null;
                        }
                        Verify(steady&&durations&&changed>0,code+" #"+id+" varied views without extra cuts "+changed);
                        Verify(unblocked&&worst<=1,code+" #"+id+" full wing bounds and visibility "+worst);
                    }
                    report.Flush();
                    IEnumerator Compare(string label,float stamp,int key){
                        if(stamp<0)yield break;
                        foreach(int seed in new[]{0,key}){
                            director.BroadcastSeed=seed;director.PlanShots(road,tape,0);
                            Scrub(stamp);yield return Expose(code+"-"+label+(seed==0?"-Original":"-New"),8);
                            var camera=rig.camera;
                            var eye=camera.transform.position;var heading=camera.transform.rotation;float zoom=camera.fieldOfView;
                            Scrub(tape.Start+.6f);yield return WaitFrames(3);
                            director.PlanShots(road,tape,0);Scrub(stamp);yield return WaitFrames(3);
                            Verify((camera.transform.position-eye).sqrMagnitude<1e-6f&&
                                Quaternion.Angle(heading,camera.transform.rotation)<.1f&&Mathf.Abs(camera.fieldOfView-zoom)<.001f,
                                code+" "+label+" seed "+seed+" repeat after seek");
                        }
                    }
                    yield return Compare("Scope",selectedTime,selectedSeed);
                    yield return Compare("Pair",pairTime,pairSeed);
                    yield return Compare("Tripod",tripodTime,tripodSeed);
                    yield return Compare("Portrait",portraitTime,portraitSeed);
                    Debug.Log("TELEPHOTO "+code+" sample count "+(sightings-before)+" subject remote "+selectedTime+" pair "+pairTime);
                    captureVideo=false;Back();yield return ReturnToClub();
                }
                Verify(remote>0&&tight>0&&team>0,"varied broadcast "+remote+" long, "+tight+" tight frames, "+team+" companion shots");
                Verify(duels>0,$"broadcast framing {duels} pairs, {trios} trios, {locked} locked shots, {passes} passes");
            }finally{
                captureVideo=false;director.BroadcastSeed=saved;
            }
        }
    }
}
