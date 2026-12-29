using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Exercise the two real input layouts from home to settlement.
        // The only persisted objects here belong to the inspection pilot.
        IEnumerator CareerChecks(){
            if(!Pilot.Trial)yield break;
            injectCursor=false;FramePacer.Set(60);
            var pad=controls.trialPad=TrialDevice<Gamepad>("XboxGamepadMacOSNative");
            var keys=controls.trialKeys=TrialDevice<Keyboard>("Keyboard");
            const ushort a=16,b=32,x=64,y=128,down=512,left=1024,right=2048,lb=4096,rb=8192;
            IEnumerator Press(ushort button){
                InputSystem.QueueStateEvent(pad,new PadWire{buttons=button});yield return null;
                InputSystem.QueueStateEvent(pad,new PadWire());yield return null;yield return null;
            }
            IEnumerator KeyPress(params Key[] key){
                InputSystem.QueueStateEvent(keys,new KeyboardState(key));yield return null;
                InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;yield return null;
            }
            try{
                pilot.team=new TeamBook();pilot.career=new TeamCareer();
                ChangeCar(2);
                Change(Page.Home);ChooseStation(CareerPlace);selected=CareerPlace;keyboard=true;
                yield return Expose("Career-Home",66);
                Verify(Stations[place]=="Team"&&Places[place]=="指挥生涯","separate command destination");
                yield return Press(a);yield return WaitPage(Page.Career,180);
                if(page!=Page.Career)yield break;
                yield return Expose("Career-Start",37);
                yield return Press(rb);
                Verify(pilot.career.selected==3,"cycle to next series");
                yield return Expose("Career-Locked",15);
                yield return Press(down);yield return Press(a);yield return Expose("Career-Locked-Second",15);
                Verify(pilot.career.selected==4&&!pilot.career.Open(4),"locked thumbnail on a new selection");
                yield return Press(x);Verify(page==Page.Career&&!pilot.career.Open(3),"blocked unreached event");
                yield return Press(lb);
                yield return Press(y);yield return WaitFrames(6);
                Verify(trainingOpen&&pilot.team.Available==0,"locked training");
                yield return Press(b);yield return WaitFrames(4);
                Verify(page==Page.Career&&!trainingOpen,"return to calendar");
                yield return Press(x);yield return WaitFrames(19);
                Verify(CareerGridLocked&&page==Page.Grid&&gridPlan.commandRound==1,"career grid settings");
                yield return Press(y);Verify(gridPlan.directing,"driver choice fixed only in career");
                yield return Expose("Career-Grid",20);
                long before=pilot.credits;
                yield return Press(x);yield return WaitPage(Page.Run,1500);
                if(page!=Page.Run)yield break;
                Verify(InTeamEvent&&race.directing&&!race.demo&&race.road.code=="TC","competition launched");
                inspectionDt=.084f;
                for(int j=0;j<200&&!started;j++)yield return null;
                while(race.time<6)yield return null;
                yield return Press(right);yield return Press(a);
                Verify(race.PaceOrder==DriverOrder.Push,"pad orders push");
                inspectionDt=1f/60;
                yield return Expose("Career-Coach",9);
                InputSystem.QueueStateEvent(pad,new PadWire{buttons=rb|y|right,rt=180});yield return WaitFrames(6);
                Verify(race.Intervention.overtake&&race.Intervention.throttle>.47f&&race.Intervention.throttle<.93f&&
                    race.Intervention.lane==1&&teamAngle==0&&radioFocus==1,"RB live input does not move cursor or camera");
                yield return Expose("Career-Control",3);
                InputSystem.QueueStateEvent(pad,new PadWire{buttons=rb|a|left,lt=120});yield return WaitFrames(5);
                Verify(race.Intervention.slipstream&&race.Intervention.brake>.3f&&race.Intervention.lane==-1,"RB brake / tow / lane");
                InputSystem.QueueStateEvent(pad,new PadWire());yield return WaitFrames(3);
                Verify(!race.Intervention.Active&&race.PaceOrder==DriverOrder.Push,"live release");
                InputSystem.QueueStateEvent(keys,new KeyboardState(Key.LeftShift,Key.Q,Key.W,Key.A));yield return WaitFrames(4);
                Verify(race.Intervention.slipstream&&race.Intervention.throttle>.99f&&race.Intervention.lane==-1&&radioFocus==1,"independent keyboard chord");
                InputSystem.QueueStateEvent(keys,new KeyboardState());yield return WaitFrames(3);
                yield return Press(lb);yield return Press(right);yield return Press(a);
                int watch=BroadcastTarget;
                Verify(teamTools&&watch!=0,"LB opens broadcast, select rival");
                yield return Press(right);yield return Press(right);yield return Press(a);
                Verify(liveTiming,"select timing from toolbar");
                yield return Press(right);yield return Press(a);yield return Expose("Career-Timing",15);
                var rival=race.field[watch].ai.Order;
                yield return KeyPress(Key.Digit6);
                Verify(race.PaceOrder==DriverOrder.Hard&&race.field[watch].ai.Order==rival,"watch rival but control own car");
                yield return Press(left);yield return Press(a);
                Verify(!liveTiming,"return to broadcast");
                yield return Press(right);yield return Press(right);yield return Press(a);
                Verify(leanTeam,"lean display");yield return Expose("Career-Lean",12);
                yield return Press(lb);
                yield return Press(down);Verify(!hud,"hide tools");
                yield return Press(left);Verify(hud,"recall tools");
                inspectionDt=.54f;
                for(int j=0;j<1350&&!scored;j++)yield return null;
                Verify(scored&&race.Classified&&pilot.career.Completed==1&&pilot.career.Open(1)&&gainedMarks>0,"entire field classified, next round awarded");
                Verify(pilot.team.Available>0&&pilot.team.drivers[0].starts==1&&pilot.credits==before+award,"career points and credits");
                inspectionDt=1f/60;OpenStandings();yield return Expose("Career-Results",70);
                long credited=pilot.credits;
                ClassifyRace();Verify(pilot.credits==credited,"no duplicate payment");
                yield return ReturnToClub();yield return Expose("Career-Progress",29);
                Verify(page==Page.Career&&pilot.career.selected==1&&pilot.career.Points>=2,"return to next race");
                yield return Press(y);yield return Expose("Career-Training",24);
                yield return Press(a);Verify(pilot.team.training[0]==1,"apply racing line lesson");
                var data=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(pilot));
                Verify(data.team.training[0]==1&&data.career.marks[0]>=5,"profile round trip");
                yield return Press(b);yield return Press(b);yield return WaitFrames(42);
                Verify(page==Page.Home,"return from training to home");
                OpenSettings();yield return WaitFrames(18);
                yield return Press(lb);yield return Expose("Career-Settings",25);
                Verify(optionTab==6&&page==Page.Setup,"coach settings shortcut");
                int score=pilot.career.Points;
                int other=pilot.team.drivers[1].xp;
                yield return Press(down);yield return Press(a);yield return Expose("Career-Confirm",16);
                Verify(page==Page.Confirm,"reset requires confirmation");
                yield return Press(b);yield return WaitFrames(4);
                Verify(pilot.team.training[0]==1&&page==Page.Setup,"cancel keeps data");
                yield return Press(down);yield return Press(a);yield return WaitFrames(5);
                yield return Press(right);yield return Press(a);yield return WaitFrames(4);
                Verify(pilot.team.training[0]==0&&pilot.team.drivers[0].xp==0&&pilot.team.Available==0&&
                    pilot.team.drivers[1].xp==other&&pilot.credits==credited&&pilot.career.Points==score,"reset one driver only");
            }finally{
                DropTrialDevice(keys);controls.trialKeys=null;
                DropTrialDevice(pad);controls.trialPad=null;
            }
        }
    }
}
