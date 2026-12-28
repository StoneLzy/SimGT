using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using static System.MathF;
using SimGT;

partial class Probe
{
    static void WeekendTest(string[] args){
        string[] tracks=args.Length>1?args[1].Split(','):new[]{"TC","FJ","TK","DY"};
        int n=int.Parse(args.Length>2?args[2]:"8");
        float[] Pass(Road road,int seed,Sky sky,out List<float> marks){
            var race=new Session(road,Setup.Factory(2),new Assists(),Discipline.Sprint,sky,1,2,
                false,n,directing:true);
            race.BriefDrivers(seed);
            var field=race.field;var choices=new HashSet<(float,float)>();
            int collisions=0,cross=0;
            float[] last=new float[n*n];
            int[] order=new int[n*n];float[] start=new float[n*n];
            race.impactObserver=(a,b,v)=>{if(v>1.8f&&race.time-last[a.id*n+b.id]>.8f){
                collisions++;last[a.id*n+b.id]=race.time;
            }};
            foreach(var e in field){
                if(e.ai.CoachLevel<0||e.ai.CoachLevel>=3)throw new Exception("no baseline");
                choices.Add((e.ai.ExitPatience,e.ai.BrakeBiasTime));
            }
            if(field.Length!=n)throw new ArgumentException("Grid size requested "+n+", supplied "+field.Length);
            if(choices.Count!=n)throw new Exception("duplicated drivers");
            for(int j=0;j<180;j++)race.Stage(.92f,1f/60);
            float[] lines=new float[n];
            marks=new List<float>();
            for(int j=0;j<240*1000&&!race.Classified;j++){
                if(race.Ended)race.Classify(1);else race.StepOnce(default);
                if(j%36!=0)continue;
                for(int i=0;i<n;i++){
                    var e=field[i];var a=e.car;
                    if(!float.IsFinite(a.s)||!float.IsFinite(a.d)||Abs(a.d)>100||!float.IsFinite(e.ai.PlannedTempo))
                        throw new Exception("invalid trajectory "+road.code);
                    if(!e.done){
                        lines[i]+=Abs(a.d-a.current.line);
                        if(race.time>8&&race.time<40)marks.Add(e.ai.OffsetGoal);
                    }
                    if(e.done||race.time<6)continue;
                    for(int k=0;k<i;k++){
                        var b=field[k];
                        if(b.done)continue;
                        int key=i*n+k;float gap=a.s-b.car.s;
                        if(Abs(gap)<5)continue;
                        int rank=Math.Sign(gap);
                        if(order[key]!=0&&order[key]!=rank&&race.time-start[key]>1){
                            cross++;start[key]=race.time;
                        }
                        order[key]=rank;
                    }
                }
            }
            var times=field.Select(e=>e.finish).ToArray();
            int count=field.Count(e=>e.done&&e.ai.ReferenceReads>0);
            Console.WriteLine(FormattableString.Invariant($"{road.code} {sky,-6} #{seed} {count}/{n} elapsed {race.time:F1} s  passes {cross}  attempts {field.Sum(e=>e.ai.Attempts)} guards {field.Sum(e=>e.ai.Covers)}  hits {collisions}  walls {field.Sum(e=>e.car.wallHits)} resets {field.Sum(e=>e.resets)}  min {times.Min():F2}  max {times.Max():F2}"));
            if(count!=n||!race.Classified)throw new Exception("unclassified race or missing driver references");
            return times;
        }
        foreach(string name in tracks){
            var road=Course(name);
            if(!road.LoadGhostPace(File.ReadAllBytes($"Assets/Resources/School/{name}.bytes")))throw new Exception("data "+name);
            var lap=new Session(road,Setup.Factory(2),new Assists(),Discipline.TimeTrial,Sky.Day,1,2);
            lap.BriefDrivers(2);
            if(lap.WeekendSeed!=0||lap.player.ai.CoachLevel>=0)throw new Exception("pacing contaminated timed event");
            var a=Pass(road,19,Sky.Day,out var f);
            var b=Pass(road,20,Sky.Day,out var g);
            int diff=a.Zip(b,(x,y)=>Abs(x-y)>.01f?1:0).Sum();
            float rms=Sqrt(f.Zip(g,(x,y)=>(x-y)*(x-y)).Average());
            Console.WriteLine($"    changed {diff}/{n} finishes    RMS lane target delta {rms:F2} m");
            if(diff<n-1||rms<.025f)throw new Exception("variation lost");
            if(name=="TC"){
                var copy=Pass(road,19,Sky.Day,out var proof);
                if(!proof.SequenceEqual(f)||!a.SequenceEqual(copy))throw new Exception("non-deterministic run");
            }
            Pass(road,21,Sky.Storm,out _);
        }
        Console.WriteLine("WEEKEND PASS "+tracks.Length);
    }
}
