using System;
using System.Linq;
using System.Collections.Generic;
using SimGT;

static partial class Podium
{
    static int checks;
    static void Must(bool yes,string reason){if(!yes)throw new Exception(reason);checks++;}
    static void CheckEntryList(Road track){
        Session Race(bool open,Discipline mode=Discipline.Sprint,bool net=false,bool demo=false,Sky sky=Sky.Day,int id=65,int level=2){
            var tune=Setup.Factory(id);int dry=tune.tyre;
            tune.tyre=Weather.GridTyre(sky,dry);
            return new Session(track,tune,new Assists(),mode,sky,1,level,demo,entries:8,multiplayer:net,
                openGrid:open,preferredDry:dry);
        }
        int[] Cuts(Session s)=>s.field.Select(e=>e.car.spec.setup.powerCut).ToArray();
        var raw=Race(false);var club=Race(true);
        var cuts=Cuts(club);
        Must(cuts[0]==0&&cuts.Any(c=>c>0)&&cuts.All(c=>c>=0&&c<=22),"bounded garage power cut, player unchanged");
        foreach(var e in club.field){
            var other=raw.field[e.id];
            Must(e.name==other.name&&e.car.spec.setup.car==other.car.spec.setup.car,"identical roster");
            Must(e.car.Mass==other.car.Mass&&e.car.tyre==other.car.tyre&&e.car.spec.hp<=other.car.spec.hp,"legal build");
        }
        foreach(var sky in new[]{Sky.Day,Sky.Storm})foreach(int level in new[]{0,4})
            Must(cuts.SequenceEqual(Cuts(Race(true,Discipline.Endurance,sky:sky,level:level))),"wet and difficulty independent");
        Must(Cuts(raw).SequenceEqual(Cuts(Race(true,net:true)))&&Cuts(raw).SequenceEqual(Cuts(Race(true,demo:true))),"room and demo");
        Must(Cuts(raw).SequenceEqual(Cuts(Race(true,Discipline.Cup))),"special series");
        foreach(int id in new[]{2,3,61})
            Must(Cuts(Race(false,id:id)).SequenceEqual(Cuts(Race(true,id:id))),"normal-power entrants "+id);
        club.BriefDrivers(72);var skill=club.field.Select(e=>e.ai.skill).ToArray();
        for(int k=0;k<2400;k++)club.StepOnce(new Command{throttle=.27f});
        Must(cuts.SequenceEqual(Cuts(club))&&skill.SequenceEqual(club.field.Select(e=>e.ai.skill)),"no in-race changes");
    }
    static void Layout(){
        var track=Course("TC");
        CheckEntryList(track);
        Session Heat(int level,int position=5,int count=8,bool net=false,bool directing=true,Discipline mode=Discipline.Sprint){
            return new Session(track,Setup.Factory(2),new Assists(),mode,Sky.Day,1,level,entries:count,
                startPosition:position,directing:directing,multiplayer:net);
        }
        var duos=new HashSet<(int,int)>();
        var poles=new HashSet<int>();
        var layouts=new HashSet<string>();
        int[] Order(Session r)=>r.field.Skip(1).OrderBy(e=>e.startPosition).Select(e=>e.id).ToArray();
        void Grid(Session s){
            int j=0;
            foreach(var e in s.field.OrderBy(e=>e.startPosition)){
                int slot=j++;
                Must(e.startPosition==slot+1&&s.field[e.id]==e,"stable id and grid order");
                float station=s.rolling?-28-s.convoySpeed*Session.RollIn-slot*s.spacing:
                    track.GridLine-7-track.GridPitch*slot;
                Must(Math.Abs(e.car.s-station)<.002f&&e.started==(station>=0),"grid placement");
                Must(Math.Abs(e.car.d-(s.rolling?0:slot%2==0?-2.25f:2.25f))<.002f,"grid row");
            }
        }
        for(int n=2;n<=8;n++){
            float[] previous=new float[n];
            for(int k=0;k<Session.Levels;k++){
                var s=Heat(k,count:n);var net=Heat(k,count:n,net:true);
                var manual=Heat(k,1,n,directing:false);var order=Heat(k,n,n);
                s.BriefDrivers(72);net.BriefDrivers(72);manual.BriefDrivers(72);
                for(int i=0;i<n;i++)order.field[i].rank=n-i;
                order.BriefDrivers(72);s.BriefDrivers(41);
                Grid(s);Grid(manual);Grid(order);
                Must(s.player.startPosition==Math.Min(n,5)&&order.player.startPosition==n&&manual.player.startPosition==1,"requested slot");
                Must(Order(s).SequenceEqual(Order(manual))&&Order(s).SequenceEqual(Order(order)),"opponent order independent of player");
                Must(s.WeekendSeed==72&&s.player.ai.skill==1&&s.player.ai.Order==DriverOrder.Balance,"one shot");
                for(int i=0;i<n;i++){
                    var ai=s.field[i].ai;var b=net.field[i].ai;
                    Must(b.skill==Session.Ability(k,i)&&b.Reaction==0&&net.field[i].startPosition==0,"network");
                    Must(i==0||ai.skill>previous[i],"monotonic");
                    Must(ai.skill==order.field[i].ai.skill&&ai.skill==manual.field[i].ai.skill,"player choices");
                    Must(ai.BrakeBiasTime==b.BrakeBiasTime&&ai.ExitPatience==b.ExitPatience,"weekend");
                    previous[i]=ai.skill;
                }
            }
        }
        for(int seed=1;seed<=70;seed++){
            var s=Heat(2);s.BriefDrivers(seed);
            var by=s.field.Skip(1).OrderByDescending(i=>i.ai.RaceForm).ToArray();
            duos.Add((by[0].id,by[1].id));
            var official=Order(s);
            poles.Add(official[0]);layouts.Add(string.Concat(official));
            var r=new Session(track,Setup.Factory(2),new Assists(),Discipline.Sprint,Sky.Storm,1,2,entries:8,directing:true,rolling:true,interval:seed%3);
            r.BriefDrivers(seed);
            Grid(r);
            Must(official.SequenceEqual(Order(r)),"weather, starting method and position do not set form");
        }
        foreach(var m in new[]{Discipline.TimeTrial,Discipline.Free}){
            var s=Heat(3,mode:m);s.BriefDrivers(4);Must(s.WeekendSeed==0&&s.player.ai.CoachLevel<0,"solo");
        }
        var reserved=Heat(2);reserved.BriefDrivers(72,qualify:false);
        Must(Order(reserved).SequenceEqual(Enumerable.Range(1,7)),"fixed grid");
        Must(poles.Count>=3&&layouts.Count>=10&&duos.Count>=3,$"weekend variation {poles.Count}/{layouts.Count}/{duos.Count}");
        Console.WriteLine($"Brief tests {checks}, distinct top pairs {duos.Count} / 70 seeds, {poles.Count} pole winners and {layouts.Count} grids.");
    }
}
