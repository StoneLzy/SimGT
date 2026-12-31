using System;
using SimGT;

// Check the actual NX progression across restarts. This runs in the host
// test profile. No grants or pre-filled unlock bits are used.
internal static class CareerTest
{
    static void Check(bool condition,string message){
        if(!condition)throw new InvalidOperationException(message);
    }
    static void DriveRound(int id,int stage,bool repeat=false){
        var profile=new DriverBook(id);
        var career=profile.Career;
        var rule=TeamRound.Calendar[stage];
        int grade=career.Grade,prior=career.marks[stage],before=profile.Team.drivers[0].starts;
        long credits=profile.Balance;
        Check(profile.State==0 && career.Open(stage),"Career locked "+stage+" grade "+grade);
        var plan=WeekendPlan.ForCommand(stage);
        profile.BeginCommand(plan);
        int sequence=profile.Briefing();
        var race=new Weekend(Drive.Course(plan.course,true),profile.Selected,false,5,plan.Length,
            profile.Tune,profile.Tyres,plan,tyre:profile.StartingTyre(plan.sky),
            team:profile.Team,serial:sequence);
        var s=race.Run;
        Check(s.WeekendSeed==sequence && s.directing && !s.demo && s.mode==rule.Mode &&
              s.field.Length==rule.grid && s.rolling==rule.rolling && s.road.code==Tracks.Code[rule.venue] &&
              s.sky==rule.weather && s.period==plan.TimeOfDay && s.difficulty==rule.difficulty,"Career grid");
        Check(career.Record(stage,s,out _)==0,"Premature award");
        s.Order(rule.task==TeamObjective.Save?DriverOrder.Save:stage>=12?DriverOrder.Hard:DriverOrder.Push);
        float decision=0;
        while(!s.Classified && s.time<1800){
            if(s.CanCall && s.player.started && !s.Forming){
                if(rule.task==TeamObjective.Save && s.SavingSeconds>=rule.goal && s.PaceOrder==DriverOrder.Save)
                    s.Order(DriverOrder.Push);
                if(!s.Tactical && s.time>=decision && s.time>=5 &&
                   ((rule.task!=TeamObjective.Save && rule.task!=TeamObjective.Push)||rule.Progress(s)>=rule.goal)){
                    s.Order(s.player.rank>1?DriverOrder.Attack:DriverOrder.Defend);
                    decision=s.time+9;
                }
                if(s.NeedsPit && s.player.stops==0 && s.player.completed==1 && s.player.service==Service.None)
                    race.Service(true,false);
            }
            race.Update(1,SMath.MaxFrame,default);
            profile.Observe(s);
        }
        Check(s.Classified && s.player.done && (!s.NeedsPit || s.player.stops>0),"Career finish "+stage);
        int earned=rule.Marks(s)&~prior;
        int paid=TeamCareer.Count(earned)*TeamCareer.Bonus(stage)+(career.Grade>grade?(grade+1)*5000:0);
        int basePay=ShowroomStock.Prize(plan,s.player.rank,s.player.contacts==0 && s.player.resets==0);
        profile.Observe(s);
        Check(profile.CareerBonus==paid && profile.MarksGained==earned && profile.Award==paid+basePay &&
              profile.Balance==credits+paid+basePay && career.Record(stage,s,out _)==0,
              "Career bonus applied more than once");
        var again=new DriverBook(id);
        Check(again.State==0 && again.Career.marks[stage]==(prior|earned) && again.Career.best[stage]==career.best[stage] &&
              again.Career.selected==career.Next && again.Balance==profile.Balance && again.RaceSerial==sequence &&
              again.Team.drivers[0].starts==before+1 && again.Races==0 && again.Tour.round==0,"Bad career reload");
        Check(!repeat || paid==0,"Rewarded completed goals again");
        Console.WriteLine($"Team {stage+1} {s.road.code} P{s.player.rank} {s.player.finish:F3} marks {again.Career.marks[stage]} bonus {paid} grade {again.Career.Grade} seed {sequence}");
    }
    internal static void Run(int id){
        var data=new DriverBook(id);
        Check(data.Career.Next==0 && !data.Career.Open(1),"Missing rookie locks");
        bool locked=false;
        try {data.BeginCommand(WeekendPlan.ForCommand(1));}catch(InvalidOperationException){locked=true;}
        Check(locked,"Ignored rookie locks");
        for(int i=0;i<TeamRound.Calendar.Length;i++)DriveRound(id,i);
        data=new DriverBook(id);
        Check(data.Career.Champion && data.Career.Completed==TeamRound.Calendar.Length,"Final grade");
        DriveRound(id,0,true);
        Console.WriteLine($"Command career OK. {data.Career.Completed} events, {data.Career.Points} goals, grade {data.Career.Grade}, no repeat bonus.");
    }
}
