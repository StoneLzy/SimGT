#if SIMGT_ONLINE
using System;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator LobbyChecks(){
            if(!Pilot.Trial)yield break;
            yield return Expose("CombinedHome",25);
            Verify(Stations.Length==12&&Places[0]=="赛事中心"&&Places[10]=="联机大厅","distinct race and multiplayer stations");
            bool space=true;
            for(int i=0;i<11;i++)
                for(int j=0;j<i;j++)space&=!old[i].rect.Overlaps(old[j].rect);
            Verify(space,"home hotspots do not overlap");
            selected=0;controls.navX=1;controls.navY=0;Navigation();
            Verify(selected==10,"right from local races enters online station");
            controls.navX=0;
            selected=0;
            int original=pilot.plan.course;
            OpenLobby();
            yield return Expose("CombinedSprint",15);
            Verify(!lobbyNoContact,"contact enabled by default");
            lobbyNoContact=true;
            lobbyMode=RoomEvent.Championship;lobbyCup=1;
            yield return Expose("CombinedCup",9);
            lobbyMode=RoomEvent.Free;roomPlan.course=1;
            yield return Expose("CombinedFree",8);
            lobbyMode=RoomEvent.Sprint;PickRoomCar();
            yield return Expose("CombinedFactory",9);
            Verify(lobbyCars.Count==hostRules.Loans(0)&&lobbyRow==pilot.car,"loan pool respects performance window");
            lobbyNoContact=false;
            hostRules=new RoomRules(RoomClass.Hypercar,650,750);lobbyGarage=true;
            PickRoomCar();
            Verify(lobbyLoan&&!BorrowGarage&&lobbyCars.Count>0&&hostRules.LoanAllowed(LobbyModel,0),"no owned match falls back to free loan");
            yield return Expose("EligibleLoans",8);
            hostRules=new RoomRules(RoomClass.Performance,500,550);lobbyGarage=false;
            LobbyTo(LobbyStep.Event);
            yield return Expose("ClassSetup",12);
            hostRules=default;
            pilot.Tune.paint=7;pilot.Tune.enamel=0xf03810;pilot.Tune.ecu=2;pilot.Tune.rims=2;
            lobbyGarage=true;PickRoomCar();
            yield return Expose("CombinedGarage",35);
            Verify(PortraitForRow(lobbyRow,pilot.Slot) is RenderTexture,"customized garage portrait is resolved in lobby");
            Verify(lobbyRow==pilot.Parked&&LobbyEntry.ecu==2&&LobbyEntry.paint==7,"garage build and active slot");
            int active=pilot.Slot;
            selected=old.Count-2;controls.navY=1;Navigation();controls.navY=0;
            Verify(selected==old.Count-1,"d-pad down reaches continue from tune selector");
            lobbySheet=(active+1)%3;
            Verify(pilot.Slot==active&&LobbyEntry.ecu==pilot.garage[3*lobbyRow+lobbySheet].ecu,
                "room sheet choice does not equip garage slot");
            lobbySheet=active;
            LobbyTo(LobbyStep.Connect);
            yield return Expose("CombinedRoute",12);
            LeaveLobby();LeaveLobby();LobbyTo(LobbyStep.Join);
            yield return Expose("CombinedJoin",10);
            SwitchRoute(LobbyRoute.Local);
            yield return Expose("CombinedDirect",11);
            LeaveLobby();LeaveLobby();
            Verify(page==Page.Home&&pilot.plan.course==original,"lobby does not overwrite local events");
            pilot.Tune.enamel=0x28cf82;
            Change(Page.Races);yield return Expose("CombinedRaceCar",37);
            Verify(PortraitForRow(pilot.Parked,pilot.Slot) is RenderTexture,"race setup refreshes after repaint");
            OpenGrid();yield return Expose("CombinedGrid",16);
        }
        // Run identical online player builds. Start lanhost first and pass
        // identical -simLanSeats and -simLanPort values to every lanjoin.
        IEnumerator LanChecks(){
            if(!Pilot.Trial)yield break;
            int Option(string name,int fallback){
                var args=Environment.GetCommandLineArgs();
                int j=Array.IndexOf(args,name);
                return j>=0&&j+1<args.Length&&int.TryParse(args[j+1],out int n)?n:fallback;
            }
            bool host=suite=="lanhost";
            bool fullLap=Option("-simLanLap",0)==1;
            int bots=Mathf.Clamp(Option("-simLanBots",0),0,LanRoom.MaxBots);
            if(host){lobbyBots=bots;lobbyNoContact=Option("-simLanGhost",0)==1;}
            int count=Mathf.Clamp(Option("-simLanSeats",4),2,4),port=Option("-simLanPort",29643);
            int id=Mathf.Clamp(Option("-simLanCar",host?5:2),0,Model.All.Length-1);
            ChangeCar(id);
            pilot.card.name=(host?"HOST ":"GUEST ")+id;
            pilot.plan=new WeekendPlan{course=fullLap?0:2,laps=1,grid=count,mode=Discipline.Sprint};
            pilot.quality=0;rig.SetQuality(0);FramePacer.Set(60);pilot.mirror=false;
            long credits=pilot.credits;
            bool cupTest=Option("-simLanTour",0)==1,freeTest=Option("-simLanFree",0)==1;
            if(host)lobbyMode=cupTest?RoomEvent.Championship:freeTest?RoomEvent.Free:RoomEvent.Sprint;
            bool custom=Option("-simLanGarage",0)==1;
            bool restricted=Option("-simLanRules",0)==1;
            if(restricted&&host)hostRules=new RoomRules(RoomClass.Sports,550,635);
            if(custom){
                pilot.registered[id]=true;
                pilot.Tune.enamel=host?0xfc6410:0x28cf82;
                pilot.Tune.ecu=host?2:1;
                if(host){lobbyGarage=true;lobbyRow=pilot.Parked;}
            }
            Change(Page.Lobby);
            Verify(HostAddress("192.168.1.20")&&HostAddress("127.0.0.1")&&!HostAddress("12.3")&&
                !HostAddress("223.12.500.0")&&!HostAddress("0.0.0.0")&&!HostAddress("255.255.255.255"),"direct IP validation");
            bool utp=Option("-simLanTransport",0)==1;
            bool cloud=Option("-simLanRelay",0)==1;
            if(host){
                yield return Expose("LanLobby",14);
                if(utp){
                    string saved=savedProject;
                    trialPaste=RoomInvitation.Make("22adff20-c260-4df1-b79d-0aa1b87f6234","67BD99");
                    PasteAddress();
                    Verify(roomAddress=="67BD99"&&guestProject.Length==36&&saved==savedProject,"temporary guest invite");
                    trialPaste="";
                    yield return Expose("LanInvite",4);
                    SwitchRoute(LobbyRoute.Tailscale);
                    Verify(LocalIP==null||DirectNetworks.IsOverlay(LocalIP),"no physical IP in overlay tab");
                    yield return Expose("LanOverlay",4);
                    SwitchRoute(LobbyRoute.Code);
                    Verify(roomAddress==""&&guestProject=="","no stale invitation");
                }
            }
            if(cloud){
                string projectId=RoomInvitation.Project(Environment.GetEnvironmentVariable("SIMGT_TEST_PROJECT"));
                if(projectId.Length==0)projectId=CloudId;
                string code=host?null:RoomInvitation.Code(Environment.GetEnvironmentVariable("SIMGT_TEST_CODE"));
                if(projectId.Length==0||!host&&code.Length==0){Verify(false,"missing relay configuration");yield break;}
                roomProject=projectId;
                OpenLan(host?null:"127.0.0.1",29640,new UnityRelayRoom(projectId,code,Option("-simLanRegion",0),Option("-simLanSocket",0)));
                double stop=Time.realtimeSinceStartupAsDouble+65;
                while(lan.Active&&!lan.Connected&&Time.realtimeSinceStartupAsDouble<stop)yield return null;
                Verify(lan.Connected,"Relay connection "+lan.Status);
                if(!lan.Connected)yield break;
                if(host)System.IO.File.WriteAllText(System.IO.Path.Combine(inspectionOutput,"join.txt"),lan.Address);
            }else if(utp){
                OpenLan(host?null:"127.0.0.1",29640,new UnityRelayRoom(host,(ushort)port));
            }else if(host)LanHost(port);else LanJoin("127.0.0.1",port);
            if(host&&!cloud)yield return Expose("LanWait",8);
            double limit=Time.realtimeSinceStartupAsDouble+110;
            while(lan.Active&&!lan.Racing&&Time.realtimeSinceStartupAsDouble<limit){
                if(custom&&!host&&lan.Choosing&&!lan.AwaitingPick){
                    yield return Expose("LanPick",8);
                    Verify(lan.Garage&&lobbyStep==LobbyStep.Cars&&(restricted?lobbyLoan:lobbyRow==pilot.Parked),"guest directed to eligible entries");
                    lan.Choose(LobbyEntry,pilot.aids,!BorrowGarage);
                }
                if(host&&lan.Count==count&&lan.CanStart){if(!cloud)yield return Expose("LanGrid",6);LanStart();}
                yield return null;
            }
            Verify(lan.Connected&&lan.Racing&&lan.Count==count&&lan.Bots==bots,"room roster "+lan.Count+" + "+lan.Bots+" "+lan.Status);
            if(!lan.Racing)yield break;
            if(restricted)Verify(lan.Loan(1)&&!lan.Loan(0)&&lan.Tune(1).ecu==0&&lan.Rules.LoanAllowed(lan.Car(1),lan.Cup),
                "automatic guest loan in restricted room");
            else if(custom)Verify(lan.Tune(0).ecu==2&&lan.Tune(1).ecu==1&&lan.Tune(1).enamel==0x28cf82,"both garage entries replicated");
            // A guest may drive the event loan selected in the lobby rather
            // than the out-of-class car they arrived with.
            int entered=restricted&&!host?LobbyModel:id;
            testDrive=new Command{directThrottle=true,throttle=.9f};
            while(lan.Active&&(!OnlineRace||!lan.Running||race.time<2.2f)&&Time.realtimeSinceStartupAsDouble<limit)yield return null;
            Verify(OnlineRace&&lan.Running&&started&&race.ticks>400,"room green "+lan.Slot);
            if(!OnlineRace||!started)yield break;
            Verify(race.noContact==lan.NoContact&&(!host||lan.NoContact==lobbyNoContact),"host contact rule");
            bool ok=Player.car.spec.setup.car==entered&&Player==race.field[0];
            var lineup=Session.LanLineup(lan);
            foreach(var e in race.field){
                int k=lan.Index(e.id);
                ok&=e.car.spec.setup.car==lineup[k]&&e.car.Kmh>1&&
                    (k>=lan.Count?e.name==Session.LanBotName(k):e.car.requestedThrottle>.84f&&e.name==lan.Name(k));
                Debug.Log($"LAN {lan.Slot} car {k} {e.name} {e.car.spec.model.file} {e.car.Kmh:F2} km/h");
            }
            Verify(ok,"host controls, local slot, remote names and models");
            EdgeShot("LanDrive");
            if(freeTest){
                Verify(race.FreeRun&&race.OpenLaps&&!race.Classified&&race.field.Length==count+bots,"unlimited network session");
                if(host)yield return new WaitForSecondsRealtime(3.2f);
                if(OnlineRace)LanLeave();
                yield return WaitPage(Page.Lobby,1200);
                Verify(!lan.Active&&!InEvent&&pilot.credits==credits,"free exit with no results");
                yield break;
            }
            if(cupTest){
                double stop=Time.realtimeSinceStartupAsDouble+300;
                for(int round=0;round<4;round++){
                    while(lan.Active&&(lan.Round!=round||!OnlineRace||!lan.Running||!started||race.time<3f)&&
                        Time.realtimeSinceStartupAsDouble<stop)yield return null;
                    Verify(lan.Touring&&OnlineRace&&lan.Round==round&&lan.Running&&
                        race.road.code==Tracks.Code[Championship.Get(0).tracks[round]],"scheduled round "+round);
                    if(!OnlineRace||lan.Round!=round)yield break;
                    if(host)foreach(var e in race.field){
                        e.started=true;e.sector=2;e.completed=race.laps-1;e.lapStart=0;
                        e.car.Reset(race.laps*race.road.length-4-e.id*6.25f,(e.id%2==0?1:-1)*2,23);
                        e.cooldown=2;
                    }
                    while(OnlineRace&&!roundScored&&Time.realtimeSinceStartupAsDouble<stop)yield return null;
                    Verify(OnlineRace&&roundScored&&lan.Points[0]==20*(round+1)&&lan.Points[1]==15*(round+1),
                        "round scores "+round+" "+lan.Points[0]+"/"+lan.Points[1]);
                    if(!OnlineRace||!roundScored)yield break;
                    yield return Expose("LanRound"+round,6);
                }
                yield return WaitPage(Page.Lobby,3000);
                Verify(!InEvent&&!lan.Active&&pilot.credits==credits,"championship return without affecting save");
                yield break;
            }
            if(fullLap){
                // No finish-line shortcut. Each process drives from its local
                // state, including the snapshots used by the guest camera.
                limit=Time.realtimeSinceStartupAsDouble+245;
                float prior=race.time;
                bool captured=false;
                while(OnlineRace&&!race.Classified&&Time.realtimeSinceStartupAsDouble<limit){
                    if(!Player.done&&race.time>prior){
                        testDrive=Player.ai.Race(Mathf.Min(.08f,race.time-prior),Player,race.field,race.noContact);
                        prior=race.time;
                    }
                    if(!captured&&race.time>23){
                        EdgeShot("LanCircuit");
                        captured=true;
                    }
                    yield return null;
                }
                if(OnlineRace){
                    int positions=0;
                    foreach(var e in race.field){
                        Verify(e.done&&e.completed==1&&e.finish>30&&e.finish<245,"full lap "+e.name);
                        positions|=1<<e.rank;
                        Debug.Log($"LAN RESULT {lan.Index(e.id)} {e.name} P{e.rank} {Mathf.RoundToInt(e.finish*1000)}");
                    }
                    Verify(positions==(2<<lan.Total)-2,"unique ranks");
                }
            }else if(host){
                while(lan.Active&&race.time<4)yield return null;
                if(!lan.Active)yield break;
                // Advance only this trial's host to the last 24 m, then let the
                // normal crossing, classification and result replication run.
                foreach(var e in race.field){
                    e.started=true;e.sector=2;e.lapStart=0;
                    e.car.Reset(race.road.length-4-e.id*6.25f,(e.id%2==0?1:-1)*2,23);
                    e.cooldown=2;
                }
            }
            while(OnlineRace&&!race.Classified&&Time.realtimeSinceStartupAsDouble<limit)yield return null;
            if(OnlineRace&&host)Verify(lan.LargestPacket<=LanRoom.MaxPacket,"largest datagram "+lan.LargestPacket);
            if(OnlineRace&&!host){
                var prediction=lan.prediction;
                Verify(prediction.Ticks>300&&prediction.Confirmations>5,"local prediction "+prediction.Ticks);
                Debug.Log($"LAN OWNER {lan.Slot} ticks {prediction.Ticks} confirmations {prediction.Confirmations} matched {prediction.MatchedTicks} replayed {prediction.Replayed} rebases {prediction.Rebases}");
            }
            Verify(OnlineRace&&race.Classified&&Player.done&&(fullLap||Player.rank==lan.Slot+1)&&pilot.credits==credits,
                "classified slot "+lan.Slot+" no offline reward");
            if(!OnlineRace)yield break;
            yield return Expose("LanResult",5);
            yield return new WaitForSecondsRealtime(host?2.8f:1.6f);
            if(OnlineRace)LanLeave();
            yield return WaitPage(Page.Lobby,1200);
            Verify(page==Page.Lobby&&!InEvent&&!lan.Active,"clean room return");
        }
    }
}
#endif
