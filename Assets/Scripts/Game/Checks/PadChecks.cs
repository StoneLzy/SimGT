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
        // Standalone capture is normally launched without keyboard focus.
        // Extend just the injected device, retaining the production HID
        // layout. Never change the input settings of a real keyboard or pad.
        T TrialDevice<T>(string source) where T:InputDevice{
            if(!Pilot.Trial||!inspecting)throw new System.InvalidOperationException("Inspection devices require an isolated trial");
            string layout="SimTrial"+source;
            InputSystem.RegisterLayout($@"{{""name"":""{layout}"",""extend"":""{source}"",""runInBackground"":""enabled""}}");
            T device=(T)InputSystem.AddDevice(layout);
            Verify(device.enabled&&device.canRunInBackground&&!device.native,
                $"isolated {source} enabled, focus={Application.isFocused}");
            return device;
        }
        static void DropTrialDevice(InputDevice device){
            if(device==null||device.native||!device.layout.StartsWith("SimTrial",System.StringComparison.Ordinal))return;
            string layout=device.layout;
            if(device.added)InputSystem.RemoveDevice(device);
            InputSystem.RemoveLayout(layout);
        }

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
                pad=controls.trialPad=TrialDevice<Gamepad>("XboxGamepadMacOSWireless");
                if(pad!=null){
                    for(int j=0;j<=8;j++){
                        ushort raw=(ushort)((1023*j+4)/8);
                        InputSystem.QueueStateEvent(pad,new PadRadio{report=1,x=32767,y=32767,u=32767,v=32767,lt=raw,rt=(ushort)(1023-raw)});
                        yield return null;
                        Verify(controls.isXbox&&Mathf.Abs(controls.stop-raw/1023f)<.003f&&Mathf.Abs(controls.gas-1+raw/1023f)<.003f,
                            $"radio pedal {raw} LT {controls.stop:F4} RT {controls.gas:F4}");
                    }
                    DropTrialDevice(pad);controls.trialPad=pad=null;
                    yield return null;
                }
                pad=controls.trialPad=TrialDevice<Gamepad>("XboxGamepadMacOSNative");
                if(pad==null){Verify(false,"Xbox device");yield break;}
                Send();yield return WaitFrames(3);
                yield return Tap(menu);
                Verify(page==Page.Setup&&controls.withPad,"Menu opens options");
                if(page!=Page.Setup)yield break;
                yield return Tap(lb);
                Verify(optionTab==6,"LB to team controls");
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
                yield return Tap(left);
                bool oldFeedback=pilot.feedback;int oldStrength=pilot.padStrength,oldGrip=pilot.pad.grip;
                pilot.feedback=true;pilot.padStrength=62;
                for(int i=0;i<3;i++)yield return Tap(down);
                yield return Tap(right);
                Verify(pilot.padStrength==85&&pilot.pad.grip==oldGrip,"custom to strong, retain channels");
                yield return Tap(left);
                Verify(pilot.padStrength==60,"standard vibration");
                yield return Tap(down);yield return Tap(right);
                Verify(pilot.padStrength==65,"master fine adjustment");
                yield return Tap(up);yield return Tap(up);yield return Tap(right);
                Verify(!pilot.feedback&&pilot.padStrength==65,"mute remembers strength");
                pilot.feedback=oldFeedback;pilot.padStrength=oldStrength;
                yield return Tap(rb);yield return Tap(b);
                Verify(page==Page.Home,"return map");
                yield return Expose("Pad-Map",27);
                int map=selected;yield return Tap(right);
                if(map==selected)yield return Tap(left);
                Verify(map!=selected,"D-pad map move");
                int profileButton=old.FindIndex(e=>e.rect.Contains(new Vector2(1160,42-edgeY)));
                Verify(profileButton>=0,"driver profile reachable above all map destinations");
                if(profileButton<0)yield break;
                yield return Go(profileButton);yield return Tap(a);yield return WaitPage(Page.Profile,100);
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
                yield return Tap(rb);yield return WaitFrames(8);
                Verify(DirectoryOpen&&directoryMode==1&&catalogueCar.car==stockId,"RB opens manufacturer filter");
                yield return Tap(rb);
                Verify(DirectoryOpen&&directoryMode==2,"RB reaches class filter");
                yield return Tap(b);yield return WaitFrames(12);
                int list=old.FindIndex(item=>item.selector&&item.rect.width>1520);
                Verify(list>=0,"stock rail available");
                if(list<0)yield break;
                yield return Go(list);yield return Tap(rb);yield return Expose("Pad-Dealer",24);
                Verify(stockId!=catalogueCar.car,"RB browses vehicles when rail focused");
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
                int family=Compound.All[stockRubber].DisplayRow;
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
                int scope=collectionMode;
                yield return Tap(rb);Verify(collectionMode!=scope,"RB changes garage collection scope");
                yield return Tap(lb);Verify(collectionMode==scope,"LB restores garage collection scope");yield return Tap(b);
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
                var priorMode=pilot.plan.mode;
                yield return Tap(rb);
                Verify(track==pilot.plan.course&&pilot.plan.mode!=priorMode,"next discipline keeps circuit");
                yield return Tap(lb);
                Verify(track==pilot.plan.course&&pilot.plan.mode==priorMode,"previous discipline keeps circuit");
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
                yield return Tap(down);
                if(GridOpponents){
                    Verify(selected==GridRule&&!gridPlan.noContact,"contact choice after fuel, default solid");
                    yield return Tap(down);
                }
                Verify(selected==GridLaunch,"launch reachable with D-pad");
                yield return Tap(a);yield return WaitPage(Page.Run);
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
                int reference=director.FocalMM;
                yield return Tap(rb);Verify(director.FocalMM>reference,"RB fits longer lens in photo mode");
                yield return Tap(lb);Verify(director.FocalMM==reference,"LB restores previous photo lens");
                yield return Tap(lb);yield return Tap(y);
                Verify(director.FocalMM==reference,"Y resets photo lens");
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
                DropTrialDevice(pad);controls.trialPad=pad=null;yield return WaitFrames(3);
                Verify(page==Page.Pause&&controls.padDevice==null,"disconnect safety pause");
            }finally{
                DropTrialDevice(pad);controls.trialPad=null;
            }
        }
    }
}
