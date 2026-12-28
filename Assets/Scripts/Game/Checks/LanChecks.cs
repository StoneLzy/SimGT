#if SIMGT_ONLINE
using System;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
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
            if(host)lobbyBots=bots;
            int count=Mathf.Clamp(Option("-simLanSeats",4),2,4),port=Option("-simLanPort",29643);
            int id=Mathf.Clamp(Option("-simLanCar",host?5:2),0,Model.All.Length-1);
            ChangeCar(id);
            pilot.card.name=(host?"HOST ":"GUEST ")+id;
            pilot.plan=new WeekendPlan{course=fullLap?0:2,laps=1,grid=count,mode=Discipline.Sprint};
            pilot.quality=0;rig.SetQuality(0);FramePacer.Set(60);pilot.mirror=false;
            long credits=pilot.credits;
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
                if(host&&lan.Count==count&&lan.CanStart){if(!cloud)yield return Expose("LanGrid",6);LanStart();}
                yield return null;
            }
            Verify(lan.Connected&&lan.Racing&&lan.Count==count&&lan.Bots==bots,"room roster "+lan.Count+" + "+lan.Bots+" "+lan.Status);
            if(!lan.Racing)yield break;
            testDrive=new Command{directThrottle=true,throttle=.9f};
            while(lan.Active&&(!OnlineRace||!lan.Running||race.time<2.2f)&&Time.realtimeSinceStartupAsDouble<limit)yield return null;
            Verify(OnlineRace&&lan.Running&&started&&race.ticks>400,"room green "+lan.Slot);
            if(!OnlineRace||!started)yield break;
            bool ok=Player.car.spec.setup.car==id&&Player==race.field[0];
            var lineup=Session.LanLineup(lan);
            foreach(var e in race.field){
                int k=lan.Index(e.id);
                ok&=e.car.spec.setup.car==lineup[k]&&e.car.Kmh>1&&
                    (k>=lan.Count?e.name==Session.LanBotName(k):e.car.requestedThrottle>.84f&&e.name==lan.Name(k));
                Debug.Log($"LAN {lan.Slot} car {k} {e.name} {e.car.spec.model.file} {e.car.Kmh:F2} km/h");
            }
            Verify(ok,"host controls, local slot, remote names and models");
            EdgeShot("LanDrive");
            if(fullLap){
                // No finish-line shortcut. Each process drives from its local
                // state, including the snapshots used by the guest camera.
                limit=Time.realtimeSinceStartupAsDouble+245;
                float prior=race.time;
                bool captured=false;
                while(OnlineRace&&!race.Classified&&Time.realtimeSinceStartupAsDouble<limit){
                    if(!Player.done&&race.time>prior){
                        testDrive=Player.ai.Race(Mathf.Min(.08f,race.time-prior),Player,race.field);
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
            if(OnlineRace&&!host)Verify(lan.prediction.Ticks>300&&lan.prediction.Corrections>5,"local prediction "+lan.prediction.Ticks);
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
