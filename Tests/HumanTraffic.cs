using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using static System.MathF;
using SimGT;

partial class Probe
{
    // The player is driven through the same analogue input path as an Xbox
    // controller. Only use the path follower for basic steering. The manual
    // car never calls Race(), chooses a pass, or negotiates with the bots.
    static float Stick(float goal){
        float x=goal;
        for(int i=0;i<4;i++)x-=(x*(.63f+.37f*x*x)-goal)/(.63f+1.11f*x*x);
        return Math.Clamp(x,-1,1);
    }
    static void HumanTraffic(string[] args){
        var tracks=(args.Length>1?args[1]:"TC,LS,SZ,FJ,BH,MN,SP,RB,IM,YM,TK,PI,DY").Split(',');
        int runs=args.Length>2?int.Parse(args[2]):2;
        bool duels=args[0]=="duels";
        int laps=duels?2:1;
        var folder=duels?".work/logs/duels":".work/logs/traffic";
        Directory.CreateDirectory(folder);
        const string header="track,weather,level,car,finishers,botsPastManual,parallelSeconds,playerContacts,botContacts,maxContact,wall,resets,out,playerTime";
        var rows=new string[tracks.Length*runs];
        Console.WriteLine(header);
        Parallel.For(0,rows.Length,new ParallelOptions{MaxDegreeOfParallelism=2},i=>{
            string code=tracks[i%tracks.Length];
            int n=i/tracks.Length;
            var road=Course(code);
            var (model,sky,level)=new[]{(2,Sky.Day,3),(2,Sky.Rain,3),(0,Sky.Day,2),(5,Sky.Storm,4),(19,Sky.Dynamic,4),(1,Sky.Day,1)}[n%6];
            // A fixed manual control policy for every class, including the
            // same dry grid at standard and advanced AI. No scripted lifts.
            if(duels)(model,sky,level)=new[]{(5,Sky.Day,2),(5,Sky.Day,3),(5,Sky.Rain,2),
                (0,Sky.Day,2),(1,Sky.Day,1),(19,Sky.Day,4)}[n%6];
            var setup=Setup.Factory(model);
            if(Weather.StartWet(sky))setup.tyre=(int)Tyre.Rain;
            var race=new Session(road,setup,new Assists{steer=0},Discipline.Sprint,sky,laps,level,false);
            var cars=race.field;var me=cars[0];var v=me.car;
            if(race.ComputerDriver)throw new Exception("Need player control");
            int passed=0,playerContact=0,botContact=0,outside=0;
            var order=new int[cars.Length];float maxContact=0,parallel=0,last=-3;
            string notes="";
            using var trace=args.Length>3&&args[3].Split(',').Contains(code+":"+n)?new StreamWriter(folder+"/"+code+"-"+n+".csv"):null;
            trace?.WriteLine("time,i,s,speed,d,width,line,dot,turn,gas,brake,limit,lane,goal,intent,foe,sideload");
            using var pack=duels?new StreamWriter(folder+"/"+code+"-"+n+"-cars.csv"):null;
            pack?.WriteLine("time,id,model,station,d,line,turn,kph,attempts,covers,yields,intent,target,contact,barrier,reset,outside,pit,finished,grid");
            var impact=new int[cars.Length];
            race.impactObserver=(a,b,closing)=>{
                if(closing<.3f)return;
                impact[a.id]++;impact[b.id]++;
                maxContact=Max(maxContact,closing);
                if(race.time<last+.51f)return;
                last=race.time;
                if(a==me||b==me)playerContact++;else botContact++;
                notes+=FormattableString.Invariant($"hit {race.time:F2} at {a.car.s:F1} {a.id} {b.id} lateral {a.car.d:F2}/{b.car.d:F2} speed {a.car.Kmh:F1}/{b.car.Kmh:F1} closing {closing:F2} intent {a.ai.Intent} {b.ai.Intent}\n");
            };
            for(int j=0;j<180;j++)race.Stage(1,1/60f);
            Command cmd=default;
            float offset=0;
            for(int tick=0;tick<240*600*laps&&!race.Classified;tick++){
                if(race.Ended&&!duels){race.Classify(12);continue;}
                if(!race.Ended&&(tick&3)==0){
                    float speed=v.GroundSpeed;
                    float limit=125;
                    bool free=true;
                    foreach(var e in cars){
                        if(e==me||e.Guided||e.done)continue;
                        float ds=e.car.s-v.s;
                        if(ds> -12&&ds<14)free=false;
                        if(ds>1&&ds<40&&Abs(e.car.d-v.d)<2.27f)
                            limit=Min(limit,Max(1,e.car.GroundSpeed+Math.Clamp((ds-6.6f)*.93f,-5,13)));
                    }
                    var at=road.At(v.s+Max(11,speed*.52f));
                    bool grid=v.s<road.GridLine+95;
                    if(grid)offset=(-2.22f-at.line)*SMath.Smooth((road.GridLine+95-v.s)/79);
                    else if(free){
                        bool straight=Abs(at.k)<.0016f&&Abs(road.At(v.s+speed*1.98f).k)<.0021f;
                        float shift=straight?1.22f*Sin(.35f*race.time+(duels?0:.34f*n)):0;
                        offset=SMath.Approach(offset,shift,.0097f);
                    }
                    float effort=(duels||n%3==2?.928f:.879f)+.025f*Sin(.51f*race.time);
                    cmd=me.ai.Drive(1f/60,offset,limit,effort);
                    cmd.autoDriver=false;cmd.directBrake=cmd.directThrottle=cmd.analog=true;
                    cmd.steer=Stick(cmd.steer);
                    cmd.throttle*=grid?.927f:.839f;
                    if(!duels&&!grid&&(n&1)!=0&&speed>33&&Abs(v.current.k)<.003f&&Sin(.73f*race.time)>.902f)
                        cmd.throttle*=.217f;
                }
                if(race.Ended)race.Classify(1);else race.StepOnce(cmd);
                if(tick%24!=0)continue;
                if(pack!=null)foreach(var e in cars){
                    var c=e.car;
                    pack.WriteLine(FormattableString.Invariant($"{race.time:F1},{e.id},{c.spec.model.file},{c.s:F3},{c.d:F3},{c.current.line:F3},{c.current.k:F6},{c.Kmh:F1},{e.ai.Attempts},{e.ai.Covers},{e.ai.Yields},{e.ai.Intent},{e.ai.Target},{impact[e.id]},{c.wallHits},{e.resets},{c.outside},{(e.Guided||e.cooldown>0?1:0)},{(e.done?1:0)},{road.GridLine:F2}"));
                }
                if(race.Ended)continue;
                if(v.outside>=4)outside++;
                if(trace!=null)foreach(var e in cars){
                    var c=e.car;
                    if(Abs(c.s-v.s)>35)continue;
                    trace.WriteLine(FormattableString.Invariant($"{race.time:F1},{e.id},{c.s:F2},{c.Kmh:F1},{c.d:F2},{c.current.width:F2},{c.current.line:F2},{c.velocity.Dot(c.current.t.Right):F2},{c.current.lineK:F4},{c.throttle:F2},{c.brake:F2},{e.ai.desired*3.6f:F1},{e.ai.lane:F2},{e.ai.goal:F2},{e.ai.Intent},{e.ai.Target},{c.lateralG:F2}"));
                }
                foreach(var e in cars){
                    if(e==me||e.Guided||e.done)continue;
                    float gap=e.car.s-v.s;
                    if(Abs(gap)<4.4f){if(Abs(e.car.d-v.d)<5.61f)parallel+=.1f;continue;}
                    int sign=Sign(gap);
                    if(sign>0&&order[e.id]<0&&gap<11)passed++;
                    order[e.id]=sign;
                }
            }
            string row=FormattableString.Invariant($"{code},{sky},{level},{model},{cars.Count(c=>c.done)},{passed},{parallel:F1},{playerContact},{botContact},{maxContact:F2},{cars.Sum(c=>c.car.wallHits)},{cars.Sum(c=>c.resets)},{outside},{me.flagTime:F2}");
            rows[i]=row;Console.WriteLine(row);
            File.WriteAllText(folder+"/"+code+"-"+n+".log",notes);
        });
        File.WriteAllLines(folder+"/runs.csv",new[]{header}.Concat(rows));
    }
}

