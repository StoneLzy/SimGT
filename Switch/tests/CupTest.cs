using System;
using System.IO;
using SimGT;

// Exercise the production session, menus and on-disk reload rather than
// supplying fake points to the cumulative standings.
internal static class CupTest
{
    static void Check(bool ok,string reason){
        if(!ok)throw new Exception(reason);
    }
    static Weekend Start(DriverBook book,Series s){
        var p=s.Plan();
        book.BeginCup(s);
        return new Weekend(Drive.Course(p.course,true),s.car,false,4,p.Length,
            book.Prepared(s),book.EntryStock(s),p,tyre:book.AutoTyre(s,p.sky),
            cup:s.cup,team:book.Team,round:s.round,serial:book.Briefing());
    }
    // Like Tests/Directing.cs, cross the line through the pit lane.
    // On the two long Eifel routes the second car can take over 495 s.
    // Keep the finish immutable throughout the actual NX classification loop.
    static void CheckLongFinish(string code){
        var road=Drive.Course(Array.IndexOf(Tracks.Code,code));
        var game=new Weekend(road,5,false,1,1,options:new WeekendPlan{level=2,grid=2});
        var run=game.Run;
        var e=run.player;
        e.sector=2;e.started=true;
        int gate=road.entryOpen;
        while(gate<road.entryDivider && !road.InPitMouth(gate,road.At(gate).lane,road.At(gate)))gate++;
        gate++;
        e.car.Reset(road.length+gate,road.At(gate).lane,21);
        run.StepOnce(default);
        Check(e.CanChooseTyres,code+" natural pit entry");
        run.Supply(false);
        while(!run.Ended && run.time<102)run.StepOnce(default);
        Check(run.Ended && e.flagPlace==1 && e.completed==1 && e.previous==Invalid.Service,code+" pit finish");
        float finish=e.finish;
        for(int steps=0;!run.Classified && steps<240*Tracks.LapWindow(road.length);steps+=12){
            game.Update(1,1f/60,default);
            Check(e.completed==1 && e.finish==finish,code+" changed final time");
        }
        Check(run.Classified && run.Pending==0 && run.Finishers==2,code+" incomplete classification");
        Console.WriteLine($"Pit finish {code} lead {finish:F3} last {run.field[1].finish:F3}");
    }
    internal static void CheckCups(int id,string a,string b){
        CheckLongFinish("NN");CheckLongFinish("NE");
        var book=new DriverBook(id);
        int count=Championship.All.Length;
        for(int i=0;i<count;i++){
            book.SelectCup(i);
            var menu=new CupMenu(book,3,0,0,true);
            var season=menu.Prepare();
            Check(season.cup==i && season.Group.Allows(season.car),"Ineligible cup car");
            var run=Start(book,season).Run;
            Check(run.mode==Discipline.Cup && run.cup==i && run.directing && run.field.Length==season.Count,
                  "Invalid championship roster");
            for(int j=0;j<4;j++){
                var p=season.Round(j);
                Check(p.course>=0 && p.course<Tracks.Count && p.Length>0,"Season schedule");
            }
        }
        book.SelectCup(1);
        var loan=new CupMenu(book,3,0,0,true).Prepare();
        Check(book.Copies(loan.car)==0 && loan.car!=id,"Cup should support a loan");
        var trial=Start(book,loan);
        trial.Order(true,false,false,true);
        Check(trial.Run.PaceOrder==DriverOrder.Push && trial.Run.PassSide==-1,"B-Spec pace and side");
        trial.Order(false,true,false,false);
        Check(trial.Run.player.ai.Order==DriverOrder.Attack,"Attack order");
        trial.Order(false,false,true,false);
        Check(trial.Run.player.ai.Order==DriverOrder.Defend,"Defend order");
        for(int i=0;i<120;i++)trial.Update(1,SMath.MaxFrame,default);
        book.Observe(trial.Run);book.Checkpoint();
        Check(book.Tour.round==0 && book.Selected==id && book.Balance==175000 && book.Team.drivers[0].xp==0,
            "Abandonment or loan changed records");
        int score=0;
        long balance=175000;
        for(int i=0;i<4;i++){
            book=new DriverBook(id);
            book.SelectCup(0);
            var season=new CupMenu(book,3,0,0,true).Prepare();
            Check(season.round==i && season.points[0]==score,"Lost previous cup round");
            var game=Start(book,season);
            var race=game.Run;
            while(!race.Classified && race.ticks<240*1800){
                game.Update(1,SMath.MaxFrame,default);
                book.Observe(race);
            }
            Check(race.Classified && race.Finishers==race.field.Length,"Cup race did not finish");
            int rank=race.player.rank;
            score+=Series.Table[rank-1];
            var p=season.Round(i);
            balance+=ShowroomStock.Prize(p,rank,race.player.contacts==0 && race.player.resets==0);
            book.Observe(race);
            Check(book.Balance==balance && book.Tour.round==i+1 && book.Tour.history[i]==rank &&
                  book.Tour.points[0]==score,"Duplicate or missing payout");
            var reload=new DriverBook(id);
            var driver=reload.Team.drivers[0];
            Check(reload.State==0 && reload.Tour.round==i+1 && reload.Tour.points[0]==score &&
                  reload.Balance==balance && driver.starts==i+1 && driver.rounds==i+1 && driver.xp>0 &&
                  reload.Races==0 && reload.CleanLaps==0 && reload.Victories==0,"Lost season or incorrect player history");
            Console.WriteLine($"Cup {i+1} {race.road.code} P{rank} {race.player.finish:F3} {score} PTS {balance} CR {driver.xp} XP");
            if(i==0){
                var other=new DriverBook(id);
                other.SelectCup(1);
                Check(other.Tour.round==0 && !other.ResetCup(),"Cross-cup reset");
                other.SelectCup(0);
                var abandoned=new CupMenu(other,0,1,1,false).Prepare();
                Start(other,abandoned);
                Check(abandoned.level==3 && abandoned.directing && abandoned.round==1 && abandoned!=other.Tour,
                      "Abandoned race must not change stored progress");
                string newest=File.Exists(b)?b:a;
                byte[] before=File.ReadAllBytes(newest);
                Check(other.ResetCup() && new DriverBook(id).Tour.round==0,"Cup reset");
                // Restore the pre-reset test directory for the rest of the season.
                File.Delete(a);File.Delete(b);File.WriteAllBytes(newest,before);
            }
        }
        book=new DriverBook(id);
        Check(book.Trophy==book.Tour.Position(0) && book.Titles==(book.Trophy==1?1:0),"Championship result");
        Check(book.Team.Available>0 && book.Train(0) && new DriverBook(id).Team.training[0]==1,"Saved team training");
        File.Delete(a);File.Delete(b);
        book=new DriverBook(id);
        Check(book.Buy(1) && book.Buy(1),"Purchase two copies");
        var edit=book.OpenWorkshop();edit.Switch(1);
        Check(edit.Store(),"Activate slot B");
        var entry=new CupMenu(book,2,1,2,false).Prepare();
        Check(entry.vin==1 && entry.slot==1 && entry.car==1 && !entry.directing,"Lost VIN or setup");
        var manual=Start(book,entry).Run;
        Check(!manual.ComputerDriver && manual.rolling && manual.player.startPosition==2,"Manual rolling cup");
        Console.WriteLine($"Cups OK. {count} grids, 4 race reloads, B-Spec, training, loan, reset, VIN and slot.");
    }
}
