using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        int drySelection=-1,entryEnergy=-1;
        bool gridCameras,gridSkipped;
        bool StartView=>gridCameras&&!gridSkipped&&!started&&Director.GridShot(countdown,DrivingLens)>0;
        // Skipping only changes the lens, never the spacing of the cues.
        int StartCount=>gridCameras?Director.GridDigit(countdown):Mathf.CeilToInt(countdown);
        int RaceRow=>factoryRun?Chassis:series!=null&&plan?.mode==Discipline.Cup?pilot.Row(Chassis,series.vin):pilot.Parked;
        void StartWeekend(bool exhibition=false){
            entryEnergy=-1;plan=pilot.plan.Copy();
            submitted=Tune.Copy();series=null;
            if(plan.mode==Discipline.Cup){Change(Page.Cup);return;}
            if(plan.mode==Discipline.TimeTrial&&exhibition){plan.mode=Discipline.Sprint;plan.grid=8;}
            drySelection=Compound.All[submitted.tyre].rain?-1:submitted.tyre;
            if(pilot.automaticWet)submitted.tyre=pilot.StartingTyre(RaceRow,plan.sky,submitted.tyre);
            Begin(exhibition);
        }
        void StartCup(bool next=false){
            // A cup locks in the chassis and serial number. Its setup can be
            // refined between rounds. Points are only committed at the flag.
            if(!next)series=pilot.tour.Active?pilot.tour:PrepareSeason();
            if(!series.Group.Allows(series.car))return;
            if(series.round>=4)return;
            entryEnergy=-1;plan=series.Plan();
            submitted=pilot.Prepared(series.car,series.vin,series.slot).Copy();
            drySelection=Compound.All[submitted.tyre].rain?-1:submitted.tyre;
            if(pilot.automaticWet)submitted.tyre=pilot.StartingTyre(RaceRow,plan.sky,submitted.tyre);
            Begin(false);
        }
        void Restart(){
            if(race!=null&&(!InCup||!scored))Begin(race.demo);
        }
        void Begin(bool demo){
            Save();
            StartCoroutine(LoadWeekend(demo));
        }
        IEnumerator LoadWeekend(bool demo){
            ShowPassage(false);
            var scenery=stage!=null&&stage.venue==Venue?null:Resources.LoadAsync<ModelAsset>("Models/"+Tracks.Asset[Venue]);
            var extra=scenery!=null&&Scenery.Setting(Venue) is string setting?
                Resources.LoadAsync<ModelAsset>("Models/"+setting):null;
            yield return null;
            ClearTrack();
            if(echoPalette==null)BuildScope();
            lastEcho=-2;
            display?.Dispose();display=null;
            if(stage==null||stage.venue!=Venue){
                stage?.Dispose();stage=null;
            }
            loadAmount=.089f;
            yield return null;
            if(scenery!=null){
                while(!scenery.isDone||extra!=null&&!extra.isDone){
                    loadAmount=.089f+.087f*(extra==null?scenery.progress:.96f*scenery.progress+.04f*extra.progress);
                    yield return null;
                }
                if(!scenery.asset)throw new InvalidOperationException("Missing race venue "+Tracks.Code[Venue]);
                if(extra!=null&&!extra.asset)throw new InvalidOperationException("Missing scenery "+Tracks.Code[Venue]);
            }
            loadAmount=.184f;
            rig.Conditions(Venue,plan.sky,plan.TimeOfDay);
            if(stage==null){
                var pack=(ModelAsset)scenery.asset;
                stage=new Scenery(transform,Venue,true);
                int done=0,total=pack.parts.Length+(extra==null?0:((ModelAsset)extra.asset).parts.Length);
                for(int index=0;index<(extra==null?1:2);index++){
                    if(index==1)pack=(ModelAsset)extra.asset;
                    int offset=0;
                    while(offset<pack.parts.Length){
                        offset=stage.Attach(pack,offset,Time.realtimeSinceStartupAsDouble+.0045);
                        loadAmount=.186f+.178f*(done+offset)/total;
                        yield return null;
                    }
                    done+=pack.parts.Length;
                }
            }
            var road=courses[Venue];
            director.Prepare(road);
            loadAmount=.37f;
            yield return null;
            race=new Session(road,submitted,pilot.aids,plan.mode,plan.sky,plan.Length,plan.level,demo,plan.Count,plan.TimeOfDay,plan.mode==Discipline.Cup?series.cup:0,drySelection,entryEnergy,pilot.card.name,plan.directing&&!factoryRun){suggestWet=pilot.automaticWet};
            if(!demo)race.SetPitStock(pilot.Stock(RaceRow));
            int n=race.field.Length;
            // Queue the original and its three reduced meshes together.
            // In particular, do not pull a rival's far mesh from disk in
            // the first live frame that happens to need that LOD.
            var requests=new ResourceRequest[n*4];
            for(int j=0;j<n;j++){
                int start=j*4;
                string file="Models/"+race.field[j].car.spec.model.file;
                requests[start]=Resources.LoadAsync<ModelAsset>(file);
                requests[start+1]=Resources.LoadAsync<ModelAsset>(file+"Close");
                requests[start+2]=Resources.LoadAsync<ModelAsset>(file+"Tour");
                requests[start+3]=Resources.LoadAsync<ModelAsset>(file+"Field");
            }
            loadAmount=.399f;
            frame=new Motion[n];last=new Motion[n];now=new Motion[n];
            cars=new RoadCar[n];
            techs=new ServiceTeam(transform);
            for(int i=0;i<n;i++){
                for(int k=i*4;k<(i+1)*4;k++){
                    var request=requests[k];
                    while(!request.isDone){
                        loadAmount=.401f+.441f*(i+.125f*(k%4+request.progress))/n;
                        yield return null;
                    }
                }
                var e=race.field[i];
                var t=e.car.spec.setup;
                cars[i]=new RoadCar(transform,t,i==0,false,e.lampTravel);
                cars[i].SeatDriver(i==0?pilot.card:null);
                cars[i].LoadDetails();
                if(race.NeedsPit||i==0)techs.Prepare(cars[i],i);
                frame[i]=last[i]=now[i]=new Motion(e);
                cars[i].Pose(frame[i].pose);
                loadAmount=.401f+.441f*(i+1)/n;
                preparedCars=i+1;
                yield return null;
            }
            rig.field=cars;
            effects=new TrackEffects(transform,race);
            currentLap=NewLap();
            if(race.TimeTrial){
                best=BestLap.Load(Chassis,Venue,plan.sky,road.length,plan.TimeOfDay);
                if(best!=null)ghost=new RoadCar(transform,submitted.ForWeather(plan.sky),false,true);
            }
            if(!race.ComputerDriver){
                var rec=Record;
                Player.record1=rec.split1;Player.record2=rec.split2;Player.record3=rec.split3;
            }
            ResetRadio();
            tape=new Replay(race);
            subject=0;scored=false;started=false;award=0;
            mapKeyStamp=-5;lastEcho=-2;slowDown=0;displaySpeed=shiftNeedle=0;
            countdown=race.TimeTrial?1.85f:Director.GridSeconds;
            hit=0;lastKm=0;lastBest=Record.best;hud=true;
            accumulator=0;elapsedToast=0;hold=0;
            director.ResetHead();director.Cut();loadAmount=.93f;
            gridSkipped=false;
            gridCameras=!race.TimeTrial&&!race.directing&&director.PlanStart(road,now[0],cars[0]);
            director.Track(road,now[0],cars[0],pilot,race.directing?coachLens:DrivingLens,false,.016f,launch:gridCameras?countdown:0);
            yield return null;
            loadAmount=1;
            yield return null;
            EndPassage();
            Change(Page.Run);
            sound.Cue(gridCameras?538:431,true);
            if(inspecting)Debug.Log($"READY {plan.mode} {road.code} {plan.sky} {Chassis} {n}");
        }
        void ClearTrack(){
            if(rig!=null)rig.field=null;
            if(cars!=null)foreach(var car in cars)car?.Dispose();
            techs?.Dispose();effects?.Dispose();ghost?.Dispose();
            cars=null;techs=null;effects=null;ghost=null;
            best=currentLap=null;tape=ownFlag=lateTape=null;race=null;
            frame=last=now=null;
        }
        void LeaveEvent(){StartCoroutine(ReturnToClub());}
        IEnumerator ReturnToClub(){
            Save();ShowPassage(true);
            loadAmount=.16f;
            yield return null;
            ClearTrack();
            stage?.Dispose();stage=null;
            loadAmount=.5f;
            yield return null;
            if(factoryRun){
                stage=new Scenery(transform,-2);
                rig.Conditions(-2,Sky.Day);
            }else Showroom();
            rig.camera.cullingMask=0;
            loadAmount=.881f;
            yield return Resources.UnloadUnusedAssets();
            loadAmount=1;
            yield return null;
            EndPassage();
            elapsedToast=0;
            if(factoryRun){
                factoryRun=false;int car=catalogueCar.car,paint=catalogueCar.paint;
                PreviewStock(car);catalogueCar.paint=paint;ShowPreview(catalogueCar);
                Change(Page.Dealer,1);
            }else Change(Page.Home);
        }
        void RaceKeys(){
            scoreboard=controls.rank;
            if(controls.route){pilot.mapView=Roll(pilot.mapView,1,MapViews.Length);mapKeyStamp=interfaceClock;}
            if(controls.radar){echoLevel=(echoLevel+1)%4;lastEcho=-2;radarStamp=interfaceClock;}
            if(controls.lights){
                Player.lowBeam=!Player.lowBeam;
                Player.manualLights=Player.lowBeam!=race.LightsAt(Player);
                Notice(Player.lowBeam?"近光灯已开启":"近光灯已关闭",1.1f);
            }
            if(race.directing){TeamKeys();return;}
            if(StartView&&(controls.camera||controls.reverse||controls.seatKey>=2)){
                gridSkipped=true;
                // A manual cut can interrupt the continuous chase move,
                // whose two endpoints normally share the same lens ID.
                director.ResetHead();director.Cut();
            }else if(controls.camera){
                StepDriveAngle(1);
                director.ResetHead();
                Notice(DrivingAngles[pilot.view],1.24f);
            }
            if(controls.seatKey>=2&&(controls.seatKey!=3||DrivingPassenger)){
                pilot.view=controls.seatKey==2?3:controls.seatKey==3?5:6;
                director.ResetHead();Notice(DrivingAngles[pilot.view],1.24f);
            }
            if(controls.hud)hud=!hud;
            if(controls.guide&&(!Player.Guided||!controls.tyreBack)){
                pilot.guide=!pilot.guide;
                Notice(pilot.guide?"动态行车线已开启":"动态行车线已关闭");
            }
            if(controls.photo){PhotoMode();return;}
            if(race.demo)return;
            if(Player.Guided){ChooseStop();return;}
            if(controls.box)PitRequest();
            if(controls.tyre)NextTyre(1);
            if(controls.recover&&started&&!Player.Guided&&hold<=0){
                race.Reposition(Player);
                director.Cut();hold=1.1f;
                Notice(race.TimeTrial?"已返回赛道，本圈无效":"赛道救援   +3.000 s");
            }
        }
        void PitRequest(){
            if(Player.Fuelling&&!race.demo){race.EndFill();sound.Cue(517);return;}
            if(!race.demo&&Player.CanChooseSupply){
                SupplyChoice(Player.PlannedEnergy==0,true);return;
            }
            if(Player.Guided||race.demo)return;
            if(!race.TimeTrial&&Player.completed+1>=race.laps){
                Notice(race.directing?"最后一圈，车手将直接冲线":"最后一圈可直接驶入维修区");return;
            }
            if(Player.service!=Service.Booked&&Player.keepSet&&Player.energyOrder==0){
                Notice("请先选择换胎或补给量");return;
            }
            race.Request(pilot.automaticWet);
            Notice(Player.service==Service.Booked?"进站辅助已开启   /   "+StopLabel(Player):"已取消辅助，可直接驶入");
            sound.Cue(517);
        }
        void NextTyre(int step){
            if(Player.InBox||Player.service==Service.Exit||race.demo)return;
            int current=Player.keepSet?0:Array.IndexOf(race.TyreOptions,(int)Player.order)+1;
            int next=Roll(current,step,race.TyreOptions.Length+1);
            if(next==0){
                Player.keepSet=true;Player.manualTyres=true;
                if(!Player.Guided&&Player.energyOrder==0)Player.energyOrder=Player.car.Capacity;
            }else race.SelectTyre((Tyre)race.TyreOptions[next-1]);
            if(!Player.Guided)Notice("进站服务    "+StopLabel(Player));
            sound.Cue(733);
        }
        BestLap NewLap()=>race.TimeTrial?new BestLap(Chassis,Venue,plan.sky,race.road.length,plan.TimeOfDay):null;
        void LapCompleted(){
            var e=Player;
            if(race.demo)return;
            if(race.directing){
                Notice("车队单圈    "+Clock(e.last)+(e.previous==Invalid.None?"":"    /    "+InvalidReason[(int)e.previous]),2.6f);
                return;
            }
            var rec=Record;
            rec.laps++;
            clean=e.previous==Invalid.None;
            if(!race.TimeTrial&&race.road.GridLine>0&&e.completed==1&&clean){
                Notice("发车圈    "+Clock(e.last)+"    /    不计入最佳圈速",3.1f);
                Save();return;
            }
            if(clean){
                pilot.cleanLaps++;
                if(rec.split1<=0||e.split1<rec.split1)rec.split1=e.split1;
                if(rec.split2<=0||e.split2<rec.split2)rec.split2=e.split2;
                if(rec.split3<=0||e.lastSplit<rec.split3)rec.split3=e.lastSplit;
                bool improved=rec.best==0||e.last<rec.best;
                if(improved){
                    rec.best=e.last;
                    rec.date=DateTime.Now.ToString("yyyy.MM.dd");
                    rec.tyre=(int)Machine.tyre;
                    lastBest=rec.best;
                }
                if(currentLap!=null&&(best==null||e.last<best.time)&&e.last<538){
                    best=currentLap;best.Finish(e.last);
                    best.Store();
                    if(ghost==null)ghost=new RoadCar(transform,submitted.ForWeather(plan.sky),false,true);
                }
                Notice((improved?"个人最佳    ":"单圈完成    ")+Clock(e.last),3.7f);
                sound.Cue(improved?1184:753,true);
            }else if(!e.Guided)Notice(InvalidReason[(int)e.previous]+"    /    "+Clock(e.last),3.1f);
            currentLap=NewLap();
            Save();
        }
        void AdvanceClock(float dt){
            Command cmd=controls.drive;
            if(inspecting)InspectionInput(ref cmd,ref dt);
            if(!started){
                int before=StartCount;
                countdown-=dt;
                float prestage=Mathf.Min(dt,Mathf.Max(0,dt+countdown));
                // Sample the current pedal all the way through release.
                // Only the part before GO can spin the free engine. Advance
                // the rest once below, with the live drivetrain connected.
                if(!race.TimeTrial)race.Stage(cmd.throttle,prestage);
                Player.MoveLights(prestage);
                race.GridRain(prestage);
                Snapshot(now);Array.Copy(now,last,now.Length);
                if(before!=StartCount)sound.Cue(countdown>0?538:1051,true);
                if(countdown>0)return;
                started=true;
                if(!race.ComputerDriver&&!race.TimeTrial)pilot.starts++;
                dt=Mathf.Max(0,-countdown);
                // A fresh tape begins with the staged revs.
                tape.RecordInitial(race);
            }
            accumulator+=dt;
            int steps=(int)(accumulator/SMath.Step);
            bool tactile=!race.ComputerDriver&&controls.CanFeel(pilot)&&!Player.Guided&&!Player.done;
            hit=Mathf.Max(0,hit-dt*35);
            for(int k=0;k<steps;k++){
                accumulator-=SMath.Step;
                int completed=race.lapSerial;
                if(k==steps-1)Snapshot(last);
                race.StepOnce(inspecting&&assistCheck?InspectionCar():cmd);
                if(tactile&&!Player.Guided)controls.Sense(Machine,pilot.pad);
                tape.Record(race);
                if(race.ticks%(240/Replay.frames)==0)effects.Record();
                if(completed!=race.lapSerial)LapCompleted();
                currentLap?.Add(Player);
                hit=Mathf.Max(hit,Machine.impact);
                if(race.Ended){accumulator=0;break;}
            }
            if(steps>0)Snapshot(now);
            if(!race.demo){
                float travelled=Mathf.Max(0,Machine.distance-lastKm)*.001f;
                if(!race.directing)pilot.kilometres+=travelled;
                if(!factoryRun)pilot.driven[InCup?pilot.Row(Chassis,series.vin):pilot.Parked]+=travelled;
                lastKm=Machine.distance;
                if(tactile&&!Player.Guided&&!race.Ended&&!Player.done)controls.Feedback(pilot,dt);
                else controls.StopFeedback();
            }
            if(race.Ended){
                for(int i=0;i<now.Length;i++)last[i]=now[i];
                sound.Cue(1020,true);elapsedToast=0;
                CrossedLine();
            }
        }
        void Snapshot(Motion[] output){
            for(int i=0;i<output.Length;i++)output[i]=new Motion(race.field[i]);
        }
        void ClassifyRace(){
            if(!race.Classified||scored)return;
            tape.Finish(race);
            lateTape=tape;
            scored=true;scoringStamp=interfaceClock;
            awardStart=Mathf.Max(finishStamp+FlagClip,interfaceClock+.26f);
            award=0;
            if(!race.demo){
                award=ShowroomStock.Prize(plan,Player.rank,Player.contacts==0&&Player.resets==0);
                pilot.credits+=award;
                if(Player.rank==1&&!race.directing){Record.victories++;pilot.wins++;}
                if(InCup){
                    series.Score(race);pilot.StoreCup(series);
                    if(series.round==4&&series.Position(0)==1)pilot.titles++;
                }
                Save();
            }
        }
        bool skipVerge;
        void Present(float dt){
            if(Parade){ParadeView(dt);return;}
            bool cutaway=page==Page.Finish&&flagFilm;
            bool replay=ReplayView||cutaway;
            float clipTime=cutaway?FlagClock:reelTime;
            bool drive=OnTrack;
            int id=Watch;
            var lens=Lens;
            float launch=StartView&&!replay&&page!=Page.Photo?countdown:0;
            var cameraMode=lens;
            if(launch>0)lens=Viewpoint.Free;
            float f=Mathf.Clamp01((float)(accumulator/SMath.Step));
            for(int i=0;i<cars.Length;i++){
                frame[i]=replay?tape.At(clipTime,i):Motion.Interpolate(last[i],now[i],f);
                if(inspecting&&i==0&&(suite=="lightbank"||suite=="beamroad")&&lampAngle>0){
                    // Apply the test state before the environment captures
                    // and the upload of the road's paired projector centres.
                    var staged=frame[i];frame[i]=new Motion(LampPose(staged.pose),staged.station,staged.pit,staged.serviceLane);
                }
                if(i!=id)cars[i].Inside(false);
                cars[i].Pose(frame[i].pose);
            }
            if(ghost!=null){
                Motion p=default;
                bool visible=pilot.ghost&&!replay&&page!=Page.Photo&&Player.started&&
                    best.Read(Player.lapTime,out p)&&(p.pose.center-frame[0].pose.center).sqrMagnitude>13.51f;
                if(visible)ghost.Pose(p.pose);
                if(visible!=ghost.root.activeSelf)ghost.root.SetActive(visible);
            }
            if(FramePacer.measuring)ViewTrace.current.pose=Time.realtimeSinceStartupAsDouble;
            float skyTime=replay?clipTime:race.time;
            float animationTime=!started&&!replay?-Mathf.Max(0,countdown):skyTime;
            stage.Animate(animationTime);
            rig.film.inkTime=animationTime;
            rig.film.travelling=lens==Viewpoint.Free||lens==Viewpoint.Trackside?0:Mathf.Abs(frame[id].pose.speed);
            var position=frame[id].pose.center;
            var climate=Weather.At(race.sky,skyTime,race.road.Temperate,plan.TimeOfDay,position.x,position.z);
            // Prelude motion uses negative seconds and meets the live
            // clock at zero. Surface saturation, lap and day stay staged.
            climate.clock=animationTime;
            rig.roadLight.Locate(race.road,frame[id]);
            float roof=race.road.Roof(frame[id].station,frame[id].serviceLane);
            rig.AdvanceSky(climate,climate.water,roof);
            effects.ShowSurface(tape,replay,skyTime);
            techs.Show(cars,frame,rig.camera);
            bool backwards=drive&&controls.reverse;
            effects.Run(launch<=0&&pilot.guide&&drive&&!race.directing&&hud&&!backwards&&!Player.Guided,replay,skyTime);
            if((drive||page==Page.Playback)&&lens.CanLook())
                director.Head(controls,lens,page==Page.Playback||race.directing,page==Page.Playback?hidden:!hud,dt);
            if(FramePacer.measuring)ViewTrace.current.scene=Time.realtimeSinceStartupAsDouble;
            director.Track(race.road,frame[id],cars[id],pilot,cameraMode,backwards,dt,page==Page.Photo,drive?hit:0,
                page!=Page.Photo&&(!replay||lens==Viewpoint.Trackside),ReplayView?tape:null,id,launch);
            effects.spray.Draw(frame,tape,skyTime,rig.roadFilm,rig.camera,rig.quality,lens==Viewpoint.Trackside);
            effects.rain?.Draw(frame,id,lens,rig.climate,frame[id].pit>=0);
            effects.haze.Draw(tape,skyTime,rig.camera);
            effects.verge.Show(rig.camera,skipVerge?0:rig.quality);
            if(inspecting){
                if(suite=="orbit"&&inspectWheel)WheelLens();
                if(suite=="contrast"||suite=="beamcheck")IsolateLens();
                if((suite=="lightbank"||suite=="beamroad")&&lampAngle>0)InspectLamp();
            }
            if(drive||page==Page.Playback&&play||page==Page.Finish&&(cutaway||!scored&&finishSpeed<=1)){
                float launchFocus=drive&&!replay&&id==0&&!race.ComputerDriver&&!race.TimeTrial&&race.time<.72f
                    ?1-Mathf.SmoothStep(0,1,race.time/.72f):0;
                sound.Live(race,frame,Volume,lens,id,rig.roadFilm*race.road.FilmExposure(frame[id].station,frame[id].serviceLane),rig.climate.rainfall*(1-.93f*roof),cutaway?.85f:replay?rate:1,
                    rig.camera.transform.position,rig.camera.transform.right,director.CutThisFrame,launchFocus);
            }else sound.Quiet(Volume);
        }
        void StartReplay(){
            if(tape==null||tape.written<2)return;
            if(page==Page.Finish) {
                if(!scored)return;
                if(!resultBoard)OpenStandings();
                RestoreGridCars(); // Camera visibility tests index the entire field.
                if(ownFlag!=null&&!showClosing)tape=ownFlag;
                else tape=lateTape;
            }
            playFrom=page;subject=0;playAngle=5;director.ResetHead();
            director.PlanShots(race.road,tape,subject);
            reelTime=playFrom==Page.Finish&&!showClosing?
                Mathf.Clamp(race.PlayerTime-12.75f,tape.Start,tape.End):director.TakeStart;
            play=true;rate=1;
            Change(Page.Playback);
        }
        void ReplayKeys(float dt){
            if(controls.hud)hidden=!hidden;
            if(controls.playToggle||hidden&&controls.accept)ToggleReplay();
            if(controls.photo){PhotoMode();return;}
            if(controls.camera)SelectAngle(1);
            if(controls.seatKey>0&&(controls.seatKey!=3||ReplayPassenger))SetAngle(SeatOrder[controls.seatKey-1]);
            if(controls.next||controls.prev)SelectSubject(controls.next?1:-1);
            if(controls.seekL||controls.seekR||Mathf.Abs(controls.push)>.06f){
                float seek=controls.withPad?controls.push:controls.seekR?1:-1;
                Scrub(reelTime+dt*seek*7);controls.navX=0;
            }
        }
        static readonly Viewpoint[] SeatOrder={Viewpoint.Trackside,Viewpoint.Cockpit,Viewpoint.Passenger,Viewpoint.Centre,
            Viewpoint.Chase,Viewpoint.Near,Viewpoint.Bonnet,Viewpoint.Bumper};
        void StepDriveAngle(int dir){
            int next=Roll(ActiveView,dir,DrivingAngles.Length);
            if(next==5&&!DrivingPassenger)next=dir>0?6:4;
            pilot.view=next;
        }
        void SetAngle(Viewpoint view){
            if(view==Viewpoint.Passenger&&!ReplayPassenger)view=Viewpoint.Cockpit;
            playAngle=(int)view;director.ResetHead();director.Cut();
        }
        void SelectAngle(int delta){
            int n=Array.IndexOf(SeatOrder,(Viewpoint)playAngle);
            int next=Roll(n,delta,SeatOrder.Length);
            if(SeatOrder[next]==Viewpoint.Passenger&&!ReplayPassenger)
                next=Roll(next,delta>0?1:-1,SeatOrder.Length);
            SetAngle(SeatOrder[next]);
        }
        void SelectSubject(int delta){
            subject=(subject+cars.Length+delta)%cars.Length;
            if(!ReplayPassenger&&playAngle==(int)Viewpoint.Passenger)SetAngle(Viewpoint.Cockpit);
            director.PlanShots(race.road,tape,subject);director.Cut();
        }
        void Scrub(float t){
            reelTime=Mathf.Clamp(t,tape.Start,tape.End);
            director.Cut();play=false;
        }
        void PhotoMode(){
            photoFrom=page;director.PhotoDefault();Change(Page.Photo);
        }
        void PhotoKeys(float dt){
            if(photoBusy)return;
            if(controls.stickNav)controls.navX=controls.navY=0;
            if(controls.photo||!controls.withPad&&controls.hud)hidden=!hidden;
            Vector2 m=controls.pointer;
            Vector2 delta=controls.rotate*dt*318;
            if(controls.drag&&(hidden||m.x<1375))delta+=controls.movement;
            director.Turn(delta.x,delta.y,controls.wheel+controls.push*dt*9,false);
            director.offset+=controls.pan*(dt*1.46f);
            director.offset=new Vector2(Mathf.Clamp(director.offset.x,-2,2),Mathf.Clamp(director.offset.y,-1.4f,1.4f));
            if(controls.camera)director.PhotoDefault();
            if(controls.saveShot)SavePhoto();
        }
        void SavePhoto(){if(!photoBusy)StartCoroutine(RecordImage());}
        IEnumerator RecordImage(){
            photoBusy=true;elapsedToast=0;
            yield return null;
            rig.film.exportPhoto=true;
            yield return new WaitForEndOfFrame();
            string fn="SGT-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".png";
            Texture2D photo=null;
            try{
                Directory.CreateDirectory(storage);
                photo=rig.film.exported;rig.film.exported=null;rig.film.exportPhoto=false;
                if(!photo)throw new IOException("No rendered exposure");
                File.WriteAllBytes(Path.Combine(storage,fn),photo.EncodeToPNG());
                shutterStamp=interfaceClock;Notice("照片已保存    "+fn,3.25f);
                sound.Cue(983);
            }catch(Exception error){Debug.LogWarning(error.Message);Notice("照片未保存，请检查磁盘空间");}
            finally{if(photo)VFX.Drop(photo);photoBusy=false;}
        }
    }
}
