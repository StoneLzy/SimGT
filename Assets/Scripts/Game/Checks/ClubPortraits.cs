using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Private recorder only. The same simulation supplies the insert
        // and the portrait. All tracking uses Director's constrained Free lens.
        readonly struct Portrait{
            public readonly string key;
            public readonly int venue,paint;
            public readonly DayPart sun;
            public readonly float at,yaw,arc,rise,reach,detail;
            public readonly int length;
            public Portrait(string key,int venue,int paint,DayPart sun,float at,float yaw,float arc,
                float rise,float reach,int length,float detail=0){
                this.key=key;this.venue=venue;this.paint=paint;this.sun=sun;this.at=at;
                this.yaw=yaw;this.arc=arc;this.rise=rise;this.reach=reach;this.length=length;this.detail=detail;
            }
        }
        IEnumerator PortraitChecks(){
            if(!Pilot.Trial||!inspecting||!reelGroups.Contains("portrait"))yield break;
            director.BroadcastSeed=0;pilot.guide=pilot.brakeArea=pilot.braking=false;
            foreach(var p in new[]{
                new Portrait("E36",8,-2,DayPart.Morning,11.36f,-149,-43,4.1f,1.17f,208,128),
                new Portrait("SLS",6,-2,DayPart.Morning,13.1f,18,40,2.65f,1.16f,252,-150),
                new Portrait("AMGGT16",7,-2,DayPart.Noon,15.7f,137,28,2.7f,1.15f,254,36),
                new Portrait("Kenmeri",2,0,DayPart.Morning,8.25f,37,-42,3,1.10f,197,162),
                new Portrait("Yaris",4,3,DayPart.Morning,9.42f,-134,-29,2.4f,1.08f,159),
                new Portrait("GRYaris",4,0,DayPart.Morning,10.2f,-161,-47,2.3f,1.04f,186,-48),
                new Portrait("Altezza",10,-1,DayPart.Dusk,11.5f,-38,-37,2.8f,1.12f,204,-100),
                new Portrait("Supra",3,-2,DayPart.Morning,14.8f,38,-43,2.6f,1.11f,186,27),
                new Portrait("M3Comp",6,0,DayPart.Morning,20.5f,36,-35,3.8f,1.13f,208,-14),
                new Portrait("AMGGT",7,-2,DayPart.Morning,14.3f,-32,28,2.5f,1.09f,184,24),
                new Portrait("LC500",9,0,DayPart.Dusk,14.6f,69,-36,2.1f,1.15f,183,-121),
                new Portrait("GT3RS",11,3,DayPart.Morning,24.8f,-31,50,5.1f,1.16f,232,-152),
                new Portrait("MustangGT3",5,0,DayPart.Morning,11.2f,33,-45,1.85f,1.21f,218,-21),
                new Portrait("M4GT3",6,0,DayPart.Noon,18.1f,-129,-36,3.7f,1.2f,183,36),
                new Portrait("MaseratiGT3",8,0,DayPart.Morning,10.6f,62,-41,3.2f,1.23f,205,-149),
                new Portrait("AMGGT3",7,0,DayPart.Noon,14.7f,-40,33,1.4f,1.2f,187,-131),
                new Portrait("SupraGT300",3,0,DayPart.Dusk,14.95f,143,42,4.1f,1.14f,194,46),
                new Portrait("CorvetteGT3",12,0,DayPart.Dusk,16.7f,48,-56,3.0f,1.23f,213,139),
                new Portrait("FerrariGT3",8,0,DayPart.Noon,11.8f,-35,43,1.9f,1.18f,207,-150),
            }){
                string name="portrait/"+p.key;
                bool main=reelCuts.ContainsKey(name),detail=reelCuts.ContainsKey(name+"In");
                bool departure=reelCuts.ContainsKey(name+"Exit");
                if(!main&&!detail&&!departure)continue;
                int id=Array.FindIndex(Model.All,m=>m.file==p.key);
                if(id<0)throw new InvalidOperationException(p.key);
                ChangeCar(id);
                pilot.garage[pilot.SlotIndex]=p.paint==-1?Coachbuilder.Make(id):Setup.Factory(id);
                if(p.paint>=0)pilot.Tune.paint=p.paint;
                Refresh();
                pilot.plan=new WeekendPlan{laps=3,course=p.venue,grid=3,level=3,mode=Discipline.Sprint,sky=Sky.Day,period=p.sun};
                inspectionDt=.25f;StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run){Verify(false,"portrait drive "+name);yield break;}
                while(page==Page.Run&&(!started||race.time<p.at+10))yield return null;
                if(page!=Page.Run){Verify(false,"portrait tape "+name);yield break;}
                Change(Page.Pause);StartReplay();play=false;
                if(detail)yield return PortraitTake(p,true);
                if(main)yield return PortraitTake(p,false);
                if(departure)yield return PortraitTake(p,false,true);
                Back();yield return ReturnToClub();
            }
            Verify(reelCuts.Count==0,"all selected portraits printed");
        }
        IEnumerator PortraitTake(Portrait p,bool detail,bool departure=false){
            var label=p.key+(detail?"In":departure?"Exit":"");
            string key="portrait/"+label;
            var row=reelCuts[key];reelCuts.Remove(key);
            var start=p.at+(detail?-1.84f:0)+ReelNumber(row,1,0,-4,4);
            var n=(int)ReelNumber(row,2,detail?99:p.length,48,328);
            var axis=ReelNumber(row,4,detail?p.detail:p.yaw,-360,360);
            var height=ReelNumber(row,5,detail?(p.key=="GT3RS"?9.3f:3.4f):p.rise,-2.5f,45);
            var reach=ReelNumber(row,6,detail?.539f:p.reach,.39f,2.7f);
            var arc=ReelNumber(row,7,detail?Mathf.Sign(axis)*14.5f:p.arc,-150,150);
            if(!float.IsFinite(start+axis+height+reach+arc)||start<tape.Start||start+n*PrintStep>=tape.End){
                Verify(false,"invalid portrait "+key);yield break;
            }
            subject=0;inspectionDt=PrintStep;recordingReel=captureVideo=hidden=true;
            string move=!detail&&row.Length>=4?row[3]:"-";
            rate=1;play=false;SetAngle(move=="Pan"?Viewpoint.Trackside:Viewpoint.Free);director.PhotoDefault();
            void Stage(int i){
                float u=Mathf.Clamp01((i+1f)/n);
                // Keep a little track motion through a cut. Accelerate only
                // the rail, not the car, sunlight, smoke or engine pitch.
                float t=Mathf.Lerp(u,SMath.Smooth(u),.61f),turn=axis+arc*t;
                director.azimuth=turn;
                director.elevation=height+(detail?1.9f:4.4f)*(1-t);
                director.zoom=reach*(detail?Mathf.Lerp(.958f,1.085f,t):Mathf.Lerp(1.155f,.96f,t));
                director.tilt=0;
                if(move=="Tail"||move=="Rim"||move=="Badge"||move=="Optics"){
                    // A complete corner becomes a detail insert without a cut.
                    // The camera stays outside the body. The optical axis follows
                    // a point attached to the physical pose of this exact frame.
                    bool back=move=="Tail",rim=move=="Rim",crest=move=="Badge";
                    var pose=tape.At(start+(i+1)*PrintStep,0).pose;
                    var m=cars[0].model;
                    float stage=SMath.Smooth(Mathf.InverseLerp(-.125f,.978f,u)),sideSign=Mathf.Sign(Mathf.Sin(axis*Mathf.Deg2Rad));
                    var focal=new Vector3(sideSign*m.width*(rim?.46f:crest?0:back?.305f:.348f),
                        (rim?.365f:back?.724f:crest?.59f:.657f)-.661f,
                        (back?-.453f:rim?.293f:.452f)*m.length-m.BumperBias);
                    float drop=SMath.Smooth(Mathf.InverseLerp(0,.95f,u));
                    director.tilt=(crest?0:rim?5:back?-4:3)*stage;
                    director.elevation=height+(back?8.8f:rim?2.5f:7f)*(1-drop);
                    director.zoom=Mathf.Lerp(ReelNumber(row,8,1.16f,.65f,2.1f),reach,stage);
                    var vector=pose.Orientation*focal*Mathf.Lerp(.085f,1,drop);
                    var forward=pose.Heading*Quaternion.Euler(-director.elevation,turn,0)*Vector3.forward;
                    var basisA=Quaternion.LookRotation(-forward);
                    float delta=6.861f*director.zoom;
                    float size=delta/Mathf.Max(.54f,delta-Vector3.Dot(vector,forward));
                    director.offset=new Vector2(Vector3.Dot(vector,basisA*Vector3.right),Vector3.Dot(vector,basisA*Vector3.up))*size;
                    return;
                }
                if(!detail){
                    // Play out the complete silhouette. The car can draw level with
                    // the camera, run away, or enter a wider banked shot.
                    // Rotate the actual lens about its optical axis. The
                    // world, occlusion and glass are projected at this angle.
                    // Text is applied separately and stays horizontal.
                    if(move=="Rake"||move=="Lift"||move=="Dutch"){
                        if(move=="Rake"){
                            director.tilt=Mathf.Lerp(-12,-4.5f,t);
                            director.elevation=height+1.25f*(1-t);
                            director.zoom=reach*Mathf.Lerp(1.075f,.952f,t);
                        }else if(move=="Lift"){
                            director.tilt=Mathf.Lerp(3.5f,11.5f,t);
                            director.elevation=height+10.52f*t*t;
                            director.zoom=reach*Mathf.Lerp(.985f,1.28f,t);
                        }else{
                            director.tilt=-6.5f;director.elevation=height;
                            director.zoom=reach;
                        }
                        director.offset=new Vector2(-.18f,-.273f);return;
                    }
                    if(move=="Glide"){
                        // Let the lens lag behind an accelerating vehicle.
                        director.elevation=height+7f*(1-t);
                        director.offset=new Vector2(Mathf.Lerp(-.48f,.75f,t),-.22f);
                        director.zoom=reach*Mathf.Lerp(.91f,1.39f,t);return;
                    }
                    if(move=="Crane"){
                        director.elevation=height+33f*t;
                        director.offset=new Vector2(.27f,-.19f);
                        director.zoom=reach*Mathf.Lerp(.95f,1.49f,t);return;
                    }
                    if(move=="Sweep"){
                        director.elevation=height+8f*(1-t);
                        director.offset=new Vector2(-.13f-.4f*t,-.24f);
                        director.zoom=reach*Mathf.Lerp(1.38f,.94f,t);return;
                    }
                    if(move=="Side"){
                        director.elevation=height+1.4f*(1-t);
                        director.offset=new Vector2(Mathf.Lerp(-.81f,.49f,t),-.31f);
                        director.zoom=reach*(1+.028f*Mathf.Sin(t*Mathf.PI));return;
                    }
                    if(move=="Rise"){
                        director.elevation=height+11*t;
                        director.offset=new Vector2(-.41f,-.27f);
                        director.zoom=reach*Mathf.Lerp(.93f,1.29f,t);return;
                    }
                    if(move=="Swoop"){
                        director.elevation=height+20*(1-t)*(1-t);
                        director.offset=new Vector2(.14f-.57f*t,-.27f);
                        director.zoom=reach*Mathf.Lerp(1.43f,.98f,t);return;
                    }
                    director.offset=new Vector2(Mathf.Lerp(-.43f,-.21f,t),-.22f);
                    return;
                }
                var q=tape.At(start+(i+1)*PrintStep,0).pose;
                var model=cars[0].model;
                bool wing=p.key=="GT3RS",wheel=p.key=="Altezza"||p.key=="LC500";
                float side=Mathf.Sign(Mathf.Sin(axis*Mathf.Deg2Rad));
                var insert=new Vector3(side*model.width*(wheel?.44f:wing?.24f:.28f),
                    (wing?1.105f:wheel?.48f:.628f)-.661f,Mathf.Sign(Mathf.Cos(axis*Mathf.Deg2Rad))*
                    model.length*(wheel?.257f:wing?.375f:.412f)-model.BumperBias);
                insert.z+=wheel?(t-.5f)*.93f:0;
                Vector3 target=q.Orientation*insert;
                var dir=q.Heading*Quaternion.Euler(-director.elevation,turn,0)*Vector3.forward;
                var basis=Quaternion.LookRotation(-dir);
                float dist=6.861f*director.zoom;
                var factor=dist/Mathf.Max(.7f,dist-Vector3.Dot(target,dir));
                director.offset=new Vector2(Vector3.Dot(target,basis*Vector3.right)*factor,Vector3.Dot(target,basis*Vector3.up)*factor);
            }
            int lead=Scouting?0:24;Stage(-lead);Scrub(start-lead*PrintStep);yield return WaitFrames(6);
            if(!Scouting){OpenReelSound();play=true;}
            var ready=new WaitForEndOfFrame();
            var dest=Path.Combine(inspectionOutput,label);
            Directory.CreateDirectory(dest);
            int count=0,miss=0;
            Debug.Log($"PORTRAIT {label} {n} {start:F3} {axis:F2}");
            using(var log=new StreamWriter(dest+".csv")){
                log.WriteLine("frame,seconds,station,speed,rpm,gear,throttle,kerb,service,cut,angle,x,y,z,motor,peakCue,screenX,screenY");
                for(int i=-lead;i<n;i++){
                    if(Scouting&&i!=n-1&&i%Math.Max(1,n/5)!=0)continue;
                    Stage(i);
                    float clock=start+(i+1)*PrintStep;
                    if(Scouting){Scrub(clock);yield return WaitFrames(3);}
                    yield return null;yield return ready;
                    if(!Scouting){
                        if(i==0)mixCapture.FilmStart();
                        mixCapture.Print(sound.motor);
                    }
                    if(i<0)continue;
                    if(!Scouting&&Mathf.Abs(reelTime-clock)>.001f)miss++;
                    var s=frame[0].pose;var eye=rig.camera.transform.position;
                    var view=rig.camera.WorldToViewportPoint(s.center+.68f*Vector3.up);
                    log.WriteLine(FormattableString.Invariant($"{i},{reelTime:F6},{frame[0].station:F3},{s.speed:F3},{s.rpm:F1},{s.gear},{s.throttle:F3},0,0,{(director.CutThisFrame?1:0)},{rig.camera.fieldOfView:F3},{eye.x:F3},{eye.y:F3},{eye.z:F3},{sound.motor.rpm:F2},{sound.motor.beepId},{view.x:F4},{view.y:F4}"));
                    var image=ScreenCapture.CaptureScreenshotAsTexture();
                    try{File.WriteAllBytes(Path.Combine(dest,i.ToString("D5")+".jpg"),image.EncodeToJPG(Scouting?90:98));}
                    finally{VFX.Drop(image);}
                    count++;
                }
            }
            play=captureVideo=recordingReel=false;
            if(!Scouting){
                sound.FilmPrint(false);
                bool valid=mixCapture.Finish(inspectionOutput,label);
                Verify(valid&&mixCapture.Count==n*1600&&count==n&&miss==0,$"{label} aligned {count}/{n} miss={miss}");
                File.WriteAllText(dest+".done",n.ToString());
            }
            yield return null;
        }

        static void MarkApproach(Session run){
            var car=run.player.car;
            run.time=0;run.ticks=0;
            car.Reset(537,-2.35f,44.2f);
            run.player.started=true;run.player.BeginLap();
        }

        // Film a single driver's identical raw commands twice, with or without
        // the game's cornering and speed aids. Choose a repeatable, slightly
        // late brake demonstration before either take. Never change commands
        // during the second run. Log both input and the intervention.
        Command[] RehearsePedals(int frames){
            Session Start(bool enable){
                var controls=Instructor.Controls;
                controls.corner=controls.slowing=enable?3:0;
                var session=new Session(race.road,Machine.spec.setup,controls,Discipline.Free,Sky.Day,plan.Length,plan.level,
                                        false,1,DayPart.Noon,0,drySelection,entryEnergy);
                MarkApproach(session);return session;
            }
            var lap=Start(false);
            var guideDriver=new Instructor(lap.player.car,Instructor.Skill(2),level:2);
            var source=new Command[4*frames];
            for(int i=0;i<source.Length;i++){
                source[i]=guideDriver.Drive(lap);lap.StepOnce(source[i]);
            }
            float best=float.MaxValue;Command[] take=null;
            foreach(float brake in new[]{.65f,.78f,.9f,.56f,1f})
            foreach(float rack in new[]{.93f,1,.84f}){
                var left=Start(false);var right=Start(true);
                var a=left.player.car;var b=right.player.car;
                float wideA=-50,wideB=-50,diff=0,delta=0,pressure=0,steer=0;
                var controls=new Command[source.Length];
                for(int i=0;i<controls.Length;i++){
                    var cmd=source[i];
                    cmd.brake*=brake;cmd.steer*=rack;cmd.autoDriver=false;
                    controls[i]=cmd;
                    left.StepOnce(cmd);right.StepOnce(cmd);
                    wideA=Mathf.Max(wideA,Mathf.Abs(a.d)+a.spec.model.width*.5f-a.current.width);
                    wideB=Mathf.Max(wideB,Mathf.Abs(b.d)+b.spec.model.width*.5f-b.current.width);
                    diff=Mathf.Max(diff,a.Speed-b.Speed);
                    delta=Mathf.Max(delta,Mathf.Abs(a.d-b.d));
                    pressure=Mathf.Max(pressure,right.BrakeAssist);
                    steer=Mathf.Max(steer,Mathf.Abs(right.TurnAssist));
                }
                float cost=(a.wallHits+b.wallHits)*1e3f+Mathf.Abs(wideA-1.5f)+Mathf.Max(0,wideB+.25f)*9
                          +Mathf.Max(0,3-diff)*.8f+Mathf.Max(0,2-delta)*1.2f
                          +Mathf.Max(.12f-pressure,0)*12+Mathf.Max(.01f-steer,0)*110;
                if(cost>=best)continue;
                best=cost;take=controls;
                Debug.Log($"APPROACH brake={brake:F2} steer={rack:F2} speed={diff*3.6f:F1}kmh lateral={delta:F2}m off={wideA:F2}m on={wideB:F2}m pressure={pressure:F3} trim={steer:F4}");
            }
            return take;
        }

        IEnumerator PedalComparison(){
            bool straight=reelCuts.Remove("pedals/Brake");
            if(!inspecting||!Pilot.Trial||(!straight&&!reelCuts.Remove("pedals/Fuji")))yield break;
            int frames=straight?410:461;
            Command[] commands=null;
            try{
                foreach(bool on in new[]{false,true}){
                    string label=on?"Guided":"Manual";
                    Change(Page.Home);ChangeCar(straight?2:1);
                    pilot.view=0;pilot.guide=pilot.brakeArea=on;
                    pilot.guideStyle=0;pilot.brakeLine=pilot.goldGuide=false;
                    pilot.aids=straight?new Assists():Instructor.Controls;
                    pilot.aids.corner=straight?0:on?3:0;pilot.aids.slowing=on?3:0;
                    pilot.plan=new WeekendPlan{course=3,mode=Discipline.Free,sky=Sky.Day,period=DayPart.Noon};
                    holdGuidePose=true;inspectionDt=PrintStep;StartWeekend();
                    yield return WaitPage(Page.Run,1800);
                    if(page!=Page.Run){Verify(false,label+" drive");yield break;}
                    started=true;countdown=0;gridCameras=false;hud=true;
                    if(straight){
                        commands=new Command[frames*4];
                        for(int k=0;k<commands.Length;k++)
                            commands[k]=new Command{throttle=1,analog=true,directThrottle=true,directBrake=true};
                        race.ticks=0;race.time=0;Machine.Reset(225,0,57);Player.started=true;Player.BeginLap();
                    }else{commands??=RehearsePedals(frames);MarkApproach(race);}
                    director.Cut();director.ResetHead();
                    Snapshot(last);Snapshot(now);tape.RecordInitial(race);
                    recordingReel=true;transition=1;OpenReelSound();
                    yield return WaitFrames(20);
                    string dest=Path.Combine(inspectionOutput,label);
                    Directory.CreateDirectory(dest);
                    float pedal=0,turn=0;
                    int marked=0;
                    var end=new WaitForEndOfFrame();
                    using(var csv=new StreamWriter(dest+".csv")){
                        csv.WriteLine("frame,seconds,station,speed,rpm,gear,throttle,brake,steer,rawGas,rawBrake,rawStick,addBrake,addLock,lateral,edge,outside,line,zone");
                        for(int i=0;i<frames;i++){
                            for(int j=0;j<4;j++){
                                race.StepOnce(commands[4*i+j]);tape.Record(race);
                                if(race.ticks%(240/Replay.frames)==0)effects.Record();
                                pedal=Mathf.Max(pedal,race.BrakeAssist);
                                turn=Mathf.Max(turn,Mathf.Abs(race.TurnAssist));
                            }
                            Snapshot(now);Array.Copy(now,last,now.Length);
                            yield return null;yield return end;
                            if(i==0)mixCapture.FilmStart();
                            mixCapture.Print(sound.motor);
                            var cmd=commands[4*i+3];var v=Machine;
                            if(effects.DrawingLine||effects.Marking)marked++;
                            csv.WriteLine(FormattableString.Invariant($"{i},{race.time:F6},{v.s:F3},{v.Speed:F4},{v.rpm:F2},{v.gear},{v.throttle:F5},{v.brake:F5},{v.steer:F5},{cmd.throttle:F6},{cmd.brake:F6},{cmd.steer:F6},{race.BrakeAssist:F5},{race.TurnAssist:F6},{v.d:F3},{v.current.width:F3},{v.outside},{(effects.DrawingLine?1:0)},{(effects.Marking?1:0)}"));
                            var image=ScreenCapture.CaptureScreenshotAsTexture();
                            try{File.WriteAllBytes(Path.Combine(dest,i.ToString("D5")+".jpg"),image.EncodeToJPG(98));}
                            finally{VFX.Drop(image);}
                        }
                    }
                    sound.FilmPrint(false);
                    bool valid=mixCapture.Finish(inspectionOutput,label);
                    Verify(valid&&mixCapture.Count==frames*1600&&Machine.wallHits==0&&
                        (on?pedal>.005f&&(straight||turn>.0001f)&&marked>12:pedal==0&&turn==0&&marked==0),
                        $"{label} brake={pedal:F3} turn={turn:F5} lines={marked} ticks={race.ticks}");
                    File.WriteAllText(dest+".done",frames.ToString());
                    holdGuidePose=recordingReel=false;
                    Change(Page.Pause);yield return ReturnToClub();
                }
            }finally{recordingReel=holdGuidePose=false;sound.FilmPrint(false);}
        }
        // All transactions occur on the temporary QA driver, never the user's
        // garage. Capture menus and the assessment without HUD suppression.
        IEnumerator Viewfinder(string label,int n,Action<int> before=null){
            recordingReel=true;inspectionDt=PrintStep;
            string dest=Path.Combine(inspectionOutput,label);
            Directory.CreateDirectory(dest);
            var end=new WaitForEndOfFrame();
            for(int i=0;i<n;i++){
                before?.Invoke(i);yield return null;yield return end;
                var image=ScreenCapture.CaptureScreenshotAsTexture();
                try{File.WriteAllBytes(Path.Combine(dest,i.ToString("D5")+".jpg"),image.EncodeToJPG(98));}
                finally{VFX.Drop(image);}
            }
            recordingReel=false;File.WriteAllText(dest+".done",n.ToString());
        }
        IEnumerator DeliveryFilm(){
            if(!Pilot.Trial||!inspecting||!reelCuts.Remove("story/Delivery"))yield break;
            int car=Array.FindIndex(Model.All,m=>m.file=="Altezza");
            pilot.UnlockMissingModels();pilot.credits=Math.Max(pilot.credits,2000000);
            ChangeCar(car);OpenSalonFromMap();rotate=false;
            CompareEdition(true);director.azimuth=57;director.elevation=6;
            yield return WaitFrames(43);
            int first=pilot.CollectionCount;
            yield return Viewfinder("Delivery",403,i=>{
                if(i<195)director.azimuth=57+21*SMath.Smooth(i/195f);
                if(i==91)CompareEdition(false);
                if(i==205)OrderEdition(true);
                if(i==298&&page==Page.Confirm)agreement?.Invoke();
                if(i==324)rotate=true;
            });
            Verify(page==Page.Garage&&pilot.CollectionCount==first+1&&pilot.car==car,
                "actual whole-car order delivered in the trial garage");
            Change(Page.Home);
        }

        IEnumerator AcademyFilm(){
            bool hood=reelCuts.Remove("story/Hood");
            if(!Pilot.Trial||!inspecting||(!hood&&!reelCuts.Remove("story/Lesson")))yield break;
            pilot.aids=Instructor.Controls;
            pilot.view=hood?2:0;pilot.mirror=pilot.guide=pilot.brakeArea=false;
            OpenAcademy();Book.follow=true;Book.advance=hood?3:6;SetLesson(4);selected=10;
            yield return WaitFrames(22);
            if(!hood)yield return Viewfinder("Lesson",120);
            inspectionDt=.1f;StartLesson(4);yield return WaitPage(Page.Run,1500);
            if(page!=Page.Run){Verify(false,"licence shot");yield break;}
            Verify(!observe&&race.guidanceLocked&&referenceLap!=null&&ghost!=null,"licence student and instructor ghost");
            // Two tenths coasting into the flying start, then take the
            // challenge at race pace. Let timing and medal land naturally.
            testDrive=default;
            while(page==Page.Run&&(!started||race.time<.18f))yield return null;
            instructor=Goals.Teacher(Machine);
            while(page==Page.Run&&(!started||race.time<8.55f))yield return null;
            recordingReel=true;inspectionDt=PrintStep;OpenReelSound();
            string dest=Path.Combine(inspectionOutput,"Exam");Directory.CreateDirectory(dest);
            int count=0,visible=0;float delta=0;
            var end=new WaitForEndOfFrame();
            using(var csv=new StreamWriter(dest+".csv")){
                csv.WriteLine("frame,seconds,station,speed,rpm,gear,throttle,ghost,delta,passed,assessment");
                for(int i=-16;i<730&&page==Page.Run;i++){
                    yield return null;yield return end;
                    if(i==0)mixCapture.FilmStart();
                    mixCapture.Print(sound.motor);
                    if(i<0)continue;
                    bool shown=ghost!=null&&ghost.root.activeSelf;
                    if(shown)visible++;
                    float d=referenceLap?.Delta(Machine.s,Player.lapTime)??0;
                    delta=Mathf.Max(delta,Mathf.Abs(d));
                    csv.WriteLine(FormattableString.Invariant($"{i},{race.time:F6},{Machine.s:F3},{Machine.Speed:F4},{Machine.rpm:F1},{Machine.gear},{Machine.throttle:F5},{(shown?1:0)},{d:F4},{attempt.passed},{(page==Page.Assessment?1:0)}"));
                    var image=ScreenCapture.CaptureScreenshotAsTexture();
                    try{File.WriteAllBytes(Path.Combine(dest,i.ToString("D5")+".jpg"),image.EncodeToJPG(98));}
                    finally{VFX.Drop(image);}
                    count++;
                }
            }
            sound.FilmPrint(false);recordingReel=false;
            bool ok=mixCapture.Finish(inspectionOutput,"Exam");
            File.WriteAllText(dest+".done",count.ToString());
            Verify(ok&&mixCapture.Count==count*1600&&visible>105&&page==Page.Assessment&&attempt.Valid&&
                attempt.passed==1&&response.rank>=1,$"actual licence run {count}f, ghost {visible}f, delta {delta:F3}, result {attempt.reason} rank {response.rank}");
            if(!hood&&page==Page.Assessment)yield return Viewfinder("Medal",166);
            yield return ReturnToClub();
        }

    }
}
