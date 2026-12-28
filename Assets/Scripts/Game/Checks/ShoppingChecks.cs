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
        // Real profile serialization and input, with no access to the user's
        // driver directory. The separate retail/salon runs drive the full lap.
        IEnumerator ShoppingChecks(){
            if(!Pilot.Trial)throw new InvalidOperationException("Inspection profile required");
            string folder=Path.Combine(inspectionOutput,"Browsing-"+Guid.NewGuid().ToString("N"));
            string path=Path.Combine(folder,"Driver.json");
            Directory.CreateDirectory(folder);
            File.WriteAllText(path,"{\"version\":6,\"car\":2,\"credits\":4200000}");
            var store=new ProfileStore(path);
            var audio=pilot.audio;
            void Reload(){
                Verify(store.Write(pilot),"bookmark snapshot");
                store=new ProfileStore(path);
                pilot=store.Read();pilot.audio=audio;
                ChangeCar(pilot.car,pilot.vin);
            }
            int toyota=Array.FindIndex(Model.All,m=>m.file=="Yaris");
            int tuned=Array.FindIndex(Model.All,m=>m.file=="Altezza");
            var make=Array.Find(ShowroomCatalogue.brands[0],s=>s.title=="TOYOTA");
            bool StockHere(StockShelf shelf)=>page==Page.Dealer&&!InSalon&&showroomShelf==shelf&&
                catalogueCar.car==toyota&&catalogueCar.paint==stockPalette[7]&&spec.setup.paint==stockPalette[7];
            bool TunedHere()=>page==Page.Dealer&&InSalon&&DriftShelf&&!compareFactory&&
                offer?.car==tuned&&WorkshopSession.Same(offer.build,catalogueCar)&&WorkshopSession.Same(catalogueCar,spec.setup);
            try{
                pilot=store.Read();pilot.audio=audio;
                pilot.registered[2]=true;
                // Give this account an existing, independently tuned Altezza.
                // A first-ever purchase may legitimately fill the factory row.
                pilot.registered[tuned]=true;
                pilot.garage[3*tuned].ecu=2;
                var firstTune=pilot.garage[3*tuned].Copy();
                ChangeCar(2);pilot.Tune.ecu=1;
                var original=pilot.Tune.Copy();
                OpenDealer();yield return WaitFrames(12);
                Verify(catalogueCar.car==pilot.car&&showroomShelf==ShowroomCatalogue.all&&
                    !InSalon&&pilot.credits==4200000,"legacy save defaults to active car");
                foreach(var region in ShowroomCatalogue.brands)
                    foreach(var shelf in region)Verify(SavedShelf(ShelfKey(shelf))==shelf,"brand filter "+shelf.title);
                foreach(var shelf in ShowroomCatalogue.classes)
                    Verify(SavedShelf(ShelfKey(shelf))==shelf,"class filter "+shelf.title);
                ApplyShelf(make);PreviewStock(toyota);yield return WaitFrames(7);
                yield return DialogClick(342,626,7);
                Verify(StockHere(make),"stock paint chosen");
                OpenSalon();EnterCollection(Edition.Groups.Length-1);ShowEdition(tuned);
                CompareEdition(true);Back();yield return WaitFrames(10);
                Verify(StockHere(make),"dealer restored after temporary factory comparison");
                TestModel();yield return WaitFrames(6);Back();
                Verify(StockHere(make)&&drivePlan==null,"cancel route preserves paint");
                BuyCurrent();Back();Back();
                Verify(page==Page.Home&&pilot.car==2&&WorkshopSession.Same(pilot.Tune,original),"cancel order keeps active tune");
                Reload();OpenSalonFromMap();yield return Expose("Salon-Resume",36);
                Verify(TunedHere(),"independent drift offer after disk reload");
                if(!TunedHere())yield break;
                OrderEdition(true);Back();Back();OpenDealer();yield return Expose("Dealer-Resume",31);
                Verify(StockHere(make)&&pilot.car==2,"salon cancel leaves stock filter and active car unchanged");
                ApplyShelf(ShowroomCatalogue.classes[1]);yield return WaitFrames(10);
                Verify(StockHere(ShowroomCatalogue.classes[1]),"changing filter without changing car preserves paint");
                BuyCurrent();yield return WaitFrames(7);yield return DialogClick(1150,629,16);
                Verify(page==Page.Garage&&pilot.car==toyota&&pilot.Tune.paint==stockPalette[7],"stock delivery");
                if(page!=Page.Garage)yield break;
                Back();Reload();OpenDealer();OpenSalon();yield return WaitFrames(10);
                Verify(TunedHere(),"stock delivery does not overwrite salon series");
                if(!TunedHere())yield break;
                int price=pilot.Quote(offer,true);long credits=pilot.credits;
                OrderEdition(true);yield return WaitFrames(7);yield return DialogClick(1150,629,14);
                Verify(page==Page.Garage&&pilot.car==tuned&&pilot.vin>0&&pilot.credits==credits-price&&
                    pilot.Copies(tuned)==2&&WorkshopSession.Same(firstTune,pilot.garage[3*tuned]),"whole edition preserves the existing car");
                if(page!=Page.Garage)yield break;
                int serial=pilot.vin;
                var kept=pilot.Tune.Copy();
                Back();Reload();OpenDealer();yield return WaitFrames(12);
                Verify(StockHere(ShowroomCatalogue.classes[1]),"whole delivery retains dealer filter, model and colour");
                Back();OpenSalonFromMap();yield return WaitFrames(8);
                Verify(TunedHere(),"direct salon retains exact delivered edition");
                Back();
                Verify(pilot.car==tuned&&pilot.vin==serial&&WorkshopSession.Same(kept,pilot.Tune),"new VIN still active");
                pilot.dealerFilter="maker:REMOVED";pilot.dealerModel="RETIRED";pilot.dealerPaint=int.MaxValue;
                OpenDealer();
                Verify(catalogueCar.car==tuned&&showroomShelf==ShowroomCatalogue.all&&
                    catalogueCar.paint==Setup.Factory(tuned).paint,"stale model, shelf and paint fall back safely");
                Back();

                pilot.plan=new WeekendPlan{mode=Discipline.Sprint,course=3,sky=Sky.Dynamic,period=DayPart.Dusk,grid=4,laps=2};
                Change(Page.Races);yield return WaitFrames(18);
                yield return DialogClick(1394,163,16);
                Verify(ChoosingEntry&&page==Page.Garage&&entryRow==pilot.Parked&&RailFocus,"event tile opens vehicle rail");
                if(!ChoosingEntry)yield break;
                OpenGarageIndex();LeaveGarageIndex(tuned);yield return Expose("Race-TwoVINs",30);
                Verify(entryRow==tuned&&entryRow!=pilot.Parked&&pilot.vin==serial&&WorkshopSession.Same(spec.setup,firstTune)&&
                    WorkshopSession.Same(kept,pilot.Tune),"overview can preview another VIN without selecting it");
                Verify(old.Exists(h=>h.rect.Contains(new Vector2(1393,712))),"visible confirmation hit target");
                yield return DialogClick(910,712,5);Back();yield return WaitFrames(5);
                Verify(ChoosingEntry&&entryRow==tuned&&page==Page.Garage,"showcase round trip retains candidate");
                yield return DialogClick(1144,712,8);
                Verify(page==Page.Races&&pilot.vin==serial&&WorkshopSession.Same(spec.setup,kept),"cancel restores exact active VIN");
                foreach(var mode in new[]{Discipline.TimeTrial,Discipline.Free,Discipline.Endurance}){
                    pilot.plan.mode=mode;yield return WaitFrames(3);
                    yield return DialogClick(1394,163,4);DriveRow(toyota);Back();yield return WaitFrames(5);
                    Verify(page==Page.Races&&pilot.plan.mode==mode&&pilot.plan.course==3&&pilot.vin==serial&&
                        pilot.plan.sky==Sky.Dynamic&&WorkshopSession.Same(spec.setup,kept),"cancel full setup "+mode);
                }
                pilot.plan.mode=Discipline.Sprint;
                OpenEntryGarage();DriveRow(toyota);yield return Expose("Race-Confirm",28);
                Verify(pilot.vin==serial&&new ProfileStore(path).Read().vin==serial,"no preview saved before confirmation");
                yield return DialogClick(1391,709,8);
                Verify(page==Page.Races&&pilot.car==toyota&&pilot.vin==0&&spec.setup.car==toyota&&pilot.plan.course==3,"click confirmation");
                Reload();Verify(pilot.car==toyota&&pilot.vin==0,"selected race car survives reload");
                yield return EntryInputChecks();
                if(page!=Page.Races)yield break;

                int parked=pilot.Parked;
                Change(Page.Cup);FocusCup(Championship.ToyotaClub,true);yield return Expose("Cup-Entry",24);
                int first=cupCar;
                yield return DialogClick(612,906,9);
                Verify(ChoosingCup&&stock.Count>1&&stock.TrueForAll(EligibleRow),"championship restricted rail");
                if(!ChoosingCup)yield break;
                OpenGarageIndex();Verify(caseRows.Count>1&&caseRows.TrueForAll(EligibleRow),"championship restricted index");
                int row=caseRows.Find(r=>pilot.ChassisOf(r)!=first);
                if(row<0){Verify(false,"second eligible model");yield break;}
                LeaveGarageIndex(row);Back();
                Verify(page==Page.Cup&&cupCar==first&&pilot.Parked==parked,"cup cancellation keeps entry and road car");
                OpenEntryGarage();DriveRow(row);yield return Expose("Cup-Confirm",26);
                yield return DialogClick(1391,709,9);
                Verify(page==Page.Cup&&cupCar==pilot.ChassisOf(row)&&cupVin==pilot.Serial(row)&&
                    pilot.Parked==parked&&cupBuild?.setup.car==cupCar,"cup confirmation only changes the provisional entry");
                pilot.tour.round=1;OpenEntryGarage();
                Verify(CupFixed&&page==Page.Cup&&!ChoosingEntry,"active season remains locked");
            }finally{
                injectCursor=injectedPress=false;
                if(Directory.Exists(folder))Directory.Delete(folder,true);
            }
        }
        IEnumerator EntryInputChecks(){
            injectCursor=injectedPress=false;
            var pad=controls.trialPad=TrialDevice<Gamepad>("XboxGamepadMacOSNative");
            var keys=controls.trialKeys=TrialDevice<Keyboard>("Keyboard");
            IEnumerator ButtonPress(ushort bits){
                InputSystem.QueueStateEvent(pad,new PadWire{buttons=bits});yield return null;
                InputSystem.QueueStateEvent(pad,new PadWire());yield return null;yield return null;
            }
            IEnumerator KeyPress(Key key){
                InputSystem.QueueStateEvent(keys,new KeyboardState(key));yield return null;
                InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;yield return null;
            }
            try{
                yield return WaitFrames(4);
                int previous=pilot.Parked;
                OpenEntryGarage();yield return WaitFrames(5);
                yield return KeyPress(Key.E);
                int pending=GarageRow;
                Verify(pending!=previous&&pilot.Parked==previous,"keyboard preview");
                yield return KeyPress(Key.Enter);
                Verify(page==Page.Races&&pilot.Parked==pending,"Enter confirms without starting a race");
                OpenEntryGarage();yield return WaitFrames(5);
                yield return ButtonPress(8192);yield return Expose("Race-Xbox",17);
                Verify(GarageRow!=pending&&pilot.Parked==pending&&controls.withPad,"Xbox RB previews");
                yield return ButtonPress(32);
                Verify(page==Page.Races&&pilot.Parked==pending,"Xbox B cancels");
                OpenEntryGarage();yield return WaitFrames(4);
                yield return ButtonPress(8192);
                previous=GarageRow;
                yield return ButtonPress(16);
                Verify(page==Page.Races&&pilot.Parked==previous&&previous!=pending,"Xbox A confirms");
                OpenEntryGarage();yield return WaitFrames(4);selected=3;
                yield return ButtonPress(4096);
                pending=GarageRow;yield return ButtonPress(4);
                Verify(page==Page.Races&&previous!=pending&&pilot.Parked==pending,"Xbox Start confirms outside the rail");
                OpenEntryGarage();yield return WaitFrames(4);selected=3;
                yield return KeyPress(Key.E);previous=GarageRow;yield return KeyPress(Key.Space);
                Verify(page==Page.Races&&previous!=pending&&pilot.Parked==previous,"Space confirms outside the rail");
            }finally{
                DropTrialDevice(keys);controls.trialKeys=null;
                DropTrialDevice(pad);controls.trialPad=null;
            }
        }
    }
}
