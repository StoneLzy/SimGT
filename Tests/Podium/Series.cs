using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using SimGT;

static partial class Podium {
    static void Seasons(){
        static void Need(bool pass,string why){if(!pass)throw new Exception(why);}
        var pro=File.ReadAllBytes("Assets/Resources/School/ProLines.bytes");
        foreach(var cup in new[]{0,1,3,8}){
            var plan=new Series{cup=cup,car=cup==0?2:Championship.Get(cup).models[1],level=2,startPosition=4,startMode=cup%2,directing=true};
            var ledger=new int[8];
            var team=new TeamBook();var expected=EntryList.Roster(plan.car,cup,plan.Count);var layouts=new HashSet<string>();
            for(int i=0;i<4;i++){
                var opts=plan.Plan();
                var code=Tracks.Code[opts.course];
                var road=Course(code);
                Need(road.LoadProLine(pro)&&road.LoadGhostPace(File.ReadAllBytes($"Assets/Resources/School/{code}.bytes")),"course");
                var t=Setup.Factory(plan.car);int dry=t.tyre;
                t.tyre=Weather.GridTyre(opts.sky,dry);
                var s=new Session(road,t,new Assists(),opts.mode,opts.sky,opts.laps,opts.level,false,opts.Count,opts.TimeOfDay,cup,dry,
                    directing:opts.directing,rolling:opts.startMode>0,interval:Session.SpacingChoice(opts.startMode),academy:team,startPosition:opts.startPosition);
                s.BriefDrivers(919+i+cup*4);
                Need(s.player.startPosition==plan.startPosition&&s.field.Length==expected.Length,"player order");
                var grid=s.field.OrderBy(e=>e.startPosition);
                Need(grid.Select(e=>e.startPosition).SequenceEqual(Enumerable.Range(1,s.field.Length)),"distinct slots");
                string layout=string.Concat(grid.Select(e=>e.id));layouts.Add(layout);
                for(int j=0;j<s.field.Length;j++){
                    var e=s.field[j];
                    Need(e.id==j&&e.name==Session.DriverName(j)&&e.car.spec.setup.car==expected[j]&&e.level==team.Level(j),"identity, car and growth");
                }
                for(int j=0;j<180;j++)s.Stage(.85f,1f/60);
                while(!s.Classified&&s.time<Tracks.LapWindow(road.length)*s.laps+300)s.StepOnce(default);
                Need(s.Classified&&s.field.All(e=>e.done),"finish");
                Need(team.Settle(s),"growth");
                plan.Score(s);
                foreach(var e in s.field)ledger[e.id]+=Series.Table[e.rank-1];
                Need(ledger.SequenceEqual(plan.points)&&plan.history[i]==s.player.rank&&plan.round==i+1,"identity scoring");
                Console.WriteLine($"C{cup}/{i+1} {code} {layout} -> "+string.Concat(s.field.OrderBy(e=>e.rank).Select(e=>e.id))+
                    $"  P{s.player.rank} ({s.field.Sum(e=>e.contacts)/2} contacts, {s.field.Sum(e=>e.car.wallHits)} walls, {s.field.Sum(e=>e.resets)} resets) "+string.Join(",",ledger));
            }
            Need(layouts.Count>1,"initial order variety");
        }
        Console.WriteLine("Series passed all 16 rounds.");
    }
}
