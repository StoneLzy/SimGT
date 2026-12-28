using System;
using System.Linq;
using SimGT;
partial class Probe
{
    static void CareerLab(){
        passed=failed=0;
        var tc=Course("TC");var stock=Setup.Factory(5);
        var log=new TeamBook();
        Session New(bool directing=true,bool rolling=false,int cars=2,bool demo=false,Discipline mode=Discipline.Sprint)=>
            new Session(tc,stock.Copy(),new Assists(),mode,Sky.Day,1,2,demo,cars,directing:directing,rolling:rolling,academy:log);
        Check(New(false).learning!=null&&New(false).Order(DriverOrder.Push)==false,"human event can be observed, never remote controlled");
        Check(New(true,false,1).learning==null&&New(demo:true).learning==null&&New(mode:Discipline.TimeTrial).learning==null,
            "no training in trials, demos or solo runs");
        Check(!log.Settle(New())&&!log.Settle(null),"retirement is not a result");
        var damaged=new TeamBook{drivers=new[]{new DriverHistory{xp=-99,starts=-1,passes=int.MaxValue,observations=-99,podiums=5,rounds=12}}};
        damaged.Validate();
        Check(damaged.drivers.Length==8&&damaged.Gained(0)==0&&damaged.drivers[0].rounds==0&&damaged.drivers[0].podiums==0,"upgrade and repair legacy data");
        damaged.drivers=null;damaged.Validate();
        for(int id=0;id<8;id++){
            int baseline=Session.DriverLevel(id);
            Check(damaged.Level(id)==baseline,"base driver "+id);
            damaged.drivers[id].xp=int.MaxValue;damaged.Validate();
            Check(damaged.Level(id)==99&&damaged.Gained(id)==99-baseline,"bounded growth "+id);
            for(int k=0;k<5;k++)
                Check(Session.Ability(k,id,damaged.Gained(id))>Session.Ability(k,id),"ability reflected "+id+"/"+k);
        }
        var race=New();
        var me=race.player;var b=race.field[1];
        me.started=b.started=true;
        void Line(float lead,int steps=1){
            for(int i=0;i<steps;i++){
                me.car.Reset(302+lead,2,33);
                b.car.Reset(302,-2,32);
                race.ticks+=20;
                race.learning.Sample(race);
            }
        }
        Line(-9,22);Line(-.3f,3);Line(8,7);
        Check(race.CleanPasses==0,"no unstable lead");
        Line(8);
        Check(race.CleanPasses==1&&race.learning.LastPassed(0)==1,"clear pass after sustained advantage");
        Line(-9,9);Line(9,9);
        Check(race.CleanPasses==1&&race.learning.results[1].passes==1,"alternation cannot farm a rival twice per lap");
        me.completed++;
        Line(-9,9);me.contacts++;Line(9,26);
        Check(race.CleanPasses==1,"collision block");
        Line(-8,10);b.service=Service.Entry;Line(8,10);b.service=Service.None;Line(8,25);
        Check(race.CleanPasses==1,"pit stop not a pass");
        Line(-8,10);Line(9,10);Check(race.CleanPasses==2,"next lap eligible");
        var wall=New(rolling:true,cars:8);
        Check(wall.PreferSide(-1)&&wall.Order(DriverOrder.Save)&&wall.Order(DriverOrder.Attack)&&wall.PaceOrder==DriverOrder.Save,
            "tactics remember baseline");
        Check(!wall.PreferSide(-2)&&wall.PassSide==-1&&wall.MarkedDriver>0,"safe side and preselected opponent");
        for(int i=0;i<240;i++)wall.StepOnce(default);
        Check(wall.Forming&&wall.CallRemaining==32,"formation does not waste a call");
        for(int i=0;i<240*55;i++)wall.StepOnce(default);
        Check(!wall.Tactical&&wall.player.ai.Order==DriverOrder.Save&&wall.LastCall!=CallOutcome.None,"return to baseline");
        Check(wall.Order(DriverOrder.Push)&&wall.Order(DriverOrder.Defend)&&wall.CallRemaining==23,"temporary defence");
        Check(wall.Order(DriverOrder.Balance)&&!wall.Tactical&&wall.PaceOrder==DriverOrder.Balance,"direct cancel");
        Console.WriteLine("Running a four-round championship with the same roster");
        int totalPasses=0;
        string[] courses={"TC","FJ","RB","DY"};
        for(int round=0;round<4;round++){
            var track=Course(courses[round]);
            var r=new Session(track,stock.Copy(),new Assists(),Discipline.Cup,round==2?Sky.Rain:Sky.Day,1,2,
                false,8,championship:0,directing:true,rolling:round%2==1,academy:log);
            r.BriefDrivers(900+round);
            r.PreferSide(round%3-1);
            var levels=r.field.Select(e=>e.level).ToArray();
            Check(r.field.All(e=>e.level==log.Level(e.id))&&r.field.Length==8,"earned levels carried into round "+round);
            for(int j=0;j<180;j++)r.Stage(0,1f/60);
            r.Order(DriverOrder.Push);r.Order(DriverOrder.Attack);
            while(!r.Classified&&r.time<420){
                if(r.ticks==240*34)r.Order(DriverOrder.Defend);
                if(r.ticks==240*59)r.Order(DriverOrder.Balance);
                r.StepOnce(default);
            }
            Check(r.Classified&&r.field.All(e=>e.done),"race completion "+round);
            Check(r.field.All(e=>e.level==levels[e.id]),"levels fixed during race");
            Check(!new TeamBook().Settle(r)&&log.Settle(r,round==3)&&!log.Settle(r,true),"only one settlement "+round);
            foreach(var e in r.field){
                var gain=r.learning.results[e.id];totalPasses+=gain.passes;
                Check(log.drivers[e.id].rounds==round+1&&log.drivers[e.id].starts==round+1&&gain.before==e.level&&
                    gain.after==log.Level(e.id)&&gain.points>=28+(round==3?22:0)&&gain.clean<=1,"earnings "+round+"/"+e.id);
            }
            Console.WriteLine($"{courses[round]} P{r.player.rank}  passes {r.CleanPasses}  field {r.learning.results.Sum(e=>e.passes)}  XP {log.drivers[0].xp}  levels {string.Join(",",r.field.Select(e=>log.Level(e.id)))}");
        }
        Check(totalPasses>0&&log.drivers.Sum(d=>d.passes)==totalPasses,"live overtake credit");
        Check(log.drivers.All(d=>d.xp>=134&&d.rounds==4)&&log.Gained(0)>0,"player and rivals progress");
        var manual=New(false);
        foreach(var e in manual.field){
            e.car.Reset(tc.length-3,e.id==0?2:-2,21);e.started=true;e.sector=2;
        }
        for(int i=0;i<240&&!manual.Classified;i++)manual.StepOnce(default);
        int wins=log.drivers[0].podiums;
        Check(manual.Classified&&log.Settle(manual)&&log.drivers[0].observations==1&&
            log.drivers[0].starts==4&&log.drivers[0].podiums==wins,"observation independent of driver races");
        Complete();
    }
}
