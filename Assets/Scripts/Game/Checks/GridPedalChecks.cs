using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator BrakeKeyChecks(){
            if(!Pilot.Trial)yield break;
            var keys=controls.trialKeys=TrialDevice<Keyboard>("Keyboard");
            bool original=pilot.spaceBrake;
            IEnumerator Press(Key key,bool braking,bool hand){
                InputSystem.QueueStateEvent(keys,new KeyboardState(key));yield return null;
                Verify((controls.drive.brake>.98f)==braking&&(controls.drive.handbrake>.98f)==hand,
                    key+" brake="+braking+" hand="+hand);
                if(key==Key.S||key==Key.Space)Verify(controls.down==(key==Key.S),"menu navigation "+key);
                InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;yield return null;
                Verify(controls.drive.brake==0&&controls.drive.handbrake==0,"release "+key);
            }
            try{
                OpenSettings();optionTab=3;pilot.spaceBrake=false;
                yield return Expose("BrakeKeysDefault",25);
                yield return Press(Key.S,true,false);
                yield return Press(Key.Space,false,true);
                TestPoint(584,432,true);yield return null;yield return null;
                TestPoint(33,723);yield return Expose("BrakeKeysSwapped",22);
                Verify(pilot.spaceBrake,"foot brake selector swaps keys");
                yield return Press(Key.S,false,true);
                yield return Press(Key.Space,true,false);
                yield return Press(Key.DownArrow,true,false);
                TestPoint(584,483,true);yield return null;yield return null;
                Verify(!pilot.spaceBrake,"parking brake selector swaps keys back");
            }finally{
                pilot.spaceBrake=original;injectCursor=false;controls.trialKeys=null;InputSystem.RemoveDevice(keys);
            }
        }
        // Supply ordinary HID reports to Actions.Read and record the live
        // pedal, staged motor and first delivered physics step together.
        // Trial devices exist only within this isolated player process.
        IEnumerator GridPedalChecks(){
            if(!Pilot.Trial)yield break;
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.showInputs=true;pilot.art=0;
            pilot.pad.pedalDead=0;
            mixCapture=rig.camera.gameObject.AddComponent<MixCapture>();
            var ready=new WaitForEndOfFrame();
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"pedal.csv"));
            log.WriteLine("input,frame,time,expected,command,request,throttle,rpm,micThrottle,micRpm,rivalThrottle,shaftTorque,speed,ticks,arc,needle");
            foreach(string take in new[]{"Wire","Radio","Keys","Team","EV"}){
                bool team=take=="Team",keys=take=="Keys",radio=take=="Radio",ev=take=="EV";
                int id=ev?Array.FindIndex(Model.All,m=>m.Electric):5;
                if(id<0&&ev)continue;
                int count=team?20:ev?80:211;
                float Trigger(int j){
                    if(team)return 0;
                    if(keys)return j>=24&&j<75||j>=118&&j<196?1:0;
                    if(j<22)return 0;
                    if(j<51)return .25f;
                    if(j<81)return .5f;
                    if(j<111)return 1;
                    return radio&&j>=154?.5f:0;
                }
                void Report(int j){
                    float value=Trigger(j);
                    if(keys)InputSystem.QueueStateEvent(controls.trialKeys,value>0?new KeyboardState(Key.W):new KeyboardState());
                    else if(radio)InputSystem.QueueStateEvent(controls.trialPad,new PadRadio{
                        report=1,x=32767,y=32767,u=32767,v=32767,rt=(ushort)Mathf.RoundToInt(value*1023)});
                    else if(!team)InputSystem.QueueStateEvent(controls.trialPad,new PadWire{rt=(byte)Mathf.RoundToInt(value*255)});
                }
                try{
                    if(keys)controls.trialKeys=TrialDevice<Keyboard>("Keyboard");
                    else if(!team){
                        controls.trialPad=TrialDevice<Gamepad>(radio?"XboxGamepadMacOSWireless":"XboxGamepadMacOSNative");
                        if(controls.trialPad==null){Verify(false,"missing "+take+" test pad");yield break;}
                    }
                    Report(0);
                    ChangeCar(id);pilot.view=0;pilot.garage[pilot.SlotIndex]=Setup.Factory(id);
                    pilot.plan=new WeekendPlan{course=2,mode=Discipline.Sprint,grid=4,sky=Sky.Day,period=DayPart.Morning,directing=team};
                    inspectionDt=1f/60;
                    // Print the player's engine alone for pitch and level
                    // checks. The startfilm takes retain the full mix.
                    if(take=="Wire"){
                        pilot.audio.traffic=pilot.audio.tyre=pilot.audio.road=pilot.audio.music=pilot.audio.cues=0;
                        sound.FilmPrint(true);sound.Balance(pilot.audio,false);mixCapture.FilmStart();
                    }
                    StartWeekend();yield return WaitPage(Page.Run,1800);
                    if(page!=Page.Run)yield break;
                    int tracking=0,cue=-1,source=0,gearbox=0,stage=0,meters=0;
                    for(int j=0;j<count;j++){
                        yield return null;
                        if(j==4&&(keys||radio)){
                            controls.camera=true;RaceKeys();controls.camera=false;
                        }
                        yield return ready;
                        var v=Machine;
                        var mixer=sound.motor;
                        float gas=Trigger(j),request=v.requestedThrottle;
                        float actual=controls.drive.throttle;
                        float pedal=arc&&!StartView&&!team?arc.GetVector("_Pedal").y:-1;
                        float revs=arc&&!StartView&&!team?arc.GetVector("_Motor").x:-1;
                        float other=race.field[1].car.throttle;
                        if(take=="Wire")mixCapture.Print(mixer);
                        if(started&&cue<0)cue=j;
                        if(Mathf.Abs(actual-gas)>.003f)tracking++;
                        if(!started){
                            float target=team?.78f:actual;
                            if(keys&&gas>0)target=Mathf.Clamp01((j-(j>=118?118:24)+1)/(60f*KeyboardDrive.GasTravel));
                            if(Mathf.Abs(request-target)>.001f||Mathf.Abs(request-v.throttle)>.001f)tracking++;
                            if(Mathf.Abs(mixer.throttle-v.throttle)>.001f||Mathf.Abs(mixer.rpm-v.rpm)>v.rpm*.05f+.1f)source++;
                            if(race.ticks!=0||v.Speed>.001f||Mathf.Abs(v.shaftTorque)>.001f||other<.77f)stage++;
                            if(ev&&v.rpm!=0||!team&&!ev&&gas==0&&(j==18||j==151)&&Mathf.Abs(v.rpm-980)>1)stage++;
                            if((radio||keys)&&j>=12&&(Mathf.Abs(pedal-target)>.003f||
                                Mathf.Abs(revs-v.rpm/(1000*Mathf.CeilToInt((v.spec.limit+160)*.001f)))>.01f))meters++;
                        }else if(j==cue){
                            if(Mathf.Abs(request-actual)>.003f||gas==0&&(v.throttle!=0||Mathf.Abs(v.shaftTorque)>.01f||mixer.throttle>.001f))gearbox++;
                        }
                        float time=started?race.time:-countdown;
                        log.WriteLine(FormattableString.Invariant($"{take},{j},{time:F5},{gas:F5},{actual:F5},{request:F5},{v.throttle:F5},{v.rpm:F3},{mixer.throttle:F5},{mixer.rpm:F3},{other:F5},{v.shaftTorque:F4},{v.Speed:F5},{race.ticks},{pedal:F5},{revs:F5}"));
                        if(j==18||j==42||j==69||j==106||j==123||j==196)EdgeShot($"Pedal-{take}-{j:D3}");
                        if(j+1<count)Report(j+1);
                    }
                    log.Flush();
                    Verify(tracking==0&&source==0&&stage==0,take+" input, audio and stationary grid "+tracking+"/"+source+"/"+stage);
                    Verify(meters==0,take+" live gauges before launch "+meters);
                    if(!ev&&!team)Verify(cue==196&&gearbox==0,take+" first GO frame follows the real pedal "+cue+"/"+gearbox);
                    if(take=="Wire")Verify(mixCapture.Finish(inspectionOutput,"Pedal-Wire"),"isolated engine recording");
                    if(keys&&started)yield return KeyboardAfterLaunch();
                    Change(Page.Pause);yield return ReturnToClub();
                }finally{
                    if(take=="Wire")sound.FilmPrint(false);
                    DropTrialDevice(controls.trialKeys);DropTrialDevice(controls.trialPad);
                    controls.trialKeys=null;controls.trialPad=null;
                }
            }
        }

        IEnumerator KeyboardAfterLaunch(){
            var ready=new WaitForEndOfFrame();
            var pad=controls.trialPad=TrialDevice<Gamepad>("XboxGamepadMacOSNative");
            if(pad==null){Verify(false,"mixed controls test pad");yield break;}
            var v=Machine;
            int pauseTick=0,meters=0,poses=0,padErrors=0;
            // The trial reports one frame at 60 Hz. Check against the
            // specified pedal travel and the quadratic pressure curve.
            float Pressure(int frames){
                float u=Mathf.Clamp01(frames/(60f*KeyboardDrive.BrakeTravel));
                return .4f*u+.6f*u*u;
            }
            float savedTime=0,frozen=0;
            CarPose saved=default;
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"keyboard.csv"));
            log.WriteLine("frame,ticks,rawGas,rawBrake,rawX,gas,brake,rack,display,barGas,barBrake");
            bool WheelMatches(CarPose p){
                var expected=Quaternion.AngleAxis(-(p.steer+p.handwheelOffset)*13.3f*Mathf.Rad2Deg,
                    RacingDriver.SteeringAxis(v.spec.setup.car));
                bool found=false;
                foreach(Transform child in cars[0].hull){
                    if(!child.name.StartsWith("Steering",StringComparison.Ordinal))continue;
                    found=true;
                    if(Quaternion.Angle(child.localRotation,expected)>.1f)return false;
                }
                return found;
            }
            for(int j=0;j<78;j++){
                KeyboardState keys=j switch{
                    <12=>new KeyboardState(Key.W,Key.A),
                    <18=>new KeyboardState(Key.UpArrow,Key.RightArrow),
                    <22=>new KeyboardState(),
                    <25=>new KeyboardState(Key.S,Key.D),
                    <27=>new KeyboardState(Key.DownArrow,Key.RightArrow),
                    <30=>new KeyboardState(Key.W,Key.LeftArrow),
                    >=34 and <39=>new KeyboardState(Key.W),
                    >=39 and <45=>new KeyboardState(Key.D),
                    >=56 and <60=>new KeyboardState(Key.A,Key.W),
                    _=>new KeyboardState()
                };
                var wire=j switch{
                    >=30 and <34=>new PadWire{x=23000,rt=137,lt=56},
                    >=34 and <39=>new PadWire{x=-20300},
                    >=39 and <45=>new PadWire{rt=137},
                    >=45 and <50=>new PadWire{x=32767},
                    >=50 and <56=>new PadWire{x=-32767},
                    _=>default(PadWire)
                };
                if(j==60){pauseTick=race.ticks;frozen=v.displayedRack;Change(Page.Pause);}
                if(j==66)Change(Page.Run);
                InputSystem.QueueStateEvent(controls.trialKeys,keys);
                InputSystem.QueueStateEvent(pad,wire);
                yield return null;yield return ready;
                var cmd=controls.drive;
                var bar=arc?arc.GetVector("_Pedal"):Vector4.zero;
                log.WriteLine(FormattableString.Invariant($"{j},{race.ticks},{cmd.throttle:F6},{cmd.brake:F6},{cmd.steer:F6},{v.requestedThrottle:F6},{v.brake:F6},{v.steer:F6},{v.displayedRack:F6},{bar.y:F6},{bar.x:F6}"));
                if(j<60&&(Mathf.Abs(bar.y-v.requestedThrottle)>.003f||Mathf.Abs(bar.x-v.brake)>.003f))meters++;
                if(!WheelMatches(frame[0].pose))poses++;
                if(j==2)Verify(Mathf.Abs(v.requestedThrottle-3/(60f*KeyboardDrive.GasTravel))<.003f&&v.steer<0&&
                    v.displayedRack>v.steer&&v.displayedRack<0,"keyboard light tap and handwheel follow");
                if(j==11){savedTime=tape.End;saved=tape.At(savedTime,0).pose;}
                if(j==17)Verify(v.requestedThrottle>.89f&&v.steer>0,"arrow continuity and countersteer");
                if(j==21)Verify(Mathf.Abs(v.requestedThrottle-(1-4/(60f*KeyboardDrive.GasLift)))<.003f,"keyboard lift");
                if(j==22)Verify(v.requestedThrottle==0&&Mathf.Abs(v.brake-Pressure(1))<.003f,"keyboard light braking");
                if(j==26)Verify(Mathf.Abs(v.brake-Pressure(5))<.003f,"progressive S to arrow handover");
                if(j==27)Verify(v.brake==0&&v.requestedThrottle>0,"release brake on throttle");
                if(j>=30&&j<34&&(!cmd.analog||Mathf.Abs(v.requestedThrottle-137/255f)>.001f||
                   Mathf.Abs(v.brake-56/255f)>.001f))padErrors++;
                if(j>=34&&j<39&&(!cmd.analog||cmd.steer>=0||cmd.directThrottle))padErrors++;
                if(j>=39&&j<45&&(cmd.analog||cmd.steer!=1||Mathf.Abs(v.requestedThrottle-137/255f)>.001f))padErrors++;
                if(j==55)Verify(cmd.analog&&cmd.steer<-.99f&&Mathf.Abs(v.displayedRack-v.steer)>.001f,"stick response and cabin damping");
                if(j>=60&&j<66&&(race.ticks!=pauseTick||frozen!=v.displayedRack))poses++;
            }
            Verify(meters==0&&padErrors==0,"live key bars and mixed Xbox control "+meters+"/"+padErrors);
            Verify(poses==0&&race.ticks>pauseTick&&v.requestedThrottle==0,"wheel animation and pause "+poses);
            // Seek back, cut cameras and seek again. No wall-clock animation
            // should change the recorded angle or write back to the tyres.
            var actual=tape.At(savedTime,0).pose;
            var live=frame[0].pose;
            cars[0].Inside(true);cars[0].Pose(actual);
            bool matches=WheelMatches(actual);
            cars[0].Inside(false);cars[0].Pose(live);cars[0].Pose(actual);
            Verify(matches&&WheelMatches(actual)&&Mathf.Abs(saved.handwheelOffset)>.001f&&
                saved.handwheelOffset==actual.handwheelOffset&&saved.steer==actual.steer&&saved.wheelTurn==actual.wheelTurn,
                "replay seek and camera cut preserve wheel pose");
            cars[0].Pose(live);
        }
    }
}
