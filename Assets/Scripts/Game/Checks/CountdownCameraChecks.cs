using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Use actual loan models and the production launch state. The long
        // pass exercises every starting location, including the banked oval.
        IEnumerator CountdownCameraChecks(){
            if(!Pilot.Trial)yield break;
            bool full=Array.IndexOf(Environment.GetCommandLineArgs(),"-allStarts")>=0;
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.ghost=false;
            Book.follow=false;
            for(int i=0;i<DrivingSchool.Count;i++){Book.times[i]=DrivingSchool.Marks[i].gold;Book.medals[i]=3;}
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"countdown-camera.csv"));
            log.WriteLine("start,course,shot,remaining,station,speed,x,y,z,qx,qy,qz,qw,eyeX,eyeY,eyeZ,fov,left,right,bottom,top");
            int lessons=DrivingSchool.Count,courses=Tracks.Count;
            int run=0;
            OpenAcademy();
            for(int k=0;k<lessons+2*courses;k++){
                bool study=k<lessons+courses;
                bool standard=k>=lessons&&study;
                int n=study?(standard?k-lessons:k):k-lessons-courses;
                bool record=k<lessons?n==0||n==1||n==4||n==49:standard?n==2||n==12:n==3||n==6||n==12;
                if(!full&&!record)continue;
                bool demo=k<lessons?n==1||n%11==4:n%4==2;
                string label=k<lessons?"School-"+n.ToString("D2"):(standard?"Standard-":"Roll-")+Tracks.Code[n];
                pilot.view=k==1||n==6?3:k<lessons?new[]{0,1,2,3,4,6}[n%6]:n%3;
                inspectionDt=record?1/40f:1/16f;
                if(k<lessons)StartLesson(n,demo);
                else if(standard)StartStandard(n,1,demo);
                else {
                    ChangeCar(2);
                    pilot.plan=new WeekendPlan{mode=Discipline.Sprint,grid=8,laps=3,level=3,
                        course=n,sky=Sky.Day,period=DayPart.Morning,startMode=1+n%3};
                    StartWeekend();
                }
                // The long pass repeatedly unloads scenery while loading the next
                // track. Bound the asynchronous work by time, independent of the
                // uncapped frame rate on the loading screen.
                double timeout=Time.realtimeSinceStartupAsDouble+30;
                while(page!=Page.Run&&Time.realtimeSinceStartupAsDouble<timeout)yield return null;
                Verify(page==Page.Run,label+" ready, loading "+loadAmount);
                if(page!=Page.Run)yield break;
                var cam=rig.camera;var car=cars[0];
                if(study){
                    var eye=cam.transform.position;
                    var axis=cam.transform.forward;
                    if(record)yield return Expose(label+"-Ready",15);
                    else yield return WaitFrames(2);
                    Verify(!started&&race.ticks==0&&Vector3.Distance(eye,cam.transform.position)<.02f&&
                        Vector3.Dot(axis,cam.transform.forward)>.9999f,label+" waiting pose holds without advancing");
                    StartStudyCountdown();
                }
                bool clear=true,handed=false,level=true,steady=true,onBeat=true;
                int seen=0,previous=-1;
                Vector3 forward=default;
                float first=study?Director.GridSeconds:Session.RollIn;
                int grab=0;
                float[] times={2.68f,1.68f,.99f,.44f};
                for(int frameIndex=0;frameIndex<360&&!started;frameIndex++){
                    float t=countdown;
                    int shot=Director.CountdownShot(t,study,DrivingLens);
                    seen|=1<<shot;
                    var pose=frame[0].pose;
                    if(previous>=0&&previous!=shot)
                        onBeat&=director.CutThisFrame==(previous>1);
                    onBeat&=shot>0?Mathf.Min(StartCount,3)==shot:StartCount==1;
                    if(shot==0){
                        if(t<.7f&&t>.43f)handed|=car.Cockpit==DrivingLens.InCar()&&rig.film.aperture==0;
                    }else{
                        if(previous==shot){
                            float delta=Vector3.Angle(forward,cam.transform.forward);
                            steady&=delta/inspectionDt<110;
                        }
                        var b=car.MotionBounds;
                        float minX=2,maxX=-1,minY=2,maxY=-1;
                        for(int i=0;i<8;i++){
                            var corner=b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                            var p=cam.WorldToViewportPoint(pose.center+pose.Orientation*corner);
                            minX=Mathf.Min(minX,p.x);maxX=Mathf.Max(maxX,p.x);
                            minY=Mathf.Min(minY,p.y);maxY=Mathf.Max(maxY,p.y);
                        }
                        if(shot>1){
                            clear&=minX>0&&maxX<1&&minY>0&&maxY<1;
                            level&=cam.transform.forward.y<=.0001f;
                        }
                        for(int i=1;i<cars.Length;i++){
                            var other=frame[i].pose;
                            if((other.center-pose.center).sqrMagnitude>16*16)continue;
                            var inverse=Quaternion.Inverse(other.Orientation);
                            var local=inverse*(cam.transform.position-other.center);
                            var target=inverse*(pose.center+pose.Orientation*b.center-other.center);
                            var bounds=cars[i].MotionBounds;
                            bounds.Expand(.6f);
                            clear&=!bounds.Contains(local)&&(!bounds.IntersectRay(new Ray(local,target-local),out float d)||
                                d>=Vector3.Distance(local,target));
                        }
                        var c=pose.center;var q=pose.Orientation;var e=cam.transform.position;
                        log.WriteLine(FormattableString.Invariant($"{label},{race.road.code},{shot},{t:F3},{frame[0].station:F2},{pose.speed:F2},{c.x:F3},{c.y:F3},{c.z:F3},{q.x:F5},{q.y:F5},{q.z:F5},{q.w:F5},{e.x:F3},{e.y:F3},{e.z:F3},{cam.fieldOfView:F2},{minX:F3},{maxX:F3},{minY:F3},{maxY:F3}"));
                    }
                    previous=shot;forward=cam.transform.forward;
                    if(record&&grab<times.Length&&t<=times[grab])yield return Expose(label+"-"+(3-grab++),0);
                    yield return null;
                }
                log.Flush();
                int required=DrivingLens.Orbits()?15:13;
                Verify(started&&handed&&seen==required,label+" camera fully returned before green, mask "+seen+" length "+first);
                Verify(onBeat,label+" lens cuts match 3/2/1, uninterrupted handover");
                Verify(clear&&level&&steady,label+" paved low dolly, whole body "+clear+" level "+level+" stable "+steady);
                run++;
                yield return ReturnToClub();
            }
            Verify(run==(full?lessons+2*courses:9),"countdown starting locations "+run);
        }
    }
}
