#if SIMGT_ONLINE
using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        readonly LanRoom lan=new LanRoom();
        bool onlineTrip,lanFlag,lanRolling;
        float lanHold,lanFinal;
        int playingRound;
        bool roundScored;
        string lastRoomResult;
        bool OnlineRace=>onlineTrip&&lan.Racing&&race!=null;
        string OnlineDriverName(int slot){
            if(!OnlineRace||(uint)slot>=race.field.Length)return null;
            if(slot>=lan.Count)return race.field[slot].name;
            int id=lan.Index(slot);
            return lan.Gone(id)?null:lan.Name(id);
        }
        void LanHost(int port=29640)=>OpenLan(null,port);
        void LanJoin(string ip,int port=29640)=>OpenLan(ip?.Trim()??"",port);
        void OpenLan(string ip,int port,IRoomLink route=null,string local=null){
            if(onlineTrip||InEvent||page!=Page.Lobby){route?.Dispose();return;}
            var p=Draft;var vehicle=LobbyEntry;
            lastRoomResult=null;
            lan.Open(ip,port,Tracks.Code.Length,p.course,p.laps,p.sky,p.TimeOfDay,pilot.card.name,
                vehicle,pilot.DriverSettings(vehicle),Time.realtimeSinceStartupAsDouble,ip==null?lobbyBots:0,
                lobbyDifficulty,route,local,lobbyMode,lobbyGarage,lobbyCup,!inspecting,hostRules,lobbyLoan,noContact:lobbyNoContact);
        }
        void LanStart(){
            if(!onlineTrip&&page==Page.Lobby)lan.Start(Time.realtimeSinceStartupAsDouble);
        }
        void LanLeave()=>LanDisconnect("已离开房间");
        void LanDisconnect(string status){
            lan.Close(status);
            if(onlineTrip&&page==Page.Run){
                controls.StopFeedback();
                LeaveEvent();
            }
        }
        void LanPoll(){
            if(lan.Active){
                lan.Poll(Time.realtimeSinceStartupAsDouble);
                if(page==Page.Lobby&&!onlineTrip){
                    if(lan.Choosing&&lobbyStep!=LobbyStep.Cars)PickRoomCar();
                    if(!lan.Active&&lobbyStep==LobbyStep.Cars)LobbyTo(LobbyStep.Join);
                }
            }
            if(onlineTrip){
                if(page==Page.Run&&(!lan.Active||playingRound!=lan.Round)){controls.StopFeedback();LeaveEvent();}
                return;
            }
            if(page!=Page.Lobby||!lan.Racing)return;
            onlineTrip=true;lanRolling=lanFlag=false;lanHold=lanFinal=0;
            series=null;entryEnergy=-1;drySelection=-1;
            playingRound=lan.Round;roundScored=false;
            plan=new WeekendPlan{mode=lan.Mode==RoomEvent.Free?Discipline.Free:Discipline.Sprint,course=lan.Course,sky=lan.Weather,
                period=lan.Period,laps=lan.Laps,grid=lan.Total,level=lan.Difficulty,noContact=lan.NoContact};
            submitted=lan.Tune(lan.Slot);
            Begin(false);
        }
        bool LanExitInput(float dt){
            var pad=controls.padDevice;
            bool exit=!inspecting&&Application.isFocused&&(Keyboard.current?.escapeKey.isPressed==true||
                pad!=null&&(pad.buttonEast.isPressed||pad.startButton.isPressed));
            lanHold=exit?lanHold+dt:0;
            if(lanHold>=1.5f){LanLeave();return true;}
            if(controls.pause||controls.back)Notice("联机比赛持续进行     长按 ESC 或 B 退出",1.3f);
            if(controls.padLost)Notice("手柄已断开     可切换至键盘驾驶",2);
            if(lanFinal>0&&Now>=lanFinal){
                if(lan.MoreRounds){
                    if(!lan.Host)return false;
                    lan.NextRound(Time.realtimeSinceStartupAsDouble);LeaveEvent();
                }else{
                    lastRoomResult=lan.Touring?"锦标赛结束    总排名 "+CupPlace(lan.Slot)+"    "+lan.Points[lan.Slot]+" 分":
                        "比赛结束     第 "+Player.rank+" 名";
                    LanDisconnect(lastRoomResult);
                }
                return true;
            }
            return false;
        }
        Motion previousDrive;
        bool senseDriver;
        void CaptureDrive()=>previousDrive=new Motion(Player);
        void SenseDrive(){
            if(senseDriver)controls.Sense(Machine,pilot.pad);
        }
        void LanDrive(float dt){
            double clock=Time.realtimeSinceStartupAsDouble;
            var cmd=inspecting?testDrive:controls.drive;
            if(!lan.Host){
                // Don't let an older echoed lamp bit undo a local switch.
                if(!Player.manualLights)Player.lowBeam=race.LightsAt(Player);
                Player.MoveLights(dt);
                lan.Submit(cmd,Player.lowBeam,controls.recover&&started&&!Player.done,clock);
            }
            if(!lan.Running){controls.StopFeedback();return;}
            if(!lanRolling){lanRolling=true;sound.Cue(gridCameras?MotorDSP.Digit(StartCount):ClubCue.Ready);}
            int before=StartCount;
            bool tactile=controls.CanFeel(pilot)&&started&&!Player.done;
            if(lan.Host){
                if(!started){
                    float warm=Mathf.Min(dt,countdown);
                    countdown=Mathf.Max(0,countdown-warm);dt-=warm;
                    race.LanStage(cmd,warm);
                    Snapshot(now);Array.Copy(now,last,now.Length);
                }
                if(countdown<=0&&!race.Classified){
                    accumulator+=dt;
                    while(accumulator>=SMath.Step){
                        if(accumulator<2*SMath.Step)Snapshot(last);
                        race.LanStep(cmd);
                        if(tactile)controls.Sense(Machine,pilot.pad);
                        accumulator-=SMath.Step;
                        if(race.Classified){accumulator=0;break;}
                    }
                    Snapshot(now);
                }
                lan.Publish(race,countdown,clock);
            }else{
                var prediction=lan.prediction;
                prediction.CapturePrevious??=CaptureDrive;
                prediction.SampleControls??=SenseDrive;
                senseDriver=tactile;
                countdown=lan.Receive(race,clock,cmd,dt);
                Snapshot(now);
                for(int i=0;i<now.Length;i++){
                    var sample=now[i];var pose=sample.pose;
                    var ride=prediction.Surface(i);
                    if(!ride.ready)continue;
                    if(i==0&&!Player.done&&prediction.Ticks>0){
                        // Identical wheel motion, yaw and chassis interpolation
                        // to a local race. Only an actual correction can add
                        // a displacement, never the latency of a snapshot.
                        sample=Motion.Interpolate(previousDrive,sample,prediction.Blend);
                        pose=sample.pose;
                        if(prediction.Correction.Sq>1e-8f){
                            float rise=prediction.CorrectionRise(Player.car);
                            pose.center+=prediction.Correction.XYZ(rise);
                            pose.heights+=Vector4.one*rise;
                        }
                        pose.yaw+=prediction.HeadingCorrection;
                    }else{
                        pose.pitch=ride.pitch;pose.roll=ride.roll;
                        pose.center.y=ride.height+pose.pitch*race.field[i].car.bodyCenter;
                        pose.heights+=Vector4.one*ride.rise;
                    }
                    float station=i==0&&!Player.done?sample.station:ride.station;
                    now[i]=new Motion(pose,station,sample.pit,sample.serviceLane,sample.feeding,sample.serviceClock,sample.stall,sample.rank);
                }
                Array.Copy(now,last,now.Length);
            }
            if(!started&&before!=StartCount)sound.Cue(MotorDSP.Digit(StartCount));
            started=countdown<=0;
            for(int i=1;i<cars.Length;i++)if(lan.Gone(lan.Index(i))&&cars[i].root.activeSelf)
                cars[i].root.SetActive(false);
            if(tactile&&started&&!Player.done&&!race.Classified&&(lan.Host||!lan.WaitingForHost))controls.Feedback(pilot,dt);
            else controls.StopFeedback();
            if(Player.done&&!lanFlag){lanFlag=true;sound.Cue(ClubCue.Finish);}
            if(race.Classified&&lanFinal==0){
                if(lan.Touring&&!roundScored){
                    foreach(var e in race.field)
                        if(e.finish<86000&&e.rank>0&&e.rank<=Series.Table.Length)
                            lan.Points[lan.Index(e.id)]+=Series.Table[e.rank-1];
                    roundScored=true;
                }
                lanFinal=Now+(lan.MoreRounds?9:lan.Host?11:10);
            }
        }
        int CupPlace(int slot){
            int place=1;
            for(int j=0;j<lan.Total;j++)if(lan.Points[j]>lan.Points[slot]||
                lan.Points[j]==lan.Points[slot]&&j<slot)place++;
            return place;
        }
        void LanHUD(){
            if(!OnlineRace)return;
            opacity=1;
            string note=lanHold>0?"退出比赛":!lan.Running?"等待车手载入赛道":lan.WaitingForHost?"连接不稳定    等待房主同步":Player.done?"已冲线    等待其余车手":null;
            if(race.Classified){
                int count=race.field.Length;
                float h=148+65*count,top=540-h*.5f;
                Panel(545,top,830,h,18,Shade(.93f));
                Latin("RACE RESULT",590,top+39,35,Color.white);
                string heading=lan.Touring?"第 "+(lan.Round+1)+" / 4 站    "+(lan.MoreRounds?"下一站 "+Mathf.CeilToInt(Mathf.Max(0,lanFinal-Now))+" s":"最终积分"):"联机竞速";
                Word(heading,924,top+45,22,acid,401,Align.R);
                for(int i=0;i<count;i++){
                    var e=Place(i+1);float y=top+110+i*65;
                    var tone=e==Player?acid:e.id>=lan.Count?ice:Color.white;
                    if(e==Player)Panel(564,y-10,792,55,10,A(smokeBlue,.72f));
                    Latin((i+1).ToString("D2"),591,y,29,tone);
                    Type(e.name,672,y,431,34,FitLabel(e.name,24,430,Face.Medium),tone,Face.Medium);
                    if(lan.Touring){
                        int id=lan.Index(e.id);
                        Latin("P"+CupPlace(id)+"   "+lan.Points[id]+" pts",1011,y,21,tone,197,Align.R);
                    }
                    Latin(e.finish>=86000?"DNF":Clock(e.finish),lan.Touring?1200:1120,y,lan.Touring?19:25,tone,lan.Touring?134:210,Align.R);
                }
            }else if(note!=null){
                Panel(737,750,446,58,10,Shade(.84f));
                Word(note,749,764,23,Color.white,422,Align.C);
            }
            if(lanHold>0)Box(737,806,446*lanHold/1.5f,4,acid);
        }
    }
}
#endif
