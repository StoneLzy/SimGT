using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SimGT
{
    public sealed partial class ClubGame : MonoBehaviour
    {
        enum Page { Home, Garage, Dealer, Parts, Races, Cup, Setup, Archive, Credits, Showcase,
                    Busy, Run, Pause, Finish, Playback, Photo, Confirm, Grid, Profile, World, Region,
                    Academy, Assessment, Guides, Career
#if SIMGT_ONLINE
                    , Lobby
#endif
        }
        Page page=Page.Home, optionFrom, photoFrom, playFrom, detailFrom, confirmFrom;
        Pilot pilot;
        LightingRig rig;
        Director director;
        DriveSound sound;
        ClubMusic music;
        Scenery stage;
        RoadCar display;
        Spec spec,lastPreviewSpec;
        Session race;
        WeekendPlan plan;
        Setup submitted;
        Road[] courses;
        Series series;
        RoadCar[] cars;
        ServiceTeam techs;
        Motion[] frame,last,now;
        Replay tape;
        BestLap best,currentLap;
        RoadCar ghost;
        TrackEffects effects;
        bool hud=true,scoreboard,rotate=true,started,scored,hidden,photoBusy,play,clean,leaving;
        float transition,stamp,countdown,elapsedToast,rate=1,reelTime,garageSlide=.129f,loadAmount;
        float hold,hit,fps=60,savedAt,lastKm,lastBest;
        string toast,loading,question,details,yesText,storage;
        Action agreement,discard;
        int subject,playAngle=5,optionTab,partTab,recordCar,recordCourse,recordSky;
        double accumulator;
        readonly Actions controls=new Actions();
        bool inspecting;
        int inputEntry=-1;
        int award;
        public const string OnlineVersion="0.1.0",CombinedVersion="4.4.2";
#if SIMGT_COMBINED
        public const string Version=CombinedVersion;
        public const string ReleaseVersion="3.0.1";
#elif SIMGT_ONLINE
        public const string Version=OnlineVersion;
        public const string ReleaseVersion=OnlineVersion;
#else
        public const string Version="4.2.0";
        public const string ReleaseVersion="2.1.0";
#endif
        bool InEvent=>race!=null;
        bool ReplayView=>page==Page.Playback||page==Page.Photo&&photoFrom==Page.Playback;
        bool OnTrack=>page==Page.Run;
        Entrant Player=>race.player;
        Vehicle Machine=>race.player.car;
        Setup Tune=>bench!=null&&bench.Current?bench.Edit:pilot.Tune;
        Model Current=>spec.model;
        int Watch=>ReplayView?subject:page==Page.Finish?liveSubject:0;
        int Venue=>plan.course;
        int Chassis=>submitted.car;
        float Volume=>pilot.volume*.01f;
        CourseRecord Record=>pilot.Record(Chassis,Venue,plan.sky,plan.TimeOfDay);
        bool InCup=>plan!=null&&plan.mode==Discipline.Cup&&!race.demo;
        bool DrivingPassenger=>race!=null?Machine.spec.model.hasPassenger:spec==null||Current.hasPassenger;
        bool ReplayPassenger=>cars!=null&&subject>=0&&subject<cars.Length&&cars[subject].model.hasPassenger;
        int ActiveView=>pilot.view==5&&!DrivingPassenger?3:pilot.view;
        Viewpoint DrivingLens=>ActiveView==5?Viewpoint.Passenger:ActiveView==6?Viewpoint.Centre:(Viewpoint)ActiveView;
        Viewpoint Lens=>page==Page.Photo?Viewpoint.Free:ReplayView?(Viewpoint)playAngle:page==Page.Finish?Viewpoint.Trackside:race!=null&&race.directing?coachLens:DrivingLens;
        float Now=>Time.unscaledTime;
        void Start(){
            Application.runInBackground=true;
            
            Time.maximumDeltaTime=.1667f;
            string[] args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"-simCheck");
            inspecting=Pilot.Trial=i>=0&&i+1<args.Length;
            if(!inspecting&&Array.IndexOf(args,"-simMusicStatus")>=0){
                leaving=true;
                StartCoroutine(MusicProbe(Array.IndexOf(args,"-simTestPaused")>=0));
                return;
            }
            pilot=Pilot.Load();
            ApplyDisplay(!inspecting);
            storage=Path.Combine(Pilot.DirectoryPath,"Photos");
            courses=new Road[Tracks.Count];
            for(int j=0;j<courses.Length;j++)courses[j]=VFX.Course(j);
            rig=new LightingRig(transform,pilot.quality){rainMist=pilot.rainMist};
            rig.film.art=pilot.art;rig.film.displayRange=pilot.displayRange;
            ApplySampling();
            director=new Director(rig);
            rig.camera.gameObject.AddComponent<AudioListener>();
            music=new ClubMusic(transform,pilot.audio,inspecting);
            sound=gameObject.AddComponent<DriveSound>();
            sound.Balance(pilot.audio,false);
            sound.Quiet(Volume);
            InitialiseUI();
            Showroom();
            Change(Page.Home);
            if(!inspecting&&Array.IndexOf(args,"-skipIntro")<0)OpenTitle();
            if(Pilot.ProfileNotice!=null)Notice(Pilot.ProfileNotice,9);
#if !UNITY_EDITOR
            Application.wantsToQuit+=RequestExit;
#endif
            if(inspecting)StartCoroutine(Inspect(args[i+1]));
        }
        IEnumerator MusicProbe(bool testPaused){
            using(var probe=new ClubMusic(transform,Pilot.Load().audio,false)){
                yield return probe.StatusProbe();
                // Exercise the same idempotent exit transport on an already
                // paused player. Never interrupt playback for a diagnostic.
                if(testPaused&&probe.Paused&&probe.PauseOnQuit)yield return probe.Leave();
            }
            disposed=true;
            Application.Quit();
        }
        void Showroom(){
            if(stage==null||stage.venue!=-1){
                stage?.Dispose();
                stage=new Scenery(transform,-1);
                rig.Conditions(-1,Sky.Day);
            }
            rig.camera.cullingMask=VFX.AllMask;
            director.Cut();
            director.azimuth=39;director.elevation=12.85f;director.radius=7.65f;
            director.exposure=1;rotate=true;garageSlide=.116f;
            ChangeCar(pilot.car,pilot.vin);
            director.Studio(display,garageSlide,0,false,false);
        }
        void ChangeCar(int which,int serial=0){
            pilot.Select((which+Model.All.Length)%Model.All.Length,serial);
            if(bench!=null&&!bench.Current)bench=page==Page.Parts?new WorkshopSession(pilot):null;
            Refresh();
        }
        void Refresh()=>ShowPreview(Tune);
        void Change(Page target,int focus=0){
            if(target==Page.Confirm&&!HasConfirmation){Notice("确认信息不完整，请重试");return;}
            if(page!=target){
                RetireLicence();
                if(page==Page.Showcase)SetDarkRoom(false);
                if(page==Page.Garage)caseOpen=false;
                if(page==Page.Finish||page==Page.Assessment){RetirePrize();sound.EndPrize();}
                if(page==Page.Finish)RestoreGridCars();
                if(materialGlass&&materialGlass.HasPlate)RestoreGraphics();
                if(target==Page.Cup&&page!=Page.Garage&&page!=Page.Confirm&&page!=Page.Parts&&page!=Page.Grid){
                    cupFrom=page==Page.Home?Page.Home:page==Page.World?Page.World:Page.Races;
                    FocusCup(pilot.tour.cup);
                }
                if(target==Page.Parts&&page!=Page.Confirm){
                    desk=Desk.None;inkDraft=null;flatSheet=false;markIndex=0;
                    bench=new WorkshopSession(pilot);workFrom=page==Page.Cup?Page.Cup:page==Page.Garage?Page.Garage:Page.Home;
                    workSlot=-1;lastPreview=null;
                }else if(bench!=null&&target!=Page.Parts&&target!=Page.Confirm){
                    bench=null;director.feature=Vector3.zero;
                    if(display!=null)Refresh();
                }
                if(target==Page.Home)ReturnToMap(page==Page.Confirm?confirmFrom:page);
                if(page==Page.Confirm){
                    // The next prompt must never inherit an earlier action.
                    agreement=discard=null;
                    question=details=yesText=null;
                }
                if(page==Page.Home&&(target==Page.Garage||target==Page.Dealer||target==Page.Parts||target==Page.Showcase)){
                    if(target==Page.Garage){director.azimuth=40;director.elevation=9.7f;director.radius=7.39f;rotate=true;}
                    director.Arrival(-11.5f);
                    if(target==Page.Parts)FramePart();
                }
                if(page==Page.Parts&&target!=Page.Confirm)director.feature=Vector3.zero;
                if(page==Page.Run&&race!=null&&race.directing){race.Intervene(default);touchLive=false;}
                if(page==Page.Run||page==Page.Playback)controls.StopFeedback();
                if(target==Page.Run)controls.BlockButtons();
                page=target;
                ListenForClubCodes(page==Page.Home);
                hidden=false;hold=0;
                transition=0;Reorient();
                stamp=Now;
                if(page!=Page.Run&&page!=Page.Playback)sound.Quiet(Volume);
                if(page==Page.Run||page==Page.Photo||page==Page.Playback)director.Cut();
                if(!inspecting){controls.DrivePointer(false);Cursor.visible=page!=Page.Run;}
            }
            controls.ResetNav();
            if(controls.withPad&&focus==0){
                if(target==Page.Career)focus=CareerFocus;
                else if(target==Page.Setup)focus=1+optionTab;
                else if(target==Page.Grid)focus=1+Mathf.Max(0,Array.IndexOf(Compound.Order,gridTyre));
                else if(target==Page.Parts)focus=6+partTab;
                else if(target==Page.Races||target==Page.Cup||target==Page.Archive||target==Page.Garage||target==Page.Dealer)focus=1;
            }
            ResetUI(target==Page.Home?place:focus);
            inputEntry=Time.frameCount;
        }
        bool HasConfirmation=>agreement!=null&&!string.IsNullOrWhiteSpace(question)&&
            !string.IsNullOrWhiteSpace(details)&&!string.IsNullOrWhiteSpace(yesText);
        void RequestConfirmation(string title,string body,string yes,Action onYes,Action onDiscard=null){
            if(page==Page.Confirm)return;
            if(onYes==null||string.IsNullOrWhiteSpace(title)||string.IsNullOrWhiteSpace(body)||string.IsNullOrWhiteSpace(yes)){
                Notice("确认信息不完整，请重试");return;
            }
            confirmFrom=page;
            question=title;details=body;yesText=yes;
            agreement=onYes;discard=onDiscard;
            Change(Page.Confirm);
        }
        void Back(){
            sound.Cue(ClubCue.Back);
            if(InGarageIndex){LeaveGarageIndex();return;}
            switch(page){
                case Page.Home:
                    if(travelling){CancelTrip();break;}
                    RequestConfirmation("退出游戏",music.PauseOnQuit&&music.Playing?
                        "进度会自动保存，Apple Music 将暂停播放。":"车库方案、圈速和锦标赛进度都会自动保存。","保存并退出",ExitGame);break;
#if SIMGT_ONLINE
                case Page.Lobby:LeaveLobby();break;
#endif
                case Page.Profile:CloseProfile(false);break;
                case Page.Career:if(trainingOpen)ToggleTraining();else{Save();Change(Page.Home);}break;
                case Page.Academy:Save();Change(academyFrom,academyOrigin);break;
                case Page.Assessment:LeaveEvent();break;
                case Page.Guides:Save();Change(Page.Races);break;
                case Page.Dealer:if(InSalon)LeaveSalon();else if(DirectoryOpen)DirectoryPage(0);else ReturnDealer();break;
                case Page.Parts:if(desk!=Desk.None)BackDesk();else LeaveWorkshop();break;
                case Page.Races:if(drivePlan==null)Save();RegionForRace(true);break;
                case Page.Region:WorldOverview(false);break;
                case Page.Archive:Save();Change(archiveOrigin,archiveOrigin==Page.Races?1+EventSlot(pilot.plan.mode):0);break;
                case Page.Garage:case Page.World:
                    if(page==Page.World&&drivePlan!=null){drivePlan=null;Change(Page.Dealer,1);break;}
                    if(page==Page.Garage&&ChoosingEntry){CloseEntryGarage(false);break;}
                    Save();Change(Page.Home);break;
                case Page.Setup:if(calibrating){CloseCalibration(false);break;}ApplyOptions();Change(optionFrom);break;
                case Page.Credits:Change(Page.Setup);break;
                case Page.Cup:Save();if(cupFrom==Page.World)WorldOverview(false);else Change(cupFrom);break;
                case Page.Grid:BackFromGrid();break;
                case Page.Showcase:
                    director.radius=7.65f;director.elevation=13;director.azimuth=41;rotate=true;
                    Change(detailFrom,ChoosingEntry?EntryRail:0);break;
                case Page.Run:
                    if(InStudy&&(observe||studyWaiting))LeaveEvent();
                    else Change(Page.Pause);
                    break;
                case Page.Pause:Change(Page.Run);break;
                case Page.Finish:if(resultBoard)LeaveEvent();else if(scored)OpenStandings();else CycleFinishRate();break;
                case Page.Confirm:Change(confirmFrom);break;
                case Page.Playback:play=false;Change(playFrom);director.Cut();break;
                case Page.Photo:if(!photoBusy){Change(photoFrom);director.Cut();}break;
            }
        }
        void OpenSettings(){optionFrom=page;optionTab=0;Change(Page.Setup);}
        Page archiveOrigin=Page.Home;
        void OpenArchive(){
            archiveOrigin=page==Page.Races?Page.Races:Page.Home;
            recordCar=pilot.car;recordCourse=pilot.plan.course;recordSky=(int)pilot.plan.sky;recordPeriod=pilot.plan.TimeOfDay;
            Change(Page.Archive);
        }
        void ApplyOptions(){
            if(race!=null&&!race.demo){
                var a=pilot.DriverSettings(Machine.spec.setup);var b=Machine.aids;
                b.tc=a.tc;b.stability=a.stability;b.steer=a.steer;
                b.corner=a.corner;b.slowing=a.slowing;
                b.abs=a.abs;b.automatic=a.automatic;
            }
            rig.rainMist=pilot.rainMist;rig.film.art=pilot.art;rig.film.displayRange=pilot.displayRange;
            if(rig.quality!=pilot.quality)rig.SetQuality(pilot.quality);
            ApplySampling();
            ApplyDisplay(!inspecting);
            Save();
        }
        void ExitGame(){
#if UNITY_EDITOR
            Save();UnityEditor.EditorApplication.isPlaying=false;
#else
            RequestExit();
#endif
        }
        void Save(){
            if(!(uiMeter!=null?uiMeter.storage.Write(pilot):pilot.Save()))Notice(Pilot.ProfileNotice??"保存失败，请检查本机的可用空间",5);
            else savedAt=Now;
        }
        void Notice(string msg,float seconds=2.3f){toast=msg;elapsedToast=seconds;}
        void OnApplicationFocus(bool focused){
            if(!focused)ClearClubCodes();
            if(!focused&&opening&&sound)sound.motor.StopTitle();
            if(EditingName&&!inspecting&&!leaving)BindProfileInput(focused?Keyboard.current:null);
            if(pilot!=null&&!inspecting&&!leaving)FramePacer.Set(focused?rates[pilot.frameCap]:25,focused);
            if(!focused&&pilot!=null&&!inspecting){
                controls.DrivePointer(false);
                controls.StopFeedback();
                if(page==Page.Run){
#if SIMGT_ONLINE
                    if(!OnlineRace)
#endif
                    Change(Page.Pause);
                }
                else if(page==Page.Playback)play=false;
                Save();
            }
        }
        bool readyToClose;
        bool RequestExit(){
            if(readyToClose)return true;
            if(!leaving){
                StopAllCoroutines();
                StartCoroutine(DrainAndQuit(0));
            }
            return false;
        }
        IEnumerator DrainAndQuit(int status){
            // Let the last queued renders, display timing updates and deferred
            // Destroy calls finish while the engine still has a player loop.
            leaving=true;controls.StopFeedback();
            if(!inspecting&&pilot!=null)pilot.Save();
            if(!inspecting&&music!=null)yield return music.Leave();
            yield return null;
            var end=VFX.Group("Fade out",transform).AddComponent<Camera>();
            end.cullingMask=0;end.clearFlags=CameraClearFlags.SolidColor;
            end.backgroundColor=Color.black;end.allowHDR=false;end.allowMSAA=false;
            ReleaseResources();
            Application.targetFrameRate=30;
            yield return null;
            yield return null;
            readyToClose=true;
            if(inspecting)Debug.Log("CHECK DRAINED "+status);
            Application.Quit(status);
        }
        void OnApplicationQuit(){
            leaving=true;controls.StopFeedback();
            if(!readyToClose&&pilot!=null)pilot.Save();
            ReleaseResources();
        }
        bool disposed;
        void ReleaseResources(){
            if(disposed)return;
            disposed=true;
#if SIMGT_ONLINE
            lan.Dispose();
#endif
            RetireLicence();
            ReleaseGaragePortraits();
            ReleaseTitle();
            FramePacer.Release();
            music?.Dispose();
            BindPlate(null);EndProfileInput();fittingRoom?.Dispose();
            ClearTrack();display?.Dispose();stage?.Dispose();rig?.Dispose();
            VFX.Drop(passage);VFX.Drop(photoPrint);
            harbour?.Dispose();
            ReleaseUI();
        }
        void OnDestroy(){
            Application.wantsToQuit-=RequestExit;
            controls.StopFeedback();
            controls.DrivePointer(false);Cursor.visible=true;
            ReleaseResources();
        }
        void Update(){
            if(wasFlat&&!FocusCanvas)LeaveProjection();
            if(pilot==null||leaving)return;
#if SIMGT_ONLINE
            LanPoll();
#endif
            uiMeter?.Begin();
            if(FramePacer.measuring)frameTrace.Begin();
            float dt=Mathf.Min(SMath.MaxFrame,Time.unscaledDeltaTime);
            if(inspecting&&(recordingReel||suite=="licencefilm"||suite=="studyperf"||suite=="ringbench"))dt=1f/60;
            if(uiMeter!=null)dt=1f/60;
            if(inspecting&&suite=="uihud")dt=hudTextHold?0:1f/30;
            if(inspecting&&((suite=="shutter"||captureVideo)&&ReplayView||suite=="startlens"||suite=="startfilm"||suite=="panel"||suite=="mapmotion"||suite=="workshop"||suite=="partsfilm"||suite=="weatherfilm"||suite=="frontdrive"||suite=="frontsteady"||suite=="instruments"||suite=="solar"||suite=="solarstorm"))dt=inspectionDt>0?inspectionDt:1f/60;
            SampleRate();PresentationClock(dt);
            bool listen=!opening&&(!inspecting||suite=="audiolab"||checkingTitleAudio);
            bool lounge=!PresentingLicence&&!InEvent&&page!=Page.Photo&&page!=Page.Busy&&page!=Page.Assessment;
            bool roadMusic=InEvent&&!InStudy&&!race.demo;
            // Score the driving itself, leaving the grid, licence coaching,
            // prize cues and paused replays their own sound.
            bool scoring=roadMusic&&started&&!race.Forming&&(page==Page.Playback?play:
                !race.Ended&&(page==Page.Run||page==Page.Pause||page==Page.Setup||page==Page.Confirm));
            float musicLevel=page==Page.Run&&scoring?ClubMusic.DriveLevel(Machine.throttle,Machine.skid,Machine.brake):
                page==Page.Playback?.53f:roadMusic?.72f:1;
            music.Tick(Now,dt,roadMusic,listen&&(lounge||scoring),Volume,musicLevel);
            sound.Balance(pilot.audio,music.Blending);RadioClock(dt);
            transition=Mathf.Min(1,transition+dt*5.7f);
            if(!opening)elapsedToast-=dt;
            hold=Mathf.Max(0,hold-dt);
            bool choosingService=page==Page.Run&&Player.Guided&&!race.demo;
            bool relativeView=page==Page.Run&&!choosingService&&!(InStudy&&(observe||studyWaiting))&&(!race.directing||!hud&&Lens.CanLook())||page==Page.Playback&&hidden&&Lens.CanLook();
            if(!inspecting)controls.DrivePointer(relativeView&&Application.isFocused);
            controls.Read(dt,pilot.pad,page==Page.Setup,page==Page.Playback,inspecting,pilot.photoShortcut,pilot.spaceBrake);
            if(PresentingLicence){LicenceInput();return;}
            if(inspecting&&suite=="orbit")InjectSight(ref dt);
            if(controls.padLost&&!leaving
#if SIMGT_ONLINE
               &&!OnlineRace
#endif
            ){
                if(page==Page.Run&&!race.demo){Change(Page.Pause);Notice("手柄已断开，比赛暂停",3.3f);return;}
                if(page==Page.Playback)play=false;
            }
#if SIMGT_ONLINE
            if(!inspecting&&!Application.isFocused&&OnlineRace)controls.drive=new Command{brake=.62f,directBrake=true};
            else
#endif
            if(!inspecting&&!Application.isFocused)return;
            if(!inspecting)Cursor.visible=!relativeView&&!controls.withPad;
            if(opening){
                AdvanceTitle(dt);
                if(FramePacer.measuring)frameTrace.End();
                return;
            }
            if(page==Page.Home)ApplyClubCodes();
#if SIMGT_ONLINE
            if(page==Page.Lobby)LobbyInput();
#endif
            if(uiMeter!=null)MenuInput();
            if(inspecting&&injectCursor)InjectMenu();
            if(controls.transport>0&&page!=Page.Profile&&page!=Page.Busy&&page!=Page.Photo
                &&(music.External||lounge||roadMusic))MusicCommand(controls.transport);
            if(page==Page.Profile)ProfileInput(dt);
            if(page==Page.Parts&&desk==Desk.Code)HexInput();
#if SIMGT_ONLINE
            if(OnlineRace&&page==Page.Run){
                if(LanExitInput(dt))return;
                if(Application.isFocused||inspecting)RaceKeys();
            }else
#endif
            if(controls.back&&page!=Page.Busy&&!photoBusy){
                Back();
            }else if(page!=Page.Busy){
                if(page==Page.Home&&!travelling&&controls.pause){OpenSettings();}
                else if(page==Page.Run){
                    if(controls.pause)Change(Page.Pause);
                    else RaceKeys();
                }else if(page==Page.Playback)ReplayKeys(dt);
                else if(page==Page.Photo)PhotoKeys(dt);
                else if(page==Page.Pause&&controls.pause)Change(Page.Run);
                else if(page==Page.Showcase&&controls.hud)hidden=!hidden;
                else if(page==Page.Showcase&&controls.recover)SetDarkRoom(!darkRoom);
                else if(page==Page.Dealer)NavigateDealer();
                else if(page==Page.Garage)NavigateGarage();
            }
            if(page==Page.Busy)return;
            // The map and timetable cameras return early. Service their
            // visible thumbnails before taking either shortcut.
            if(!InEvent)TickGaragePortraits();
            if(MapCamera(dt))return;
            if(!InEvent&&ScheduleCamera())return;
            if(InEvent){
                if(page==Page.Run)AdvanceClock(dt);
                else if(page==Page.Playback&&play){
                    reelTime=Mathf.Clamp(reelTime+dt*rate,tape.Start,tape.End);
                    if(rate>0?reelTime>=tape.End:reelTime<=tape.Start)play=false;
                }else if(page==Page.Finish)FinishUpdate(dt);
                if(FramePacer.measuring)frameTrace.physicsEnd=Time.realtimeSinceStartupAsDouble;
                Present(dt);
            }else{
                bool detail=page==Page.Showcase;
                var location=detail?detailFrom:page==Page.Confirm?confirmFrom:page;
                int room=location==Page.Dealer?DealerVenue:detail&&location==Page.Home?-2:-1;
                if(stage==null||stage.venue!=room){
                    stage?.Dispose();
                    stage=new Scenery(transform,room);
                    rig.Conditions(room,Sky.Day);
                    director.Cut();
                }
                if(page==Page.Profile){
                    DrawPilot(dt);
                    sound.Quiet(Volume);
                    if(FramePacer.measuring)frameTrace.End();
                    return;
                }
                bool look=detail||page==Page.Dealer||page==Page.Garage||page==Page.Parts;
                if(look&&!DirectoryOpen&&!InGarageIndex&&!FocusCanvas){
                    if(controls.lights)ToggleDisplayLamps();
                    var m=controls.pointer;
                    bool clear=m.x>(page==Page.Parts?733:page==Page.Garage?611:detail?0:568)&&m.y>102&&m.y<(detail?978:782);
                    if(controls.rotate.sqrMagnitude>.00001f||Mathf.Abs(controls.push)>.004f||clear&&(controls.drag||controls.wheel!=0)){
                        Vector2 input=controls.rotate*dt*314+(clear&&controls.drag?controls.movement:Vector2.zero);
                        float wheel=clear?controls.wheel:0;
                        if(detail)wheel=director.DetailZoom(wheel,pilot.showcaseZoom,Time.unscaledTime);
                        director.Turn(input.x,input.y,wheel+controls.push*dt*6.15f,true);rotate=false;
                    }
                    if(controls.camera||detail&&controls.pause)rotate=!rotate;
                }
                float slide=location==Page.Parts?.177f:location==Page.Garage||location==Page.Dealer?detail?0:.139f:detail?0:.116f;
                garageSlide=Mathf.Lerp(garageSlide,slide,1-Mathf.Exp(-dt*9));
                if(page==Page.Parts)DisplayWorkingCar();
                if(spec!=lastPreviewSpec){
                    rig.film.edges.Cut();
                    lastPreviewSpec=spec;
                }
                display.MoveLights(dt);
                bool gallery=page==Page.Garage||page==Page.Dealer||page==Page.Confirm&&(confirmFrom==Page.Dealer||confirmFrom==Page.Garage);
                director.Studio(display,garageSlide,dt,rotate&&look&&!InGarageIndex&&!DirectoryOpen,detail,gallery,darkRoom);
                if(FocusCanvas)ProjectMarks();
                if(inspecting&&suite=="doors"&&page==Page.Showcase)DoorLens();
                if(inspecting&&suite=="metals"&&page==Page.Showcase)MetalView();
                if(inspecting&&suite=="glassbank"&&page==Page.Showcase)InspectGlass();
                if(inspecting&&(suite=="hinges"||suite=="lampfilm")&&page==Page.Showcase)InspectHinge();
                if(inspecting&&suite=="emblems"&&page==Page.Showcase)InspectEmblem();
                if(inspecting&&suite=="lampscope"&&page==Page.Showcase)LampStudyView();
                sound.Quiet(Volume);
            }
            if(FramePacer.measuring)frameTrace.End();
        }
        void ChooseCar(int dx){ChangeCar(pilot.car+dx);director.azimuth=40;director.elevation=12;director.radius=7.65f;}
        void ViewCar(){detailFrom=page;director.radius=7.3f;Change(Page.Showcase);}
    }
}
