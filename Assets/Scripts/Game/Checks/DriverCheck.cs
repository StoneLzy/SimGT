using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using System.Collections;
namespace SimGT
{
    public sealed partial class ClubGame
    {
        string trialPaste;
        // Replay native-style events on an isolated keyboard. Never read
        // the user's clipboard or switch the OS input method during QA.
        IEnumerator NameChecks(){
            var k=controls.trialKeys=TrialDevice<Keyboard>("Keyboard");
            void Preedit(string text){
                var e=IMECompositionEvent.Create(k.deviceId,text,InputState.currentTime);
                InputSystem.QueueEvent(ref e);
            }
            void Letters(string text){foreach(char c in text)InputSystem.QueueTextEvent(k,c);}
            IEnumerator Tap(params Key[] keys){
                InputSystem.QueueStateEvent(k,new KeyboardState(keys));yield return null;
                InputSystem.QueueStateEvent(k,new KeyboardState());yield return null;
            }
            try{
                EditName();
                Debug.Log($"IME test focus={Application.isFocused} enabled={k.enabled} active={k.canRunInBackground} bound={k==textDevice}");
                Verify(k.enabled&&k.canRunInBackground&&k==textDevice,"isolated text device receives events");
                Preedit("a'ze");
                yield return Expose("Driver-Composition",8);
                Verify(EditingName&&entry==""&&composition=="a'ze","preedit remains uncommitted");
                Preedit("a'z");
                yield return Tap(Key.Backspace);
                Verify(EditingName&&composition=="a'z"&&entry=="","backspace belongs to the IME");
                Preedit("");Letters("阿泽");yield return Tap(Key.Enter);
                Verify(EditingName&&entry=="阿泽"&&composition=="","candidate Enter consumed before name acceptance");
                if(!EditingName)yield break;
                Preedit("pin");yield return null;
                Preedit("");yield return Tap(Key.Escape);
                Verify(EditingName&&entry=="阿泽","candidate Escape preserves committed text");
                if(!EditingName)yield break;
                Preedit("shi");yield return null;
                Letters("试");yield return null;
                Verify(composition==""&&entry=="阿泽试","commit without a trailing empty preedit");
                yield return Tap(Key.Backspace);
                Verify(EditingName&&entry=="阿泽","delete one committed ideograph");
                Preedit("new");yield return null;
                BindProfileInput(null);BindProfileInput(k);
                Verify(EditingName&&entry=="阿泽"&&composition=="","focus restores committed text only");
                foreach(var command in new[]{Key.LeftCtrl,Key.LeftCommand}){
                    yield return Tap(command,Key.A);
                    trialPaste="  极限赛车手甲乙";
                    yield return Tap(command,Key.V);
                    Verify(entry=="极限赛车手甲","bounded Unicode paste "+command);
                }
                yield return Tap(Key.LeftCtrl,Key.A);
                trialPaste="阿泽　７１";
                yield return Tap(Key.LeftCtrl,Key.V);
                yield return Tap(Key.LeftArrow);
                yield return Tap(Key.Delete);
                Letters("1");yield return null;
                Verify(entry=="阿泽 71","mixed-width name, caret and delete");
                yield return Expose("Driver-Type",12);
                yield return Tap(Key.Enter);
                Verify(!EditingName&&textDevice==null&&outfit.name=="阿泽 71","explicit Enter saves name once");
            }finally{
                if(EditingName)FinishName(false);
                DropTrialDevice(k);
                controls.trialKeys=null;trialPaste=null;
            }
        }
        void SuitChecks(){
            float crown=0,soles=1,collar=0,visor=0;
            foreach(var p in VFX.Package("Overalls").parts){
                var bounds=p.mesh.bounds;
                switch(p.name){
                    case "Helmet": crown=bounds.max.y+p.pivot.y;break;
                    case "Overalls":soles=bounds.min.y+p.pivot.y;break;
                    case "Jacket":collar=bounds.max.y+p.pivot.y;break;
                    case "Visor":visor=p.pivot.y;break;
                }
            }
            Verify(crown-soles>1.80f&&crown-soles<1.83f&&visor>1.65f&&visor<1.68f&&collar>visor-.08f&&collar<visor,
                $"profile height {crown-soles:F3}, eye {visor:F3}, collar {collar:F3}");
            float left=0,right=0,jump=0,clearance=180,free=0;
            for(int i=-2160;i<=2160;i++){
                float l=RacingDriver.GripAngle(i*.25f,-1,out float releaseL);
                float r=RacingDriver.GripAngle(i*.25f,1,out float releaseR);
                if(i> -2160)jump=Mathf.Max(jump,Mathf.Max(Mathf.Abs(l-left),Mathf.Abs(r-right)));
                left=l;right=r;
                free=Mathf.Max(free,Mathf.Min(releaseL,releaseR));
                clearance=Mathf.Min(clearance,Mathf.Abs(Mathf.DeltaAngle(l+180,r)));
            }
            Verify(free==0&&jump<.87f&&clearance>=71.99f,
                $"both steering locks, max jump {jump:F3}° at 0.25°, minimum grip separation {clearance:F1}°, simultaneous release {free:F3}");
        }
        IEnumerator DriverCheck(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);
            var legacy=JsonUtility.FromJson<Pilot>("{\"version\":9,\"car\":2,\"credits\":41036}");
            legacy.Validate();
            Verify(legacy.card!=null&&legacy.credits==41036&&legacy.card.name=="DRIVER","legacy profile");
            Verify(DriverCard.Filter("  GT!  超级车手01234")=="GT 超级车手0","name validation");
            SuitChecks();
            yield return Expose("Driver-Map",60);OpenProfile();
            yield return Expose("Driver-Base",41);
            yield return NameChecks();
            outfit.number=71;outfit.decoration=2;outfit.ink=7;outfit.helmet=3;
            outfit.seams=5;outfit.gloves=0;outfit.visor=2;outfit.overall=3;
            Garment(0);fittingRoom.turn=-27;
            yield return Expose("Driver-Helmet",63);
            fittingRoom.turn=187;
            yield return Expose("Driver-Back",60);
            fittingRoom.turn=18;Garment(1);
            yield return Expose("Driver-Overall",68);
            fittingRoom.turn=87;
            yield return Expose("Driver-Side",44);
            fittingRoom.turn=18;
            outfit.ink=10;outfit.gloves=5;outfit.seams=0;outfit.overall=7;
            yield return Expose("Driver-Suit",34);ChoosePortrait(1);
            yield return Expose("Driver-Jacket",46);
            CloseProfile(true);
            var saved=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(pilot));
            saved.Validate();
            Verify(pilot.card.Same(saved.card)&&saved.card.name=="阿泽 71"&&saved.card.number==71,"complete kit roundtrip");
            OpenProfile();outfit.number=16;outfit.gloves=8;
            yield return WaitFrames(3);CloseProfile(false);
            Verify(saved.card.Same(pilot.card)&&display.root.activeSelf&&page==Page.Home,"cancel edits and restore showroom");
            ChangeCar(3);
            pilot.plan=new WeekendPlan{course=2,sky=Sky.Day,period=DayPart.Noon,grid=6,laps=2};
            pilot.view=0;StartWeekend(true);yield return WaitPage(Page.Run);
            Verify(race.field[0].name=="阿泽 71"&&race.field[1].name!="阿泽 71","player identity");
            for(int i=0;i<2;i++){
                int hats=0;
                foreach(var r in cars[i].root.GetComponentsInChildren<MeshRenderer>(true)){
                    if(r.name!="Helmet")continue;
                    var block=new MaterialPropertyBlock();r.GetPropertyBlock(block);
                    var u=block.GetVector("_Uniform");
                    if(i==0?u.x==1&&u.z==71:u.x==0)hats++;
                }
                Verify(hats>0,"driver uniform "+i);
            }
            inspectionDt=.19f;while(!started||race.time<6.4f)yield return null;
            yield return Expose("Driver-Race",3);
            Change(Page.Pause);StartReplay();hidden=true;Scrub(3.41f);
            yield return Expose("Driver-Playback",8);
            SetAngle(Viewpoint.Cockpit);
            director.LookAt(new Vector2(0,21));
            yield return Expose("Driver-Hands",26);
            if(ReplayPassenger){
                SetAngle(Viewpoint.Passenger);
                director.LookAt(new Vector2(Mathf.Sign(cars[0].model.driverX)*59,9));
                yield return Expose("Driver-Seated",26);
            }
            Back();yield return ReturnToClub();
        }
    }
}
