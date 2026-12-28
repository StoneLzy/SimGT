using System.Collections;
using UnityEngine;
namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator FreeChecks(){
            FramePacer.Set(60);
            pilot.plan=new WeekendPlan{course=1,mode=Discipline.TimeTrial,period=DayPart.Morning,sky=Sky.Day,laps=1,directing=true};
            Visit(0);yield return WaitPage(Page.World);
            if(page!=Page.World)yield break;
            TestPoint(0,0);yield return WaitFrames(51);
            var region=PinBox(GroupOf(1)).center;
            TestPoint(region.x,region.y);yield return Expose("Free-World",30);
            var tile=EventRect(EventSlot(Discipline.Free)).center;
            TestPoint(tile.x,tile.y,true);yield return WaitPage(Page.Races,35);injectCursor=false;
            Verify(page==Page.Races&&pilot.plan.mode==Discipline.Free&&pilot.plan.course==1,"free run in atlas");
            if(page!=Page.Races||pilot.plan.mode!=Discipline.Free)yield break;
            yield return Expose("Free-Setup",36);
            OpenGrid();yield return Expose("Free-Grid",41);
            Verify(!gridPlan.directing&&gridPlan.OpenLaps&&gridPlan.Count==1,"no grid or AI in free run");
            var oldStarts=pilot.starts;var oldCredits=pilot.credits;
            inspectionDt=1/60f;EnterGrid();
            yield return WaitPage(Page.Run,1800);
            if(page!=Page.Run)yield break;
            yield return Expose("Free-Start",24);
            Verify(started&&race.FreeRun&&race.constantSupplies&&race.field.Length==1&&!race.directing&&!race.rolling&&
                !gridCameras&&countdown==0&&ghost==null&&currentLap==null&&race.learning==null,"stationary free practice");
            testDrive=new Command{throttle=.9f};inspectionDt=1/15f;
            int pass=0;
            while(!Player.started&&pass++<150)yield return null;
            Verify(Player.started,"timing after crossing the start");
            testDrive=default;
            inspectionDt=1/60f;
            // Place the test car at known, fixed gates to exercise classification
            // through the normal physics step and the real record writer.
            void Gate(float time,Invalid kind){
                var e=Player;float s=(e.completed+1)*race.road.length-1.5f;
                Machine.Reset(s,0,28);e.sector=2;e.split1=time*.32f;e.split2=time*.3f;
                e.lapStart=race.time-time;e.Mark(kind);
            }
            var rec=Record;
            int cleanBefore=pilot.cleanLaps;
            Gate(86,Invalid.None);yield return WaitFrames(12);
            float bestClean=rec.best;
            Verify(bestClean>86&&bestClean<87&&equality(),"first clean lap");
            bool equality()=>rec.markedBest==0&&pilot.cleanLaps==cleanBefore+1;
            Gate(84,Invalid.Contact);yield return WaitFrames(11);
            Verify(rec.best==bestClean&&rec.markedBest>84&&rec.markedBest<85,"dual times on contact");
            Gate(83,Invalid.Limits);yield return WaitFrames(11);
            float excursion=rec.markedBest;
            Verify(excursion>83&&excursion<84&&rec.markedReason==Invalid.Limits,"faster excursion recorded");
            Gate(81,Invalid.Barrier);Player.Mark(Invalid.Reset);yield return WaitFrames(12);
            Verify(rec.markedBest==excursion,"reset not entered in either record");
            Gate(85,Invalid.None);yield return WaitFrames(12);
            Verify(rec.best>85&&rec.best<86&&rec.markedBest==excursion&&pilot.cleanLaps==cleanBefore+2,"clean wraps independently");
            Machine.Reset(race.road.length*Player.completed+race.road.sector1-2,0,28);
            Player.lapStart=race.time-27;Player.Mark(Invalid.Limits);
            yield return Expose("Free-Note",24);
            Verify(Player.lastSector==1&&!Player.splitValid,"unofficial split still timed");
            yield return Expose("Free-Times",129);
            Verify(!race.Ended&&!race.Classified&&Player.completed==5&&pilot.starts==oldStarts&&pilot.credits==oldCredits,
                "unlimited without prize or race start");
            var check=JsonUtility.FromJson<CourseRecord>(JsonUtility.ToJson(rec));
            Verify(check.best==rec.best&&check.markedBest==excursion&&check.markedReason==Invalid.Limits,"dual time save roundtrip");
            Change(Page.Pause);yield return Expose("Free-Pause",36);
            yield return ReturnToClub();
            OpenArchive();yield return Expose("Free-Records",55);
            Change(Page.Home);
        }
    }
}
