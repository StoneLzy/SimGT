using System.Collections;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Stage the cars, not the penalties. All charges and adjusted times
        // come from the same recovery and crossing paths used in a race.
        IEnumerator PenaltyChecks(){
            if(!Pilot.Trial)yield break;
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.view=0;pilot.speedBlur=false;
            ChangeCar(2);
            pilot.plan=new WeekendPlan{mode=Discipline.Endurance,grid=4,laps=4,level=3,
                course=0,sky=Sky.Day,period=DayPart.Morning};
            inspectionDt=.44f;StartWeekend();yield return WaitPage(Page.Run,1800);
            if(page!=Page.Run)yield break;
            while(!started||race.time<3)yield return null;
            inspectionDt=1/60f;
            var e=Player;
            race.Reposition(e);director.Cut();
            yield return Expose("Penalty-Recovery",8);
            Verify(e.penalty==3&&penaltyNow=="赛道救援 +3 s","recovery charge displayed");
            race.Reposition(e);
            yield return Expose("Penalty-Repeat",8);
            Verify(e.penalty==6&&penaltyNow=="赛道救援 +3 s ×2","consecutive recoveries preserved");
            hud=false;yield return Expose("Penalty-Minimal",4);hud=true;

            void Stage(Entrant car,int lap){
                car.started=true;car.sector=2;car.completed=lap-1;
                car.lapStart=race.time-77;car.split1=23;car.split2=26;
                if(car==e){car.wide=true;car.Mark(Invalid.Limits);}
                car.car.Reset(race.road.length*lap-.05f-10*car.id,0,27);
            }
            Stage(e,1);Snapshot(last);Snapshot(now);director.Cut();
            yield return WaitFrames(2);
            Notice("单圈完成    "+Clock(e.last),3.7f);
            yield return Expose("Penalty-Overlap",8);
            Verify(e.penalty==8&&penaltyNow.Contains("四轮越界 +2 s")&&penaltyTotal=="累计 +8 s",
                "lap notification cannot overwrite charges");
            penaltyStamp=interfaceClock-PenaltyHold-.1f;
            yield return Expose("Penalty-Total",4);
            foreach(var car in race.field)Stage(car,race.laps);
            Snapshot(last);Snapshot(now);director.Cut();
            yield return WaitPage(Page.Finish,240);
            if(page!=Page.Finish)yield break;
            yield return Expose("Penalty-Flag",23);
            Verify(e.penalty==70&&penaltyNow=="四轮越界 +2 s    未按规定进站 +60 s"&&penaltyTotal=="累计 +70 s",
                "two final-lap decisions displayed together");
            for(int i=0;i<300&&!scored;i++)yield return null;
            Verify(scored&&System.Math.Abs(e.finish-race.PlayerTime-70)<.00001f,
                $"penalties included once in classified time {e.finish:R} - {race.PlayerTime:R} s");
            if(!scored)yield break;
            OpenStandings();yield return Expose("Penalty-Results",92);
            Verify(penaltyDetails=="赛道救援 +3 s ×2    四轮越界 +2 s ×2    未按规定进站 +60 s",
                "complete penalty breakdown retained");
        }
    }
}
