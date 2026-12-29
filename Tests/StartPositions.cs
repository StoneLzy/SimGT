using System;
using System.IO;
using System.Linq;
using SimGT;
partial class Probe
{
    static void PositionChecks()
    {
        var r=Course("FJ");
        var tune=Setup.Factory(2);
        bool[] states={false,true};
        int cases=0;
        foreach(int n in new[]{2,3,4,5,6,7,8})
        foreach(var mode in new[]{Discipline.Sprint,Discipline.Endurance,Discipline.Cup})
        foreach(bool manager in states)
        foreach(int style in new[]{0,1,2,3})
        for(int p=0;p<=n+1;p++){
            var s=new Session(r,tune.Copy(),new Assists(),mode,Sky.Day,1,4,entries:n,directing:manager,
                rolling:style!=0,interval:Session.SpacingChoice(style),startPosition:p);
            int selected=p==0?Math.Min(5,n):Math.Min(n,p);
            Check(s.field.Length==n&&s.player==s.field[0]&&s.player.startPosition==selected&&s.directing==manager,
                $"identity {n}/{mode}/{p}/{style}/{manager}");
            int id=0,expectedBox=1;
            foreach(var e in s.field.OrderBy(e=>e.startPosition)){
                int place=e.startPosition;
                Check(place==expectedBox++&&place==e.rank&&e.id==(place==selected?0:++id)&&s.field[e.id]==e,"identity order by occupied slot");
                float expected=style==0?r.GridLine-7-r.GridPitch*(place-1):-28-s.convoySpeed*Session.RollIn-(place-1)*s.spacing;
                Check(Math.Abs(e.car.s-expected)<.002f,"station P"+place);
                Check(Math.Abs(e.car.d-(style!=0?0:(place&1)==1?-2.25f:2.25f))<.002f,"row P"+place);
            }
            if(n==8&&mode==Discipline.Sprint&&p>=1&&p<=n){
                for(int i=0;i<180;i++)s.Stage(.85f,1f/60f);
                if(style!=0){
                    var e=s.field.First(x=>x.startPosition==1);
                    e.rank=8; // standings are output, never the formation control target
                    while(s.Forming)s.StepOnce(default);
                    Check(s.field.All(x=>Math.Abs(-28-(x.startPosition-1)*s.spacing-x.car.s)<2.7f),"green formation");
                }
                for(int i=0;i<240*3;i++)s.StepOnce(new Command{throttle=1,autoDriver=true});
                Check(s.field.All(x=>x.contacts+x.resets+x.car.wallHits==0),"first three seconds P"+p);
            }
            cases++;
        }
        foreach(var mode in new[]{Discipline.Free,Discipline.TimeTrial}){
            var s=new Session(r,tune.Copy(),new Assists(),mode,Sky.Day,1,2,startPosition:8);
            Check(s.field.Length==1&&s.player.rank==1,"single-car mode");
        }
        foreach(bool net in states){
            var s=new Session(r,tune,new Assists(),Discipline.Sprint,Sky.Day,1,4,demo:!net,multiplayer:net,startPosition:1);
            Check(s.player.rank==5,"do not override host or demo grid");
        }
        Console.WriteLine("GRID POSITIONS PASS "+cases+" grid permutations + 64 physical starts");
    }
    // Same car, factory parts, fuel and dry/wet tyre choice, including the
    // independent B-spec reference in the player's car. The classification
    // is measured, not asserted: the driver can lose or gain places.
    static void EqualGrid(string[] args){
        var levels=Array.ConvertAll((args.Length>3?args[3]:"0,1,2,3,4").Split(','),int.Parse);
        var skies=Array.ConvertAll((args.Length>4?args[4]:"Day").Split(','),Enum.Parse<Sky>);
        int laps=args.Length>5?int.Parse(args[5]):2;
        Console.WriteLine("track,model,sky,level,player,win,place,best,driver,contacts,walls,resets,off,attempts,covers,gains");
        foreach(string code in (args.Length>1?args[1]:"TC,FJ,LS,RB,PI,TK").Split(',')){
            var road=Course(code);
            Check(road.LoadProLine(File.ReadAllBytes("Assets/Resources/School/ProLines.bytes")),"pro "+code);
            Check(road.LoadGhostPace(File.ReadAllBytes($"Assets/Resources/School/{code}.bytes")),"pace "+code);
            foreach(int model in Array.ConvertAll((args.Length>2?args[2]:"2").Split(','),int.Parse))
            foreach(Sky sky in skies)foreach(int level in levels){
                var tune=Setup.Factory(model);tune.tyre=Weather.GridTyre(sky,tune.tyre);
                var s=new Session(road,tune,new Assists(),Discipline.Sprint,sky,laps,level,entries:8,directing:true);
                var grid=s.field;
                for(int i=1;i<grid.Length;i++){
                    var old=grid[i];var v=old.car;
                    var car=new Vehicle(road,tune.Copy(),new Assists{stability=3,tc=3},v.rain){paths=s.paths,flood=v.flood};
                    car.Reset(v.s,v.d);
                    grid[i]=new Entrant(i,old.name,car,Session.Ability(level,i)){
                        rank=old.rank,startPosition=old.rank,followGrid=true,started=old.started,drySet=tune.tyre
                    };
                    Check(car.spec.hp==s.player.car.spec.hp&&car.tyre==s.player.car.tyre&&car.Mass==s.player.car.Mass&&
                          car.spec.Friction(car.tyre,0)==s.player.car.spec.Friction(car.tyre,0)&&
                          car.spec.Friction(car.tyre,1)==s.player.car.spec.Friction(car.tyre,1)&&car.spec.braking==s.player.car.spec.braking&&
                          car.spec.clA==s.player.car.spec.clA&&car.spec.cdA==s.player.car.spec.cdA,"identical field");
                }
                s.BriefDrivers(72);
                for(int i=0;i<180;i++)s.Stage(.85f,1f/60);
                for(int t=0;t<240*650*laps&&!s.Classified;t++)s.StepOnce(default);
                Check(s.Classified,"missing finish "+code);
                var winner=grid.First(e=>e.rank==1);
                var fast=grid.Where(e=>e.id!=0).OrderBy(e=>e.finish).First();
                Console.WriteLine(FormattableString.Invariant($"{code},{model},{sky},{level},{s.player.finish:F2},{winner.finish:F2},{s.player.rank},{fast.finish:F2},{fast.id},{grid.Sum(e=>e.contacts)/2},{grid.Sum(e=>e.car.wallHits)},{grid.Sum(e=>e.resets)},{grid.Sum(e=>e.car.offTime):F2},{grid.Sum(e=>e.ai.Attempts)},{grid.Sum(e=>e.ai.Covers)},{grid.Sum(e=>Math.Max(0,e.startPosition-e.rank))}"));
            }
        }
    }
}
