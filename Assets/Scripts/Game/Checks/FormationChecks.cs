using System;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator FormationChecks()
        {
            var oldProfile=new Pilot();oldProfile.Validate();
            Verify(oldProfile.plan.startMode==0&&oldProfile.plan.startPosition==0&&oldProfile.tour.Plan().startMode==0,"previous grid defaults to standing");
            pilot.plan=new WeekendPlan{course=3,startMode=2,startPosition=2,grid=8,laps=1,mode=Discipline.Sprint};
            pilot.view=0;pilot.guide=true;pilot.mirror=true;
            Change(Page.Races,1);yield return Expose("StartChoice",42);
            OpenGrid();yield return Expose("RollingGrid",39);
            int starts=pilot.starts;
            inspectionDt=1/60f;testDrive=new Command{steer=1,throttle=1,handbrake=1};
            EnterGrid();yield return WaitPage(Page.Run);
            if(page!=Page.Run)yield break;
            Verify(Player.id==0&&Player.startPosition==2&&Player.rank==2,"second box keeps the player identity");
            var mark=frame[0].pose;
            int calls=0;float minSpace=100;
            bool ordered=true,clear=true;
            while(page==Page.Run&&!started&&calls++<370){
                if(!race.Forming||Player.started||race.lapSerial!=0||Player.lapTime!=0)ordered=false;
                if(Player.car.handbrake>.01f||Machine.Kmh<30)clear=false;
                for(int i=1;i<race.field.Length;i++)
                    minSpace=Mathf.Min(minSpace,Place(i).car.s-Place(i+1).car.s);
                if(calls==68)yield return Expose("RollingApproach",3);
                if(calls==189)yield return Expose("RollingReady",4);
                if(countdown<.22f)testDrive=new Command{throttle=1};
                yield return null;
            }
            Verify(ordered&&clear&&started&&calls>200&&pilot.starts==starts+1&&
                Mathf.Abs(race.GreenClock)<.03f,"first real input accepted at green");
            Verify(minSpace>13&&race.spacing==16&&race.rolling&&!race.ShortGrid&&Machine.s<0,
                "eight car launch with clear headway "+minSpace);
            Verify((mark.center-frame[0].pose.center).magnitude>62&&tape.written>=160&&
                tape.At(0,0).station+62<tape.At(4,0).station,"complete moving replay prelude");
            yield return Expose("RollingGo",12);
            Verify(Machine.requestedThrottle>.65f,"pedal transfer");
            Change(Page.Pause);StartReplay();play=false;playAngle=0;Scrub(2);
            yield return Expose("RollingReplay",14);
            Verify(ReplayView&&Mathf.Abs(frame[0].station-tape.At(2,0).station)<.022f,"replay at t=2 s");
            Back();Change(Page.Run);assistCheck=true;inspectionDt=.16f;
            while(page==Page.Run&&Machine.s<175&&race.time<21)yield return null;
            Verify(Player.started&&Player.lapStart>Session.RollIn&&Player.lapTime>2&&Player.contacts==0,"first lap clock excludes formation");
            assistCheck=false;testDrive=default;
            yield return ReturnToClub();

            // A representative wet night and manager handover. The separate
            // simulation matrix covers all tracks and both control modes.
            FocusCup(0,true);Change(Page.Cup);OpenGrid();
            gridPlan.directing=true;gridPlan.startMode=3;gridPlan.startPosition=1;
            gridPlan.period=DayPart.Night;gridPlan.sky=Sky.Rain;
            gridTyre=(int)Tyre.Rain;
            if(!pilot.HasTyre(GridRow,gridTyre))pilot.tyreStock[GridRow]|=1<<gridTyre;
            inspectionDt=1/60f;EnterGrid();yield return WaitPage(Page.Run);
            if(page!=Page.Run)yield break;
            Verify(InCup&&race.directing&&race.Forming&&race.StartMode==3&&series.Plan().startMode==3&&series.Plan().startPosition==1&&Player.startPosition==1,
                "cup and race director launch with selected interval");
            while(race.time<1.3f)yield return null;
            yield return Expose("WetTeamApproach",5);
            float oldWiper=Player.wipers.Turns;
            while(race.time<3.57f)yield return null;
            Verify(Player.lowBeam&&Player.wipers.Turns!=oldWiper,"wet night lights and wipers move");
            while(!started&&race.time<5)yield return null;
            yield return Expose("WetTeamGo",16);
            Verify(started&&Player.contacts==0&&Player.car.wallHits==0&&pilot.starts==starts+1,
                "manager does not credit a personal start");
            var loaded=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(pilot));loaded.Validate();
            Verify(loaded.plan.startMode==3&&loaded.plan.startPosition==1,"grid launch options survive save reload");
            yield return ReturnToClub();
        }
    }
}
