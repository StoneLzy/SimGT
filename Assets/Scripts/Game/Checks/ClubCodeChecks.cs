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
        // A delivered second copy used to live in the physical slot now
        // occupied by the SLS. Test the on-disk migration in an isolated
        // trial directory, never against the player's own save.
        void VerifyBetaCollection(string root){
            const int before=53;
            var old=new Pilot{catalogue=before,car=9,vin=1,credits=983257,
                deliveries=new[]{9,39},registered=new bool[before],
                slots=new int[before+2],driven=new float[before+2],
                garage=new Setup[3*(before+2)],tyreStock=new int[before+2],
                tunerRights=new int[before],card=new DriverCard{
                    name="森川",plate=new Registration{style=1,text="SIM-410"}}};
            for(int i=0;i<before+2;i++){
                var model=i<before?i:old.deliveries[i-before];
                for(int n=0;n<3;n++)old.garage[3*i+n]=Setup.Factory(model);
            }
            old.registered[9]=old.registered[39]=old.registered[52]=true;
            old.tunerRights[39]=1;old.slots[before]=2;old.driven[before]=812.5f;
            old.garage[before*3+2].paint=14;
            old.garage[(before+1)*3+1].wing=2;
            old.tyreStock[before]=(1<<Compound.All.Length)-1;
            Directory.CreateDirectory(root);
            string file=Path.Combine(root,"Before410.json");
            File.WriteAllText(file,JsonUtility.ToJson(old));
            var store=new ProfileStore(file);
            bool Preserved(Pilot p)=>p.catalogue==Model.All.Length&&p.CollectionCount==5&&
                p.registered[52]&&!p.registered[53]&&!p.registered[54]&&
                p.garage[53*3].car==53&&p.garage[54*3].car==54&&
                p.vin==1&&p.car==9&&p.Slot==2&&p.Tune.paint==14&&p.driven[p.Parked]==812.5f&&
                p.Prepared(39,2,1).wing==2&&p.Stock(p.Parked)==old.tyreStock[before]&&
                p.tunerRights[39]==1&&p.credits==old.credits&&p.card.plate.Equals(old.card.plate);
            var after=store.Read();
            Verify(Preserved(after),"4.0 collection shifts both serials past new cars");
            Verify(store.Write(after)&&Preserved(new ProfileStore(file).Read()),
                "4.1 reload retains personal tag, entitlements, mileage and three tune slots");
        }

        IEnumerator ClubCodeChecks(){
            if(!Pilot.Trial)yield break;
            FramePacer.Set(60);
            var keys=controls.trialKeys=TrialDevice<Keyboard>("Keyboard");
            var root=Path.Combine(inspectionOutput,"ClubCode-"+Guid.NewGuid().ToString("N"));
            IEnumerator TypeCode(string text,bool keypad=false,bool burst=false){
                foreach(char ch in text){
                    Key key=char.ToUpperInvariant(ch) switch{
                        'C'=>Key.C,'S'=>Key.S,'H'=>Key.H,'Z'=>Key.Z,
                        '2'=>keypad?Key.Numpad2:Key.Digit2,'3'=>keypad?Key.Numpad3:Key.Digit3,_=>Key.J
                    };
                    InputSystem.QueueStateEvent(keys,char.IsUpper(ch)?new KeyboardState(Key.LeftShift,key):new KeyboardState(key));
                    if(!burst)yield return null;
                    InputSystem.QueueStateEvent(keys,new KeyboardState());
                    if(!burst)yield return null;
                }
                yield return null;yield return null;
            }
            try{
                Verify(Application.version==Version&&(Version==OnlineVersion||Version==CombinedVersion&&ReleaseVersion=="2.2.0 Beta"||Version=="4.2.0"&&ReleaseVersion=="2.1.0"),"internal version in player and code");
                VerifyBetaCollection(root);
                var balance=pilot.credits;
                yield return TypeCode("c32jc32");
                Verify(pilot.credits==balance,"intervening key resets prefix");
                OpenSettings();yield return TypeCode("c32C32sshhzz",true,true);
                Verify(page==Page.Setup&&pilot.credits==balance&&pilot.CollectionCount==1,"settings excluded");
                Back();yield return WaitFrames(15);
                yield return TypeCode("C32");OnApplicationFocus(false);OnApplicationFocus(true);yield return TypeCode("c32");
                Verify(pilot.credits==balance,"focus loss resets prefix");
                yield return TypeCode("C32");
                Verify(pilot.credits==balance+CreditGift&&page==Page.Home,"mixed case cash on home");
                yield return Expose("Cash",17);
                yield return TypeCode("C32C32",true,true);
                yield return TypeCode("c32c32");
                Verify(pilot.credits==balance+3*CreditGift,"lowercase and same-frame shifted keypad codes");
                balance=pilot.credits;
                InputSystem.QueueStateEvent(keys,new KeyboardState(Key.S));
                yield return WaitFrames(26);
                InputSystem.QueueStateEvent(keys,new KeyboardState(Key.S));yield return null;
                InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;
                yield return TypeCode("hhzz");
                Verify(pilot.CollectionCount==1,"a held key is one press");
                // Build an intentionally non-trivial existing collection.
                int model=Array.FindIndex(Model.All,m=>m.file=="Trueno");
                var offer=Edition.For(model,true);
                pilot.driven[model]=8.25f;
                Verify(pilot.Purchase(offer,true,pilot.Quote(offer,true))&&!pilot.registered[model]&&pilot.Copies(model)==1,
                    "only copy is a separate tuned delivery");
                ChangeCar(pilot.car,pilot.vin);
                int serial=pilot.vin,row=pilot.Parked,placeBefore=place;
                var savedTune=pilot.Tune;
                savedTune.paint=9;pilot.driven[row]=31.5f;
                var savedJson=JsonUtility.ToJson(savedTune);
                int stock=pilot.Stock(row);
                balance=pilot.credits;
                bool Preserved()=>pilot.car==model&&pilot.vin==serial&&pilot.Tune==savedTune&&
                    JsonUtility.ToJson(pilot.Tune)==savedJson&&pilot.Stock(row)==stock&&pilot.driven[row]==31.5f&&
                    pilot.Licensed(offer)&&pilot.credits==balance;
                yield return TypeCode("sShHzZ");
                bool unique=true;
                for(int i=0;i<Model.All.Length;i++)unique&=pilot.Copies(i)==1;
                Verify(unique&&pilot.CollectionCount==Model.All.Length&&Preserved()&&place==placeBefore,"only missing models unlocked");
                yield return Expose("Unlocked",20);
                yield return TypeCode("SSHHZZ",false,true);
                yield return Expose("Offer",24);
                VisibleDialog("已集齐全部车型",Page.Home);
                Verify(details!=null&&details.Contains(Model.All[model].name),"names the current model");
                yield return TypeCode("c32c32",false,true);
                yield return DialogClick(714,626);
                ClearedDialog(Page.Home);
                Verify(pilot.CollectionCount==Model.All.Length&&Preserved(),"cancel and modal input leave garage unchanged");
                injectCursor=false;
                yield return TypeCode("sshhzz");
                yield return WaitFrames(24);
                yield return DialogClick(1165,630);
                ClearedDialog(Page.Home);
                int extra=Model.All.Length+pilot.deliveries.Length-1;
                Verify(Preserved()&&pilot.CollectionCount==Model.All.Length+1&&pilot.Copies(model)==2&&pilot.Serial(extra)!=serial&&
                    pilot.driven[extra]==0&&WorkshopSession.Same(pilot.garage[extra*3],Setup.Factory(model))&&
                    pilot.garage[extra*3]!=pilot.garage[extra*3+1],"one separate factory car only after confirmation");
                yield return Expose("Extra",8);
                string path=Path.Combine(root,"Driver.json");
                var store=new ProfileStore(path);store.Read();
                Verify(store.Write(pilot),"test-only disk save");
                var restored=new ProfileStore(path).Read();
                Verify(restored.CollectionCount==Model.All.Length+1&&restored.Copies(model)==2&&restored.credits==balance&&
                    restored.vin==serial&&restored.driven[row]==31.5f&&restored.Tune.paint==9&&restored.Licensed(offer),
                    "reload preserves original serial, tuning, delivery and balance");
                Change(Page.Garage);yield return WaitFrames(24);
                OpenGarageIndex();yield return Expose("Garage",24);
                Verify(InGarageIndex,"collection available in garage");
                pilot.credits=long.MaxValue-1;Change(Page.Home);
                yield return TypeCode("c32c32",false,true);
                Verify(pilot.credits==long.MaxValue,"cannot wrap credits negative");
            }finally{
                DropTrialDevice(keys);controls.trialKeys=null;
                if(Directory.Exists(root))Directory.Delete(root,true);
            }
        }
    }
}
