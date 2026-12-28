using System;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator FlagChecks(bool longRun)
        {
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);
            int track=Array.IndexOf(Tracks.Code,longRun?"SP":"YM");
            ChangeCar(longRun?19:2);pilot.view=1;
            pilot.plan=new WeekendPlan{course=track,mode=Discipline.Sprint,grid=8,
                period=longRun?DayPart.Dusk:DayPart.Night,sky=longRun?Sky.Day:Sky.Rain,
                laps=longRun?2:1,level=2};
            StartWeekend();yield return WaitPage(Page.Run,1800);
            if(page!=Page.Run)yield break;
            inspectionDt=.16f;
            while(!started)yield return null;
            // Stage a wide gap and a post-penalty rank change. From here
            // each car advances exclusively via normal simulation ticks.
            float line=race.road.length*race.laps;
            foreach(var e in race.field){
                if(e.id==0||!longRun){
                    e.completed=race.laps-1;e.started=true;e.sector=2;
                    float behind=e.id==0?96:192*e.id+104;
                    e.car.Reset(line-behind,0,e.id==0?39:23);
                }
            }
            Player.penalty=longRun?0:35;
            Snapshot(last);Snapshot(now);director.Cut();inspectionDt=.064f;
            for(int i=0;i<122&&page==Page.Run;i++)yield return null;
            Verify(race.Ended&&!scored&&Player.flagPlace==1&&page==Page.Finish,"player takes initial flag");
            if(!race.Ended)yield break;
            float result=Player.finish;
            inspectionDt=1/60f;
            yield return Expose("Finish-Own",60);
            for(int i=0;flagFilm&&i<220;i++)yield return null;
            Verify(!flagFilm&&liveSubject>0&&race.Pending>1,"onboard handover");
            yield return Expose("Finish-Track",44);
            int prev=liveSubject;
            TestPoint(SwapButton.center.x,SwapButton.center.y,true);
            yield return WaitFrames(2);injectCursor=false;
            Verify(liveSubject!=prev,"switch to second finisher");
            TestPoint(FinishButton.center.x,FinishButton.center.y,true);
            yield return WaitFrames(2);injectCursor=false;
            Verify(finishSpeed==1,"accelerate without projected finishes");
            if(longRun){CycleFinishRate();CycleFinishRate();}
            for(int i=0;i<3000&&!scored;i++)yield return null;
            Verify(scored&&race.Pending==0&&race.time>=race.LastFlag&&Player.finish==result,"immutable flag and complete timing");
            if(!scored)yield break;
            Verify(ownFlag!=null==longRun,"long-gap tape policy");
            Verify(longRun||Player.rank>1,"correction changes official podium");
            Verify(tape.End>=race.LastFlag-.001f&&tape.End-race.LastFlag<.031f,"last stamp visible");
            yield return Expose("Finish-Intro",77);
            yield return Expose("Finish-Parade",208);
            Verify(paradeMounted&&winnerId==Place(1).id,"official winner");
            TestPoint(AwardButton.center.x,AwardButton.center.y,true);
            yield return WaitFrames(2);injectCursor=false;
            Verify(resultBoard,"results button");
            yield return Expose("Finish-Official",72);
            StartReplay();
            Verify(ReplayView&&rig.field.Length==race.field.Length&&tape.End>=race.PlayerTime&&tape.Start<=race.PlayerTime,
                "player crossing remains in replay");
            Back();yield return WaitFrames(2);
            if(longRun){
                showClosing=true;StartReplay();
                Verify(ReplayView&&tape.End>=race.LastFlag-.001f,"separate full closing feed");
                Back();
            }
            yield return ReturnToClub();
        }
        IEnumerator TeamChecks(bool cup)
        {
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);
            ChangeCar(cup?19:5);pilot.view=3;
            pilot.plan=new WeekendPlan{laps=2,course=Array.IndexOf(Tracks.Code,"DY"),level=3,sky=Sky.Day,mode=Discipline.TimeTrial};
            Change(Page.Races);OpenGrid();
            Verify(!gridPlan.directing&&gridPlan.Count==1,"solo always human");
            BackFromGrid();pilot.plan.mode=Discipline.Sprint;
            if(cup){Change(Page.Cup);FocusCup(1);SetCupEntry(19);}
            OpenGrid();
            yield return WaitFrames(48);
            Verify(!gridPlan.directing,"manual by default");
            TestPoint(343,940,true);
            yield return WaitFrames(2);
            Verify(gridPlan.directing,"choose pit wall from grid");
            TestPoint(1510,894);
            yield return Expose("Team-Grid",27);
            TestPoint(1510,894,true);
            yield return WaitFrames(2);injectCursor=false;
            yield return WaitPage(Page.Run,1800);
            if(page!=Page.Run)yield break;
            Verify(race.directing&&!race.demo&&race.ComputerDriver&&InCup==cup,"controlled driver, official race");
            var rec=Record;long credits=pilot.credits;int laps=rec.laps,starts=pilot.starts,wins=pilot.wins;
            float km=pilot.kilometres,bestTime=rec.best;
            int firstXP=pilot.team.drivers[0].xp;
            Verify(race.learning!=null&&Player.level==pilot.team.Level(0),"active driver licence");
            controls.recover=true;RaceKeys();controls.recover=false;
            Verify(race.PassSide==-1,"choose left with controller or R");
            TestPoint(RadioLine.center.x,RadioLine.center.y,true);
            yield return WaitFrames(3);
            Verify(race.PassSide==1,"select right from radio strip");
            var tile=RadioTile(2);TestPoint(tile.center.x,tile.center.y,true);
            inspectionDt=.038f;
            yield return Expose("Team-Start",33);injectCursor=false;
            Verify(Player.ai.Order==DriverOrder.Attack,"mouse dispatch during grid");
            while(!started)yield return null;
            inspectionDt=.092f;
            yield return Expose("Team-Field",51);
            Verify(Machine.Kmh>20&&(Player.ai.Order==DriverOrder.Attack||race.LastCall==CallOutcome.Passed||race.LastCall==CallOutcome.Clear),
                "driver moves independently");
            controls.camera=true;RaceKeys();controls.camera=false;
            Verify(Lens==Viewpoint.Chase&&pilot.view==3,"independent coach camera");
            controls.radioKey=4;RaceKeys();controls.radioKey=0;
            Verify(Player.ai.Order==DriverOrder.Defend,"direct number");
            yield return Expose("Team-Reply",8);
            controls.next=true;RaceKeys();controls.next=false;
            Verify(radioFocus==4&&Player.ai.Order==DriverOrder.Defend,"selection does not change order");
            controls.accept=true;RaceKeys();controls.accept=false;
            Verify(Player.ai.Order==DriverOrder.Save,"confirm selection");
            teamAngle=3;director.Cut();
            inspectionDt=.25f;
            yield return Expose("Team-Cockpit",26);
            int initialAngle=teamAngle;
            for(int j=0;j<(DrivingPassenger?8:7);j++){
                controls.camera=true;RaceKeys();controls.camera=false;
                Verify(DrivingPassenger||Lens!=Viewpoint.Passenger,"valid crew seat "+j);
                yield return null;
            }
            Verify(initialAngle==teamAngle,"all cameras cycled");
            teamAngle=0;director.Cut();
            if(!cup){
                controls.box=true;RaceKeys();controls.box=false;
                Verify(Player.service==Service.Booked,"request service");
                inspectionDt=.52f;
                while(page==Page.Run&&!Player.Guided&&race.time<174)yield return null;
                Verify(Player.CanChooseTyres,"pit tyre selection");
                if(Player.CanChooseTyres){
                    inspectionDt=.1f;yield return Expose("Team-Entry",6);
                    controls.box=true;RaceKeys();controls.box=false;
                    Verify(Player.PlannedEnergy==0,"no supply via command");
                }
            }
            inspectionDt=.56f;
            while(page==Page.Run&&race.time<700)yield return null;
            if(!cup)Verify(Player.stops==1,"stop executed");
            if(!scored)Verify(!resultBoard&&page==Page.Finish,"live broadcast until final crossing");
            inspectionDt=1/60f;
            yield return Expose("Team-Flag",55);
            if(!scored){
                yield return Expose("Team-Live",144);
                CycleFinishRate();CycleFinishRate();
            }
            for(int i=0;i<1800&&!scored;i++)yield return null;
            Verify(scored&&race.Classified&&race.Pending==0,"classified all");
            Verify(rec.laps==laps&&rec.best==bestTime&&pilot.starts==starts&&pilot.wins==wins&&pilot.kilometres==km,
                "no automatic personal records");
            Verify(award>0&&pilot.credits-credits==award,"award paid once");
            int newXP=pilot.team.drivers[0].xp;
            Verify(race.learning.settled&&newXP==firstXP+race.learning.results[0].points&&newXP>firstXP,"training once after last flag");
            var savedBook=JsonUtility.FromJson<TeamBook>(JsonUtility.ToJson(pilot.team));
            savedBook.Validate();
            foreach(var who in race.field){
                var report=race.learning.results[who.id];
                Verify(savedBook.drivers[who.id].xp==pilot.team.drivers[who.id].xp&&report.points>0&&
                    report.after==savedBook.Level(who.id)&&!report.observed,"saved growth "+who.name);
            }
            inspectionDt=1/60f;
            Verify(tape.End>=race.LastFlag-.005f&&tape.End<=race.LastFlag+.031f,"replay finishes on last flag");
            float where=race.field[0].car.s;
            float earned=pilot.credits;
            while(!Parade&&!resultBoard)yield return null;
            yield return Expose("Team-Award",62);
            yield return Expose("Team-Podium",238);
            Verify(paradeMounted&&prizeCars.Length==3&&prizeCars[0]==cars[Place(1).id],"three actual prize vehicles");
            Verify(race.field[0].car.s==where,"ceremony poses only");
            OpenStandings();
            yield return Expose("Team-Score",63);
            Encore();yield return WaitFrames(10);OpenStandings();
            Verify(earned==pilot.credits&&pilot.team.drivers[0].xp==newXP&&!pilot.team.Settle(race,cup),"encore without duplicate prize or training");
            if(cup){
                Verify(pilot.tour.round==1&&pilot.tour.points[0]>0&&pilot.tour.history[0]==Player.rank,"cup score");
                OpenGrid();yield return WaitFrames(4);
                Verify(gridPlan.directing&&gridFrom==Page.Finish,"continue series as coach");
                BackFromGrid();
            }
            StartReplay();
            Verify(page==Page.Playback&&!paradeMounted&&rig.field==cars,"replay from coach");
            yield return Expose("Team-Replay",26);
            Back();yield return ReturnToClub();
            Verify(pilot.view==3&&page==Page.Home,"restore driver preference");
        }
    }
}

