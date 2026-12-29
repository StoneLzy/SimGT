using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // -simSuite academybooks. Use real menu focus, waits and controllers.
        // Only the isolated trial profile receives the seeded bronze records.
        IEnumerator AcademyBooks()
        {
            if(!Pilot.Trial)yield break;
            var key=controls.trialKeys=TrialDevice<Keyboard>("Keyboard");
            var pad=controls.trialPad=TrialDevice<Gamepad>("Gamepad");
            var mouse=controls.trialMouse=TrialDevice<Mouse>("Mouse");
            IEnumerator KeyTap(Key value){
                InputSystem.QueueStateEvent(key,new KeyboardState(value));yield return null;
                InputSystem.QueueStateEvent(key,new KeyboardState());yield return null;yield return null;
            }
            IEnumerator PadTap(GamepadButton value){
                InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(value));yield return null;
                InputSystem.QueueStateEvent(pad,new GamepadState());yield return null;yield return null;
            }
            IEnumerator Click(float x,float y){
                // A real release at the same pixel is not a second hover.
                // The dialog injector intentionally signals motion every frame.
                var p=Actions.Origin+new Vector2(x,y)*Actions.Scale;
                p.y=Screen.height-p.y;
                InputSystem.QueueStateEvent(mouse,new MouseState{position=p}.WithButton(MouseButton.Left));yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState{position=p});yield return WaitFrames(5);
            }
            void Pass(int i){
                Book.times[i]=DrivingSchool.Marks[i].At(1);Book.medals[i]=1;
            }
            try{
                inspectionDt=1/60f;
                pilot.view=0;pilot.aids=Instructor.Controls;Book.follow=true;
                OpenAcademy();yield return Expose("Standard",36);
                Verify(AcademyPage==0&&selected==AcademyRow(0)&&!Book.Available(9),"standard begins at N01 with N10 locked");
                yield return PadTap(GamepadButton.DpadUp);
                yield return PadTap(GamepadButton.DpadUp);
                Verify(selected==AcademyTabs,"row to grade to standard tab");
                yield return PadTap(GamepadButton.DpadRight);
                yield return PadTap(GamepadButton.South);
                yield return Expose("MasterLocked",24);
                Verify(AcademyPage==1&&lessonFocus==50&&Book.lesson==0&&selected==AcademyRow(50),"master preview leaves standard progress untouched");
                yield return PadTap(GamepadButton.South);
                Verify(page==Page.Academy&&!InStudy,"A cannot enter a locked master lesson");
                yield return KeyTap(Key.Q);
                Verify(lessonFocus==90,"Q wraps only through the visible master grades");
                yield return PadTap(GamepadButton.RightShoulder);
                Verify(lessonFocus==50,"RB wraps back to MN");
                yield return PadTap(GamepadButton.West);
                Verify(lessonFocus==0&&selected==AcademyRow(0),"X restores N01");
                yield return Click(300,895);
                yield return Expose("N10Locked",16);
                Verify(lessonFocus==9&&Book.lesson==0&&old.Count==AcademyActions,"locked final does not expose watch or start actions");
                yield return Click(300,630);
                Verify(lessonFocus==5&&Book.lesson==5,"N06 selected by pointer");
                long credits=pilot.credits;
                yield return Click(1330,886);
                yield return WaitPage(Page.Run,3600);if(page!=Page.Run)yield break;
                Verify(observe&&studyWaiting&&lessonIndex==5&&markers!=null&&ghost==null,"N06 demonstration staged with physical gates");
                inspectionDt=.05f;
                yield return PadTap(GamepadButton.South);
                for(int j=0;j<500&&page==Page.Run&&Machine.s<exercise.gates[0]-39;j++)yield return null;
                yield return Expose("N06Blue",1);
                for(int j=0;j<120&&page==Page.Run&&attempt.passed==0;j++)yield return null;
                Verify(page==Page.Run&&attempt.passed>0,"N06 demonstration passes the blue gate");
                yield return PadTap(GamepadButton.Start);
                yield return Expose("N06Pause",16);
                Verify(page==Page.Pause&&observe,"pause during demonstration");
                yield return KeyTap(Key.R);
                yield return WaitPage(Page.Run,3600);if(page!=Page.Run)yield break;
                Verify(!observe&&studyWaiting&&instructor==null&&ghost!=null&&attempt.passed==0&&race.ticks==0&&
                    lessonIndex==5&&Book.medals[5]==0&&pilot.credits==credits,"challenge from paused demo restores N06 grid without a reward");
                yield return KeyTap(Key.Enter);
                for(int j=0;j<160&&page==Page.Run&&!started;j++)yield return null;
                yield return KeyTap(Key.Escape);
                Verify(page==Page.Pause&&!observe,"ordinary ESC pauses a challenge");
                yield return PadTap(GamepadButton.DpadDown);
                yield return PadTap(GamepadButton.South);
                yield return WaitPage(Page.Run,3600);if(page!=Page.Run)yield break;
                Verify(studyWaiting&&race.ticks==0&&lessonIndex==5,"pause retry stages the same loan and waits for fresh input");
                yield return PadTap(GamepadButton.East);
                yield return WaitPage(Page.Academy,1800);
                Verify(lessonFocus==5&&selected==AcademyRow(5),"B returns to the N06 row");
                for(int i=0;i<49;i++)Pass(i);
                Verify(Book.Available(49)&&!Book.Available(50),"nine passed unlock S10 but do not yet open master");
                Pass(49);
                Verify(Book.Available(50)&&!Book.Available(59),"all standard bronze opens MN01 but keeps MN10 locked");
                yield return Click(762,47);
                yield return Expose("Master",24);
                Verify(lessonFocus==50&&Book.lesson==50&&selected==AcademyRow(50),
                    $"pointer opens the active master book, preview {lessonFocus}, saved {Book.lesson}, row {selected}");
                yield return KeyTap(Key.R);
                Verify(lessonFocus==5&&selected==AcademyRow(5),"keyboard restores previous standard lesson");
                yield return KeyTap(Key.R);
                yield return PadTap(GamepadButton.DpadRight);
                yield return PadTap(GamepadButton.DpadRight);
                Verify(selected==AcademyActions+1,"master row reaches demonstration by D-pad");
                yield return PadTap(GamepadButton.South);
                yield return WaitPage(Page.Run,3600);if(page!=Page.Run)yield break;
                Verify(observe&&studyWaiting&&lessonIndex==50,"MN01 staged");
                yield return PadTap(GamepadButton.West);
                yield return WaitPage(Page.Run,3600);if(page!=Page.Run)yield break;
                Verify(!observe&&studyWaiting&&lessonIndex==50&&instructor==null&&Book.medals[50]==0&&
                    Book.medals[0]==1&&pilot.credits==credits,"master X uses an independent unscored start");
                yield return Expose("MasterReady",16);
                yield return PadTap(GamepadButton.East);
                yield return WaitPage(Page.Academy,1800);
                Verify(Book.lesson==50&&lessonFocus==50&&selected==AcademyRow(50),"return to MN01 preserves book and focus");
                for(int i=50;i<DrivingSchool.Count;i++)Pass(i);
                SetLesson(99);MenuFocus(AcademyRow(99));
                yield return Expose("MasterSuper",22);
                yield return KeyTap(Key.C);
                licenceAge=3.32f;yield return Expose("MasterCertificate",3);
                Verify(PresentingLicence&&licenceGrade==9&&licencePress!=null&&!HasDelivery,"MS certificate with its own medals and no gift on replay");
                yield return PadTap(GamepadButton.East);
                Verify(!PresentingLicence||licenceExit>=0,"B starts the certificate exit");
                // LicenceInput uses real UI time, not the test physics step.
                for(int i=0;i<180&&PresentingLicence;i++)yield return null;
                yield return WaitFrames(3);
                Verify(!PresentingLicence&&page==Page.Academy&&lessonFocus==99&&Book.lesson==99&&selected==AcademyRow(99)&&
                    BookPasses(0)==50&&BookPasses(1)==50,
                    $"certificate closes without double selection, active {PresentingLicence}, saved {Book.lesson}, row {selected}");
            }finally{
                RetireLicence();
                DropTrialDevice(mouse);controls.trialMouse=null;
                DropTrialDevice(key);controls.trialKeys=null;
                DropTrialDevice(pad);controls.trialPad=null;
            }
        }
    }
}
