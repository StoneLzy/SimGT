using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator StudyStartChecks()
        {
            if(!Pilot.Trial)yield break;
            var key=controls.trialKeys=TrialDevice<Keyboard>("Keyboard");
            var pad=controls.trialPad=TrialDevice<Gamepad>("Gamepad");
            IEnumerator KeyPress(Key v){
                InputSystem.QueueStateEvent(key,new KeyboardState(v));yield return null;
                InputSystem.QueueStateEvent(key,new KeyboardState());yield return null;
            }
            IEnumerator PadPress(GamepadButton v){
                InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(v));yield return null;
                InputSystem.QueueStateEvent(pad,new GamepadState());yield return null;
            }
            try{
                inspectionDt=.15f;
                pilot.aids=Instructor.Controls;
                OpenAcademy();
                for(int k=0;k<3;k++){
                    bool show=k>0,standard=k==2;
                    int id=k==0?0:1;
                    if(standard){Change(Page.Races,1);OpenGuides();StartStandard(0,1,true);}
                    else {SetLesson(id);StartLesson(id,show);}
                    InputSystem.QueueStateEvent(key,new KeyboardState(Key.Enter));
                    yield return WaitPage(Page.Run,3600);
                    if(page!=Page.Run)yield break;
                    float station=Machine.s,initial=Machine.vf;
                    InputSystem.QueueStateEvent(pad,new GamepadState{leftStick=new Vector2(.42f,0)});
                    yield return WaitFrames(32);
                    InputSystem.QueueStateEvent(key,new KeyboardState());
                    InputSystem.QueueStateEvent(pad,new GamepadState());
                    yield return WaitFrames(3);
                    yield return Expose("Staged-"+k);
                    Verify(studyWaiting&&!started&&race.ticks==0&&race.time==0&&Machine.s==station&&Machine.vf==initial
                        &&countdown==Director.GridSeconds&&observe==show,"held entry key and stick cannot start "+k);
                    inspectionDt=1/32f;
                    if(k==1)yield return PadPress(GamepadButton.South);
                    else yield return KeyPress(Key.Enter);
                    int digits=0;
                    float first=0;
                    for(int i=0;i<140&&page==Page.Run&&!started;i++){
                        int number=StartCount;
                        if((digits&(1<<number))==0){
                            Verify(race.time==0&&race.ticks==0&&Machine.s==station&&Machine.vf==initial&&number>=1&&number<=3,
                                "staged through "+number+", session "+k);
                            digits|=1<<number;
                            if(k==1)yield return Expose("Count-"+number,5);
                        }
                        first+=inspectionDt;
                        yield return null;
                    }
                    Verify(digits==14&&started&&!studyWaiting&&race.time<.05f&&first>2.4f,
                        "all three beats precede timing "+k);
                    inspectionDt=.1f;
                    yield return WaitFrames(13);
                    if(k==0){
                        Restart();yield return WaitPage(Page.Run,3600);
                        yield return WaitFrames(20);
                        Verify(studyWaiting&&race.time==0,"retry requires a new press");
                        yield return KeyPress(Key.Escape);
                        yield return WaitPage(Page.Academy,1800);
                    }else if(k==1){
                        yield return Expose("Demo-Controls",3);
                        yield return PadPress(GamepadButton.West);
                        yield return WaitPage(Page.Run,3600);yield return WaitFrames(18);
                        Verify(studyWaiting&&!observe&&instructor==null&&lessonIndex==id&&Machine.s==station&&race.time==0&&
                            Book.medals[id]==0,"pad can challenge from demonstration without taking over its state");
                        yield return PadPress(GamepadButton.East);
                        yield return WaitPage(Page.Academy,1800);
                        Verify(lessonFocus==id,"restore previous lesson selection");
                    }else{
                        yield return KeyPress(Key.Escape);
                        yield return WaitPage(Page.Guides,1800);
                        Verify(!InStudy&&!observe,"back from active standard demo returns directly");
                    }
                    inspectionDt=.15f;
                }
            }finally{
                DropTrialDevice(key);controls.trialKeys=null;
                DropTrialDevice(pad);controls.trialPad=null;
            }
        }
    }
}
