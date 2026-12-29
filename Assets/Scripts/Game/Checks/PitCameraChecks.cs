using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Drive the real pit controller and examine the full recording,
        // including the in-between frames skipped by accelerated QA playback.
        IEnumerator PitCameraChecks(){
            if(!Pilot.Trial)yield break;
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.view=0;pilot.speedBlur=false;
            var args=Environment.GetCommandLineArgs();
            int ix=Array.IndexOf(args,"-pitSites");
            var sites=ix>=0&&ix+1<args.Length?args[ix+1].Split(','):Tracks.Code;
            bool full=Array.IndexOf(args,"-pitDetail")>=0;
            bool signs=Array.IndexOf(args,"-pitSigns")>=0;
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"pit-camera.csv"));
            log.WriteLine("course,t,station,speed,clock,tyres,feed,eyeX,eyeY,eyeZ,x,y,z,aimX,aimY,aimZ,fov,screen,pan,move");
            foreach(string code in sites){
                int course=Array.IndexOf(Tracks.Code,code);
                bool coach=code=="FJ"||code=="YM";
                bool cockpit=code=="TC"||code=="PI";
                pilot.view=cockpit?3:0;
                ChangeCar(2);
                pilot.plan=new WeekendPlan{mode=coach?Discipline.Sprint:Discipline.TimeTrial,
                    grid=coach?4:1,laps=4,level=3,course=course,directing=coach,
                    sky=Sky.Day,period=DayPart.Morning};
                inspectionDt=.44f;StartWeekend();yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started||race.time<1)yield return null;
                var road=race.road;
                var car=cars[0];
                var e=Player;
                bool fuelOnly=code=="LS"||code=="PI";
                bool wheelsOnly=code=="TC"||code=="BH";
                e.started=true;e.completed=0;e.sector=2;
                float near=road.length+road.entry-.7f-(coach?9:0);
                if(coach){
                    for(int i=1;i<race.field.Length;i++){
                        var rival=race.field[i];
                        float line=near+(i==1?9:9-9*i);
                        rival.started=true;rival.completed=0;rival.sector=2;
                        rival.car.Reset(line,road.At(line).lane,25);
                        rival.service=Service.Booked;
                    }
                }
                Machine.Reset(near,road.At(near).lane,25);
                Machine.ServiceEnergy(Mathf.Max(4,Machine.Capacity-34));
                if(e.service!=Service.Booked)race.Request();
                director.Cut();
                inspectionDt=1/60f;
                for(int k=0;k<115&&!e.Guided;k++)yield return null;
                Verify(e.Guided&&e.CanChooseTyres&&e.CanChooseSupply,code+" automatic entry and interactive choices");
                if(!e.Guided)yield break;
                if(fuelOnly)e.keepSet=true;
                race.Supply(!wheelsOnly,true);
                bool selection=e.PlannedEnergy==(wheelsOnly?0:Machine.Capacity);
                inspectionDt=.36f;
                while(!e.InBox&&e.Guided&&race.time<140){
                    yield return null;
                    selection&=!car.Cockpit;
                    if(e.CanChooseTyres&&e.car.s-e.station>=road.limitIn&&selection){
                        inspectionDt=1/60f;
                        if(full||coach||code=="TC")yield return Expose(code+"-Arrival",4);
                        inspectionDt=.36f;break;
                    }
                }
                while(!e.InBox&&e.Guided&&race.time<140)yield return null;
                Verify(e.InBox&&selection,code+" reached team marks");
                if(!e.InBox)yield break;
                float start=race.time-e.boxTime;
                while(e.InBox&&e.boxTime<(code=="PI"?1.65f:2.84f))yield return null;
                if(e.Fuelling&&code=="PI")race.EndFill();
                inspectionDt=1/60f;
                if(full||coach||code=="TC")yield return Expose(code+"-Service",3);
                inspectionDt=.34f;
                while(e.InBox&&e.boxTime<8.4f)yield return null;
                if(e.Fuelling&&code=="YM")race.EndFill();
                while(e.InBox&&race.time<157)yield return null;
                while(e.Guided&&e.car.s-e.station<road.limitOut&&race.time<200)yield return null;
                inspectionDt=1/60f;
                if(full||coach||code=="TC")yield return Expose(code+"-Departure",3);
                inspectionDt=.36f;
                while(e.Guided&&race.time<210)yield return null;
                yield return WaitFrames(2);
                Verify(!e.Guided&&e.stops>0&&page==Page.Run&&car.Cockpit==cockpit,
                    code+" passed release and handed control back");
                inspectionDt=1/60f;
                Change(Page.Pause);StartReplay();hidden=true;play=false;captureVideo=true;
                int samples=0,clipped=0,hiddenByTraffic=0;
                bool tyres=false,fuel=false;
                var lastHeading=Vector3.zero;
                var lastEye=Vector3.zero;
                float peak=0,worst=0;
                for(int k=0;k<tape.written;k++){
                    var sample=tape.samples[k*tape.cars];
                    if(!sample.serviceLane)continue;
                    var pose=sample.pose;
                    float t=k/(float)Replay.frames;
                    tyres|=sample.pit>=0;fuel|=sample.feeding;
                    for(int i=1;i<tape.cars;i++)cars[i].Pose(tape.samples[k*tape.cars+i].pose);
                    director.ServiceShot(road,sample,car,Viewpoint.Trackside,16f/9,0,out var eye,out var aim,out var fov);
                    var facing=(aim-eye).normalized;
                    var centre=pose.center+pose.Orientation*car.MotionBounds.center;
                    for(int i=1;i<tape.cars;i++){
                        var other=cars[i];
                        var vehicle=other.pose;
                        var local=Quaternion.Inverse(vehicle.Orientation);
                        var origin=local*(eye-vehicle.center);
                        var size=new Vector3(other.model.width*.85f,other.model.height*.83f,other.model.length*.9f);
                        var volume=new Bounds(other.MotionBounds.center,size);
                        if(volume.IntersectRay(new Ray(origin,local*(centre-eye)),out float at)&&
                           at<Vector3.Distance(eye,centre)){hiddenByTraffic++;break;}
                    }
                    float move=samples==0?0:Vector3.Distance(lastEye,eye);
                    float pan=samples==0?0:Vector3.Angle(facing,lastHeading);
                    if(pan>peak){peak=pan;worst=road.Signed(sample.station);}
                    float screen=0;
                    var bounds=car.MotionBounds;
                    var inverse=Quaternion.Inverse(Quaternion.LookRotation(facing));
                    for(int corner=0;corner<8;corner++){
                        var pt=Vector3.Scale(bounds.extents,new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1));
                        var local=inverse*(centre-eye+pose.Orientation*pt);
                        float limit=Mathf.Max(Mathf.Abs(local.x)*9/16,Mathf.Abs(local.y));
                        screen=Mathf.Max(screen,limit/(local.z*Mathf.Tan(fov*.5f*Mathf.Deg2Rad)));
                    }
                    if(screen>.99f||screen<=0||facing.y>.0001f||!float.IsFinite(fov))clipped++;
                    log.WriteLine(FormattableString.Invariant($"{code},{t:F3},{road.Signed(sample.station):F3},{pose.speed:F2},{sample.serviceClock:F2},{sample.pit:F2},{sample.feeding},{eye.x:F3},{eye.y:F3},{eye.z:F3},{centre.x:F3},{centre.y:F3},{centre.z:F3},{aim.x:F3},{aim.y:F3},{aim.z:F3},{fov:F2},{screen:F3},{pan:F3},{move:F3}"));
                    samples++;lastHeading=facing;lastEye=eye;
                }
                log.Flush();
                Verify(tyres!=fuelOnly&&fuel!=wheelsOnly,code+" wheel and supply phases on tape");
                Verify(samples>300&&clipped==0,code+" full body coverage "+(samples-clipped)+"/"+samples);
                if(coach)Verify(hiddenByTraffic==0,code+" clear line of sight in traffic "+hiddenByTraffic+"/"+samples);
                Verify(peak<3,code+" peak pan per 25 ms "+peak+" at "+worst+" m");
                if(signs){
                    SetAngle(Viewpoint.Chase);
                    Scrub(OnTape(road.length+road.limitIn-14));
                    yield return Expose(code+"-Sign-In",5);
                    Scrub(OnTape(road.length+road.limitOut-14));
                    yield return Expose(code+"-Sign-Out",5);
                }
                SetAngle(Viewpoint.Trackside);
                float stop=e.stall;
                foreach(float s in new[]{road.limitIn,stop-21,stop,stop+25,road.limitOut}){
                    Scrub(s==stop?start+2.83f:OnTape(road.length+s));
                    if(full||s!=stop&&s!=road.limitIn&&s!=road.limitOut)yield return Expose(code+"-Lane-"+Mathf.RoundToInt(s),3);
                }
                if(!wheelsOnly&&code!="PI"){
                    Scrub(start+8.1f);
                    if(full||coach||fuelOnly)yield return Expose(code+"-Fuel",3);
                }
                if(code=="YM"){
                    foreach(float s in new[]{325f,386f,462f,508f,675f}){
                        Scrub(OnTape(road.length+s));
                        yield return Expose(code+"-Tunnel-"+s,4);
                    }
                }
                Scrub(start+1.53f);SetAngle(Viewpoint.Cockpit);
                yield return WaitFrames(2);
                Verify(car.Cockpit&&frame[0].serviceLane,code+" manual replay cockpit retained");
                SetAngle(Viewpoint.Free);yield return WaitFrames(2);
                var before=rig.camera.transform.position;
                SetAngle(Viewpoint.Trackside);yield return WaitFrames(2);
                Verify(Vector3.Distance(before,rig.camera.transform.position)>.4f,code+" manual orbit retained");
                if(coach){
                    var directed=rig.camera.transform.position;
                    PhotoMode();yield return WaitFrames(3);
                    Verify(page==Page.Photo&&Vector3.Distance(directed,rig.camera.transform.position)>.4f,
                        code+" photo orbit takes precedence during service");
                    Back();yield return WaitFrames(2);
                    Verify(Vector3.Distance(directed,rig.camera.transform.position)<.012f,
                        code+" photo return restores the same service camera");
                }
                captureVideo=false;Back();yield return ReturnToClub();
            }
        }
    }
}
