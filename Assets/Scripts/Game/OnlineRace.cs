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
            var p=pilot.plan;
            lan.Open(ip,port,Tracks.Code.Length,p.course,p.laps,p.sky,p.TimeOfDay,pilot.card.name,
                LobbyEntry,pilot.aids,Time.realtimeSinceStartupAsDouble,ip==null?lobbyBots:0,lobbyDifficulty,route,local);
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
            if(lan.Active)lan.Poll(Time.realtimeSinceStartupAsDouble);
            if(onlineTrip){
                if(page==Page.Run&&!lan.Active){controls.StopFeedback();LeaveEvent();}
                return;
            }
            if(page!=Page.Lobby||!lan.Racing)return;
            onlineTrip=true;lanRolling=lanFlag=false;lanHold=lanFinal=0;
            series=null;entryEnergy=-1;drySelection=-1;
            plan=new WeekendPlan{mode=Discipline.Sprint,course=lan.Course,sky=lan.Weather,
                period=lan.Period,laps=lan.Laps,grid=lan.Total,level=lan.Difficulty};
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
                LanDisconnect("比赛结束     第 "+Player.rank+" 名");return true;
            }
            return false;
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
            if(!lan.Running)return;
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
                countdown=lan.Receive(race,clock,cmd,dt);
                Snapshot(now);
                var sample=now[0];var pose=sample.pose;
                pose.center+=lan.prediction.Offset.XYZ(0);
                pose.yaw+=lan.prediction.Heading;
                now[0]=new Motion(pose,sample.station,sample.pit,sample.serviceLane,sample.feeding);
                Array.Copy(now,last,now.Length);
                if(tactile)controls.Sense(Machine,pilot.pad);
            }
            if(!started&&before!=StartCount)sound.Cue(MotorDSP.Digit(StartCount));
            started=countdown<=0;
            for(int i=1;i<cars.Length;i++)if(lan.Gone(lan.Index(i))&&cars[i].root.activeSelf)
                cars[i].root.SetActive(false);
            if(tactile)controls.Feedback(pilot,dt);else controls.StopFeedback();
            if(Player.done&&!lanFlag){lanFlag=true;sound.Cue(ClubCue.Finish);}
            if(race.Classified&&lanFinal==0)lanFinal=Now+(lan.Host?11:10);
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
                Word("联机竞速",1132,top+45,22,acid,196,Align.R);
                for(int i=0;i<count;i++){
                    var e=Place(i+1);float y=top+110+i*65;
                    var tone=e==Player?acid:e.id>=lan.Count?ice:Color.white;
                    if(e==Player)Panel(564,y-10,792,55,10,A(smokeBlue,.72f));
                    Latin((i+1).ToString("D2"),591,y,29,tone);
                    Type(e.name,672,y,431,34,FitLabel(e.name,24,430,Face.Medium),tone,Face.Medium);
                    Latin(e.finish>=86000?"DNF":Clock(e.finish),1120,y,25,tone,210,Align.R);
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
