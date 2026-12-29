using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator LicenceChecks(){
            if(!Pilot.Trial)yield break;
            FramePacer.Set(60);
            var keys=controls.trialKeys=TrialDevice<Keyboard>("Keyboard");
            var pad=controls.trialPad=TrialDevice<Gamepad>("XboxGamepadMacOSNative");
            IEnumerator Press(ushort buttons){
                InputSystem.QueueStateEvent(pad,new PadWire{buttons=buttons});yield return null;
                InputSystem.QueueStateEvent(pad,new PadWire());yield return null;yield return null;
            }
            IEnumerator Tap(Key key){
                InputSystem.QueueStateEvent(keys,new KeyboardState(key));yield return null;
                InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;yield return null;
            }
            try{
                OpenAcademy();yield return WaitFrames(18);
                long money=pilot.credits;
                int carsBefore=pilot.CollectionCount;
                pilot.card.name="DRIVER";pilot.card.number=7;
                ShowLicence(0,false);
                Verify(!PresentingLicence,"unearned licence stays locked");
                for(int i=0;i<DrivingSchool.Count;i++){
                    Book.medals[i]=i>=40?3:1+(i+2)%3;
                    Book.times[i]=DrivingSchool.Marks[i].gold;
                }
                if(suite!="licencefilm")yield return Expose("Licence-Desk",20);
                if(suite=="licencefilm"){
                    int grade=4;
                    if(int.TryParse(System.Environment.GetEnvironmentVariable("SIMGT_LICENCE_LEVEL"),out int which))
                        grade=Mathf.Clamp(which,0,DrivingSchool.Stages-1);
                    if(grade==0)pilot.card.name="石头 86";
                    SetLesson(grade*DrivingSchool.PerStage);yield return WaitFrames(27);
                    sound.FilmPrint(true);sound.Balance(pilot.audio,false);sound.Quiet(.84f);
                    mixCapture.FilmStart();ShowLicence(grade,false);
                    for(int f=0;f<372;f++){
                        yield return new WaitForEndOfFrame();
                        mixCapture.Print(sound.motor);
                        var image=ScreenCapture.CaptureScreenshotAsTexture();
                        try{File.WriteAllBytes(Path.Combine(inspectionOutput,f.ToString("D4")+".jpg"),image.EncodeToJPG(97));}
                        finally{VFX.Drop(image);}
                    }
                    Verify(mixCapture.Finish(inspectionOutput,"Ceremony"),"award mix rendered without clipping");
                    RetireLicence();yield break;
                }
                yield return Tap(Key.C);Verify(PresentingLicence&&licenceGrade==0,"revisit owned licence");
                yield return Tap(Key.E);
                Verify(lessonFocus==0&&licenceGrade==0,"shoulder and grade shortcuts stay behind the curtain");
                int k=0;
                foreach(float stamp in new[]{.25f,.68f,1.02f,1.41f,1.87f,2.43f,3.05f,3.85f}){
                    licenceAge=stamp;
                    yield return Expose("N-"+(k++).ToString("00"),1);
                }
                yield return Tap(Key.C);
                Verify(PresentingLicence&&licenceAge<.25f,"play again");
                yield return Tap(Key.Escape);yield return WaitFrames(27);
                Verify(page==Page.Academy&&!PresentingLicence&&licencePress==null,"back consumes only ceremony");
                for(int grade=1;grade<DrivingSchool.Stages;grade++){
                    pilot.card.name=grade==1?"山田 太郎":grade==2?"石头 86":grade==3?"NORTHSTAR RACING":"DRIVER";
                    pilot.card.number=grade*13;
                    SetLesson(grade*10);yield return WaitFrames(4);
                    ShowLicence(grade,false);licenceAge=3.42f;yield return Expose("Licence-"+DrivingSchool.Codes[grade],2);
                    yield return Tap(Key.Enter);yield return WaitFrames(27);
                    Verify(!PresentingLicence&&page==Page.Academy,"accept closes licence "+grade);
                }
                yield return Press(128);
                Verify(PresentingLicence&&licenceGrade==DrivingSchool.Stages-1,"pad Y reprises the selected licence");
                yield return WaitFrames(12);
                double begin=Time.realtimeSinceStartupAsDouble;
                yield return WaitFrames(170);
                double elapsed=Time.realtimeSinceStartupAsDouble-begin;
                Debug.Log($"CEREMONY natural progression {170/elapsed:F1} fps over {elapsed:F2} s");
                Verify(licenceSettled&&licenceSound&&licencePress!=null,"award and seal in ordinary playback");
                yield return Expose("Licence-Pad",6);
                yield return Press(128);Verify(PresentingLicence&&licenceAge<.28f,"pad Y replay");
                yield return Press(16);yield return WaitFrames(25);
                Verify(!PresentingLicence&&page==Page.Academy,"pad A never starts a test on dismissal");
                yield return Press(128);yield return Press(32);yield return WaitFrames(25);
                Verify(!PresentingLicence&&page==Page.Academy,"pad B skips only the ceremony");
                Verify(pilot.credits==money&&pilot.CollectionCount==carsBefore,"replay never grants anything");
            }finally{
                DropTrialDevice(pad);controls.trialPad=null;
                DropTrialDevice(keys);controls.trialKeys=null;RetireLicence();
                if(suite=="licencefilm")sound.FilmPrint(false);
            }
        }
    }
}
