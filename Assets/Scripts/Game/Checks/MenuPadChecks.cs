using System;
using System.Collections;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Exercise the actual menu with isolated device reports. No focus
        // assignment, pointer warp or L3 + shoulder shortcut is used.
        IEnumerator MenuPadChecks(){
            if(!Pilot.Trial)yield break;
            injectCursor=false;FramePacer.Set(60);
            var pad=controls.trialPad=TrialDevice<Gamepad>("XboxGamepadMacOSNative");
            var keys=controls.trialKeys=TrialDevice<Keyboard>("Keyboard");
            const ushort menu=4,view=8,a=16,b=32,x=64,y=128,up=256,down=512,left=1024,right=2048;
            const ushort lb=4096,rb=8192;
            IEnumerator Press(ushort button,bool stick=false){
                short sx=(short)(button==right?28200:button==left?-28200:0);
                short sy=(short)(button==up?28200:button==down?-28200:0);
                var state=stick?new PadWire{x=sx,y=sy}:new PadWire{buttons=button};
                InputSystem.QueueStateEvent(pad,state);yield return null;
                InputSystem.QueueStateEvent(pad,new PadWire());yield return null;yield return null;
            }
            IEnumerator KeyPress(Key key){
                InputSystem.QueueStateEvent(keys,new KeyboardState(key));yield return null;
                InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;yield return null;
            }
            IEnumerator LeftEdge(bool stick){
                for(int c=(selected-1)%3;c>0;c--)yield return Press(left,stick);
            }
            try{
                ChangeCar(5);
                pilot.plan=new WeekendPlan{mode=Discipline.Sprint,course=2,sky=Sky.Day,grid=3,laps=1};
                Change(Page.Races);yield return WaitFrames(12);
                yield return Press(down);
                Verify(selected==EventTabs.Length+2,"event tab down reaches car");
                int parked=pilot.Parked;
                yield return Press(a);yield return WaitFrames(10);
                if(page!=Page.Garage){Verify(false,"open entry garage");yield break;}
                yield return Press(right,true);
                Verify(RailFocus&&GarageRow!=parked&&pilot.Parked==parked,"stick previews another car in place");
                yield return Press(b);yield return WaitFrames(5);
                Verify(page==Page.Races&&pilot.Parked==parked,"B cancels car selection");
                Change(Page.Cup);yield return WaitFrames(5);
                int cup=pilot.tour.cup;
                yield return Press(rb);yield return Press(a);
                Verify(pilot.tour.cup!=cup&&selected==1+pilot.tour.cup,"RB selects cup and A keeps the highlighted cup");
                yield return Press(lb);
                for(int j=1;j<=Championship.All.Length;j++){
                    yield return Press(rb);
                    Verify(pilot.tour.cup==(cup+j)%Championship.All.Length&&cupBuild!=null,"championship selector "+j);
                    if(pilot.tour.cup==Championship.Prototypes||pilot.tour.cup==Championship.ClubLight)
                        yield return Expose("Club-Rail-"+pilot.tour.cup,18);
                }
                yield return Press(b);yield return WaitFrames(5);
                Verify(page==Page.Races&&pilot.tour.cup==cup,"LB restores the original cup and B returns");
                OpenAcademy();yield return WaitFrames(14);
                int firstLesson=selected;
                bool ghostBefore=Book.follow;
                yield return Press(right);yield return Press(a);
                Verify(Book.follow!=ghostBefore,"academy toggle from lesson row");
                yield return Press(a);yield return Press(right);yield return Press(right);
                Verify(selected==old.Count-1&&Book.follow==ghostBefore,"academy action strip, no accidental toggle");
                yield return Press(up);
                Verify(selected==firstLesson,"return to the same lesson");
                yield return Press(b);yield return WaitFrames(5);
                OpenArchive();yield return WaitFrames(5);
                int previous=recordCar;
                yield return Press(left,true);
                Verify(selected==1&&recordCar!=previous,"stick edits archive choice without jumping to back");
                yield return Press(b);yield return WaitFrames(5);
                for(int device=0;device<2;device++){
                    bool stick=device==1;
                    OpenGrid();yield return WaitFrames(12);
                    int tyre=gridTyre,fuel=gridEnergy;
                    long balance=pilot.credits;
                    Verify(old.Count==GridTeam+3&&selected==1+Array.IndexOf(Compound.Order,tyre),
                        "grid initial focus and control count, stick "+stick);
                    yield return LeftEdge(stick);
                    for(int row=(selected-1)/3;row>0;row--)yield return Press(up,stick);
                    bool reaches=selected==1;
                    for(int row=0;row<Compound.Families.Length;row++){
                        if(row>0)yield return Press(down,stick);
                        for(int col=0;col<3;col++){
                            bool forward=(row&1)==0;
                            if(col>0)yield return Press(forward?right:left,stick);
                            reaches&=selected==row*3+1+(forward?col:2-col);
                        }
                    }
                    Verify(reaches&&gridTyre==tyre&&pilot.credits==balance,
                        "all tyre buttons reachable without buying or fitting, stick "+stick);
                    int last=selected;
                    yield return Press(down,stick);yield return Press(up,stick);
                    Verify(selected==last,"fuel returns to the previous tyre column");
                    yield return Press(down,stick);yield return Press(left,stick);
                    Verify(selected==GridFuel&&gridEnergy==fuel-1,"horizontal fuel adjustment, stick "+stick);
                    yield return Press(down,stick);
                    Verify(selected==GridRule&&!gridPlan.noContact,"race defaults to contact");
                    yield return Press(a);
                    Verify(gridPlan.noContact&&page==Page.Grid,"allow passing through cars");
                    if(!stick)yield return Expose("Grid-Ghost-Rule",15);
                    yield return Press(left,stick);
                    Verify(!gridPlan.noContact,"return to contact");
                    yield return Press(down,stick);yield return Press(left,stick);
                    Verify(selected==GridReset&&gridEnergy==fuel-1,"reach recommendation without changing fuel");
                    yield return Press(right,stick);
                    Verify(selected==GridLaunch,"start button reachable");
                    yield return Press(down,stick);yield return Press(right,stick);
                    Verify(selected==GridTeam&&!gridPlan.directing,"focus pit wall before confirming, stick "+stick);
                    if(!stick)yield return Expose("Grid-Focus-Director",18);
                    yield return Press(a);
                    Verify(gridPlan.directing&&page==Page.Grid&&controls.withPad&&LaunchKey=="X",
                        "A selects B-spec without leaving grid");
                    yield return Press(right,stick);yield return Press(right,stick);
                    Verify(selected==GridTeam+1&&gridPlan.startMode==1,"start type accessible beside driver");
                    yield return Press(left,stick);yield return Press(down,stick);
                    int initial=Session.GridPosition(gridPlan.startPosition,gridPlan.Count);
                    yield return Press(right,stick);
                    Verify(selected==old.Count-1&&gridPlan.startMode==0&&gridPlan.startPosition==initial%gridPlan.Count+1,
                        "adjust position independently of start type");
                    yield return Press(left,stick);yield return Press(down,stick);
                    Verify(selected==0&&gridPlan.startPosition==initial,"back reachable below start position");
                    yield return Press(up,stick);yield return Press(left,stick);yield return Press(a);
                    Verify(selected==GridManual&&!gridPlan.directing,"return and choose manual driver");
                    yield return Press(up,stick);yield return Press(up,stick);
                    yield return LeftEdge(stick);yield return Press(left,stick);
                    Verify(selected==GridManual,"driver selectable from tyre edge");
                    yield return Press(y);
                    Verify(selected==GridTeam&&gridPlan.directing,"Y selects pit wall from grid");
                    if(!stick)yield return Expose("Grid-Pad-Director",18);
                    yield return Press(b);yield return WaitFrames(4);
                    Verify(page==Page.Races&&!pilot.plan.directing,"cancel does not commit driver mode");
                }
                foreach(var mode in new[]{Discipline.Free,Discipline.TimeTrial}){
                    pilot.plan.mode=mode;OpenGrid();yield return WaitFrames(6);
                    yield return Press(y);yield return KeyPress(Key.C);
                    Verify(page==Page.Grid&&!gridPlan.directing&&old.Count==GridLaunch+1,"no driver row in "+mode);
                    yield return Press(b);yield return WaitFrames(4);
                }
                pilot.plan.mode=Discipline.Sprint;OpenGrid();yield return WaitFrames(6);
                InputSystem.QueueStateEvent(pad,new PadWire{rt=90});
                yield return null;
                yield return KeyPress(Key.C);
                Verify(gridPlan.directing&&!controls.withPad&&LaunchKey=="ENTER"&&ConfirmKey=="SPACE",
                    "keyboard changes B-spec hints even with a held trigger");
                yield return Press(0);
                yield return KeyPress(Key.LeftArrow);yield return KeyPress(Key.Space);
                Verify(!gridPlan.directing&&page==Page.Grid,"Space chooses driver without launching");
                yield return KeyPress(Key.D);yield return KeyPress(Key.Space);
                Verify(gridPlan.directing&&selected==GridTeam,"WASD can also choose B-spec");
                yield return Expose("Grid-Keyboard-Director",18);
                yield return Press(x);yield return WaitPage(Page.Run,1500);
                if(page!=Page.Run)yield break;
                Verify(race.directing&&race.ComputerDriver&&!race.demo,"X launches controlled driver");
                yield return Press(view);yield return WaitFrames(10);
                Verify(page==Page.Photo,"View opens photo panel");
                if(page==Page.Photo){
                    int focus=selected;
                    yield return Press(right,true);
                    Verify(selected==focus,"photo pan does not move focus");
                    yield return Press(down);
                    Verify(selected!=focus,"D-pad navigates photo parameters");
                    yield return Press(b);
                }
                yield return Press(menu);
                Verify(page==Page.Pause,"Menu opens pause");
                yield return ReturnToClub();
                pilot.plan.mode=Discipline.Sprint;
                Change(Page.Races);OpenGrid();yield return WaitFrames(8);
                yield return KeyPress(Key.Enter);yield return WaitPage(Page.Run,1500);
                if(page!=Page.Run)yield break;
                Verify(!race.directing&&!race.ComputerDriver,"Enter launches manual driving");
                Change(Page.Pause);yield return ReturnToClub();
            }finally{
                DropTrialDevice(keys);controls.trialKeys=null;
                DropTrialDevice(pad);controls.trialPad=null;
            }
        }
    }
}
