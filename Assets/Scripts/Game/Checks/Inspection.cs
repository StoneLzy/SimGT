using System;
using System.IO;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    // Invoked only by -simCheck <directory>. The QA profile cannot write
    // driver records or load the user's saved setups. All output comes from
    // the real standalone player, including the film pass and the interface.
    public sealed partial class ClubGame
    {
        string inspectionOutput,suite;
        float inspectionDt;
        int inspectionSky;
        Command testDrive;
        int fails;
        IEnumerator Inspect(string folder){
            inspectionOutput=Path.GetFullPath(folder);
            Directory.CreateDirectory(inspectionOutput);
            string[] args=Environment.GetCommandLineArgs();
            int ix=Array.IndexOf(args,"-simSuite");
            suite=ix>=0&&ix+1<args.Length?args[ix+1]:"pictures";
            // Keep image and performance regressions on the same transfer
            // function across monitors. HDR trials opt in explicitly.
            bool hdrTrial=suite=="xdr"||suite.StartsWith("hdr-");
            if(hdrTrial)rig.film.displayRange=pilot.displayRange=0;
            if(suite!="meter")RequestRange(hdrTrial);
            if(suite.StartsWith("hdr-"))suite=suite.Substring(4);
            if(suite=="licencefilm"||suite=="driftfilm"||suite=="laurels"||suite=="passing"||suite=="audiolab"||suite=="acoustics"||suite=="soundfilm"||suite=="lightfilm"||suite=="startfilm")mixCapture=rig.camera.gameObject.AddComponent<MixCapture>();
            // Paired component tests compare identical subpixel locations.
            // Driving, photo, motion and performance checks use the real preset.
            if(suite is "aperture" or "sunpath" or "skyhours" or "focus" or "transport" or "reflectionAtlas" or "footprint" or "contactphase" or "suncontact" or "sunrange" or "cloudfield"
                or "sunshadow" or "palette" or "lightparts" or "midnight" or "nightfall"
                or "rainlight" or "bankmix" or "roadreturn" or "vault" or "axle" or "canopymeter" or "vergepass" or "coachmesh" or "grandlight" or "tkflank" or "tkglass" or "wetcoat"
                or "wetspray" or "lensguard" or "mistcheck" or "beamcost" or "sheen" or "meter"
                or "light" or "xdr" or "citymeter" or "eyes" or "dynamicrange")
                rig.film.edges.setting=pilot.antialiasing=EdgeResolve.Hardware;
            Application.logMessageReceived+=CheckLog;
            var startedAt=Time.realtimeSinceStartup;
            Debug.Log($"CHECK {suite} {Screen.width}x{Screen.height} {SystemInfo.graphicsDeviceName} {Application.unityVersion}");
            rotate=false;
            yield return WaitFrames(25);
            // Baseline optics for paired images before and after changing a single layer.
            if(suite is "sunrange" or "sunfilm" or "suncontact" or "driftwake" or "driftfilm" or "citywake" or "beamorigin" or "beamdrive" or "beamload" or "wetspray" or "wetbudget" or "smokefleet" or "sprayfleet")
                director.BroadcastSeed=0;
            if(suite=="opening")yield return OpeningChecks();
            if(suite=="codes")yield return ClubCodeChecks();
            if(suite=="pictures"||suite=="menus"){
                yield return ClubInspections();
            }
            if(suite=="pictures"||suite=="driving"){
                yield return EventInspections();
            }
            if(suite=="water"||suite=="waterclip")yield return GlassChecks(suite=="waterclip");
            if(suite=="startlens"||suite=="startfilm")yield return StartingChecks(suite=="startfilm");
            if(suite=="countdownlens")yield return CountdownCameraChecks();
            if(suite=="brakekeys")yield return BrakeKeyChecks();
            if(suite=="gridpedal")yield return GridPedalChecks();
#if SIMGT_ONLINE
            if(suite=="lobby2")yield return LobbyChecks();
            if(suite=="lanhost"||suite=="lanjoin")yield return LanChecks();
#endif
            if(suite=="gridlights")yield return GridLightChecks();
            if(suite=="fujiroad"||suite=="fujidusk")yield return FujiRoadChecks();
            if(suite=="outlook44"||suite=="skyshort")yield return OutlookChecks();
            if(suite=="skyrepeat")yield return OutlookRepeat();
            if(suite=="academybooks")yield return AcademyBooks();
            if(suite=="frontdrive"||suite=="frontsteady")yield return ContinuousFront(suite=="frontsteady");
            if(suite=="meadow44")yield return MeadowChecks();
            if(suite=="turfseam")yield return TurfSeamChecks();
            if(suite=="showreel"||suite=="reelscout"||suite.StartsWith("reel-",StringComparison.Ordinal))yield return ShowreelChecks();
            if(suite is "betascout" or "betadrift")yield return BetaTrailerChecks();
            if(suite=="fins")yield return RearFinChecks();
            if(suite=="beamdrive"||suite=="duskdrive")yield return NightBeamDrive();
            if(suite=="panelstudy")yield return PanelStudy();
            if(suite is "evolution" or "evo-detail" or "evo-track" or "evo-cabin" or "fleetmirrors" or "fleet44")yield return EvolutionChecks();
            if(suite=="atelier")yield return AtelierChecks();
            if(suite=="garageprint")yield return GaragePortraitChecks();
            if(suite=="platelook")yield return PlateStudy();
            if(suite is "beamorigin" or "beamload")yield return BeamOriginChecks();
            if(suite=="nightreview"||suite=="nightseek"||suite=="nighttake")yield return NightReviewChecks();
            if(suite=="bankshade")yield return BankShadeChecks();
            if(suite=="bankmix")yield return BankMixChecks();
            if(suite=="roadreturn")yield return RoadLightChecks();
            if(suite=="rainorder")yield return RainOrderChecks();
            if(suite=="finish"||suite=="latetape")yield return FlagChecks(suite=="latetape");
            if(suite=="team"||suite=="teamcup")yield return TeamChecks(suite=="teamcup");
            if(suite=="pad")yield return PadChecks();
            if(suite=="menupad")yield return MenuPadChecks();
            if(suite=="passghost")yield return PassGhostChecks();
            if(suite=="pitwall")yield return CareerChecks();
            if(suite=="teamtiming")yield return TeamTimingChecks();
            if(suite=="padatlas")yield return AtlasPadChecks();
            if(suite=="licence"||suite=="licencefilm")yield return LicenceChecks();
            if(suite=="academy")yield return AcademyChecks();
            if(suite=="studystart")yield return StudyStartChecks();
            if(suite=="studyperf")yield return StudyPerfChecks();
            if(suite=="ghostframe")yield return GhostFilmChecks();
            if(suite=="ghosts")yield return GuideChecks();
            if(suite=="guidesync")yield return GuideSyncChecks();
            if(suite=="linecheck")yield return LineChecks();
            if(suite=="certificates")yield return CertificateChecks();
            if(suite=="formation")yield return FormationChecks();
            if(suite=="vault")yield return VaultChecks();
            if(suite=="signals44")yield return SignalChecks();
            if(suite=="panel")yield return PanelChecks();
            if(suite=="adjustable")yield return LightCalibrationChecks();
            if(suite=="sdrlevel")yield return SdrLevelChecks();
            if(suite=="sdrscan")yield return SdrScan();
            if(suite=="nameplates")yield return NameplateChecks();
            if(suite=="axle")yield return AxleChecks();
            if(suite=="wheelroll")yield return WheelRollChecks();
            if(suite=="wheelgrid")yield return FleetRollChecks();
            if(suite=="kitfit")yield return KitFitChecks();
            if(suite=="aeroflow")yield return AeroFlowChecks();
            if(suite=="longlens")yield return LongLensChecks();
            if(suite=="telephoto")yield return TelephotoChecks();
            if(suite is "replayangles" or "replaydistance" or "fujidistance")yield return ReplayAngleChecks();
            if(suite=="raintrace")yield return RainTraceChecks();
            if(suite=="lensfleet")yield return LensFleetChecks();
            if(suite=="tailshift")yield return LensFleetChecks(true);
            if(suite=="tailfar")yield return LensFleetChecks(true,78);
            if(suite=="frontfar")yield return LensFleetChecks(true,78,true);
            if(suite=="frontflow")yield return LensFleetChecks(true,78,true,true);
            if(suite=="tailflow")yield return LensFleetChecks(true,78,false,true);
            if(suite=="taildetail")yield return LensFleetChecks(true,4);
            if(suite=="rainlight"||suite=="rainstreet"||suite=="rainmove")yield return RainLightChecks();
            if(suite=="wheels"||suite=="wheelpair")yield return WheelChecks();
            if(suite=="prototypearches")yield return PrototypeArches();
            if(suite=="matched"||suite=="track60"||suite=="matchfast")yield return MatchedDrive();
            if(suite=="ringbench")yield return RingBenchChecks();
            if(suite=="passbudget")yield return PassBudgetChecks();
            if(suite=="wetbudget")yield return WetPassChecks();
            if(suite=="skinsplit"||suite=="beamsplit")yield return CoachPassChecks();
            if(suite=="mirrordepth")yield return MirrorDepthChecks();
            if(suite is "flicker" or "flickergrid")yield return FlickerChecks(suite=="flickergrid");
            if(suite=="mirrorcycle")yield return MirrorCycleChecks();
            if(suite=="scenecache")yield return SceneCacheChecks();
            if(suite=="cloudstride")yield return CloudStrideChecks();
            if(suite=="focus"||suite=="reflectionAtlas"||suite=="transport"||suite=="folio"||suite=="portraits"||suite=="boulevard"||suite=="port"||suite=="daylight"||suite=="colours")yield return RoadPhotography();
            if(suite is "wetspray" or "wetcoat" or "lensguard" or "citywake" or "sprayfleet")yield return SprayChecks();
            if(suite=="midnight"||suite=="nightfall")yield return MidnightChecks();
            if(suite=="flood")yield return ShadowVolumeChecks();
            if(suite=="lightfilm"||suite=="lightfolio")yield return OpticalReel();
            if(suite=="aaframe"||suite=="aaflow"||suite=="aawiper"||suite=="aacost"||suite=="aascope")yield return SamplingChecks();
            if(suite is "footprint" or "contactphase")yield return ContactChecks();
            if(suite=="coachmesh")yield return CoachMeshChecks();
            if(suite=="coachflow")yield return CoachFlowChecks();
            if(suite=="aperture")yield return SkyApertureChecks();
            if(suite=="sunpath"||suite=="skyhours")yield return ColumnChecks(suite=="skyhours");
            if(suite=="grandlight")yield return GrandLightChecks();
            if(suite=="tkflank")yield return TokyoFlankChecks();
            if(suite=="tkglass")yield return TokyoGlassChecks();
            if(suite=="tkward")yield return TokyoWardChecks();
            if(suite=="landweather")yield return LandWeatherChecks();
            if(suite=="landbanks")yield return LandBankChecks();
            if(suite=="landexit")yield return LandExitChecks();
            if(suite=="pitposts")yield return PitPostChecks();
            if(suite=="landcost"||suite=="wardcost")yield return LandscapeCost();
            if(suite=="airspeed")yield return AirCost();
            if(suite=="eifel44"||suite=="landscape"||suite=="landatlas"||suite=="vergepass")yield return LandscapeChecks();
            if(suite=="cloudfield")yield return CloudChecks();
            if(suite=="sunshadow")yield return CheckSunCache();
            if(suite=="solar"||suite=="solarstorm")yield return SolarChecks();
            if(suite=="dynamicrange")yield return CheckDisplayTransfer();
            if(suite=="palette")yield return PaletteChecks();
            if(suite=="eyes"||suite=="citymeter")yield return EyeChecks();
            if(suite=="light"||suite=="xdr"||suite=="meter"||suite=="neon"||suite=="lightparts"||suite=="lampscan")yield return IlluminationChecks();
            if(suite=="passing")yield return PassingChecks();
            if(suite=="audiolab")yield return AudioLab();
            if(suite=="acoustics"||suite=="soundfilm")yield return SoundChecks(suite=="soundfilm");
            if(suite=="passage")yield return PassageChecks();
            if(suite=="doors")yield return DoorChecks();
            if(suite=="salon")yield return TunerChecks();
            if(suite=="retail")yield return RetailChecks();
            if(suite=="shopping")yield return ShoppingChecks();
            if(suite=="metals")yield return MetalChecks();
            if(suite=="cards")yield return CardChecks();
            if(suite=="pitaccess")yield return PitControlTests();
            if(suite=="pitcamera")yield return PitCameraChecks();
            if(suite=="penalties")yield return PenaltyChecks();
            if(suite=="orbit")yield return OrbitChecks();
            if(suite=="chase44")yield return ChaseChecks();
            if(suite=="assistance")yield return AssistanceChecks();
            if(suite=="uiflow"||suite=="uishots"||suite=="uirail"||suite=="uirailbase")yield return MenuFlowChecks();
            if(suite=="uitrace")yield return MenuStateChecks();
            if(suite=="uihud")yield return HudTextChecks();
            if(suite=="fleetbench"||suite=="fleetdetail"||suite=="fleetgt"||suite=="fleetmix")yield return FleetBenchChecks();
            if(suite=="atlas")yield return AtlasChecks();
            if(suite=="free")yield return FreeChecks();
            if(suite is "sunrange" or "sunfilm" or "suncontact" or "driftview" or "driftfilm" or "driftwake" or "smokefleet" or "photolens")yield return DriftPractice();
            if(suite=="corners44")yield return CornerChecks();
            if(suite=="brakepreview")yield return BrakeGuideChecks();
            if(suite=="dialogs"||suite=="quitdialog")yield return DialogChecks();
            yield return AdditionalChecks();
            yield return WaitFrames(4);
            Debug.Log($"CHECK COMPLETE {suite} {Time.realtimeSinceStartup-startedAt:0.0} seconds   errors={fails}");
            Application.logMessageReceived-=CheckLog;
            yield return DrainAndQuit(fails==0?0:1);
        }
        void CheckLog(string msg,string stack,LogType type){
            if(type==LogType.Assert||type==LogType.Exception||type==LogType.Error)fails++;
        }
        void InspectionInput(ref Command command,ref float dt){
            if(suite!="pad"&&suite!="gridpedal")command=testDrive;
            if(inspectionDt>0)dt=inspectionDt;
        }
        void Verify(bool condition,string msg){
            if(!condition)Debug.LogError("CHECK FAIL "+msg);
            else Debug.Log("CHECK PASS "+msg);
        }
        IEnumerator WaitFrames(int frames){
            for(int i=0;i<frames;i++)yield return null;
        }
        IEnumerator Expose(string label,int frames=3){
            if(page!=Page.Run&&frames<=15&&(suite=="pictures"||suite=="menus"||suite=="driving"))frames=42;
            for(int i=0;i<frames;i++){transition=1;yield return null;}
            transition=1;
            yield return new WaitForEndOfFrame();
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(inspectionOutput,label+".png"),image.EncodeToPNG());
            VFX.Drop(image);
            Debug.Log($"SCREEN {label}    {fps:F1} FPS   {(race!=null?race.time:0):F2}   graphics {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576} MiB");
        }
        IEnumerator MenuReview(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);
            yield return Expose("Menu-Home",60);
            ChangeCar(5);Change(Page.Garage);yield return Expose("Menu-Garage",42);
            OpenDealer();yield return Expose("Menu-Dealer",46);
            Back();Change(Page.Parts);
            foreach(int tab in new[]{0,1,2,3,4,5,6,7}){
                ChangePart(tab);yield return Expose("Menu-Part-"+tab,44);
            }
            Back();
            pilot.plan=new WeekendPlan{course=6,mode=Discipline.Sprint,sky=Sky.Day};
            Change(Page.Races);yield return Expose("Menu-Races",67);
            pilot.plan.course=2;pilot.plan.sky=Sky.Dynamic;pilot.plan.mode=Discipline.Endurance;
            yield return Expose("Menu-Wet",63);
            OpenGrid();yield return Expose("Menu-Grid",71);
            Back();Change(Page.Cup);FocusCup(7);
            yield return Expose("Menu-Cup",65);
            FocusCup(4);yield return Expose("Menu-Nippon",62);
            OpenArchive();yield return Expose("Menu-Archive",51);
            OpenSettings();
            for(int j=0;j<4;j++){optionTab=j;yield return Expose("Menu-Options-"+j,38);}
            Back();
        }
        IEnumerator ClubInspections(){
            yield return Expose("01-Home");
            Change(Page.Garage,pilot.car+1);
            yield return Expose("02-Garage");
            ChooseCar(1);Change(Page.Parts);
            for(int j=0;j<8;j++){
                ChangePart(j);
                if(j==2){Tune.Preset(1);Refresh();}
                if(j==4){Tune.wing=2;Tune.splitter=1;Refresh();}
                if(j==5){Tune.rims=2;Tune.rimPaint=3;Refresh();}
                if(j==7){Tune.stripes=5;Tune.number=71;Refresh();}
                yield return Expose("03-Parts-"+j);
            }
            pilot.garage[pilot.SlotIndex]=Setup.Factory(pilot.car);
            ChangeCar(2);director.azimuth=40;director.elevation=12;director.radius=7.65f;
            ChangePart(3);
            yield return Expose("03-AWD-Adaptive");
            Tune.centre=1;Tune.driveSplit=37;Refresh();
            yield return Expose("03-AWD-Manual");
            Tune.Preset(0);Refresh();
            Verify(Tune.centre==0&&Tune.response==50,"restore dynamic transfer");
            Change(Page.Races,1);yield return Expose("04-Races");
            pilot.plan.course=1;pilot.plan.sky=Sky.Sunset;pilot.plan.mode=Discipline.Endurance;
            yield return Expose("05-Laguna");
            pilot.plan.course=2;pilot.plan.sky=Sky.Showers;
            yield return Expose("05-Suzuka");
            pilot.plan.course=3;pilot.plan.sky=Sky.Day;pilot.plan.mode=Discipline.TimeTrial;
            yield return Expose("05-Fuji");
            bool images=true;
            for(int k=0;k<Tracks.Count;k++)for(int j=0;j<Weather.Count;j++)
                if(!postcards[k,j]||postcards[k,j].width<1500)images=false;
            Verify(images,"all venues have every forecast image");
            Change(Page.Cup);yield return Expose("06-Championship");
            OpenArchive();yield return Expose("07-Archive");
            OpenSettings();
            for(optionTab=0;optionTab<=3;optionTab++)yield return Expose("08-Controls-"+optionTab);
            optionTab=0;Change(Page.Credits);yield return Expose("09-Credits");
            Change(Page.Home);pilot.plan=new WeekendPlan();
        }
        IEnumerator WaitPage(Page target,int maximum=600){
            for(int j=0;j<maximum&&page!=target;j++)yield return null;
            Verify(page==target,"arrived at "+target);
        }
        IEnumerator WaitStudy(){
            yield return WaitPage(Page.Run,1500);
            if(page!=Page.Run)yield break;
            Verify(studyWaiting,"study is staged until a new button press");
            StartStudyCountdown();
        }
        IEnumerator EventInspections(){
            inspectionDt=1/60f;
            pilot.plan=new WeekendPlan{laps=1};
            StartWeekend();
            yield return WaitPage(Page.Run);
            testDrive=new Command{throttle=1};
            yield return Expose("10-Grid",29);
            inspectionDt=1/15f;
            while(!started)yield return null;
            yield return Expose("11-Launch",24);
            yield return Expose("12-Straight",20);
            Verify(Machine.Kmh>40&&Machine.s> -40,"launch");
            pilot.view=3;
            yield return Expose("13-Dashboard",6);
            pilot.view=1;testDrive=new Command{brake=1};
            yield return Expose("14-Braking",13);
            Change(Page.Pause);
            yield return Expose("15-Pause");
            StartReplay();
            yield return Expose("16-Replay",14);
            PhotoMode();
            yield return Expose("17-Photo");
            Back();Back();Back();
            Change(Page.Pause);
            yield return ReturnToClub();
            Verify(page==Page.Home,"race to showroom");
            pilot.plan=new WeekendPlan{laps=1,course=1,sky=Sky.Rain};
            ChangeCar(3);pilot.view=0;
            StartWeekend(true);
            yield return WaitPage(Page.Run);
            inspectionDt=.12f;
            while(!started)yield return null;
            yield return Expose("18-Wet",54);
            inspectionDt=.306f;
            while(page==Page.Run&&Machine.s<2423&&race.time<220)yield return null;
            yield return Expose("19-Corkscrew");
            while(page==Page.Run&&race.time<240)yield return null;
            yield return WaitPage(Page.Finish);
            yield return new WaitUntil(()=>race.Classified);
            yield return Expose("20-Finish");
            Verify(Player.done&&race.Classified,"full field settled");
            StartReplay();
            Scrub(tape.End*.65f);playAngle=5;
            yield return Expose("21-Trackside");
            Back();
            yield return ReturnToClub();
        }
        IEnumerator NavCheck(){
            inspectionDt=1f/60;
            for(int r=0;r<Tracks.Count;r++){
                pilot.plan=new WeekendPlan{laps=1,course=r};
                ChangeCar(5);pilot.view=0;pilot.mapView=0;StartWeekend(true);
                yield return WaitPage(Page.Run);
                inspectionDt=.22f;
                while(!started||race.time<5.6f)yield return null;
                inspectionDt=1f/60;
                for(int mode=0;mode<3;mode++){
                    pilot.mapView=mode;
                    yield return Expose("Nav-"+r+"-"+mode,31);
                }
                inspectionDt=.25f;
                while(race.time<12f)yield return null;
                inspectionDt=1f/60;
                yield return Expose("Bend-"+r,21);
                Change(Page.Pause);yield return ReturnToClub();
            }
        }
        IEnumerator InstrumentChecks(){
            pilot.view=0;pilot.guide=false;pilot.showInputs=true;pilot.mapView=0;
            // Timing trials now approach the line from the final corner.
            // Use a stationary run so an unsteered input exercises the
            // clock and both pedals on the straight before turn one.
            ChangeCar(5);pilot.plan=new WeekendPlan{course=2,mode=Discipline.Free,freeFly=false};
            StartWeekend();yield return WaitPage(Page.Run);
            testDrive=new Command{throttle=1};
            inspectionDt=.08f;
            while(!started||race.time<2.25f)yield return null;
            inspectionDt=1/60f;
            yield return WaitFrames(4);
            foreach(int size in new[]{52,76,26,20}){
                float w=Measure("0:00.000",size,Face.Instruments);
                bool fixedAdvance=w>3.8f*size;
                for(int k=1;k<10;k++)
                    fixedAdvance&=Mathf.Abs(w-Measure("0:00.000".Replace('0',(char)('0'+k)),size,Face.Instruments))<.01f;
                Verify(fixedAdvance,"fixed advance at "+size+" ("+w+")");
            }
            bool film=suite=="instruments";
            var folder=Path.Combine(inspectionOutput,"Dash");
            if(film)Directory.CreateDirectory(folder);
            int index=0,full=0,brakes=0,steps=0;
            float prev=Player.lapTime;
            var eof=new WaitForEndOfFrame();
            while(race.time<9f){
                if(race.time>=6.8f)testDrive=new Command{brake=1};
                if(!film)inspectionDt=.052f;
                yield return null;
                var v=Machine;
                float now=Player.lapTime;
                if(now>prev)steps++;
                if(now<prev)Verify(false,"lap clock went backwards");
                prev=now;
                bool drive=v.throttle>.86f&&v.Kmh>100,stop=v.brake>.56f&&v.Kmh>100;
                if(drive)full++;if(stop)brakes++;
                if(film){
                    yield return eof;
                    var img=ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(folder,(index++).ToString("D5")+".jpg"),img.EncodeToJPG(94));
                    VFX.Drop(img);
                }else if(drive&&full==2||stop&&brakes==2){
                    yield return Expose(drive?"Full":"Stop",0);
                }
                if(brakes>(film?54:7)&&full>5)break;
            }
            Verify(steps>25&&brakes>1&&full>1,$"accelerating {full}, braking {brakes}, timer steps {steps}");
            Change(Page.Pause);yield return ReturnToClub();
        }
        IEnumerator AdditionalChecks(){
            if(suite=="contrast"||suite=="optic"||suite=="beamcheck")yield return ContrastCheck();
            if(suite=="fleet")yield return CheckMotorPool();
            if(suite=="ink"||suite=="inkmovie")yield return InkChecks();
            if(suite=="trim")yield return TrimCheck();
            if(suite=="coach")yield return CoachChecks();
            if(suite=="bay")yield return BayChecks();
            if(suite=="circles")yield return WheelCatalogueChecks();
            if(suite=="buildbook")yield return AllCoachChecks();
            if(suite=="driver")yield return DriverCheck();
            if(suite=="plates")yield return RegistrationTests();
            if(suite=="profileio")yield return ProfileChecks();
            if(suite=="glossfilm")yield return ShowroomFilm();
            if(suite=="polish"||suite=="varnish")yield return PolishCheck();
            if(suite=="glassbank")yield return GlassBank();
            if(suite=="lightbank"||suite=="beamroad")yield return LampCheck();
            if(suite=="broadcast"||suite=="reelfilm"||suite=="ridefilm"||suite=="nightfilm")yield return BroadcastChecks();
            if(suite=="cabin"||suite=="passenger"||suite=="spider")yield return InsideChecks();
            if(suite=="dash"||suite=="instruments")yield return InstrumentChecks();
            if(suite=="weatherfilm")yield return FrontFilm();
            if(suite=="conditions"||suite=="fronts"||suite=="lights")yield return SkyInspection();
            if(suite=="navigator")yield return NavCheck();
            if(suite=="workshop")yield return WorkshopCheck();
            if(suite=="partsfilm")yield return PartFilm();
            if(suite=="itinerary"||suite=="mapmotion")yield return CampusCheck();
            if(suite=="signing")yield return SigningChecks();
            if(suite=="laurels")yield return PrizeChecks();
            if(suite=="collection")yield return GarageIndexChecks();
            if(suite=="linestyle")yield return GuideStyleChecks();
            if(suite=="rotor"||suite=="rotorfilm")yield return RotorCheck();
            if(suite=="lounge")yield return MenuReview();
            if(suite=="gridplan")yield return StartingPlan();
            if(suite=="cupclub"||suite=="cuprun"||suite=="cupfilm")yield return ClubTitles();
            if(suite=="invites")yield return InviteChecks();
            if(suite=="worklab"||suite=="sectorfilm"||suite=="kerbfilm"||suite=="kerbshots")yield return RunLab();
            if(NewTrackCheck>=0&&!suite.EndsWith("pit")||suite=="europe"||suite=="alps"||suite=="ridges"||suite=="imola"||suite=="cycling")yield return Continental();
            if(NewTrackCheck>=0&&suite.EndsWith("pit")||suite=="grand"||suite=="eastfilm"||suite=="fujiroll"||suite=="clocked"||suite=="eastpit"||suite=="alpspit"||suite=="imolapit")yield return JapanRun();
            if(suite=="euro60"||suite=="east60"||suite=="eastlap"||suite=="eastfree"||suite=="wet60"||suite=="alps60"||suite=="alpswet60"||suite=="imola60"||suite=="imolawet60")yield return JapanRates();
            if(suite=="segment"||suite=="isolate"||suite=="flypast"||suite=="lightcost")yield return JapanCost();
            if(suite=="launch"||suite=="launchfilm")yield return LaunchCheck();
            if(suite=="performance")yield return Benchmark();
            if(suite=="shower")yield return RainChecks();
            if(suite=="edges"||suite=="rainfilm")yield return RainChecks();
            if(suite=="stops")yield return BrakeCheck();
            if(suite=="shutter")yield return ShutterCheck();
            if(suite=="monzacost"||suite=="cost"||suite=="mirrorcost"||suite=="detailcost"||suite=="fan"||suite=="beamcost"||suite=="mistcheck")yield return CostCheck();
            if(suite=="layers"||suite=="buffer")yield return LayerCheck();
            if(suite=="pace")yield return PaceCheck();
            if(suite=="lampfilm")yield return LampMontage();
            if(suite=="hinges")yield return Hinges();
            if(suite=="emblems")yield return EmblemChecks();
            if(suite=="lampscope")yield return LampStudy();
            if(suite=="lamps")yield return LampChecks();
            if(suite=="brakes")yield return BrakeCheck();
            if(suite=="canopymeter")yield return CanopyMeter();
            if(suite=="treespeed")yield return TreeSpeed();
            if(suite=="treeshade")yield return TreeShade();
            if(suite=="grove"||suite=="leafmovie")yield return GroveCheck();
            if(suite=="sheen"||suite=="probecost")yield return ReflectionCheck();
            if(suite=="transfer")yield return TransferCheck();
            if(suite=="service"||suite=="pitfilm")yield return GarageCheck();
            if(suite=="front")yield return ClimateCheck();
            if(suite=="rates"||suite=="limit"||suite=="native"||suite=="laguna"||suite=="long"||suite=="long60")yield return FrameCheck();
        }
        IEnumerator GarageCheck(){
            pilot.quality=3;rig.SetQuality(3);pilot.view=0;pilot.guide=false;
            FramePacer.Set(60);
            for(int track=0;track<2;track++){
                pilot.plan=new WeekendPlan{course=track,sky=track==1?Sky.Clearing:Sky.Day,
                    mode=Discipline.Endurance,laps=4,level=2};
                ChangeCar(track==1?3:2);Tune.Preset(0);
                if(track==0){Tune.rims=3;Tune.rimPaint=2;}
                Refresh();
                inspectionDt=.25f;
                StartWeekend(true);yield return WaitPage(Page.Run);
                while(!started)yield return null;
                hud=false;
                inspectionDt=.736f;
                while(race.time<(track==1?196:231))yield return null;
                Change(Page.Pause);StartReplay();hidden=true;
                float[] times=new float[cars.Length];
                int peak=0,stops=0;
                float when=0;
                for(int k=0;k<tape.written;k++){
                    int load=0;
                    for(int i=0;i<tape.cars;i++){
                        if(tape.samples[k*tape.cars+i].pit<0)continue;
                        if(times[i]==0){times[i]=k/(float)Replay.frames;stops++;}
                        load++;
                    }
                    if(load>peak){peak=load;when=k/(float)Replay.frames;}
                }
                string label=track==0?"TC":"LS";
                Debug.Log($"BAYS {label} peak {peak} at {when:F2} s, player {times[0]:F2}, stops {stops}");
                Verify(times[0]>0&&peak>=2&&stops>=4,label+" concurrent stops");
                if(times[0]>0&&suite=="pitfilm"){
                    yield return Take(label,5,times[0]+.03f,342);
                }else if(times[0]>0){
                    foreach(int key in new[]{-26,18,108,235,289,395,435,609,271,235,103,590}){
                        Scrub(times[0]+key*.01f);
                        yield return Expose(label+"-"+key,5);
                        for(int w=0;w<4;w++)Verify(cars[0].DiscSeated(w),label+" brake at upright "+w+" / "+key);
                        float removed=cars[0].rollers[0].localPosition.magnitude;
                        Verify(key>160&&key<358?removed>.19f:removed<.002f,label+" reversible wheel position "+key);
                    }
                    for(int i=0;i<times.Length;i++){
                        if(times[i]==0)continue;
                        subject=i;Scrub(times[i]+2.34f);
                        yield return Expose(label+"-garage-"+i);
                        Verify(cars[i].rollers[0].localPosition.magnitude>.19f,label+" wheel off "+i);
                    }
                    subject=0;
                    Scrub(when);
                    for(int j=0;j<cars.Length;j++)if(tape.At(when,j).pit>=0){subject=j;break;}
                    yield return TestInterval(label+"-concurrent",214);
                    Scrub(times[0]);subject=0;play=true;
                    yield return TestInterval(label+"-pit",257);
                }
                Back();yield return ReturnToClub();
            }
        }
        IEnumerator TransferCheck(){
            pilot.quality=3;rig.SetQuality(3);pilot.showInputs=true;
            foreach(int id in new[]{2,5}){
                pilot.plan=new WeekendPlan{mode=Discipline.TimeTrial,sky=id==5?Sky.Rain:Sky.Day};
                pilot.guide=false;pilot.view=0;ChangeCar(id);
                Tune.Preset(0);Refresh();
                string label=Current.code;
                inspectionDt=1f/60;
                testDrive=new Command{throttle=1};
                StartWeekend();yield return WaitPage(Page.Run);
                while(!started)yield return null;
                while(race.time<1.56f)yield return null;
                yield return Expose(label+"-Input",2);
                float moment=tape.End;
                var record=tape.samples[(tape.written-1)*tape.cars].pose;
                Verify(record.frontShare>.12f&&record.frontShare<=.501f&&record.driveTorque>225,label+" on-power transfer");
                while(race.time<2.37f)yield return null;
                testDrive=new Command{brake=1};
                while(race.time<2.94f)yield return null;
                Verify(Machine.coupling.pressure<.001f,label+" pressure relief");
                Change(Page.Pause);StartReplay();hidden=false;
                Scrub(moment);
                yield return Expose(label+"-Trace",11);
                Verify(Mathf.Abs(frame[0].pose.frontShare-record.frontShare)<.001f&&
                    Mathf.Abs(frame[0].pose.driveTorque-record.driveTorque)<.1f,label+" recorded axle split"+
                    $" at {moment:F4}s {record.frontShare:F4} / {frame[0].pose.frontShare:F4}, {record.driveTorque:F2} / {frame[0].pose.driveTorque:F2} Nm");
                Scrub(moment+.5f/Replay.frames);
                yield return WaitFrames(4);
                var after=tape.At(moment+1f/Replay.frames,0).pose;
                Verify(Mathf.Abs(frame[0].pose.frontShare-(record.frontShare+after.frontShare)*.5f)<.0001f&&
                    Mathf.Abs(frame[0].pose.driveTorque-(record.driveTorque+after.driveTorque)*.5f)<.1f,label+" fractional frame torque");
                testDrive=default;Back();yield return ReturnToClub();
            }
        }
        IEnumerator ClimateCheck(){
            var legacy=new Pilot{version=2,history=new CourseRecord[36]};
            legacy.garage[7].driveSplit=64;
            legacy.history[35]=new CourseRecord{best=207.14f,laps=6};
            legacy.Validate();
            Verify(legacy.garage[7].centre==1&&legacy.garage[7].driveSplit==64&&
                legacy.garage[6].centre==0&&legacy.garage[6].response==50,"legacy axle bias and factory coupling");
            Verify(legacy.Record(5,1,Sky.Rain).laps==6&&legacy.Record(5,1,Sky.Clearing).laps==0,"legacy course records");
            var used=new System.Collections.Generic.HashSet<int>();bool unique=true;
            for(int i=0;i<Model.All.Length;i++)for(int j=0;j<Tracks.Count;j++)foreach(var s in Weather.Options)
            for(int k=0;k<Weather.Times;k++)unique&=used.Add(Pilot.RecordID(i,j,s,(DayPart)k));
            bool preservesKeys=true;
            for(int i=0;i<Tracks.RecordCount;i++)preservesKeys&=used.Contains(i);
            Verify(unique&&preservesKeys,"independent weather / sun position records, every 1.6 key preserved");
            legacy.Record(5,3,Sky.Dynamic,DayPart.Night).best=135.42f;
            var mixed=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(legacy));mixed.Validate();
            Verify(mixed.Record(5,3,Sky.Dynamic,DayPart.Night).best==135.42f&&mixed.Record(5,3,Sky.Dynamic).best==0,"saved conditions do not alias");
            var saved=new Pilot{version=4,history=new CourseRecord[60]};
            for(int j=0;j<60;j++)saved.history[j]=new CourseRecord{best=60+j,laps=j+1};
            saved.tour.round=2;saved.tour.points[0]=29;saved.tour.history[0]=1;
            saved.garage[15].wing=2;saved.garage[15].paint=22;saved.garage[15].driveSplit=41;
            var restored=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(saved));
            restored.Validate();restored.Validate();
            bool clean=true;
            for(int j=0;j<restored.history.Length;j++)
                clean&=restored.history[j].laps==(j<60?j+1:0)&&restored.history[j].best==(j<60?60+j:0);
            Verify(clean&&restored.garage[15].wing==2&&restored.garage[15].paint==22&&restored.garage[15].driveSplit==41,
                "1.5 records and R35 setup retained across two migrations");
            Verify(restored.tour.legacy&&restored.tour.points[0]==29&&restored.tour.Plan().course==0&&
                   restored.tour.Round(3).course==1,"existing championships can finish on their original schedule");
            var fresh=new Series();
            Verify(fresh.Round(0).course==0&&fresh.Round(1).course==1&&fresh.Round(2).course==3&&fresh.Round(3).course==2,
                "new cup visits four different venues");
            pilot.quality=3;rig.SetQuality(3);
            pilot.plan=new WeekendPlan{laps=3,course=0,sky=Sky.Showers};
            ChangeCar(2);pilot.view=0;
            Change(Page.Races,1);yield return Expose("01-Cloudfront",12);
            StartWeekend(true);yield return WaitPage(Page.Run);
            inspectionDt=.247f;
            while(!started)yield return null;
            foreach(float stamp in new[]{5,28,47,63,83,101,118,146}){
                while(page==Page.Run&&race.time<stamp)yield return null;
                pilot.view=stamp==28||stamp==63||stamp==118?3:0;
                inspectionDt=1/60f;
                yield return Expose("Front-"+(int)stamp,4);
                Verify(Mathf.Abs(Machine.rain-rig.roadFilm)<.003f,"surface agrees at "+stamp);
                inspectionDt=.247f;
            }
            Verify(race.paths.revision>200,"wheel path history");
            Change(Page.Pause);yield return Expose("Front-Strategy",4);StartReplay();
            Scrub(63);playAngle=3;hidden=true;
            yield return Expose("Front-Playback",8);
            Verify(rig.climate.shower>.9f&&tape.PathAt(63)!=null,"replay rain at earlier instant");
            Back();yield return ReturnToClub();
        }
        IEnumerator ShutterCheck(){
            // A 200 rad/s wheel advances 5 rad between replay samples.
            var startPose=new CarPose{wheelRate=Vector4.one*200,wheelSpin=Vector4.one*4};
            var nextPose=new CarPose{wheelRate=startPose.wheelRate,wheelSpin=Vector4.one*(9-Mathf.PI*2)};
            var half=CarPose.Interpolate(startPose,nextPose,.5f,1/40f);
            Verify(Mathf.Abs(half.wheelSpin.x-6.5f)<.0005f,"spinning wheels unwrap at 40 Hz");
            pilot.quality=3;rig.SetQuality(3);
            pilot.plan=new WeekendPlan{laps=2,course=0,sky=Sky.Day};
            ChangeCar(2);pilot.view=0;
            StartWeekend(true);yield return WaitPage(Page.Run);
            inspectionDt=.221f;
            while(!started||race.time<84)yield return null;
            Change(Page.Pause);StartReplay();hidden=true;
            inspectionDt=1/60f;
            foreach(int view in new[]{0,3,5,4}){
                playAngle=view;
                foreach(float t in new[]{7.86f,19.71f,56.71f}){
                    foreach(bool blur in new[]{false,true}){
                        pilot.speedBlur=blur;
                        Scrub(t);play=true;
                        yield return Expose("Shutter-"+view+"-"+(int)t+"-"+(blur?"On":"Off"),11);
                        Verify(Mathf.Abs(reelTime-t-11/60f)<.002f,"controlled replay time "+reelTime+" at "+t);
                    }
                }
            }
            Scrub(56);play=false;
            yield return Expose("Shutter-parked",5);
            Back();yield return ReturnToClub();
        }
        IEnumerator RainChecks(){
            pilot.quality=3;rig.SetQuality(3);
            pilot.plan=new WeekendPlan{laps=1,course=0,sky=Sky.Rain};
            ChangeCar(2);pilot.view=0;
            StartWeekend(true);yield return WaitPage(Page.Run);
            inspectionDt=.17f;
            while(!started)yield return null;
            hud=false;
            while(race.time<20)yield return null;
            Change(Page.Pause);
            StartReplay();hidden=true;
            play=false;
            if(suite=="rainfilm"){
                yield return Take("Rain",1,7.5f,252);
                yield return Take("Cabin",3,7.5f,256);
                yield return Take("Pack",5,8.35f,240);
                Back();yield return ReturnToClub();yield break;
            }
            if(suite=="edges"){
                playAngle=1;Scrub(10f);
                foreach(var key in new[]{"Main","Unlit","NoSpray","NoDepth","NoShadow","NoRays","NoBlur","NoDrops","NoAA","Control"}){
                    rig.lightTest=key=="Unlit";
                    effects.spray.enabled=key!="NoSpray";
                    rig.film.contact=key=="NoDepth"?0:1.083f;
                    QualitySettings.shadows=key=="NoShadow"?ShadowQuality.Disable:ShadowQuality.All;
                    rig.tracing=key!="NoRays";
                    pilot.speedBlur=key!="NoBlur";
                    effects.rain.enabled=key!="NoDrops";
                    rig.camera.allowMSAA=key!="NoAA";
                    yield return Expose(key,9);
                }
                Back();yield return ReturnToClub();yield break;
            }
            foreach(int view in new[]{0,3,5,1}){
                playAngle=view;
                foreach(float t in new[]{4f,7.9f,10f,11.41f,12f,16.7f}){
                    Scrub(t);
                    yield return Expose("mist-"+view+"-"+Mathf.RoundToInt(100*t),3);
                }
            }
            Back();yield return ReturnToClub();
        }
        IEnumerator MeasureFrames(string test,int count=190){
            yield return WaitFrames(36);
            float[] milliseconds=new float[count];
            double start=Time.realtimeSinceStartupAsDouble;
            double tick=start;
            for(int i=0;i<count;i++){
                yield return null;
                double t=Time.realtimeSinceStartupAsDouble;
                milliseconds[i]=(float)((t-tick)*1000);
                tick=t;
            }
            Array.Sort(milliseconds);
            Debug.Log($"RATE  {test}   {count/(tick-start):F1} avg  {milliseconds[count/2]:F2} median ms  {milliseconds[count*95/100]:F2} p95  {milliseconds[count*99/100]:F2} p99  {milliseconds[count-1]:F2} slowest ms");
        }
        IEnumerator Benchmark(){
            FramePacer.Set(-1);
            rig.tracing=false;
            yield return MeasureFrames("garage / probe");
            rig.tracing=true;
            yield return MeasureFrames("garage / trace");
            inspectionDt=1f/60f;
            pilot.plan=new WeekendPlan{laps=1,course=0,sky=Sky.Day};
            foreach(var sky in new[]{Sky.Day,Sky.Rain}){
                pilot.plan.sky=sky;
                StartWeekend(true);yield return WaitPage(Page.Run);
                while(!started)yield return null;
                foreach(int level in new[]{2,3,1}){
                    rig.SetQuality(level);pilot.quality=level;
                    rig.tracing=true;
                    yield return MeasureFrames(sky+" / "+level);
                    yield return Expose("perf-"+sky+"-"+level);
                    if(level!=2)continue;
                    rig.tracing=false;
                    yield return MeasureFrames(sky+" / 2 / probe");
                }
                yield return ReturnToClub();
            }
        }
    }
}
