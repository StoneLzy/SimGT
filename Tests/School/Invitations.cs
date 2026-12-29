using System;
using System.Linq;
using System.IO;
using SimGT;
using static System.MathF;

static partial class SchoolProbe
{
    static void Invitations(string mode,int selected)
    {
        if(mode!=""&&mode!="race"&&mode!="all")throw new ArgumentException("invites [race|all] [cup ID]");
        // Cup IDs and driver positions are part of a saved season's identity.
        var original=new[]{"CLUB SERIES","CITY COMPACT","HERITAGE","STREET PERFORMANCE",
            "JAPAN SPORT","SPORTS CAR","EUROPEAN TOUR","GRAND TOURING","WORLD RACING",
            "HILL CIRCUITS","LITTLE GIANTS","JAPAN COUPES","TOURING MASTERS"};
        for(int i=0;i<original.Length;i++){
            var g=Championship.Get(i);
            Must(!g.Invitation&&g.category==original[i],"historical season id "+i);
        }
        Must(GTClasses.Name("MaseratiGT3")=="GT2"&&GTClasses.Name("SupraGT300")=="GT300"&&
            GTClasses.Name("CorvetteGT3")=="GTD PRO"&&GTClasses.Name("GT3RS")=="ROAD"&&
            GTClasses.Name("M3Comp")=="ROAD"&&GTClasses.Name("LMS")=="GT3","category identities");
        int checks=0,starts=0,races=0,contacts=0,walls=0,resets=0;
        var all=Model.All;
        for(int player=0;player<all.Length;player++){
            var roster=EntryList.Roster(player,0,8);
            bool race=all[player].Competition;
            Must(roster[0]==player&&roster.Distinct().Count()==8,"duplicate free grid");
            int comparable=all.Count(m=>m.Competition==race);
            Must(roster.Take(Math.Min(8,comparable)).All(m=>all[m].Competition==race),"class first "+player);
            string key=GTClasses.Name(all[player].file);
            if(key!="ROAD"&&key!="PROTO"){
                int available=all.Count(m=>m.Competition&&GTClasses.Name(m.file)!="PROTO");
                Must(roster.Take(Math.Min(8,available)).All(m=>GTClasses.Name(all[m].file)!="PROTO"),"GT field "+player);
            }
        }
        var groups=Championship.All;
        Must(groups.Length==15+(all.Length>=49?1:0)+(all.Length>=63?1:0)+(all.Length>=67?1:0),"activation threshold");
        Must(selected<0||selected>=Championship.ToyotaClub&&selected<groups.Length,"invitation ID");
        for(int k=Championship.ToyotaClub;k<groups.Length;k++){
            var g=groups[k];
            Must(g.Invitation&&g.Count>=6&&g.Count<=8&&g.tracks.Distinct().Count()==4,"unique invitation rounds");
            Must(g.models.All(id=>all[id].Competition==(k==Championship.InternationalGT||k==Championship.Prototypes)),"road/race mix");
            for(int n=6;n<=g.Count;n++)foreach(int player in g.models.Take(n)){
                var grid=EntryList.Roster(player,k,n);
                Must(grid.SequenceEqual(new[]{player}.Concat(g.models.Take(n).Where(x=>x!=player))),"saved driver order");
            }
            if(g.Count>6)Must(g.RegisteredCount(g.models[g.Count-1],6)==g.Count,"invalid history");
            foreach(int player in g.models){
                Setup own=Setup.Factory(player);
                var roster=EntryList.Roster(player,k,g.Count);
                Must(roster[0]==player&&roster.Distinct().Count()==g.Count&&roster.All(g.Allows),"eligible field");
                float target=EntryList.Target(own,k);
                Must(target==new Spec(own).PP,"entry target");
                var pp=new float[g.Count];
                for(int i=1;i<g.Count;i++){
                    var rival=EntryList.Opponent(roster[i],i,target,Sky.Day,k);
                    var spec=new Spec(rival);
                    Must(rival.tyre!=(int)Tyre.Drift&&!Compound.All[rival.tyre].rain&&spec.hp>0&&
                        rival.ballast<=200&&rival.powerCut<=50&&rival.restrictor<=30,"legal tune");
                    var wet=EntryList.Opponent(roster[i],i,target,Sky.Storm,k);
                    Must(Compound.All[wet.tyre].rain&&wet.ecu==rival.ecu&&wet.powerCut==rival.powerCut&&
                        wet.ballast==rival.ballast&&wet.restrictor==rival.restrictor,"weather hardware");
                    pp[i]=spec.PP-target;checks++;
                }
                Console.WriteLine($"{g.category} {all[player].file} {target:F1} PP   min {pp.Min():F1}  max {pp.Max():F1}   "+
                    string.Join("  ",roster.Skip(1).Select((id,i)=>all[id].file+" "+pp[1+i].ToString("+0.0;-0.0;0"))));
                // An early club car can reach the limit of legal parts; it
                // should still have a competitive group to race, and never
                // face a factory opponent far above its own performance.
                Must(pp.Max()<12&&pp.Skip(1).Count(delta=>Abs(delta)<12)>=3,"stock parity "+all[player].file);
                // Tuned or DR-shod entries are legal, without silently giving
                // the same drift compound to all cars on the grid.
                own.tyre=(int)Tyre.Drift;own.ecu=3;own.turbo=3;
                var tuned=EntryList.Target(own,k);
                var rival0=EntryList.Opponent(roster[1],1,tuned,Sky.Day,k);
                Must(tuned==new Spec(own).PP&&rival0.tyre!=(int)Tyre.Drift,"custom target");
                own.tyre=(int)Tyre.Rain;
                Must(EntryList.Target(own,k,(int)Tyre.Drift)==tuned,"wet entry uses nominated dry tyres");
            }
            if(mode==""||selected>=0&&selected!=k)continue;
            bool exhaustive=mode=="all";
            for(int trial=0;trial<(exhaustive?g.Count:1);trial++)
            for(int r=0;r<4;r++){
                int player=exhaustive?g.models[trial]:
                    k==Championship.ToyotaClub?new[]{38,39,g.models[g.Count-1],13}[r]:g.models[(r*2+1)%g.Count];
                int difficulty=exhaustive?trial%Session.Levels:2;
                int formation=exhaustive?trial:r;
                var road=Course(g.tracks[r]);
                if(road.GhostTime(2)==0)
                    Must(road.LoadGhostPace(File.ReadAllBytes("Assets/Resources/School/"+road.code+".bytes")),"racing reference");
                var setup=Setup.Factory(player);int dry=setup.tyre;
                var sky=g.weather[r];
                setup.tyre=Weather.GridTyre(sky,dry);
                var s=new Session(road,setup,new Assists(),Discipline.Cup,sky,g.laps[r],difficulty,
                    false,g.Count,g.hours[r],k,dry,directing:true,rolling:formation%2==1,interval:formation%3);
                s.BriefDrivers(971+k*4+r+trial*43);
                if(!s.rolling)for(int i=0;i<180;i++)s.Stage(1,1f/60);
                while(!s.Classified&&s.time<Tracks.LapWindow(road.length)*s.laps+212){
                    if(s.Ended)s.Classify(1);else s.StepOnce(default);
                }
                var field=s.field;
                Must(s.Classified&&field.Length==g.Count&&field.All(e=>e.done&&e.completed==s.laps&&e.finish>0&&float.IsFinite(e.car.Speed))
                    &&field.Select(e=>e.car.spec.setup.car).Distinct().Count()==g.Count
                    &&field.Select(e=>e.rank).OrderBy(n=>n).SequenceEqual(Enumerable.Range(1,g.Count)),g.category+" round "+r+" classification");
                starts+=field.Length;races++;
                int hit=field.Sum(e=>e.contacts)/2,barrier=field.Sum(e=>e.car.wallHits),reset=field.Sum(e=>e.resets);
                contacts+=hit;walls+=barrier;resets+=reset;
                Console.WriteLine($"Race {k}/{r+1} {road.code} {sky} {all[player].file} P{s.player.rank} level {difficulty} grid {s.StartMode} "+
                    $"{field.Min(e=>e.finish):F2}..{field.Max(e=>e.finish):F2} contacts {hit} walls {barrier} reset {reset}  "+
                    string.Join(" ",field.Select(e=>e.car.spec.model.file+" "+e.best.ToString("F1"))));
            }
        }
        Console.WriteLine($"Checked {checks} stock pairings, {races} rounds, {starts} finishes, {contacts} contacts, {walls} walls, {resets} resets.");
    }
}
