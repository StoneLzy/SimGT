using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Compare the same race, car and timestamps on the original and
        // current programmes. Count frames, so a long steep sweep cannot
        // hide behind a large number of short, shallow shots.
        IEnumerator ReplayAngleChecks(){
            if(!Pilot.Trial)yield break;
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.view=0;pilot.guide=false;pilot.braking=false;pilot.mirror=false;
            pilot.exposure=100;pilot.speedBlur=true;pilot.art=0;
            if(suite!="replayangles"){yield return ReplayDistanceChecks();yield break;}
            using var output=new StreamWriter(Path.Combine(inspectionOutput,"replay-angles.csv"));
            output.WriteLine("course,seed,subject,start,end,framing,remote,hidden,frames,low,steep,up,mean_deg,max_deg,body_frame,pairs,grade");
            int[] seeds={0,0x3167,2813};
            int original=0,oldLow=0,oldSteep=0,frames=0,low=0,steep=0,up=0,pairs=0,locked=0;
            int saved=director.BroadcastSeed;
            foreach(int course in new[]{3,1,12,6}){
                string code=Tracks.Code[course];
                ChangeCar(2);
                pilot.plan=new WeekendPlan{mode=Discipline.Sprint,grid=8,laps=3,level=3,course=course,
                    sky=Sky.Day,period=course==3?DayPart.Dusk:DayPart.Morning};
                inspectionDt=.457f;StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started||race.time<(course==12?75:106))yield return null;
                inspectionDt=1/60f;
                Change(Page.Pause);StartReplay();hidden=true;play=false;captureVideo=true;
                var road=race.road;
                const float aspect=16/9f;
                bool stable=true,visible=true;
                var preview=new (int id,int seed,float time,float score)[5];
                void Pick(int index,int id,int seed,float time,float score){
                    if(score>preview[index].score)preview[index]=(id,seed,time,score);
                }
                foreach(int id in new[]{0,1,5}){
                    Director.Shot[] cuts=null;
                    foreach(int seed in seeds){
                        director.BroadcastSeed=seed;director.PlanShots(road,tape,id);
                        if(seed==0)cuts=director.shots.ToArray();
                        stable&=cuts.Length==director.shots.Count;
                        for(int j=0;j<director.shots.Count;j++){
                            var shot=director.shots[j];
                            stable&=j<cuts.Length&&cuts[j].start==shot.start&&cuts[j].end==shot.end;
                            int count=0,shallow=0,high=0,rising=0,duels=0;
                            float sum=0,max=0,worst=0,slope=0;
                            for(float t=shot.start+.025f;t<shot.end;t+=.1f){
                                bool cut=false;
                                var state=tape.At(t,id);
                                director.Compose(road,state,cars[id].model,aspect,tape,id,t,
                                    out var eye,out var aim,out float fov,ref cut);
                                float pitch=-Mathf.Asin((aim-eye).normalized.y)*Mathf.Rad2Deg;
                                stable&=(eye-(Vector3)shot.lens).sqrMagnitude<1e-8f&&(!cut||count==0);
                                float half=Mathf.Tan(fov*.5f*Mathf.Deg2Rad);
                                float fill=TVBounds(state.pose,cars[id].MotionBounds,eye,aim,aspect,half);
                                worst=Mathf.Max(worst,fill);
                                float grade=Mathf.Abs(road.At(state.station).grade);
                                slope=Mathf.Max(slope,grade);
                                if(pitch<-.001f)rising++;
                                else if(pitch<=5)shallow++;
                                if(pitch>15)high++;
                                count++;max=Mathf.Max(max,pitch);sum+=pitch;
                                if(seed==0)continue;
                                bool pair=shot.partner>=0&&TVBounds(tape.At(t,shot.partner).pose,
                                    cars[shot.partner].MotionBounds,eye,aim,aspect,half)<=1;
                                if(pair)duels++;
                                if(t<shot.start+.35f||t>shot.end-.35f)continue;
                                if(j==0&&id==0)Pick(0,id,seed,t,10-Mathf.Abs(t-1.45f));
                                if(j>0&&pitch<4&&pair)Pick(1,id,seed,t,10-Mathf.Abs(fill-.58f)*7-pitch);
                                if(grade>.04f)Pick(2,id,seed,t,grade*50+fill-Mathf.Abs(pitch-2)*.14f);
                                if(shot.framing==Director.Framing.Tripod)Pick(3,id,seed,t,fill);
                                if(j>0&&shot.telephoto&&pitch<3)Pick(4,id,seed,t,7-Mathf.Abs(fill-.66f)*6-pitch);
                            }
                            if(seed==0){original+=count;oldLow+=shallow;oldSteep+=high;}
                            else{
                                frames+=count;low+=shallow;steep+=high;up+=rising;pairs+=duels;
                                if(shot.framing==Director.Framing.Tripod)locked++;
                                visible&=worst<=1&&shot.hidden<=shot.blocked;
                            }
                            output.WriteLine(System.FormattableString.Invariant($"{code},{seed},{id},{shot.start:F3},{shot.end:F3},{shot.framing},{shot.telephoto},{shot.hidden},{count},{shallow},{high},{rising},{sum/Mathf.Max(1,count):F3},{max:F3},{worst:F4},{duels},{slope:F3}"));
                        }
                        yield return null;
                    }
                }
                output.Flush();
                Verify(stable&&visible,code+" unchanged cuts, fixed posts and visible body");
                string[] labels={"Start","Battle","Slope","Tripod","Long"};
                for(int j=0;j<preview.Length;j++){
                    var scene=preview[j];
                    if(scene.score==0)continue;
                    subject=scene.id;
                    foreach(int seed in new[]{0,scene.seed}){
                        director.BroadcastSeed=seed;director.PlanShots(road,tape,subject);
                        Scrub(scene.time);yield return Expose(code+"-"+labels[j]+(seed==0?"-Original":"-New"),7);
                    }
                }
                captureVideo=false;Back();yield return ReturnToClub();
            }
            director.BroadcastSeed=saved;
            Verify(up==0&&low>frames*.5f&&low*original>oldLow*frames&&steep*original<oldSteep*frames,
                $"replay pitch <=5° {oldLow}/{original} to {low}/{frames}, >15° {oldSteep} to {steep}, upward {up}");
            Verify(pairs>0&&locked>0,$"replay group frames {pairs}, locked shots {locked}");
        }

        // Measure the projected box, not the car's offset from screen centre.
        // On a locked head a small car can be very near one side of the image.
        static Vector2 CarCoverage(CarPose pose,Bounds body,Vector3 eye,Vector3 aim,float half){
            var inv=Quaternion.Inverse(Quaternion.LookRotation(aim-eye));
            var centre=inv*(pose.center+pose.Orientation*body.center-eye);
            var bodyAxes=inv*pose.Orientation;
            var lo=Vector2.positiveInfinity;
            var hi=Vector2.negativeInfinity;
            for(int k=0;k<8;k++){
                var corner=body.extents;
                if((k&1)==0)corner.x=-corner.x;
                if((k&2)==0)corner.y=-corner.y;
                if((k&4)==0)corner.z=-corner.z;
                var p=centre+bodyAxes*corner;
                var q=new Vector2(p.x*9/16,p.y)/(p.z*half*2);
                lo=Vector2.Min(lo,q);hi=Vector2.Max(hi,q);
            }
            return hi-lo;
        }
        void MeasureReplay(Replay film,Road road,int seed,StreamWriter output){
            director.BroadcastSeed=seed;director.PlanShots(road,film,0);
            int count=0,close=0,run=0,longest=0,upward=0,tiny=0,obscured=0;
            float worst=0,total=0;
            var body=cars[0].MotionBounds;
            for(int step=0;step*.1f<film.End;step++){
                float t=step*.1f;
                var moving=film.At(t,0);
                int shot=director.ShotIndex(t);
                var take=director.shots[shot];
                bool cut=false;
                director.Compose(road,moving,cars[0].model,16/9f,film,0,t,out var eye,out var aim,out float fov,ref cut);
                float half=Mathf.Tan(fov*.5f*Mathf.Deg2Rad);
                var size=CarCoverage(moving.pose,body,eye,aim,half);
                float scale=Mathf.Max(size.x,size.y);
                float pitch=-Mathf.Asin((aim-eye).normalized.y)*Mathf.Rad2Deg;
                float distance=Vector3.Distance(moving.pose.center,eye);
                worst=Mathf.Max(worst,TVBounds(moving.pose,body,eye,aim,16/9f,half));
                total+=scale;count++;
                if(pitch<-.001f)upward++;
                if(scale<.06f)tiny++;
                if(scale>=.45f){close++;run++;longest=Mathf.Max(longest,run);}else run=0;
                // Preserve the physical transform for tracing the selected
                // eyes against the independently exported track meshes.
                var p=moving.pose.center;
                var q=moving.pose.Orientation;
                output.WriteLine(System.FormattableString.Invariant($"{road.code},{film.cars},{seed},{t:F1},{moving.station:F1},{shot},{take.framing},{distance:F2},{size.x:F4},{size.y:F4},{pitch:F3},{fov:F3},{eye.x:F4},{eye.y:F4},{eye.z:F4},{p.x:F4},{p.y:F4},{p.z:F4},{q.x:F6},{q.y:F6},{q.z:F6},{q.w:F6}"));
            }
            output.Flush();
            foreach(var shot in director.shots)obscured+=shot.hidden;
            Verify(worst<=1&&upward==0&&tiny==0&&close<count*.22f&&longest<=40&&obscured<=director.PrimaryBlocks,
                $"DISTANCE {road.code} grid {film.cars} seed {seed} mean {total/count:P1} close {close}/{count} longest {longest*.1f:F1}s tiny {tiny} crop {worst:F3} up {upward} blocked {obscured}/{director.PrimaryBlocks}");
        }

        IEnumerator ReplayDistanceChecks(){
            bool pictures=suite=="fujidistance";
            using var output=new StreamWriter(Path.Combine(inspectionOutput,"screen-distance.csv"));
            output.WriteLine("course,grid,seed,seconds,metres,shot,framing,distance,width,height,pitch,fov,eye_x,eye_y,eye_z,car_x,car_y,car_z,qx,qy,qz,qw");
            int saved=director.BroadcastSeed;
            foreach(int grid in new[]{1,8}){
                ChangeCar(2);pilot.garage[pilot.SlotIndex]=Setup.Factory(2);
                pilot.plan=new WeekendPlan{mode=Discipline.Sprint,grid=grid,laps=3,level=3,course=3,
                    sky=Sky.Day,period=DayPart.Morning};
                inspectionDt=1.35f;StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                Verify(cars.Length==grid,"replay field "+grid);
                if(pictures){
                    while(!started||race.time<220&&Machine.s<race.road.GridLine+race.road.length)yield return null;
                    inspectionDt=1/60f;
                    Change(Page.Pause);StartReplay();hidden=true;play=false;captureVideo=true;
                    MeasureReplay(tape,race.road,0x3167,output);
                    foreach(int station in new[]{340,490,655,750,782,795,808,825,868,1010,1160,1290,1450,1740,1980,2170,2192,2210,2400,2520,
                        2720,2960,3170,3370,3394,3418,3520,3720,3910,4050,4200,4330,4460,4590,4720}){
                        Scrub(OnTape(station));
                        yield return Expose($"FJ-{grid}-{station:0000}",5);
                    }
                    captureVideo=false;Back();
                }else{
                    Change(Page.Pause);
                    // The same field, tune and tyre set can be reused for all
                    // circuits. Only the physics and actual replay are needed.
                    for(int n=0;n<Tracks.Count;n++){
                        var road=courses[(n+3)%Tracks.Count];
                        var drive=new Session(road,Setup.Factory(2),new Assists(),Discipline.Sprint,Sky.Day,3,3,true,grid,DayPart.Morning);
                        var film=new Replay(drive);
                        float stop=drive.player.car.s+road.length;
                        while(drive.time<238&&drive.player.car.s<stop){
                            drive.StepOnce(default);film.Record(drive);
                            if(drive.ticks%4800==0)yield return null;
                        }
                        Verify(drive.player.car.s>=stop,road.code+" whole lap "+grid);
                        foreach(int seed in new[]{0x3167,2813})MeasureReplay(film,road,seed,output);
                        yield return null;
                    }
                }
                yield return ReturnToClub();
            }
            director.BroadcastSeed=saved;
        }
    }
}
