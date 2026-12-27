using System;
using System.IO;
using SimGT;
using static System.MathF;
partial class Probe
{
    static void Laps(string[] args)
    {
        int count=args.Length>1?int.Parse(args[1]):1;
        foreach(string code in args.Length>2?args[2].Split(','):new[]{"TC","LS","SZ","FJ"}){
            var road=Course(code);
            for(int index=0;index<Model.All.Length;index++){
                foreach(int rain in new[]{0,1}){
                    var setup=Setup.Factory(index);
                    if(rain==1)setup.tyre=4;
                    var v=new Vehicle(road,setup,new Assists(),rain);
                    v.Reset(-12,0);
                    var ai=new Driver(v);
                    int lap=0;float worst=0,travel=0,peak=0,pitch=0,alpha=0;Command cmd=default;
                    using var log=new StreamWriter($".work/logs/{code}-{index}-{rain}.csv");
                    log.WriteLine("t,s,d,line,v,target,steer,throttle,brake,gx,gz,slip,gear,rpm,load,travel,body,roll,pitch,off,hits,temp");
                    for(int i=0;i<240*310*count;i++){
                        float t=i*SMath.Step;
                        if(i%4==0)cmd=ai.Drive(SMath.Step*4);
                        v.Tick(cmd);
                        var w=v.wheels[0];
                        worst=Max(worst,Abs(v.d)-v.current.width);travel=Max(travel,Abs(w.travel));
                        peak=Max(peak,Abs(v.lateralG));pitch=Max(pitch,Abs(v.pitch));alpha=Max(alpha,Abs(v.vr)/Max(5,v.vf));
                        if(i%12==0)log.WriteLine(FormattableString.Invariant($"{t:F2},{v.s:F2},{v.d:F2},{v.current.line:F2},{v.Kmh:F2},{ai.desired*3.6:F2},{v.steer/SMath.Rad:F2},{v.throttle:F2},{v.brake:F2},{v.lateralG:F2},{v.longitudinalG:F2},{v.vr:F1},{v.gear},{v.rpm:F0},{w.load:F0},{w.travel:F3},{v.height:F3},{v.roll:F3},{v.pitch:F3},{v.outside},{v.wallHits},{v.Temp:F1}"));
                        if(v.s>(lap+1)*road.length){lap++;if(lap>=count)break;}
                    }
                    Console.WriteLine($"{code} {index} {(rain==0?"dry":"wet")} {lap} laps {v.s:F0} m {v.distance:F0} travelled, peak {v.topSpeed*3.6f:F1} km/h, edge {worst:F1}, hits {v.wallHits} dirt {v.offTime:F1}, peak {peak:F2}g travel {travel*1000:F0} pitch {pitch/SMath.Rad:F1} beta {alpha:F2} temp {v.Temp:F0} wear {v.Wear:P1}");
                }
            }
        }
    }
}
