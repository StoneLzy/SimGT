using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using static System.MathF;
using SimGT;
partial class Probe
{
    // Compare the same independent entrants without traffic. Record the
    // worst edge, side-slip, misses of the speed target, and the place
    // they occurred. Keep full high-rate telemetry only on request.
    static void PaceCheck(string[] args){
        string tag=args[1];
        var tracks=args[2]=="all"?Tracks.Code:args[2].Split(',');
        var cars=args[3]=="all"?Enumerable.Range(0,Model.All.Length).ToArray():Array.ConvertAll(args[3].Split(','),int.Parse);
        var skies=Array.ConvertAll(args[4].Split(','),Enum.Parse<Sky>);
        int laps=args.Length>5?int.Parse(args[5]):1;
        bool trace=args.Length>6&&args[6]=="y";
        string folder=".work/logs/solo-"+tag;Directory.CreateDirectory(folder);
        var stats=new string[tracks.Length*cars.Length*skies.Length];
        const string header="track,id,car,sky,laps,time,top,wall,resets,limits,maxOutside,at,maxSlip,slipAt,maxError,errorAt,slow";
        Console.WriteLine(header);
        Parallel.For(0,stats.Length,new ParallelOptions{MaxDegreeOfParallelism=3},z=>{
            string code=tracks[z%tracks.Length];
            var road=Course(code);
            int car=cars[(z/tracks.Length)%cars.Length];
            Sky sky=skies[z/tracks.Length/cars.Length];
            var tune=Setup.Factory(car);
            tune.tyre=Weather.GridTyre(sky,tune.tyre);
            var race=new Session(road,tune,new Assists(),Discipline.TimeTrial,sky,1,3,true);
            var me=race.player;var v=me.car;
            using var f=trace?new StreamWriter(folder+$"/{code}-{car}-{sky}.csv"):null;
            f?.WriteLine("station,time,speed,target,ideal,k,lineK,d,line,width,error,offset,yaw,beta,throttle,brake,steer,ay,ax,fx,fy,rx,ry,temp,pace,grip,water,lift,gas,wall,grade,roll,load,travel,tyre,pressure,drive,active");
            int n=0,limits=0,slow=0;float outside=-20,at=0,slip=0,slipAt=0,err=0,where=0;
            for(int i=0;i<240*550*laps&&me.completed<laps;i++){
                race.StepOnce(default);
                if(!me.started||i%8!=0)continue;
                if(me.completed!=n){n=me.completed;if(me.previous==Invalid.Limits)limits++;}
                float beta=Atan2(v.vr-v.yawRate*v.spec.rear,Max(5,v.vf))/SMath.Rad;
                var w=v.wheels;var a=v.current;
                float edge=Abs(v.d)-a.width;
                if(edge>outside){outside=edge;at=v.s;}
                if(Abs(beta)>slip){slip=Abs(beta);slipAt=v.s;}
                if(v.vf<3)slow++;
                if(v.Kmh-me.ai.desired*3.6f>err){err=v.Kmh-me.ai.desired*3.6f;where=v.s;}
                f?.WriteLine(FormattableString.Invariant($"{v.s:F2},{race.time:F3},{v.Kmh:F2},{me.ai.desired*3.6:F2},{me.ai.pace.At(v.s)*3.6:F2},{a.k:F5},{a.lineK:F5},{v.d:F3},{a.line:F3},{a.width:F3},{v.d-a.line:F3},{me.ai.goal:F3},{SMath.WrapAngle(v.yaw-a.t.Angle)/SMath.Rad:F2},{beta:F2},{v.throttle:F3},{v.brake:F3},{v.steer:F4},{v.lateralG:F3},{v.longitudinalG:F3},{w[0].slip:F2},{w[0].alpha:F3},{w[2].slip:F2},{w[2].alpha:F3},{v.Temp:F1},{me.ai.pace.estimate:F3},{v.Grip:F3},{w[0].water:F3},{w[0].liftFraction:F3},{v.fuel:F2},{v.wallHits},{a.grade:F4},{v.roll:F3},{w[0].loadRatio:F2},{w[0].travel:F3},{(int)v.tyre},{w[0].livePressure:F2},{w[2].drive:F1},{v.tcActive}"));
            }
            int bad=(me.previous==Invalid.Limits&&n!=me.completed?1:0);
            var row=FormattableString.Invariant($"{code},{car},{v.spec.model.code},{sky},{me.completed},{race.time:F2},{v.topSpeed*3.6f:F1},{v.wallHits},{me.resets},{limits+bad},{outside:F2},{at:F1},{slip:F1},{slipAt:F1},{err:F1},{where:F1},{slow}");
            if(v.wallHits+me.resets+bad+limits>0||me.completed<laps||outside>.8f)Console.WriteLine(row);
            stats[z]=row;
        });
        File.WriteAllLines(folder+"/summary.csv",new[]{header}.Concat(stats));
    }
}
