using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    // Two QA drivers and the real road, tyres, powertrain and contact solver.
    // Select the starting interval before a run. Once rolling, neither car is
    // moved, resampled onto a spline or given any steering outside Vehicle.Tick.
    public sealed partial class ClubGame
    {
        static Setup PremiereBody(int model){
            var t=DriftGarage.Make(model);
            bool rotary=Model.All[model].file=="FD";
            t.enamel=(rotary?0xffc108:0xf9faf6)+1;
            t.pearl=(rotary?0xffdb25:0xfafcff)+1;
            t.alloy=(rotary?0x4e555b:0x454548)+1;
            t.marks=Array.Empty<Mark>();t.stripes=t.number=t.bonnet=t.canopy=0;
            t.NormaliseDesign();return t;
        }
        static SlideTestDriver PremiereStart(Vehicle v,bool tc,float speedFJ=15,float station=713,float entry=-3){
            float speed=tc?16.75f:speedFJ;
            v.Reset(tc?204:station,tc?-1:entry,speed);
            return new SlideTestDriver(1,speed,25,12,12,1,tc?283:765,speed);
        }
        static float InnerShoulder(Vehicle v){
            float best=100;
            foreach(var w in v.wheels){
                V2 centre=v.position+v.Forward*w.z+v.Right*w.x;
                v.road.Project(centre,v.s+w.z,out float across,out var edge);
                best=Mathf.Min(best,edge.width-across-w.width*.5f);
            }
            return best;
        }
        void ApexTable(Setup[] models,float leadSpeed,float followSpeed){
            using var output=new StreamWriter(Path.Combine(inspectionOutput,"apex.csv"));
            output.WriteLine("id,start,line,tick,s,d,x,z,slip,rack,kerb,speed");
            for(int i=0;i<2;i++)for(int start=709;start<=718;start+=1)for(int lane=-8;lane<=9;lane++){
                var v=i==0?new Session(race.road,models[i],Machine.aids,plan.mode,plan.sky,plan.Length,plan.level,
                    false,2,plan.TimeOfDay,0,drySelection,entryEnergy).player.car:
                    new Vehicle(race.road,models[i],Setup.Sideways());
                var hand=PremiereStart(v,false,i==0?leadSpeed:followSpeed,start,lane*.5f);
                for(int k=0;k<=990;k++){
                    if(k%6==0)
                        output.WriteLine(FormattableString.Invariant($"{i},{start},{lane*.5:F1},{k},{v.s:F3},{v.d:F3},{v.Mid.x:F3},{v.Mid.z:F3},{BetaSlip(v):F2},{v.steer:F4},{InnerShoulder(v):F4},{v.Speed:F2}"));
                    v.Tick(hand.Sample(v,k));
                }
            }
        }
        static float BetaSlip(Vehicle v)=>-Mathf.Atan2(v.vr,v.vf)*Mathf.Rad2Deg;
        static bool BetaCounter(Vehicle v){
            float a=BetaSlip(v);
            return a>14&&a<38&&v.steer<0&&v.Speed>7&&v.handbrake<.05f;
        }
        // Choose an initial head start from independent sighting laps.
        // Penalise cars which crowd one another, not just their mean gap.
        int PremiereGap(Setup[] models,bool tc,int ticks,int lead,float leadSpeed,float followSpeed,float goal,float station,float home,float guest){
            V2[,] path=new V2[2,ticks+324];
            for(int slot=0;slot<2;slot++){
                // The grid prepares the driver with a dry weather tune, warm
                // wheels, grid reset and the track water map. Match that
                // initialization before predicting the following distance.
                var v=slot==0?new Session(race.road,models[0],Machine.aids,plan.mode,plan.sky,plan.Length,plan.level,
                    false,2,plan.TimeOfDay,0,drySelection,entryEnergy).player.car:
                    new Vehicle(race.road,models[slot],Setup.Sideways());
                var hand=PremiereStart(v,tc,slot==lead?leadSpeed:followSpeed,station,slot==0?home:guest);
                for(int i=0;i<path.GetLength(1);i++){
                    path[slot,i]=v.Mid;v.Tick(hand.Sample(v,i));
                }
            }
            float best=float.MaxValue,predicted=0;int selected=120;
            for(int delay=tc?222:54;delay<=318;delay+=goal<6?1:6){
                float score=0,closest=100;
                for(int i=0;i<ticks;i+=4){
                    float gap=(path[lead,i+delay]-path[1-lead,i]).Length;
                    closest=Mathf.Min(closest,gap);
                    float delta=gap-goal;
                    score+=delta*delta*(i>240&&i<1152?1:.22f);
                }
                float error=Mathf.Max(0,Mathf.Min(5.42f,goal-.35f)-closest);
                score+=error*error*90000;
                if(score<best){best=score;selected=delay;predicted=closest;}
            }
            Debug.Log($"PAIR interval={selected} expected={predicted:F3}");return selected;
        }
        IEnumerator PremiereSlide(bool tc,int leader,string name){
            bool white=!tc&&reelCuts.ContainsKey("FJ/White");
            bool dusk=!tc&&(white||reelCuts.ContainsKey("FJ/Twilight"));if(white)leader=0;
            int ae=Array.FindIndex(Model.All,m=>m.file=="Trueno");
            int fd=Array.FindIndex(Model.All,m=>m.file=="FD");
            var models=new[]{PremiereBody(ae),PremiereBody(fd)};
            ChangeCar(ae);pilot.driftAids=Setup.Sideways();
            pilot.plan=new WeekendPlan{grid=2,course=Array.IndexOf(Tracks.Code,tc?"TC":"FJ"),
                mode=Discipline.Sprint,sky=Sky.Day,period=tc?DayPart.Morning:DayPart.Dusk};
            plan=pilot.plan.Copy();series=null;
            submitted=models[0];drySelection=submitted.tyre;entryEnergy=-1;
            holdGuidePose=true;
            Begin(false);yield return WaitPage(Page.Run,1800);
            if(page!=Page.Run||race.field.Length!=2){Verify(false,"two entrants at "+name);yield break;}
            started=true;countdown=0;gridCameras=false;
            var partner=new Vehicle(race.road,models[1],Setup.Sideways());
            var second=new Entrant(1,"FD3S",partner,1){manualDriver=true,started=true,rank=leader==1?1:2};
            race.field[1]=second;
            second.lowBeam=Player.lowBeam;second.MoveLights(0);
            Player.rank=3-second.rank;Player.started=true;Player.followGrid=false;
            cars[1].Dispose();cars[1]=new RoadCar(transform,models[1],false,false,second.lampTravel);
            cars[1].Register(Registration.ForCar(null,fd,1));cars[1].SeatDriver();cars[1].LoadDetails();
            var group=new[]{Machine,partner};
            int ticks=white?1130:tc?1944:1632,raiseAE=414,raiseFD=506;
            if(white&&reelCuts.TryGetValue("FJ/Beam",out var lamps)){
                raiseAE=(int)ReelNumber(lamps,1,414,180,750);
                raiseFD=(int)ReelNumber(lamps,2,506,220,785);
                reelCuts.Remove("FJ/Beam");
            }
            float leadSpeed=15,followSpeed=15;
            if(white&&reelCuts.TryGetValue("FJ/Speed",out var speeds)){
                leadSpeed=ReelNumber(speeds,1,15.68f,12,19);
                followSpeed=ReelNumber(speeds,2,14.35f,12,18);reelCuts.Remove("FJ/Speed");
            }else if(white){leadSpeed=15.68f;followSpeed=14.35f;}
            float goal=6.32f;
            if(white&&reelCuts.TryGetValue("FJ/Gap",out var distance)){
                goal=ReelNumber(distance,1,5,4.74f,6.31f);reelCuts.Remove("FJ/Gap");
            }
            float station=713,guestStation=713,home=-3,guest=-3;int gapTicks=0;
            if(white&&reelCuts.Remove("FJ/Scout"))ApexTable(models,leadSpeed,followSpeed);
            if(white&&reelCuts.TryGetValue("FJ/Apex",out var approach)){
                station=ReelNumber(approach,1,713,701,722);
                guestStation=ReelNumber(approach,5,station,701,722);
                home=ReelNumber(approach,2,-3,-6.5f,6.5f);guest=ReelNumber(approach,3,-3,-6.5f,6.5f);
                gapTicks=(int)ReelNumber(approach,4,0,0,260);
                ticks=835;
                reelCuts.Remove("FJ/Apex");
            }
            if(gapTicks==0)gapTicks=PremiereGap(models,tc,ticks,leader,leadSpeed,followSpeed,goal,station,home,guest);
            var controls=new[]{PremiereStart(group[0],tc,leader==0?leadSpeed:followSpeed,station,home),PremiereStart(group[1],tc,leader==1?leadSpeed:followSpeed,guestStation,guest)};
            for(int tick=0;tick<gapTicks;tick++)
                group[leader].Tick(controls[leader].Sample(group[leader],tick));
            foreach(var entry in race.field){
                entry.BeginLap();
                if(dusk){entry.lowBeam=false;entry.lampTravel=0;}
            }
            race.time=0;race.ticks=0;
            Snapshot(now);Snapshot(last);tape.RecordInitial(race);
            float separation=100,together=0,maxAngle=0;
            int hits=0,outside=0;
            using(var log=new StreamWriter(Path.Combine(inspectionOutput,name+"-motion.csv"))){
                log.WriteLine("time,gap,aeStation,fdStation,aeSlip,fdSlip,aeRack,fdRack,aeWheel,fdWheel,aeSpeed,fdSpeed,aeSmoke,fdSmoke,aeInsideEdge,fdInsideEdge,aeOffset,fdOffset");
                for(int i=0;i<ticks;i++){
                    for(int j=0;j<2;j++){
                        var v=group[j];
                        v.Tick(controls[j].Sample(v,i+(j==leader?gapTicks:0)));
                        outside=Mathf.Max(outside,v.outside);
                        maxAngle=Mathf.Max(maxAngle,Mathf.Abs(BetaSlip(v)));
                    }
                    var a=group[0];var b=group[1];
                    float gap=(a.Mid-b.Mid).Length;
                    if(Contacts.Resolve(a,b)>.001f)hits++;
                    separation=Mathf.Min(gap,separation);
                    if(BetaCounter(a)&&BetaCounter(b))together+=SMath.Step;
                    if(dusk){
                        // The leader raises its lamps first, the second driver follows.
                        // Record the production headlamp linkage in the replay.
                        second.lowBeam=i>=(white?raiseFD:445);Player.lowBeam=i>=(white?raiseAE:546);
                        second.MoveLights(SMath.Step);Player.MoveLights(SMath.Step);
                    }
                    race.ticks++;race.time=race.ticks*SMath.Step;
                    tape.Record(race);
                    if(race.ticks%(240/Replay.frames)==0){
                        effects.Record();
                        log.WriteLine(FormattableString.Invariant($"{race.time:F5},{gap:F4},{a.s:F3},{b.s:F3},{BetaSlip(a):F3},{BetaSlip(b):F3},{a.steer:F5},{b.steer:F5},{a.wheels[0].steer:F5},{b.wheels[0].steer:F5},{a.Speed:F4},{b.Speed:F4},{a.wheels[2].tread.smoke:F5},{b.wheels[2].tread.smoke:F5},{InnerShoulder(a):F4},{InnerShoulder(b):F4},{a.d:F3},{b.d:F3}"));
                    }
                }
            }
            Snapshot(now);Snapshot(last);
            Debug.Log($"TANDEM {name} lead={leader} interval={gapTicks} paired={together:F3}s min={separation:F2}m max={maxAngle:F2} contacts={hits} outside={outside} walls={Machine.wallHits+partner.wallHits}");
            Verify(together>1.15f&&maxAngle<44&&separation>4.35f&&hits==0&&
                outside==0&&Machine.wallHits+partner.wallHits==0,"two controlled drifts "+name);
            Change(Page.Pause);StartReplay();hidden=true;play=false;rate=1;
            rig.film.fixedMeter=true;
            if(tc){
                yield return BetaTake(name,"Double",Viewpoint.Free,.20f,424,0,15,5.4f,1.73f,-23,.44f);
                yield return BetaTake(name,"Side",Viewpoint.Free,.85f,279,0,-61,15,2.43f,24,.49f);
                yield return BetaTake(name,"Rail",Viewpoint.Trackside,.15f,460,0);
                yield return BetaTake(name,"Inside",Viewpoint.Cockpit,.45f,335,1);
                yield return BetaTake(name,"Draft",Viewpoint.Free,.63f,360,1,-162,4,1.39f,-19,.45f);
                yield return BetaTake(name,"Rear",Viewpoint.Chase,.30f,404,1);
            }else{
                if(white)yield return BetaTake(name,"White",Viewpoint.Free,.989f,266,0,18,3.1f,1.34f,11,.446f);
                if(dusk&&!white)yield return BetaTake(name,"Twilight",Viewpoint.Free,.075f,492,1,5,4.35f,1.435f,20,.445f);
                yield return BetaTake(name,"Ridge",Viewpoint.Free,.12f,375,1,8,4.5f,1.52f,24,.44f);
                yield return BetaTake(name,"Side",Viewpoint.Free,.35f,308,1,-39,13.5f,1.85f,-31,.51f);
                yield return BetaTake(name,"Rail",Viewpoint.Trackside,.09f,390,1);
                yield return BetaTake(name,"Mirror",Viewpoint.Cockpit,.4f,284,0);
                yield return BetaTake(name,"Wake",Viewpoint.Free,.33f,360,0,164,4.1f,1.58f,22,.47f);
            }
            captureVideo=holdGuidePose=false;rig.film.fixedMeter=false;
            Back();yield return ReturnToClub();
        }

        // cuts.txt lines: TC/Double   seconds-offset frames driver yaw pitch distance orbit
        // The shot names and output paths are fixed, including when tuning a lens.
        IEnumerator BetaTake(string scene,string lensName,Viewpoint lens,float t,int n,int watch,
            float yaw=0,float pitch=0,float zoom=1,float arc=0,float pair=0){
            if(reelGroups.Count>0){
                string key=scene+"/"+lensName;
                if(!reelCuts.TryGetValue(key,out var row))yield break;
                reelCuts.Remove(key);
                t+=ReelNumber(row,1,0,-6,6);
                n=(int)ReelNumber(row,2,n,36,500);watch=(int)ReelNumber(row,3,watch,0,1);
                yaw=ReelNumber(row,4,yaw,-360,360);pitch=ReelNumber(row,5,pitch,-4,70);
                zoom=ReelNumber(row,6,zoom,.74f,4);arc=ReelNumber(row,7,arc,-160,160);
            }
            string label=scene+lensName;
            // Use the game replay interpolation at two thirds speed. The
            // actual mixer follows the same clock as the picture.
            bool twilight=lensName=="Twilight"||lensName=="White";
            float stride=twilight?1f/90f:PrintStep;
            if(lensName=="White"&&reelCuts.TryGetValue("FJ/Timebase",out var sampling)){
                // More camera exposures per simulated second. The native replay
                // and engine synth run off this same timebase, never repeated frames.
                stride=1f/ReelNumber(sampling,1,144,60,180);
                reelCuts.Remove("FJ/Timebase");
            }
            bool pushIn=false,transfer=false;
            float settle=0;
            if(lensName=="White"&&reelCuts.TryGetValue("FJ/Finish",out var finalGlance)){
                settle=ReelNumber(finalGlance,1,.078f,-.15f,.15f);reelCuts.Remove("FJ/Finish");
            }
            float rackStart=.31f,rackFinish=.84f,rackWeight=.96f,finalSlope=4;
            if(lensName=="White"&&reelCuts.TryGetValue("FJ/Rack",out var rack)){
                transfer=true;
                rackStart=ReelNumber(rack,1,.31f,.05f,.57f);rackFinish=ReelNumber(rack,2,.82f,.62f,1);
                rackWeight=ReelNumber(rack,3,.97f,0,1.2f);finalSlope=ReelNumber(rack,4,4,0,17);
                reelCuts.Remove("FJ/Rack");
            }
            float rollIn=1,rise=pitch,endYaw=yaw+arc,pull=1,sweep=.52f;
            if(lensName=="White"&&reelCuts.TryGetValue("FJ/Dolly",out var slider)){
                pushIn=true;
                rollIn=ReelNumber(slider,1,1.82f,.6f,3.5f);
                rise=ReelNumber(slider,2,8,0,29);
                endYaw=ReelNumber(slider,3,endYaw,-170,170);
                pull=ReelNumber(slider,4,1.04f,.54f,1.4f);
                sweep=ReelNumber(slider,5,.52f,.21f,.95f);
                reelCuts.Remove("FJ/Dolly");
            }
            if(float.IsNaN(t+yaw+pitch+zoom+arc)||watch<0||watch>1||n<36||t<0||t+n*stride>=tape.End){
                Verify(false,label+" invalid trim or framing");yield break;
            }
            bool still=suite=="betascout";
            recordingReel=true;captureVideo=true;hidden=true;rate=stride/PrintStep;play=false;
            subject=watch;director.PlanShots(race.road,tape,watch);SetAngle(lens);
            director.PhotoDefault();director.elevation=pitch;director.zoom=zoom;
            void ComposePair(int k){
                if(lens!=Viewpoint.Free)return;
                float turn=yaw+arc*SMath.Smooth(Mathf.Clamp01((k+1f)/n)),slope=pitch;
                if(lensName=="White"){
                    float u=(k+.5f)/n;
                    director.zoom=zoom*(1-.065f*SMath.Smooth(u));
                    if(pushIn){
                        // Move with the front car, gently brake the dolly as
                        // the second grille emerges, widen a little on exit.
                        float inT=SMath.Smooth(Mathf.InverseLerp(-.032f,sweep,u));
                        float outT=SMath.Smooth(Mathf.InverseLerp(sweep,1.11f,u));
                        director.zoom=Mathf.Lerp(rollIn,zoom,inT)+zoom*(pull-1)*outT;
                        slope=director.elevation=Mathf.Lerp(rise,pitch,inT)+(transfer?(finalSlope-pitch)*outT:0);
                        turn=yaw+arc*inT+(endYaw-yaw-arc)*outT;
                    }
                }else if(twilight){
                    float blend=SMath.Smooth(Mathf.InverseLerp(.59f,.99f,(k+.5f)/n));
                    turn-=blend*5;
                    director.zoom=zoom*(1+.16f*blend);
                }
                director.azimuth=turn;
                float clock=t+(k+1)*stride;
                var p=tape.At(clock,watch).pose;
                var d=tape.At(clock,1-watch).pose.center-p.center;
                var look=p.Heading*Quaternion.Euler(-slope,turn,0)*Vector3.forward;
                var axis=Quaternion.LookRotation(-look);
                float gap=Vector3.Dot(d,look);
                // Balance both vehicles in the moving frame. Only use the
                // virtual operator's pan and tilt, never adjust car poses.
                float w=pair*Mathf.Clamp(1+.52f*gap/(6.861f*(pushIn?director.zoom:zoom)),.6f,1.31f);
                if(transfer){
                    float focus=SMath.Smooth(Mathf.InverseLerp(rackStart,rackFinish,(k+.5f)/n));
                    float weight=Mathf.Lerp(.035f,rackWeight,focus);
                    float forward=6.861f*director.zoom;
                    w=weight*forward/Mathf.Max(.5f,forward-gap);
                }
                director.offset=new Vector2(w*Vector3.Dot(d,axis*Vector3.right),
                    .048f+w*Vector3.Dot(d,axis*Vector3.up));
                if(settle!=0){
                    // Keep the leader in the foreground. Give the inside car
                    // a little more air only over the final 48 film frames.
                    float ease=SMath.Smooth(Mathf.InverseLerp(n-4f-48f*(1f/90)/stride,n-4f,k));
                    director.offset.x-=settle*ease*6.861f*director.zoom*.8865f;
                }
            }
            int lead=still?0:Mathf.Clamp((int)(t*60),0,24);
            ComposePair(-lead);Scrub(t-lead*stride);yield return WaitFrames(7);
            if(!still){OpenReelSound();play=true;}
            rate=stride/PrintStep;
            var end=new WaitForEndOfFrame();
            string folder=Path.Combine(inspectionOutput,label);
            Directory.CreateDirectory(folder);
            Debug.Log($"BETA {label} {n} {t:F3} {watch} {lens}");
            int saved=0,visible=0,together=0,cuts=0,missed=0;
            using(var csv=new StreamWriter(Path.Combine(inspectionOutput,label+".csv"))){
                csv.WriteLine("frame,seconds,station,speed,rpm,gear,throttle,kerb,service,cut,angle,x,y,z,motor,peakCue,aeX,aeY,fdX,fdY,aeSlip,fdSlip,aeRack,fdRack,smoke,aeLamp,fdLamp");
                for(int i=-lead;i<n;i++){
                    if(still&&i!=n-1&&i%Math.Max(1,n/10)!=0)continue;
                    ComposePair(i);
                    if(still){Scrub(t+(i+1)*stride);yield return WaitFrames(4);}
                    yield return null;yield return end;
                    if(!still){
                        if(i==0)mixCapture.FilmStart();
                        mixCapture.Print(sound.motor);
                    }
                    if(i<0)continue;
                    if(!still&&Mathf.Abs(reelTime-t-(i+1)*stride)>.001f)missed++;
                    var camera=rig.camera;
                    var a=frame[0].pose;var b=frame[1].pose;
                    var x=camera.WorldToViewportPoint(a.center+Vector3.up*.64f);
                    var y=camera.WorldToViewportPoint(b.center+Vector3.up*.64f);
                    if(x.z>0&&y.z>0&&Mathf.Min(x.x,x.y,y.x,y.y)>.025f&&Mathf.Max(x.x,x.y,y.x,y.y)<.975f){
                        visible++;
                        if(Mathf.Abs(a.driftAngle)>14&&Mathf.Abs(b.driftAngle)>14&&a.steer<0&&b.steer<0)together++;
                    }
                    if(i>0&&director.CutThisFrame)cuts++;
                    var p=frame[watch].pose;var eye=camera.transform.position;
                    csv.WriteLine(FormattableString.Invariant($"{i},{reelTime:F6},{frame[watch].station:F3},{p.speed:F3},{p.rpm:F1},{p.gear},{p.throttle:F3},{ContactSound.Part(p.contactSound.surface,0):F3},{frame[watch].pit:F3},{(director.CutThisFrame?1:0)},{camera.fieldOfView:F3},{eye.x:F3},{eye.y:F3},{eye.z:F3},{sound.motor.rpm:F1},{sound.motor.beepId},{x.x:F4},{x.y:F4},{y.x:F4},{y.y:F4},{a.driftAngle:F3},{b.driftAngle:F3},{a.steer:F5},{b.steer:F5},{effects.haze.Volumes},{a.lampTravel:F4},{b.lampTravel:F4}"));
                    var image=ScreenCapture.CaptureScreenshotAsTexture();
                    try{File.WriteAllBytes(Path.Combine(folder,i.ToString("D5")+".jpg"),image.EncodeToJPG(still?91:98));}
                    finally{VFX.Drop(image);}
                    saved++;
                }
            }
            play=recordingReel=false;rate=1;
            Debug.Log($"DUO {label} both={visible}/{saved} sliding={together} cuts={cuts}");
            if(!still){
                sound.FilmPrint(false);
                bool valid=mixCapture.Finish(inspectionOutput,label);
                Verify(valid&&mixCapture.Count==n*1600&&saved==n&&missed==0,$"{label} aligned {saved} frames, missed {missed}");
                File.WriteAllText(Path.Combine(inspectionOutput,label+".done"),saved.ToString());
            }
            yield return null;
        }
        IEnumerator BetaTrailerChecks(){
            if(!Pilot.Trial||!ReelSelection())yield break;
            bool scout=suite=="betascout";
            if(!scout&&!(Screen.width==1920&&Screen.height==1080)){Verify(false,"1080p tandem");yield break;}
            if(!scout)mixCapture=rig.camera.gameObject.AddComponent<MixCapture>();
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.view=0;pilot.exposure=100;pilot.art=0;pilot.speedBlur=true;
            pilot.guide=pilot.brakeArea=pilot.braking=pilot.mirror=pilot.ghost=false;
            pilot.audio.music=0;inspectionDt=PrintStep;director.BroadcastSeed=0;
            try{
                if(reelGroups.Count==0||reelGroups.Contains("TC"))yield return PremiereSlide(true,0,"TC");
                if(reelGroups.Count==0||reelGroups.Contains("FJ"))yield return PremiereSlide(false,1,"FJ");
                Verify(reelCuts.Count==0,"all selected tandem shots accounted for");
            }finally{
                recordingReel=captureVideo=holdGuidePose=false;
                rig.film.fixedMeter=false;sound.FilmPrint(false);
                reelGroups.Clear();reelCuts.Clear();
            }
        }
    }
}
