using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        bool trainingOpen;
        int gainedMarks,careerBonus;
        bool promoted;
        bool CareerGridLocked=>gridPlan!=null&&gridPlan.commandRound>0;
        string CareerGridTitle=>"指挥生涯   第 "+gridPlan.commandRound+" 站";
        bool InTeamEvent=>plan!=null&&plan.commandRound>0&&race!=null&&race.directing;
        int CareerFocus=>trainingOpen?1:1+TeamRound.Chapters+pilot.career.selected%TeamRound.PerChapter;
        TeamRound CareerRace=>TeamRound.Calendar[pilot.career.selected];
        TeamRound RunningRound=>TeamRound.Calendar[plan.commandRound-1];
        string CareerResult{
            get{
                if(race.NeedsPit&&Player.stops==0)return "未履行规定进站    /    本站未通过";
                int n=TeamCareer.Count(gainedMarks);
                string progress=promoted?pilot.career.Champion?"生涯通关":"晋升 "+TeamRound.Titles[pilot.career.Grade]:
                    "本站目标  "+TeamCareer.Count(pilot.career.marks[plan.commandRound-1])+" / 3";
                return progress+(n==0?"    /    已记录本场成绩":"    + "+careerBonus.ToString("N0")+" Cr.  首次达成");
            }
        }
        void OpenCareer(){
            trainingOpen=false;
            Change(Page.Career,CareerFocus);
        }
        void ToggleTraining(){
            trainingOpen=!trainingOpen;
            // This subpage has its own focus graph. Don't copy only the back
            // button from a half-rendered frame and clamp focus to zero.
            elements.Clear();
            inputEntry=Time.frameCount;
            ResetUI(trainingOpen?1:9);
            controls.ResetNav();
        }
        void SelectChapter(int c){
            int first=c*TeamRound.PerChapter,up=pilot.career.Next;
            pilot.career.selected=up/TeamRound.PerChapter==c?up:first;
            selected=CareerFocus;
        }
        void OpenCareerGrid(){
            int id=pilot.career.selected;
            if(!pilot.career.Open(id)){Notice("先完成上一站和阶段晋级目标");return;}
            var r=CareerRace;
            elapsedToast=0;
            gridFrom=Page.Career;gridSeries=null;
            gridPlan=new WeekendPlan{course=r.venue,mode=r.Mode,grid=r.grid,laps=r.laps,level=r.difficulty,
                sky=r.weather,period=r.hour,directing=true,commandRound=id+1,startMode=r.rolling?1:0};
            gridCar=Tune.Copy();
            gridTyre=pilot.automaticWet?pilot.StartingTyre(GridRow,gridPlan.sky,gridCar.tyre):gridCar.tyre;
            gridEnergy=Model.All[gridCar.car].EnergyCapacity;
            gridSpecs=null;
            changeStamp=cycleStamp=interfaceClock;
            Change(Page.Grid);
        }
        void SettleTeamEvent(){
            int grade=pilot.career.Grade;
            careerBonus=pilot.career.Record(plan.commandRound-1,race,out gainedMarks);
            promoted=grade<pilot.career.Grade;
            pilot.credits+=careerBonus;
            award+=careerBonus;
        }
    }
}
