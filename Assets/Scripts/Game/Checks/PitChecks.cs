using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator PitControlTests(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);
            pilot.view=0;pilot.guide=false;pilot.mirror=false;
            ChangeCar(5);
            pilot.plan=new WeekendPlan{mode=Discipline.TimeTrial,course=0,sky=Sky.Day,period=DayPart.Dusk,laps=1};
            var old=new Pilot{credits=10000000,tyreStock=null};
            old.garage[6].tyre=3;old.garage[8].tyre=8;
            old.Validate();
            Verify(old.HasTyre(2,3)&&old.HasTyre(2,8)&&old.HasTyre(2,4)&&old.HasTyre(2,1),"legacy A/C and supplied tyres");
            var garage=new WorkshopSession(old);
            var edit=garage.Edit.Copy();edit.tyre=2;garage.Set(edit);garage.Duplicate(1);
            long money=old.credits;
            Verify(garage.Price==Pilot.RubberPrice(2)&&garage.Store()&&old.credits==money-Pilot.RubberPrice(2),"one invoice for duplicate fitment");
            old.Order(Setup.Factory(2));
            Verify(old.Parked>=Model.All.Length&&!old.HasTyre(old.Parked,2)&&old.HasTyre(2,2),"VIN inventory isolated");
            old.credits=0;
            Verify(!old.StockTyres(old.Parked,1<<2)&&!old.HasTyre(old.Parked,2)&&old.credits==0,"insufficient balance");
            old=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(old));old.Validate();
            Verify(old.HasTyre(2,2)&&!old.HasTyre(old.Parked,2),"entitlements survive reload");
            Change(Page.Races);OpenGrid();gridEnergy=17;
            pilot.StockTyres(GridRow,(1<<(int)Tyre.Soft)|(1<<(int)Tyre.RaceMedium));
            inspectionDt=.25f;testDrive=default;
            EnterGrid();yield return WaitPage(Page.Run,1200);
            if(page!=Page.Run)yield break;
            while(!started)yield return null;
            void Click(Rect r){
                controls.withPad=false;controls.pointer=r.center;
                controls.press=true;ChooseStop();controls.press=false;
            }
            for(int n=0;n<3;n++){
                var road=race.road;
                int join=road.entryOpen;
                while(join<road.entryDivider&&!road.InPitMouth(join,road.At(join).lane,road.At(join)))join++;
                float station=road.length*(n+1)+join+1;
                var e=Player;
                e.started=true;e.completed=n;e.sector=2;
                Machine.Reset(station,road.At(station).lane,23);
                director.Cut();
                inspectionDt=1/60f;
                yield return WaitFrames(3);
                Verify(e.CanChooseTyres&&e.service==Service.Entry&&Machine.wallHits==0,"entered without prior call "+n);
                if(!e.CanChooseTyres)yield break;
                Verify(race.TyreOptions.Length==4&&System.Array.IndexOf(race.TyreOptions,(int)Tyre.Hard)<0,"show four sets only");
                var before=e.order;
                race.SelectTyre(Tyre.Hard);
                Verify(e.order==before,"cannot request unowned compound");
                Click(TyreTile(1+System.Array.IndexOf(race.TyreOptions,(int)Tyre.RaceMedium)));
                Verify(!e.keepSet&&e.order==Tyre.RaceMedium,"direct selection");
                controls.withPad=true;controls.tyre=true;ChooseStop();controls.tyre=false;
                Verify(e.order==Tyre.Soft,"next compound");
                controls.tyreBack=true;ChooseStop();controls.tyreBack=false;
                Verify(e.order==Tyre.RaceMedium,"previous compound");
                if(n==0){
                    Click(SupplyTile(true,1));
                    Verify(e.PlannedEnergy==0,"skip fuel inside entry");
                    Click(SupplyTile(true,0));
                    yield return Expose("Service-Entry",42);
                }else if(n==2)Click(TyreTile(0));
                inspectionDt=.26f;
                while(!e.InBox&&race.time<300)yield return null;
                Verify(e.InBox,"stopped on marks "+n);
                if(!e.InBox)yield break;
                inspectionDt=1/60f;
                if(n==0){
                    yield return WaitFrames(127);
                    Click(SupplyTile(false,1));
                    yield return Expose("Service-Tyres",32);
                    Verify(e.TyreWork&&e.PlannedEnergy==0,"change to no refuel during wheel service");
                }else if(n==1){
                    PitRequest();Verify(e.PlannedEnergy==0,"shortcut skips fuel");
                    controls.withPad=true;controls.accept=true;ChooseStop();controls.accept=false;
                    Verify(e.PlannedEnergy==Machine.Capacity,"accept returns to full");
                }
                inspectionDt=.082f;
                while(e.InBox&&!e.Fuelling&&race.time<320)yield return null;
                if(n==0)Verify(e.service==Service.Exit&&e.delivered==0&&e.boxTime<6,"immediate release after tyres");
                else if(n==1){
                    inspectionDt=1/60f;
                    yield return Expose("Service-Supply",98);
                    float metered=Machine.Stored;
                    Click(CutTile);
                    Verify(e.supplyStopped&&e.delivered>0,"end flow during filling");
                    yield return WaitFrames(29);
                    Verify(e.service==Service.Exit&&Mathf.Abs(Machine.Stored-metered)<.005f,"meter stays stopped");
                }else{
                    while(e.InBox&&race.time<380)yield return null;
                    Verify(e.keepSet&&e.service==Service.Exit&&Machine.Stored>=Machine.Capacity-.005f,"keep wheels and fill");
                }
                inspectionDt=.25f;
                while(e.Guided&&race.time<420)yield return null;
                Verify(!e.Guided&&e.stops==n+1,"return control "+n);
            }
        }
    }
}
