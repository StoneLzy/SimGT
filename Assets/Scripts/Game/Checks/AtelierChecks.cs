using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator AtelierChecks(){
            if(!Pilot.Trial)yield break;
            ChangeCar(5);Change(Page.Parts);ChangePart(1);
            FramePacer.Set(60);rotate=false;pilot.credits=9000000;
            TestPoint(936,336);yield return WaitFrames(45);
            var baseline=bench.Edit.Copy();
            ChangePart(7);
            OpenMarks(bench.Edit);
            Verify(desk==Desk.Add,"empty design starts with add");
            DeskChange(Desk.Library);Back();
            Verify(desk==Desk.Add&&flatSheet,"library back restores the sticker view");
            Back();yield return WaitFrames(3);
            Verify(desk==Desk.None&&!flatSheet&&page==Page.Parts,"back out of add without a layer");
            DeskChange(Desk.Library);Back();
            Verify(desk==Desk.None&&page==Page.Parts,"library from tuning returns to the main desk");
            ChangePart(1);
            foreach(int j in Compound.Order){
                var draft=baseline.Copy();draft.tyre=j;bench.Set(draft);
                yield return Expose("Rubber-"+Compound.All[j].code,11);
                for(int wheel=0;wheel<4;wheel++)
                    Verify(display.TyreAt(wheel)?.compound==j,"mounted "+Compound.All[j].code+" on "+wheel);
            }
            ChangePart(5);
            for(int j=0;j<RimFinishes.Length;j++){
                var draft=baseline.Copy();draft.rimFinish=j;draft.rims=2;draft.tyre=(int)Tyre.Rain;
                bench.Set(draft);
                yield return Expose("Alloy-"+j,j==0?34:10);
                Verify(display.TyreAt(1)?.compound==(int)Tyre.Rain&&display.setup.rimFinish==j,"wheel finish "+j);
            }
            ChangePart(6);bench.Set(baseline);yield return WaitFrames(30);
            TestPoint(542,836,true);yield return WaitFrames(19);
            Verify(Mixing&&inkDraft!=bench.Edit,"colour on a detached draft");
            if(!Mixing)yield break;
            TestPoint(354,357,true);yield return Expose("Preview",12);
            Verify(!WorkshopSession.Same(inkDraft,baseline)&&WorkshopSession.Same(bench.Edit,baseline),"pad previews without saving");
            Back();yield return WaitFrames(3);
            Verify(desk==Desk.None&&WorkshopSession.Same(spec.setup,baseline),"cancel restores the exact sheet");
            OpenSwatches(0);yield return WaitFrames(15);TestPoint(571,414,true);
            yield return WaitFrames(15);
            Verify(desk==Desk.Code,"colour code editor");
            var keys=controls.trialKeys=TrialDevice<Keyboard>("Keyboard");
            if(keys==null){Verify(false,"hex keyboard");yield break;}
            try{
                foreach(var key in new[]{Key.Digit1,Key.Numpad0,Key.A,Key.D,Key.E,Key.F}){
                    InputSystem.QueueStateEvent(keys,new KeyboardState(key));yield return null;
                    InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;
                }
                Verify(typeBuffer=="10ADEF"&&desk==Desk.Code&&partTab==6,"hex input isolates WASD and category shortcuts "+typeBuffer);
                yield return Expose("Code",8);
                InputSystem.QueueStateEvent(keys,new KeyboardState(Key.Enter));yield return null;
                InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;
            }finally{DropTrialDevice(keys);controls.trialKeys=null;}
            Verify(desk==Desk.Mix&&inkDraft?.enamel==0x10ADEF+1,"HEX returned to paint desk");
            if(desk!=Desk.Mix)yield break;
            TestPoint(303,261,true);yield return WaitFrames(11);
            TestPoint(506,710,true);yield return Expose("WheelPaint",13);
            Verify(inkZone==2&&inkDraft.rimFinish==3,"wheel zone and matte selection");
            TestPoint(537,930,true);yield return WaitFrames(9);
            Verify(desk==Desk.None&&bench.Edit.enamel==0x10ADEF+1&&bench.Edit.rimFinish==3&&
                WorkshopSession.Same(pilot.Tune,baseline),"colour transaction staged, not written");
            bench.Undo();yield return WaitFrames(6);
            Verify(WorkshopSession.Same(bench.Edit,baseline),"one-step undo covers multiple colour zones");
            injectCursor=false;
        }
    }
}
