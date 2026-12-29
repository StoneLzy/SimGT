using System;
using System.IO;
using System.Diagnostics;
using SimGT;

static partial class Podium
{
    // Time the weekend briefing and one minute of eight-car simulation
    // separately. Leave road loading, car building and warm-ups out.
    static void Cost(string output){
        string path=Path.Combine(output,"cost.csv");
        using var log=new StreamWriter(path);
        log.WriteLine("track,sky,run,briefMs,briefBytes,stepUs,raceBytes");
        foreach(string code in new[]{"TC","NG"}){
            var r=Course(code);
            if(!r.LoadProLine(File.ReadAllBytes("Assets/Resources/School/ProLines.bytes"))||
               !r.LoadGhostPace(File.ReadAllBytes($"Assets/Resources/School/{code}.bytes")))throw new Exception(code);
            foreach(var sky in new[]{Sky.Day,Sky.Storm}){
                var t=Setup.Factory(2);t.tyre=Weather.GridTyre(sky,t.tyre);
                for(int k=-2;k<5;k++){
                    var s=new Session(r,t,new Assists(),Discipline.Sprint,sky,2,3,directing:true);
                    long alloc=GC.GetAllocatedBytesForCurrentThread(),start=Stopwatch.GetTimestamp();
                    s.BriefDrivers(572);
                    double budget=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    long brief=GC.GetAllocatedBytesForCurrentThread()-alloc;
                    for(int j=0;j<180;j++)s.Stage(.85f,1f/60);
                    alloc=GC.GetAllocatedBytesForCurrentThread();start=Stopwatch.GetTimestamp();
                    for(int i=0;i<14400;i++)s.StepOnce(default);
                    double step=Stopwatch.GetElapsedTime(start).TotalMicroseconds/14400;
                    long delta=GC.GetAllocatedBytesForCurrentThread()-alloc;
                    if(k>=0)log.WriteLine($"{code},{sky},{k},{budget:F4},{brief},{step:F3},{delta}");
                }
            }
        }
        Console.WriteLine("20 samples. "+path);
    }
}
