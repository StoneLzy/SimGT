using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // The real run in AcademyChecks has already received both cars.
        // Isolated result books cover the two possible single-car receipts.
        IEnumerator LicenceDeliveryChecks(){
            var original=Book;var both=response;
            long credits=pilot.credits;int count=pilot.CollectionCount,vin=pilot.Parked;
            var keys=controls.trialKeys=TrialDevice<Keyboard>("Keyboard");
            var pad=controls.trialPad=TrialDevice<Gamepad>("XboxGamepadMacOSNative");
            IEnumerator Tap(Key key){
                InputSystem.QueueStateEvent(keys,new KeyboardState(key));yield return null;
                InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;yield return null;
            }
            IEnumerator Dismiss(){
                yield return Tap(Key.Enter);
                for(int frame=0;frame<240&&PresentingLicence;frame++)yield return null;
                yield return WaitFrames(2);
                Verify(!PresentingLicence&&!HasDelivery&&page==Page.Assessment,"continue dismisses only the receipt");
            }
            IEnumerator HoldForReceipt(){
                for(int frame=0;frame<600&&PresentingLicence&&handoverAge<1.24f;frame++)yield return null;
            }
            try{
                for(int grade=0;grade<DrivingSchool.Stages;grade++)
                    Verify(Profile(SchoolBook.Gift(grade,false))&&Profile(SchoolBook.Gift(grade,true)),"both factory photos "+grade);
                yield return HoldForReceipt();
                Verify(PresentingLicence&&passReward==both.gift&&goldReward==both.goldGift&&handoverAge>=0,
                    "automatic dual handover uses the result");
                yield return Expose("Delivery-Double",2);
                yield return Dismiss();
                yield return Expose("Delivery-Receipt",2);
                ShowLicence(0,false);licenceAge=4.2f;
                yield return WaitFrames(3);
                Verify(PresentingLicence&&!HasDelivery&&handoverAge<0,"certificate archive never repeats the receipt");
                yield return Dismiss();
                foreach(bool gold in new[]{false,true}){
                    var book=pilot.school=new SchoolBook();
                    for(int i=0;i<DrivingSchool.PerStage;i++){
                        book.medals[i]=i==0?(gold?2:0):(gold?3:2);
                        book.times[i]=DrivingSchool.Marks[i].silver;
                    }
                    book.acquired=gold?1:0;
                    response=book.Record(0,attempt);
                    ShowLicence(0,true);
                    Verify(HasDelivery&&passReward==(gold?-1:SchoolBook.Gift(0,false))&&
                        goldReward==(gold?SchoolBook.Gift(0,true):-1),"only the newly earned model "+gold);
                    if(!gold){
                        licenceAge=3.55f;yield return Tap(Key.Enter);
                        yield return Tap(Key.Enter);
                        Verify(handoverAge>=0&&licenceExit<0,"rapid confirm cannot dismiss the handover");
                        handoverAge=.21f;yield return Expose("Delivery-Fold",0);
                        handoverAge=.56f;yield return Expose("Delivery-Reveal",0);
                    }else{
                        InputSystem.QueueStateEvent(pad,new PadWire{buttons=16});
                        yield return HoldForReceipt();
                        Verify(PresentingLicence&&handoverAge>=0&&licenceExit<0,"held pad A skips only the certificate");
                        InputSystem.QueueStateEvent(pad,new PadWire());yield return null;
                    }
                    yield return HoldForReceipt();
                    yield return Expose(gold?"Delivery-Gold":"Delivery-Pass",2);
                    yield return Dismiss();
                }
                Verify(pilot.credits==credits&&pilot.CollectionCount==count&&pilot.Parked==vin,"presentation never changes awards or selection");
            }finally{
                pilot.school=original;response=both;
                DropTrialDevice(pad);controls.trialPad=null;
                DropTrialDevice(keys);controls.trialKeys=null;RetireLicence();
            }
        }
    }
}
