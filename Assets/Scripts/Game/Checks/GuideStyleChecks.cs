using System;
using System.IO;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator GuideStyleChecks(){
            if(!Pilot.Trial)throw new InvalidOperationException("Inspection profile required");
            Verify(pilot.guide&&!pilot.brakeLine&&pilot.guideStyle==0&&!pilot.goldGuide&&pilot.brakeArea,"line factory state");
            float Row(int index)=>262+(index+.5f)*DrivingRowHeight;
            OpenSettings();
            yield return WaitFrames(31);
            yield return DialogClick(815,173,25);
            Verify(page==Page.Setup&&optionTab==2,"driving view tab");
            yield return Expose("Dashes",4);
            yield return DialogClick(918,Row(6));
            Verify(pilot.guideStyle==1,"chevron option");
            yield return Expose("Arrows",4);
            yield return DialogClick(918,Row(6));
            yield return DialogClick(918,Row(7));
            yield return DialogClick(918,Row(8));
            Verify(pilot.guideStyle==2&&pilot.goldGuide&&pilot.guide&&!pilot.brakeArea,"independent line palette and brake area");
            Verify(pilot.cornerCues==0,"automatic corner cue default");
            yield return DialogClick(918,Row(9));
            Verify(pilot.cornerCues==1,"apex-only option");
            yield return DialogClick(918,Row(9));
            Verify(pilot.cornerCues==2,"corner cue off");
            yield return DialogClick(918,Row(9));
            yield return Expose("Band",4);
            yield return DialogClick(918,Row(5));
            yield return DialogClick(918,Row(8));
            Verify(!pilot.guide&&pilot.brakeArea,"zone without line");
            yield return Expose("Zone",4);
            yield return DialogClick(918,Row(5));
            yield return DialogClick(618,Row(6));
            Verify(pilot.guide&&pilot.brakeLine&&pilot.guideStyle==1,"brake markers only");
            yield return Expose("Gold",4);
            string sandbox=Path.Combine(inspectionOutput,"Guide-"+Guid.NewGuid().ToString("N"));
            try{
                var path=Path.Combine(sandbox,"Driver.json");
                var store=new ProfileStore(path);store.Read();
                Verify(store.Write(pilot),"write independent profile");
                var restored=new ProfileStore(path).Read();
                Verify(restored.guide&&restored.brakeLine&&restored.brakeArea&&restored.guideStyle==1&&restored.goldGuide,"load independent profile");
                restored.guideStyle=77;restored.Validate();
                Verify(restored.guideStyle==2,"style index upper bound");
                var old=JsonUtility.FromJson<Pilot>("{\"car\":0,\"guide\":false,\"brakeLine\":true}");
                old.Validate();
                Verify(!old.guide&&old.brakeLine&&old.guideStyle==0&&!old.goldGuide,"legacy line preference");
                Debug.Log("GUIDE LEGACY AREA "+old.brakeArea);
            }finally{if(Directory.Exists(sandbox))Directory.Delete(sandbox,true);}
            // Stop driving the pointer on every Update before switching to
            // HID. Otherwise its synthetic displacement from (0,0) retakes
            // keyboard focus on the frame after each D-pad release.
            injectCursor=false;injectedPress=false;
            yield return WaitFrames(2);
            var pad=controls.trialPad=TrialDevice<Gamepad>("XboxGamepadMacOSNative");
            IEnumerator Press(ushort bits){
                InputSystem.QueueStateEvent(pad,new PadWire{buttons=bits});yield return null;
                InputSystem.QueueStateEvent(pad,new PadWire());yield return null;yield return null;
            }
            try{
                yield return Press(0);
                selected=old.FindIndex(e=>e.rect.Contains(new Vector2(918,Row(6))));
                if(selected<0){Verify(false,"style control present");yield break;}
                const ushort right=2048,down=512;
                yield return Press(right);
                Verify(pilot.guideStyle==2,"Xbox D-pad changes profile");
                yield return Press(down);yield return Press(right);
                Verify(!pilot.goldGuide,"Xbox D-pad changes palette");
                yield return Press(down);yield return Press(right);
                Verify(!pilot.brakeArea&&pilot.brakeLine,"Xbox D-pad changes only road zone");
                yield return Press(down);yield return Press(right);
                Verify(pilot.cornerCues==1,"Xbox D-pad chooses apex-only");
                Verify(controls.withPad,"Xbox focus retained after release");
                Verify(controls.withPad&&pilot.guideStyle==2&&!pilot.goldGuide&&!pilot.brakeArea&&pilot.brakeLine,
                    "Xbox D-pad adjusts pattern, palette and zone independently");
                yield return Expose("Xbox",19);
            }finally{DropTrialDevice(pad);controls.trialPad=null;}
        }
    }
}
