using System;
using System.IO;
using System.Linq;
using static System.MathF;
using static SimGT.SMath;
using SimGT;
partial class Probe{
    static void Trace(string[] args){
        string code=args[1];
        int id=int.Parse(args[2]);
        int water=int.Parse(args[3]);
        int end=int.Parse(args[4]);
        var road=Course(code);var v=New(id,water==1?4:1,water,track:road);
        v.Reset(-63,0,26);
        var driver=new Driver(v);Command input=default;
        using var file=new StreamWriter($".work/logs/{code}-{id}-{water}.csv");
        file.WriteLine("time,s,kmh,demand,d,line,steer,yaw,lat,gas,brake,grade,load,edge,FL,FR,RL,RR,wear,grip,pitch,roll,road");
        for(int k=0;v.s<end&&k<240*500;k++){
            if(k%4==0)input=driver.Drive(Step*4);
            v.Tick(input);
            if(k%12!=0)continue;
            var ws=v.wheels;
            float edge=ws.Max(w=>w.contact.kerb),load=ws.Sum(w=>w.load)/v.Mass/G;
            file.WriteLine($"{k*Step:F2},{v.s:F1},{v.Kmh:F1},{driver.desired*3.6f:F1},{v.d:F2},{v.current.line:F2},{input.steer:F2},{v.yawRate:F2},{v.vr:F2},{input.throttle:F2},{input.brake:F2},{v.current.grade*100:F1},{load:F2},{edge:F2},{ws[0].travel*1000:F1},{ws[1].travel*1000:F1},{ws[2].travel*1000:F1},{ws[3].travel*1000:F1},{v.Wear:F3},{driver.pace.estimate:F2},{v.pitch/Rad:F2},{v.roll/Rad:F2},{v.current.width:F2}");
        }
        Console.WriteLine($"Trace {code} {id} {v.s:F0} m off {v.offTime:F2}s walls {v.wallHits}");
    }
}

