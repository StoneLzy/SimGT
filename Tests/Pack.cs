using System;
using System.IO;
using SimGT;
using System.Linq;
using System.Threading.Tasks;
partial class Probe
{
    static void Pack(string[] args)
    {
        int laps=args.Length>1?int.Parse(args[1]):1;
        Parallel.For(0,2*Model.All.Length,new ParallelOptions{MaxDegreeOfParallelism=4},i=>{
            var road=Course(i<Model.All.Length?"TC":"LS");
            var tune=Setup.Factory(i%Model.All.Length);
            if(i%2==1)tune.tyre=4;
            var session=new Session(road,tune,new Assists(),laps>=4?Discipline.Endurance:Discipline.Sprint,i%2==0?Sky.Day:Sky.Rain,laps,1,true);
            var player=session.player;
            float pit=0,merge=0;
            for(int k=0;k<180;k++)session.Stage(1,1/60f);
            using var log=new StreamWriter($".work/logs/Pack-{road.code}-{i%Model.All.Length}.csv");
            for(int j=0;j<240*230*laps&&!session.Ended;j++){
                session.StepOnce(default);
                foreach(var x in session.field)if(x.Guided||x.cooldown>0){
                    foreach(var y in session.field)if(x!=y&&!y.done&&(x.car.position-y.car.position).Sq<44){
                        float overlap=Contacts.Overlap(x.car,y.car);
                        if(y.Guided&&x.Guided)pit=Math.Max(pit,overlap);
                        else merge=Math.Max(merge,overlap);
                    }
                }
                if(j%24==0){
                    log.Write(session.time.ToString("F1"));
                    foreach(var e in session.field)log.Write($",{e.car.s:F2},{e.car.d:F2},{e.car.Kmh:F1},{e.car.wallHits},{e.contacts},{e.service}");
                    log.WriteLine();
                }
            }
            session.Classify(240*211);
            var all=session.field;
            Console.WriteLine($"{road.code}-{i%Model.All.Length} {session.time:F1}s P{player.rank} {player.completed} laps, impacts {all.Sum(e=>e.car.wallHits)}, contacts {all.Sum(e=>e.contacts)/2}, stops {all.Sum(e=>e.stops)}, pen {all.Sum(e=>e.penalty)}, pit {pit:F3}m merge {merge:F3}m reset {all.Sum(e=>e.resets)} DNF {all.Count(e=>!e.done)}");
        });
    }
}
