using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using static System.MathF;
using SimGT;

partial class Probe
{
    // Count settled passes, not the momentary exchange of timing order as
    // two cars cross a sector. Ignore the launch and any service traffic.
    static void Battles(string[] args){
        string name=args.Length>1?args[1]:"trial";
        int laps=args.Length>2?int.Parse(args[2]):2;
        string[] codes=args.Length>3?args[3].Split(','):"TC,LS,SZ,FJ,BH,MN,SP,RB,IM,YM,TK,PI,DY".Split(',');
        int count=args.Length>4?int.Parse(args[4]):1;
        int cap=args.Length>5?int.Parse(args[5]):3;
        string focus=args.Length>6?args[6]:"";
        int hybrid=Array.FindIndex(Model.All,m=>m.file=="Hybrid");
        var schedule=new[]{(5,Sky.Day,3),(0,Sky.Rain,2),(hybrid,Sky.Storm,4),(19,Sky.Day,1),(1,Sky.Dynamic,4),(6,Sky.Showers,3)};
        var output=new string[codes.Length*count];
        string folder=".work/logs/battle-"+name;Directory.CreateDirectory(folder);
        const string header="track,car,sky,level,laps,runners,finishers,passes,rivalPasses,repases,corners,parallelSeconds,blockedSeconds,lines,first,last,contact,bumps,wall,resets,out,pit,postMetres";
        Console.WriteLine(header);
        Parallel.For(0,output.Length,new ParallelOptions{MaxDegreeOfParallelism=cap},i=>{
            var code=codes[i%codes.Length];
            var road=Course(code);
            var (id,sky,level)=schedule[i/codes.Length%schedule.Length];
            if(args.Length>7)(id,sky,level)=schedule[int.Parse(args[7])];
            var tune=Setup.Factory(id);
            if(Weather.StartWet(sky))tune.tyre=(int)Tyre.Rain;
            var race=new Session(road,tune,new Assists(),Discipline.Sprint,sky,laps,level,true);
            string title=code+"-"+id+"-"+sky;
            var cars=race.field;
            int size=cars.Length;
            int[] order=new int[size*size],counter=new int[size*size];
            var hitCounts=new int[size];var resets=new int[size];var offAt=new float[size];
            float[] last=new float[size*size],doneAt=new float[size];
            int pass=0,against=0,rep=0,corners=0,contact=0,bumps=0;
            float side=0,waiting=0;
            var moves=new List<string>();
            int slots=road.length*laps/20+3;
            int[] prev=Enumerable.Repeat(-1,size).ToArray();
            int[] num=new int[slots];
            float[] summ=new float[slots],sqq=new float[slots],bumptime=new float[size*size];
            using var trace=Array.IndexOf(focus.Split(','),code)>=0?new StreamWriter(folder+"/"+title+"-trace.csv"):null;
            trace?.WriteLine("time,id,s,speed,offset,line,path,goal,desired,steer,gas,brake,yaw,grip,temp,lateral,wall,passing,rain,flood,slip,ideal,edge,intent,target,rivalGap,order,attempts,covers,aborts,load");
            race.impactObserver=(a,b,v)=>{
                int pair=a.id*size+b.id;
                if(v>.3f&&(race.time-bumptime[pair]>.8f||v>1.8f)){
                    moves.Add(FormattableString.Invariant($"hit,{race.time:F2},{a.id},{b.id},{a.car.s:F1},{a.car.d:F1},{b.car.s:F1},{b.car.d:F1},{v:F3}"));
                    bumptime[pair]=race.time;
                    if(v>1.8f)contact++;else bumps++;
                }
            };
            for(int f=0;f<180;f++)race.Stage(1,1/60f);
            for(int f=0;f<240*(600*laps+200)&&!race.Classified;f++){
                if(race.Ended)race.Classify(1);else race.StepOnce(default);
                if(f%24!=0)continue;
                foreach(var e in cars){
                    var v=e.car;int a=e.id;
                    if(v.wallHits!=hitCounts[a]||e.resets!=resets[a]||v.outside==4&&race.time-offAt[a]>1.9f){
                        string evt=v.wallHits!=hitCounts[a]?"wall":e.resets!=resets[a]?"reset":"out";
                        hitCounts[a]=v.wallHits;resets[a]=e.resets;offAt[a]=race.time;
                        moves.Add(FormattableString.Invariant($"{evt},{race.time:F2},{a},{v.spec.model.code},{v.s:F0},{v.d:F2},{v.current.line:F2},{e.ai.lane:F2},{e.ai.goal:F2},{v.Kmh:F0},{e.ai.desired*3.6f:F0},{e.ai.Intent},{e.ai.Target}"));
                    }
                    if(e.done){if(doneAt[a]==0)doneAt[a]=v.s;continue;}
                    trace?.WriteLine(FormattableString.Invariant($"{race.time:F1},{a},{v.s:F2},{v.Kmh:F2},{v.d:F3},{v.current.line:F3},{e.ai.lane:F3},{e.ai.goal:F3},{e.ai.desired*3.6f:F2},{v.steer:F4},{v.throttle:F3},{v.brake:F3},{SMath.WrapAngle(v.yaw-v.current.t.Angle):F3},{e.ai.pace.estimate:F3},{v.Temp:F2},{v.lateralG:F3},{v.wallHits},{(e.ai.Passing?1:0)},{v.rain:F3},{v.flood:F3},{v.vr:F3},{e.ai.pace.At(v.s)*3.6:F2},{v.current.width:F3},{(int)e.ai.Intent},{e.ai.Target},{e.ai.Gap:F2},{(int)e.ai.Order},{e.ai.Attempts},{e.ai.Covers},{e.ai.Yields},{e.ai.TurnDemand:F3}"));
                    if(v.s<road.GridLine+240||e.Guided||e.cooldown>0)continue;
                    int slot=(int)(v.s/20);
                    if(slot<slots&&slot!=prev[a]){
                        prev[a]=slot;num[slot]++;
                        float off=v.d-v.current.line;
                        summ[slot]+=off;sqq[slot]+=off*off;
                    }
                    bool close=false;
                    foreach(var q in cars){
                        int b=q.id;
                        if(a==b||q.done||q.Guided||q.cooldown>0||q.car.s<road.GridLine+240)continue;
                        var w=q.car;
                        float gap=v.s-w.s;
                        if(gap< -5&&gap>-Max(12,v.GroundSpeed*.46f)&&Abs(v.d-w.d)<1.88f&&Abs(v.GroundSpeed-w.GroundSpeed)<2.35f)close=true;
                        if(a<b)continue;
                        if(Abs(gap)<4.26f&&Abs(v.d-w.d)<5.64f)side+=.1f;
                        int key=a*size+b;
                        if(Abs(gap)<4.8f)continue;
                        int who=Sign(gap);
                        if(order[key]==0){order[key]=who;continue;}
                        if(who==order[key])continue;
                        order[key]=who;
                        if(Abs(gap)>17||v.wallHits+w.wallHits>0)continue;
                        int overtaker=who>0?a:b;
                        bool corner=Abs(v.current.k)>.0055f;
                        if(corner)corners++;
                        if(b!=0)against++;
                        if(counter[key]++>0)rep++;
                        pass++;last[key]=race.time;
                        moves.Add(FormattableString.Invariant($"pass,{race.time:F2},{overtaker},{(who>0?b:a)},{v.s:F1},{v.d:F2},{w.s:F1},{w.d:F2},{v.current.k:F5}"));
                    }
                    if(close)waiting+=.1f;
                }
            }
            float spread=0;int valid=0;
            for(int j=0;j<slots;j++){
                if(num[j]<size-1)continue;
                spread+=Sqrt(Max(0,sqq[j]/num[j]-SMath.Sq(summ[j]/num[j])));valid++;
            }
            float rolling=0;
            foreach(var e in cars)if(doneAt[e.id]>0)rolling=Max(rolling,e.car.s-doneAt[e.id]);
            moves.Add($"actions,{cars.Sum(q=>q.ai.Attempts)},{cars.Sum(q=>q.ai.Covers)},{cars.Sum(q=>q.ai.Yields)}");
            var body=FormattableString.Invariant($"{code},{id},{sky},{level},{laps},{size},{cars.Count(e=>e.done)},{pass},{against},{rep},{corners},{side:F1},{waiting:F1},{spread/Max(valid,1):F3},{cars.Min(e=>e.finish):F2},{cars.Max(e=>e.finish):F2},{contact},{bumps},{cars.Sum(e=>e.car.wallHits)},{cars.Sum(e=>e.resets)},{cars.Count(e=>e.penalty>0)},{cars.Sum(e=>e.stops)},{rolling:F1}");
            output[i]=body;Console.WriteLine(body);
            File.WriteAllLines(folder+"/"+title+".csv",moves);
        });
        File.WriteAllLines(folder+"/summary.csv",new[]{header}.Concat(output));
    }
}
