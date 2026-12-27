using System.Collections;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Synthetic HID reports use the byte offsets of the installed Unity
        // Input System layouts. They never read, disable or vibrate a real pad.
        [StructLayout(LayoutKind.Explicit,Size=18)]
        struct PadWire:IInputStateTypeInfo {
            public FourCC format=>new FourCC('H','I','D');
            [FieldOffset(4)]public ushort buttons;
            [FieldOffset(6)]public byte lt;
            [FieldOffset(8)]public byte rt;
            [FieldOffset(10)]public short x;
            [FieldOffset(12)]public short y;
            [FieldOffset(14)]public short u;
            [FieldOffset(16)]public short v;
        }
        [StructLayout(LayoutKind.Explicit,Size=18)]
        struct PadRadio:IInputStateTypeInfo {
            public FourCC format=>new FourCC('H','I','D');
            [FieldOffset(0)]public byte report;
            [FieldOffset(1)]public ushort x;
            [FieldOffset(3)]public ushort y;
            [FieldOffset(5)]public ushort u;
            [FieldOffset(7)]public ushort v;
            [FieldOffset(9)]public ushort lt;
            [FieldOffset(11)]public ushort rt;
        }
        IEnumerator PadChecks(){
            if(!Pilot.Trial)yield break;
            const int menu=4,view=8,a=16,b=32,y=128,up=256,down=512,left=1024,right=2048,lb=4096,rb=8192,ls=16384;
            Gamepad pad=null;
            void Send(int buttons=0,byte gas=0,byte brake=0,short x=0,short y0=0,short u=0){
                InputSystem.QueueStateEvent(pad,new PadWire{buttons=(ushort)buttons,rt=gas,lt=brake,x=x,y=y0,u=u});
            }
            IEnumerator Tap(int bits){
                Send(bits);yield return null;Send();yield return null;yield return null;
            }
            IEnumerator Go(int id){
                yield return WaitFrames(3);
                int n=old.Count;
                if(id<0)id+=n;
                for(int k=0;k<n&&selected!=id;k++)
                    yield return Tap(ls|((id-selected+n)%n<=n/2?rb:lb));
                Verify(selected==id&&id>=0&&id<n,$"focus {page} {selected}/{n} to {id}");
            }
            try{
                pad=InputSystem.AddDevice("XboxGamepadMacOSWireless") as Gamepad;
                if(pad!=null){
                    for(int j=0;j<=8;j++){
                        ushort raw=(ushort)((1023*j+4)/8);
                        InputSystem.QueueStateEvent(pad,new PadRadio{report=1,x=32767,y=32767,u=32767,v=32767,lt=raw,rt=(ushort)(1023-raw)});
                        yield return null;
                        Verify(controls.isXbox&&Mathf.Abs(controls.stop-raw/1023f)<.003f&&Mathf.Abs(controls.gas-1+raw/1023f)<.003f,
                            $"radio pedal {raw} LT {controls.stop:F4} RT {controls.gas:F4}");
                    }
                    InputSystem.RemoveDevice(pad);pad=null;
                    yield return null;
                }
                pad=InputSystem.AddDevice("XboxGamepadMacOSNative") as Gamepad;
                if(pad==null){Verify(false,"Xbox device");yield break;}
                Send();yield return WaitFrames(3);
                yield return Tap(menu);
                Verify(page==Page.Setup&&controls.withPad,"Menu opens options");
                if(page!=Page.Setup)yield break;
                yield return Tap(lb);
                Verify(optionTab==5,"LB to pad");
                yield return WaitFrames(22);
                for(int j=0;j<=16;j++){
                    byte raw=(byte)((255*j+8)/16);
                    Send(0,raw,(byte)(255-raw));yield return null;
                    Verify(Mathf.Abs(controls.gas-raw/255f)<.001f&&Mathf.Abs(controls.stop-1+raw/255f)<.001f,$"cable {j} LT {controls.stop:F4} RT {controls.gas:F4}");
                }
                Send(0,146,58,11685);yield return Expose("Pad-Meters",12);
                Verify(controls.drive.steer>.26f&&controls.drive.steer<.36f,"steering deadzone once");
                Send();yield return null;
                yield return Tap(down);int before=pilot.pad.steeringDead;
                yield return Tap(right);
                Verify(pilot.pad.steeringDead==before+1,"down right change deadzone");
                yield return Tap(left);yield return Tap(rb);yield return Tap(b);
                Verify(page==Page.Home,"return map");
                yield return Expose("Pad-Map",27);
                int map=selected;yield return Tap(right);
                if(map==selected)yield return Tap(left);
                Verify(map!=selected,"D-pad map move");
                yield return Go(10);yield return Tap(a);yield return WaitPage(Page.Profile,100);
                if(page!=Page.Profile)yield break;
                yield return WaitFrames(20);yield return Go(1);yield return Tap(a);
                Verify(EditingName,"pad opens name keyboard");
                if(!EditingName)yield break;
                yield return Go(0);yield return Tap(a);
                Verify(entry=="A","pad name keyboard");
                yield return Tap(b);
                Verify(page==Page.Profile&&!EditingName,"B cancels name only");
                yield return Tap(rb);
                Verify(apparel==1&&portrait==0,"pad switches to overalls");
                yield return Go(8);yield return Tap(a);
                Verify(outfit.overall==2,"suit dye via D-pad");
                yield return Tap(b);
                Verify(page==Page.Home&&pilot.card.overall==3,"discard profile");
                yield return WaitFrames(22);
                yield return Go(2);yield return Tap(a);yield return WaitPage(Page.Dealer,140);
                if(page!=Page.Dealer)yield break;
                yield return WaitFrames(24);
                int stockId=catalogueCar.car;
                yield return Tap(rb);yield return Expose("Pad-Dealer",24);
                Verify(stockId!=catalogueCar.car,"stock changes");
                float radiusBefore=director.radius;
                Send(0,245,0,0,0,16384);yield return WaitFrames(5);Send();yield return null;
                Verify(director.radius<radiusBefore,"showroom RT zoom");
                yield return Tap(b);yield return WaitPage(Page.Home,100);
                if(page!=Page.Home)yield break;
                yield return WaitFrames(24);
                yield return Go(3);yield return Tap(a);yield return WaitPage(Page.Parts,140);
                if(page!=Page.Parts)yield break;
                yield return Tap(rb);Verify(partTab==1,"workshop RB");
                int stockRubber=bench.Edit.tyre;
                int family=Compound.All[stockRubber].family;
                int firstTile=6+Parts.Length+Compound.Families.Length;
                yield return Go(firstTile+(Compound.Order[family*3]==stockRubber?1:0));
                yield return Expose("Pad-Parts",28);
                Verify(lastPreview!=null&&bench.Edit.tyre==stockRubber&&lastPreview.tyre!=stockRubber,"preview without fitting");
                yield return Tap(a);
                Verify(bench.Edit.tyre!=stockRubber&&bench.CanUndo,"fit preview with A");
                Send(ls);yield return WaitFrames(3);Verify(compareSetup,"hold LS to compare");
                Send();yield return null;
                yield return Tap(64);Verify(bench.Edit.tyre==stockRubber,"X undo");
                yield return Go(firstTile+(Compound.Order[family*3]==stockRubber?1:0));
                yield return Tap(a);yield return Tap(b);yield return WaitFrames(14);
                CheckWorkshopPrompt("gamepad B");
                if(page!=Page.Confirm)yield break;
                yield return Tap(b);yield return WaitFrames(15);
                Verify(page==Page.Parts&&bench.Dirty,"B resumes workshop");
                yield return Tap(b);yield return WaitFrames(14);
                yield return Go(1);yield return Tap(a);
                yield return WaitPage(Page.Home,90);
                if(page!=Page.Home)yield break;
                yield return WaitFrames(26);
                yield return Go(4);yield return Tap(a);yield return WaitPage(Page.Cup,140);
                if(page!=Page.Cup)yield break;
                int cup=pilot.tour.cup;yield return Tap(rb);Verify(pilot.tour.cup!=cup,"series shoulder");
                yield return Tap(b);yield return WaitPage(Page.Home,100);yield return WaitFrames(23);
                yield return Go(1);yield return Tap(a);yield return WaitPage(Page.Garage,140);
                if(page!=Page.Garage)yield break;
                yield return Tap(rb);yield return Tap(lb);yield return Tap(b);
                yield return WaitPage(Page.Home,100);yield return WaitFrames(23);
                yield return Go(0);yield return Tap(a);yield return WaitPage(Page.World,140);
                if(page!=Page.World)yield break;
                yield return Tap(lb);yield return Tap(rb);
                yield return Go(1+GroupOf(2));
                yield return Expose("Pad-Atlas",31);
                yield return Tap(a);yield return WaitPage(Page.Region,65);
                if(page!=Page.Region)yield break;
                yield return Expose("Pad-Region",50);
                yield return Tap(a);yield return WaitPage(Page.Races,70);
                if(page!=Page.Races)yield break;
                int track=pilot.plan.course;
                yield return Tap(rb);
                Verify(track!=pilot.plan.course,"next circuit");yield return Tap(lb);
                yield return Go(-1);yield return Tap(a);yield return WaitPage(Page.Grid,45);
                if(page!=Page.Grid)yield break;
                yield return Expose("Pad-Grid",24);
                int energy=gridEnergy,compound=gridTyre;
                yield return Go(1+System.Array.IndexOf(Compound.Order,compound));
                yield return Tap(right);
                if(selected==1+System.Array.IndexOf(Compound.Order,compound))yield return Tap(left);
                yield return Tap(a);
                if(page==Page.Confirm){
                    long balance=pilot.credits;
                    yield return Go(1);yield return Tap(a);yield return WaitPage(Page.Grid,64);
                    Verify(page==Page.Grid&&pilot.credits==balance-Pilot.RubberPrice(gridTyre)&&pilot.HasTyre(GridRow,gridTyre),"buy grid set with gamepad");
                }
                Verify(compound!=gridTyre,"choose grid tyre");
                int plannedTyre=gridTyre;
                // Follow the visible rows. Race grids have a driver choice
                // after the start button, time trials do not.
                yield return WaitFrames(3);
                for(int i=0;i<Compound.Families.Length&&selected>=0&&selected<old.Count&&!old[selected].selector;i++)
                    yield return Tap(down);
                bool atFuel=selected>=0&&selected<old.Count&&old[selected].selector;
                Verify(atFuel,"D-pad from selected tyre to fuel");
                if(!atFuel)yield break;
                yield return Tap(left);
                Verify(gridEnergy==energy-1,"change grid fuel by one litre");
                yield return Tap(down);yield return Tap(a);yield return WaitPage(Page.Run);
                if(page!=Page.Run)yield break;
                Verify(!race.directing&&(int)Machine.tyre==plannedTyre&&Mathf.Abs(Machine.Stored-gridEnergy)<.06f,"manual grid reaches race with selected tyres and fuel");
                inspectionDt=1/60f;countdown=0;started=true;
                Machine.Reset(-35,0,72/3.6f);
                Snapshot(last);Snapshot(now);tape.RecordInitial(race);
                Send(0,81,32);yield return WaitFrames(8);
                Verify(Mathf.Abs(Machine.requestedThrottle-81f/255)<.001f&&Mathf.Abs(Machine.brake-32f/255)<.001f,"mixed input reaches physical pedals");
                Send();yield return null;
                Verify(Machine.requestedThrottle==0&&Machine.brake==0,"pedals release in next sample");
                Send(0,0,0,0,0,27600);yield return WaitFrames(21);
                Verify(!controls.reverse&&director.Sight.x>31,"direct right-stick look with no press");
                Send();yield return WaitFrames(36);
                int mode=pilot.mapView;
                yield return Tap(ls|right);Verify(mode!=pilot.mapView,"change map");
                int cam=pilot.view;yield return Tap(y);Verify(cam!=pilot.view,"change lens");
                yield return Tap(view);Verify(page==Page.Photo,"View opens photo");
                yield return WaitFrames(4);
                var offset0=director.offset;
                Send(0,0,0,24500);yield return WaitFrames(4);Send();yield return null;
                Verify((director.offset-offset0).sqrMagnitude>.00001f,"photo pan");
                yield return Tap(b);yield return WaitFrames(30);
                yield return Tap(menu);yield return WaitPage(Page.Pause,25);
                yield return Expose("Pad-Pause",29);
                yield return Go(1);yield return Tap(a);
                Verify(page==Page.Confirm&&question=="重新开始","restart second, confirmation required");
                yield return Tap(b);yield return WaitPage(Page.Pause,26);
                yield return Go(4);yield return Tap(a);Verify(page==Page.Setup,"pause settings");
                yield return Tap(b);yield return WaitPage(Page.Pause,24);
                yield return Go(2);yield return Tap(a);yield return WaitPage(Page.Playback,42);
                if(page!=Page.Playback)yield break;
                yield return Tap(ls|left);Verify(Lens==Viewpoint.Cockpit,"replay driver");
                yield return Tap(ls|right);Verify(Lens==(ReplayPassenger?Viewpoint.Passenger:Viewpoint.Cockpit),"replay passenger availability");
                yield return Tap(ls|up);Verify(Lens==Viewpoint.Trackside,"replay broadcast");
                yield return Expose("Pad-Replay",20);
                yield return Tap(b);yield return Tap(menu);
                Verify(page==Page.Run,"resume racing");
                InputSystem.RemoveDevice(pad);pad=null;yield return WaitFrames(3);
                Verify(page==Page.Pause&&controls.padDevice==null,"disconnect safety pause");
            }finally{
                if(pad!=null&&pad.added)InputSystem.RemoveDevice(pad);
            }
        }
    }
}
