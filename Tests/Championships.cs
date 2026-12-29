using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using SimGT;
using static System.MathF;
using static SimGT.SMath;

partial class Probe
{
    static void Cups(string[] args){
        passed=failed=0;
        int many=args.Length>1?int.Parse(args[1]):1;
        int n=Championship.All.Length;
        var used=new HashSet<int>();
        using var specs=new StreamWriter(".work/logs/Fields.csv");
        specs.WriteLine("Series,Target,Player,ID,Model,FactoryPP,EntryPP,Tyre,Power,Mass,Layout");
        for(int k=0;k<n;k++){
            var group=Championship.All[k];
            Check(group.Count>=6&&group.Count<=8&&group.tracks.Distinct().Count()==4,"format "+k);
            foreach(int id in group.Open?Enumerable.Range(0,Model.All.Length):group.models){
                if(!group.Open)used.Add(id);
                var ids=EntryList.Roster(id,k,8);var stock=Setup.Factory(id);
                Check(group.Count==ids.Length&&ids[0]==id&&ids.Distinct().Count()==ids.Length&&ids.All(group.Allows),"roster "+k+" player "+id);
                float aim=EntryList.Target(stock,k);
                for(int d=0;d<ids.Length;d++){
                    int m=ids[d];
                    var factory=new Spec(Setup.Factory(m));
                    var ai=d==0?factory:new Spec(EntryList.Opponent(m,d,aim,Sky.Day,k));
                    Check(ai.setup.car==m&&ai.PP>0&&ai.hp>0,"rating "+m);
                    specs.WriteLine($"{group.category},{aim:F2},{id},{d},{ai.model.code},{factory.PP:F2},{ai.PP:F2},{Compound.All[ai.setup.tyre].code},{ai.hp:F0},{ai.mass:F0},{ai.model.drive}");
                }
            }
        }
        Check(used.Count==Model.All.Length,"all models have a specific series");
        for(int i=1;i<8;i++)for(int j=1;j<Session.Levels;j++)Check(Session.Ability(j,i)>Session.Ability(j-1,i),"skill "+i+" "+j);
        specs.Flush();
        int[] sample=args.Length>2?Array.ConvertAll(args[2].Split(','),int.Parse):Enumerable.Range(0,n*4*many).ToArray();
        var rows=new string[sample.Length];
        var detail=new string[rows.Length];
        var faults=new int[rows.Length];
        Parallel.For(0,rows.Length,new ParallelOptions{MaxDegreeOfParallelism=3},item=>{
            int index=sample[item];
            int k=index/4%n,j=index%4,variant=index/(n*4);
            var group=Championship.All[k];
            int model=group.Open?new[]{5,23,2,3,34}[variant%5]:group.models[variant%group.Count];
            var road=Course(Tracks.Code[group.tracks[j]]);
            var sky=group.weather[j];
            var build=Setup.Factory(model);int dry=build.tyre;
            build.tyre=Weather.GridTyre(sky,build.tyre);
            int level=(variant+(many==1?2:0))%Session.Levels;
            int laps=group.laps[j];
            var s=new Session(road,build,new Assists(),Discipline.Cup,sky,laps,level,true,group.Count,group.hours[j],k,dry);
            using var log=args.Length>3?new StreamWriter(".work/logs/cup-"+args[3]+"-"+index+".csv"):null;
            log?.WriteLine("t,id,s,d,k,v,ref,goal,pace,desired,steer,gas,brake,yaw,vy,grip,water,temp,wear,action,target,gap,lat,acc,sides");
            int passes=0,approaches=0;
            int[] order=new int[64];float maxImpulse=0;
            s.impactObserver=(a,b,mps)=>{
                if(mps>2.2f)Console.WriteLine($"HIT {index} {s.time:F2} {a.car.spec.model.code} {b.car.spec.model.code} {a.car.s%road.length:F1}m {mps:F1}m/s {a.car.d:F2} {b.car.d:F2} {a.car.Kmh:F0}/{b.car.Kmh:F0}");
                maxImpulse=Max(maxImpulse,mps);
            };
            for(int i=0;i<180;i++)s.Stage(1,1f/60);
            var prev=new float[8];var wall=new int[8];
            while(!s.Classified&&s.time<Tracks.LapWindow(road.length)*laps+212){
                if(s.Ended)s.Classify(1);else s.StepOnce(default);
                if(s.ticks%24!=0)continue;
                for(int a=0;a<s.field.Length;a++){
                    var x=s.field[a];if(x.ai.Passing)approaches++;
                    var v=x.car;
                    if(log!=null&&!x.done){
                        Driver ai=x.ai;
                        log.WriteLine(FormattableString.Invariant($"{s.time:F1},{x.id},{v.s:F2},{v.d:F3},{v.current.lineK:F4},{v.Kmh:F1},{v.current.line:F2},{ai.lane:F3},{ai.pace.At(v.s)*3.6f:F1},{ai.desired*3.6f:F1},{v.steer:F4},{v.throttle:F2},{v.brake:F2},{SMath.WrapAngle(v.yaw-v.current.t.Angle):F3},{v.velocity.Dot(v.current.t.Right):F2},{ai.pace.estimate:F2},{v.rain:F2},{v.Temp:F1},{v.Wear:F3},{ai.Intent},{ai.Target},{ai.Gap:F1},{v.lateralG:F2},{v.longitudinalG:F2},{v.vr:F2}"));
                    }
                    if(v.offTime>prev[a]&&(s.ticks%240==0||prev[a]==0)||wall[a]!=v.wallHits)
                        Console.WriteLine($"LINE {index} {v.spec.model.code} {s.time:F1} {v.s%road.length:F0}m {v.Kmh:F0}/{x.ai.desired*3.6f:F0} yaw{v.yawRate:F2} d{v.d:F1}/{v.current.line:F1} temp{v.Temp:F0} mu{x.ai.pace.estimate:F2} wet{v.rain:F2}/{v.flood:F2} walls{v.wallHits}");
                    prev[a]=v.offTime;wall[a]=v.wallHits;
                    for(int b=0;b<a;b++){
                        var y=s.field[b];
                        float gap=x.car.s-y.car.s;int pair=a*8+b;
                        if(x.done||y.done||x.car.s<road.GridLine+110||y.car.s<road.GridLine+110||
                            x.Guided||y.Guided||x.cooldown>0||y.cooldown>0){order[pair]=0;continue;}
                        if(Abs(gap)<5.8f)continue;
                        if(order[pair]*gap<0)passes++;order[pair]=Sign(gap);
                    }
                }
            }
            var field=s.field;
            int reset=field.Sum(e=>e.resets),walls=field.Sum(e=>e.car.wallHits),dnf=field.Count(e=>!e.done);
            int touches=field.Sum(e=>e.contacts)/2;
            float off=field.Sum(e=>e.car.offTime);
            int unique=field.Select(e=>e.car.spec.setup.car).Distinct().Count();
            bool ok=s.Classified&&field.Length==group.Count&&unique==group.Count&&dnf==0&&field.All(e=>e.completed==laps&&e.finish>0&&float.IsFinite(e.car.Speed))&&
                field.Select(e=>e.rank).OrderBy(x=>x).SequenceEqual(Enumerable.Range(1,group.Count));
            var row=$"{index},{group.category},{road.code},{sky},{level},{model},{laps},{unique},{s.PlayerTime:F2},{s.player.rank},{field.Min(e=>e.finish):F2},{field.Max(e=>e.finish):F2},{passes},{touches},{walls},{reset},{dnf},{off:F2},{maxImpulse:F2}";
            rows[item]=row;
            detail[item]=string.Join("\n",field.Select(e=>$"{index},{road.code},{e.id},{e.car.spec.model.code},{e.rank},{e.best:F2},{e.finish:F2},{e.contacts},{e.car.wallHits},{e.resets},{e.car.offTime:F2},{e.ai.skill:F3},{e.penalty:F1},{e.car.Wear:F3}"));
            if(!ok||reset>0||walls>0||touches>1||maxImpulse>3||off>1.0f)Console.WriteLine("REVIEW "+row);
            if(!ok)faults[item]=1;
        });
        string route=".work/logs/Cups-"+many+(args.Length>2?"-sample":"");
        File.WriteAllLines(route+".csv",new[]{"Race,Class,Track,Weather,Level,Player,Laps,Unique,Time,Position,First,Last,Passes,Contacts,Walls,Resets,DNF,Offs,Impact"}.Concat(rows));
        File.WriteAllLines(route+"-entries.csv",new[]{"Race,Track,Driver,Model,Place,Best,Finish,Contacts,Walls,Reset,Off,Skill,Penalty,Wear"}.Concat(detail));
        float Sum(int i)=>rows.Sum(x=>float.Parse(x.Split(',')[i]));
        Console.WriteLine($"CUPS {rows.Length} races {Sum(7)} starts {Sum(12)} passes {Sum(13)} contacts {Sum(14)} walls {Sum(15)} resets {Sum(16)} DNF {Sum(17):F1}s outside");
        for(int i=0;i<rows.Length;i++)Check(faults[i]==0,"classified "+rows[i]);
        Complete();
    }
}

