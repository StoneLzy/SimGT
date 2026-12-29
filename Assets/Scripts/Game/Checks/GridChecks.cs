using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator StartingPlan(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);pilot.guide=false;
            pilot.automaticWet=true;
            ChangeCar(23);pilot.plan=new WeekendPlan{course=3,sky=Sky.Showers};
            Change(Page.Races);OpenGrid();gridEnergy=75;
            yield return Expose("Start-Electric",48);Back();
            Verify(page==Page.Races&&Tune.tyre==(int)Tyre.Sport,"return to race configuration");
            ChangeCar(5);pilot.plan=new WeekendPlan{course=3,sky=Sky.Dynamic,laps=5,mode=Discipline.Endurance,directing=true};
            OpenGrid();gridEnergy=7;
            yield return Expose("Start-Stint",48);
            gridEnergy=1;
            yield return Expose("Start-Low",33);Back();
            Change(Page.Cup);FocusCup(8);SetCupEntry(33);
            OpenGrid();gridEnergy=17;gridTyre=2;
            yield return Expose("Start-Cup",49);Back();
            Verify(page==Page.Cup&&pilot.tour.cup==8&&cupCar==33&&pilot.tour.round==0,"return to series without scoring");
            ChangeCar(5);
            pilot.plan=new WeekendPlan{course=0,mode=Discipline.TimeTrial,sky=Sky.Day};
            Change(Page.Races);OpenGrid();
            int original=Tune.tyre;
            long balance=pilot.credits;
            PickGridTyre(9);yield return Expose("Start-Purchase",33);
            Verify(page==Page.Confirm&&pilot.credits==balance&&gridTyre==original,"price before payment");
            Back();Verify(!pilot.HasTyre(GridRow,9)&&page==Page.Grid,"cancel purchase");
            PickGridTyre(9);agreement?.Invoke();
            Verify(gridTyre==9&&page==Page.Grid&&pilot.credits==balance-Pilot.RubberPrice(9)&&pilot.HasTyre(GridRow,9),"buy one tyre set");
            PickGridTyre(9);
            Verify(pilot.credits==balance-Pilot.RubberPrice(9),"no duplicate charge");
            gridEnergy=12;
            yield return Expose("Start-R35",49);
            assistCheck=true;testDrive=default;inspectionDt=.25f;
            EnterGrid();yield return WaitPage(Page.Run,1200);
            Verify(Machine.tyre==Tyre.RaceMedium&&Mathf.Abs(Machine.fuel-12)<.01f&&Tune.tyre==original,"explicit tyre, energy and garage isolation");
            while(race.time<28)yield return null;
            Player.keepSet=true;Player.energyOrder=11;
            Change(Page.Pause);yield return Expose("Start-Reserve",34);
            PitRequest();Verify(Player.service==Service.Booked,"stop reserved");
            Change(Page.Run);inspectionDt=.182f;
            while(!Player.InBox&&race.time<165)yield return null;
            Verify(Player.InBox,"connected to fuel service");
            if(Player.InBox){
                float before=Machine.fuel,wear=Machine.Wear;
                inspectionDt=1f/60;
                while(!Player.Fuelling&&Player.InBox)yield return null;
                yield return Expose("Start-Filling",89);
                Verify(Machine.fuel>before&&Machine.fuel<before+10&&Player.Fuelling,"progressive fill");
                while(Player.InBox)yield return null;
                Verify(Mathf.Abs(Machine.fuel-before-11)<.005f&&Machine.tyre==Tyre.RaceMedium&&Mathf.Abs(wear-Machine.Wear)<.0001f,"add 11 litres without new tyres");
            }
            assistCheck=false;testDrive=default;
            Change(Page.Pause);yield return ReturnToClub();
            Change(Page.Cup);FocusCup(1);SetCupEntry(21);OpenGrid();
            PickGridTyre(8);if(page==Page.Confirm)agreement?.Invoke();
            gridEnergy=19;EnterGrid();yield return WaitPage(Page.Run,1200);
            Verify(race.mode==Discipline.Cup&&series.cup==1&&Machine.tyre==Tyre.SportSoft&&Machine.fuel==19&&race.field.Length==6,"cup grid choice");
            Change(Page.Pause);yield return Expose("Pause-Return",42);
            AskReconfigure();Back();
            Verify(page==Page.Pause&&race!=null,"cancel reconfiguration keeps the session");
            AskReconfigure();agreement?.Invoke();yield return WaitPage(Page.Grid,1200);
            Verify(page==Page.Grid&&race==null&&gridCar.car==21&&gridEnergy==19&&gridTyre==8&&gridSeries.round==0,"return to cup starting setup with supplies and entry");
            Back();
            Verify(page==Page.Cup&&cupCar==21&&pilot.tour.round==0,"leave returned grid for the same cup");
        }
    }
}

