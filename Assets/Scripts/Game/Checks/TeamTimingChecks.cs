using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        void VerifyBroadcastIntervals(){
            var target=race.field[BroadcastTarget];
            for(int mode=0;mode<3;mode++){
                bool valid=(int)gapReference==mode;
                foreach(var e in race.field){
                    var reference=GapOrigin(e);
                    valid&=reference==(mode==0?Place(1):mode==1?target:Place(Mathf.Max(1,e.rank-1)));
                    float delta=BroadcastGap(e,reference);
                    if(e==reference){valid&=delta==0;continue;}
                    valid&=float.IsFinite(delta)&&(e.rank<reference.rank?delta<=0:delta>=0);
                    if(!float.IsFinite(delta))continue;
                    var front=e.rank<reference.rank?e:reference;
                    var rear=front==e?reference:e;
                    float passage=race.time-Mathf.Abs(delta);
                    if(passage<=tape.End){
                        float recorded=tape.At(passage,front.id).station;
                        valid&=Mathf.Abs(recorded-rear.car.s)<.06f;
                    }
                }
                Verify(valid,"same-station interval "+mode+" at "+race.time);
                CycleGap();
            }
        }

        IEnumerator TeamTimingChecks(){
            if(!Pilot.Trial)yield break;
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            ChangeCar(2);
            pilot.plan=new WeekendPlan{mode=Discipline.Sprint,course=3,laps=4,grid=8,level=3,
                sky=Sky.Day,period=DayPart.Morning,directing=true};
            inspectionDt=.44f;
            StartWeekend();yield return WaitPage(Page.Run,1800);
            if(page!=Page.Run)yield break;
            Verify(race.directing&&!race.demo&&!liveTiming&&BroadcastTarget==0,"team camera opens on our car");
            while(!started||race.time<3.5f)yield return null;
            inspectionDt=1/60f;
            int count=race.field.Length;
            Verify(count==8,"complete team timing grid");
            bool order=true,audio=true;
            for(int k=0;k<count;k++){
                var current=race.field[BroadcastTarget];
                int next=Place(1+current.rank%count).id;
                CycleBroadcastTarget(1);
                order&=BroadcastTarget==next;
                yield return WaitFrames(2);
                audio&=sound.motor.car==cars[next].setup.car&&Mathf.Abs(frame[next].pose.rpm-sound.motor.rpm)<.1f;
            }
            Verify(order&&audio,"trackside target and engine follow running order");
            int middle=Player.rank==4?5:4;
            CycleBroadcastTarget(middle-race.field[BroadcastTarget].rank);
            int id=BroadcastTarget;
            var watched=race.field[id];
            var previous=watched.ai.Order;
            Verify(id!=0&&race.Order(DriverOrder.Push)&&Player.ai.Order==DriverOrder.Push&&watched.ai.Order==previous,
                "radio still controls own driver");
            yield return Expose("Broadcast-Pack",5);
            bool seats=true;
            for(int i=1;i<TeamCameras.Length;i++){
                if(TeamCameras[i]==Viewpoint.Passenger&&!BroadcastPassenger)continue;
                teamAngle=i;director.ResetHead();director.Cut();yield return WaitFrames(3);
                seats&=BroadcastTarget==id&&cars[id].Cockpit==coachLens.InCar()&&!cars[0].Cockpit&&
                    sound.motor.car==watched.car.spec.setup.car;
                if(coachLens==Viewpoint.Cockpit)yield return Expose("Broadcast-Rival",3);
            }
            Verify(seats,"onboard views retain driver and microphone");
            teamAngle=0;director.Cut();
            int samples=0,misses=0;
            void CheckFrame(){
                var camera=rig.camera;
                var pose=frame[id].pose;
                var point=camera.WorldToViewportPoint(pose.center+pose.Orientation*cars[id].MotionBounds.center);
                if(point.z<=0||point.x<.05f||point.y<.05f||point.x>.95f||point.y>.95f||
                   camera.transform.forward.y>.0001f)misses++;
                samples++;
            }
            inspectionDt=1.31f;
            while(race.time<48){yield return null;CheckFrame();}
            inspectionDt=1/60f;
            yield return Expose("Broadcast-Corner",5);
            SwapTools();SelectTool(3);
            Verify(teamTools&&liveTiming,"open live timing from the broadcast desk");
            VerifyBroadcastIntervals();
            yield return Expose("Timing-Start",5);
            inspectionDt=2.1f;
            while(race.time<322){yield return null;CheckFrame();}
            inspectionDt=1/60f;
            Verify(samples>120&&misses==0,"trackside framing over two laps "+(samples-misses)+"/"+samples);
            Verify(tape.written>Replay.capacity&&BroadcastTarget==id,"live timing survives ring wrap and position changes");
            VerifyBroadcastIntervals();
            SelectTool(1);
            bool changed=BroadcastTarget!=id;
            SelectTool(2);
            Verify(changed&&BroadcastTarget==id,"cycle timing reference car both ways");
            foreach(string mode in new[]{"Leader","Target","Ahead"}){
                yield return Expose("Timing-"+mode,6);
                SelectTool(4);
            }
            SelectTool(3);SwapTools();
            Verify(!liveTiming&&!teamTools&&gapReference==GapReference.Leader&&BroadcastTarget==id,
                "return to the same live driver after cycling all gaps");
            Change(Page.Pause);StartReplay();yield return WaitFrames(2);
            Verify(ReplayView&&subject==0&&director.shots.Count>0&&sound.motor.car==cars[0].setup.car,
                "independent replay target");
            Back();yield return ReturnToClub();
        }
    }
}
