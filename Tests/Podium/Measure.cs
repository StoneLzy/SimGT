using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Globalization;
using SimGT;

static partial class Podium
{
    static Road Course(string code){
        string p="Assets/Resources/Courses/"+code;
        return new Road(File.ReadAllBytes(p+".bytes"),code,File.ReadAllBytes(p+"Drain.bytes"),File.ReadAllBytes(p+"Space.bytes"));
    }
    // A new session for each race. The two player references are the
    // unmodified team driver and a separate controller sending real commands.
    // Neither has access to predicted results or a change in vehicle grip.
    static int[] Numbers(string s)=>Array.ConvertAll(s.Split(','),int.Parse);
    static void Main(string[] a){
        CultureInfo.DefaultThreadCurrentCulture=CultureInfo.InvariantCulture;
        string Arg(int i,string fallback)=>a.Length>i?a[i]:fallback;
        string mode=Arg(1,"check");
#if CHECK_LAYOUT
        if(mode=="check"){Layout();return;}
        if(mode=="series"){Seasons();return;}
#endif
        if(mode=="cost"){Cost(a[0]);return;}
        if(mode!="equal"&&mode!="mixed"&&mode!="pilot"&&mode!="mixedpilot")
            throw new ArgumentException("check | series | cost | equal | mixed | pilot | mixedpilot");
        string[] tracks=Arg(2,"TC,FJ,LS,RB,PI,TK").Split(',');
        int[] cars=Numbers(Arg(3,"2")),levels=Numbers(Arg(4,"0,1,2,3,4")),seeds=Numbers(Arg(6,"72"));
        int laps=int.Parse(Arg(7,"2"));int[] positions=Numbers(Arg(8,"5"));
        bool mixed=mode.Contains("mixed"),proxy=mode.Contains("pilot");
        var pro=File.ReadAllBytes("Assets/Resources/School/ProLines.bytes");
        var all=tracks.Distinct().ToDictionary(k=>k,k=>{
            var road=Course(k);
            if(!road.LoadProLine(pro)||!road.LoadGhostPace(File.ReadAllBytes($"Assets/Resources/School/{k}.bytes")))
                throw new Exception(k);return road;
        });
        int workers=Environment.ProcessorCount;
        var matrix=(from pos in positions from seed in seeds from code in tracks from car in cars from sky in Arg(5,"Day,Storm").Split(',')
            from level in levels select (pos,seed,code,car,sky:Enum.Parse<Sky>(sky),level)).ToArray();
        string path=Path.Combine(a[0],mode+".csv");
        using var log=new StreamWriter(path){AutoFlush=true};
        log.WriteLine("mode,track,car,sky,level,seed,start,laps,driver,player,position,leader,chaser,pack,fourth,last,gap12,gap23,gap34,winner,second,third,p1slot,highestSkill,nextSkill,passes,attempts,rubs,hits,walls,resets,off,dnf,peak,place1,place2,place3,place4,place5,place6,place7");
        Parallel.ForEach(matrix,new ParallelOptions{MaxDegreeOfParallelism=workers},test=>{
            var (pos,seed,code,id,sky,grade)=test;
            var road=all[code];
            var tune=Setup.Factory(id);int original=tune.tyre;
            tune.tyre=Weather.GridTyre(sky,tune.tyre);
            var session=new Session(road,tune,new Assists{tc=3,stability=3},Discipline.Sprint,sky,laps,grade,
#if OPEN_GRID
                openGrid:true,
#endif
                entries:8,directing:!proxy,startPosition:pos,preferredDry:mixed?original:-1);
            var grid=session.field;
            if(!mixed)for(int i=1;i<grid.Length;i++){
                var old=grid[i];var v=old.car;
                var car=new Vehicle(road,tune.Copy(),new Assists{stability=3,tc=3},v.rain){paths=session.paths,flood=v.flood};
                car.Reset(v.s,v.d);
                grid[i]=new Entrant(i,old.name,car,Session.Ability(grade,i)){
                    rank=old.rank,startPosition=old.rank,followGrid=true,started=old.started,drySet=tune.tyre};
                if(car.spec.hp!=session.player.car.spec.hp||car.tyre!=session.player.car.tyre||
                   car.Mass!=session.player.car.Mass||car.spec.cdA!=session.player.car.spec.cdA)throw new Exception("unequal");
            }
            session.BriefDrivers(seed);
            var field=grid.Skip(1).ToArray();
            var order=field.OrderByDescending(e=>e.ai.skill).ToArray();
            var player=session.player;
            float reference=proxy?(.565f+.092f*grade):player.ai.skill;
            Entrant[] view=null;
            if(proxy){
                view=(Entrant[])grid.Clone();
                view[0]=new Entrant(0,"reference",player.car,reference){startPosition=pos,followGrid=true};
                view[0].ai.Weekend(0,seed,road.length,grade);
            }
            int touches=0,passes=0;float peak=0;
            session.impactObserver=(x,y,s)=>{touches++;peak=Math.Max(peak,s);};
            for(int i=0;i<180;i++)session.Stage(.85f,1f/60);
            Command input=new Command{keyboard=false};
            int[] prior=new int[64];
            int limit=240*(int)(Math.Max(650,Tracks.LapWindow(road.length))*laps+40);
            for(int t=0;t<limit&&!session.Classified;t++){
                if(proxy&&t%4==0&&!player.done){
                    var e=view[0];e.followGrid=player.followGrid;e.started=player.started;e.cooldown=player.cooldown;
                    e.service=player.service;e.rank=player.rank;
                    input=e.ai.Race(4*SMath.Step,e,view);
                }
                session.StepOnce(input);
                if(t%48!=0)continue;
                for(int j=1;j<grid.Length;j++)for(int k=0;k<j;k++){
                    var x=grid[j];var y=grid[k];
                    if(x.done||y.done||x.car.s<road.GridLine+110||y.car.s<road.GridLine+110)continue;
                    float d=x.car.s-y.car.s;
                    if(Math.Abs(d)<5.8f)continue;
                    if(d*prior[8*j+k]<0)passes++;prior[8*j+k]=Math.Sign(d);
                }
            }
            if(!session.Classified||grid.Any(e=>!e.done||!float.IsFinite(e.finish)))
                throw new Exception($"Incomplete race {code} car={id}, level={grade}, sky={sky}, seed={seed}");
            var race=grid.OrderBy(e=>e.rank).ToArray();
            var rivals=field.OrderBy(e=>e.rank).ToArray();
            float F(int i)=>rivals[i].finish;
            lock(log)log.WriteLine($"{mode},{code},{id},{sky},{grade},{seed},{pos},{laps},{reference:F3},{player.finish:F3},{player.rank},{F(0):F3},{F(1):F3},{F(2):F3},{F(3):F3},{F(rivals.Length-1):F3},{F(1)-F(0):F3},{F(2)-F(1):F3},{F(3)-F(2):F3},{race[0].id},{race[1].id},{race[2].id},{race[0].startPosition},{order[0].id},{order[1].id},{passes},{grid.Sum(e=>e.ai.Attempts)},{touches},{grid.Sum(x=>x.contacts)/2},{grid.Sum(x=>x.car.wallHits)},{grid.Sum(x=>x.resets)},{grid.Sum(x=>x.car.offTime):F2},{grid.Count(x=>!x.done)},{peak:F3},"+string.Join(",",field.Select(x=>x.rank)));
        });
        Console.WriteLine($"{matrix.Length} races, {matrix.Length*8} finishes. {path}");
    }
}
