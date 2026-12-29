using System;
using System.IO;
using System.Linq;
using SimGT;

partial class Probe
{
    // Rotate all eight grid slots and freeze car, tyres, weather, fuel,
    // difficulty and order. Driver zero is a B-spec reference and excluded
    // from the comparative statistics. Ordinary timing decides all places.
    static void LevelTest(string[] args){
        string[] tracks=(args.Length>1?args[1]:"TC,FJ,LS,RB,PI,TK,DY").Split(',');
        int laps=args.Length>2?int.Parse(args[2]):1;
        int repeats=args.Length>3?int.Parse(args[3]):1;
        var wins=new int[8];var podiums=new int[8];var ranks=new int[8];var attacks=new int[8];
        var covers=new int[8];var completed=new int[8];var contact=new int[8];var gains=new int[8];
        var runs=0;int resets=0;
        foreach(string track in tracks){
            var road=Course(track);
            if(!road.LoadGhostPace(File.ReadAllBytes($"Assets/Resources/School/{track}.bytes")))throw new Exception("data "+track);
            for(int r=0;r<8*repeats;r++){
                var setup=Setup.Factory(2);
                var s=new Session(road,setup,new Assists(),Discipline.Sprint,Sky.Day,laps,2,entries:8,directing:true);
                int[] positions=new int[8];
                var grid=s.field;
                for(int i=0;i<8;i++){
                    int slot=(r+i)%8;positions[i]=slot+1;
                    var m=grid[i];
                    if(i!=0){
                        var car=new Vehicle(road,setup.Copy(),new Assists{stability=3,tc=3},0);
                        grid[i]=m=new Entrant(i,m.name,car,Session.Ability(2,i)){followGrid=true};
                    }
                    m.rank=m.startPosition=slot+1;
                    m.car.Reset(road.GridLine-7-road.GridPitch*slot,slot%2==0?-2.25f:2.25f,0);
                    m.started=m.car.s>=0;
                    if(m.level!=Session.DriverLevel(i)||m.car.spec.hp!=s.player.car.spec.hp)throw new Exception("mismatched field");
                    for(int d=0;d<Session.Levels;d++){
                        if(d>0&&i>0&&Session.Ability(d,i)<=Session.Ability(d-1,i))throw new Exception("difficulty");
                        for(int j=1;j<i;j++)if(Session.DriverLevel(j)<m.level!=(Session.Ability(d,j)<Session.Ability(d,i)))
                            throw new Exception("skill order");
                    }
                }
                s.BriefDrivers(1+r,qualify:false);
                for(int step=0;step<180;step++)s.Stage(.86f,1f/60);
                int[] side=new int[64];
                for(int t=0;t<240*1100*laps&&!s.Classified;t++){
                    if(s.Ended)s.Classify(1);else s.StepOnce(default);
                    if(t%48!=0||s.time<2)continue;
                    for(int i=1;i<8;i++)for(int j=0;j<i;j++){
                        if(grid[i].done||grid[j].done)continue;
                        float delta=grid[i].car.s-grid[j].car.s;
                        if(Math.Abs(delta)<=5)continue;
                        int k=8*i+j,leader=delta>0?i:j;
                        if(side[k]!=0&&side[k]!=leader+1)completed[leader]++;
                        side[k]=leader+1;
                    }
                }
                if(!s.Classified)throw new Exception("unclassified "+track+" r"+r+" "+string.Join(", ",grid.Select(x=>$"{x.id}:{x.car.s:F0} started={x.started} done={x.done}")));
                runs++;
                for(int i=0;i<8;i++){
                    var m=grid[i];
                    ranks[i]+=m.rank;
                    if(m.rank==1)wins[i]++;
                    if(m.rank<=3)podiums[i]++;
                    gains[i]+=positions[i]-m.rank;
                    attacks[i]+=m.ai.Attempts;covers[i]+=m.ai.Covers;
                    resets+=m.resets;contact[i]+=m.contacts;
                }
            }
            Console.WriteLine("LEVEL ran "+track+" "+runs+" heats");
        }
        var ids=Enumerable.Range(1,7).OrderBy(i=>Session.DriverLevel(i)).ToArray();
        foreach(int i in ids)Console.WriteLine($"{Session.DriverName(i),10}  Lv.{Session.DriverLevel(i)}  rank {(float)ranks[i]/runs:F2}   wins {wins[i]}  podium {podiums[i]}/{runs}  attempts {attacks[i]}  overtakes {completed[i]}  covers {covers[i]}  gains {gains[i]}  contact {contact[i]}");
        int Compare(int[] a)=>ids.Skip(4).Sum(i=>a[i])-ids.Take(3).Sum(i=>a[i]);
        if(Compare(ranks)>=0||Compare(podiums)<=0||Compare(completed)<=0||resets>0)throw new Exception("grade performance, resets="+resets);
        Console.WriteLine("LEVEL PASS "+runs+" contests");
    }
}
