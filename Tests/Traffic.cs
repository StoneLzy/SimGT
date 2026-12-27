using System;
using System.IO;
using SimGT;
using System.Globalization;
partial class Probe
{
    // Per-car 10 Hz engineering trace, without the Unity renderer.
    static void Traffic(string[] args)
    {
        string track=args.Length>1?args[1]:"TC";
        int car=args.Length>2?int.Parse(args[2]):3;
        int count=args.Length>3?int.Parse(args[3]):4;
        var road=Course(track);
        var tune=Setup.Factory(car);
        Sky sky=args.Length>4?Enum.Parse<Sky>(args[4]):car%2!=0?Sky.Rain:Sky.Day;
        if(Weather.WetWeekend(sky))tune.tyre=(int)Tyre.Rain;
        var s=new Session(road,tune,new Assists(),count>=4?Discipline.Endurance:Discipline.Sprint,sky,count,args.Length>5?int.Parse(args[5]):1,true);
        for(int k=0;k<180;k++)s.Stage(1,1/60f);
        using var output=new StreamWriter($".work/logs/Traffic-{track}-{car}.csv");
        output.WriteLine("time,id,model,s,d,line,lane,width,kmh,target,steer,brake,gas,yaw,lat,yawrate,wear,temperature,water,brakeTemp,contacts,resets,wall,service,tyre,front,rear,sideslip");
        for(int j=0;j<240*(225*count+211)&&!s.Classified;j++){
            if(s.Ended)s.Classify(1);else s.StepOnce(default);
            if(j%24!=0)continue;
            foreach(var e in s.field){
                var v=e.car;
                var w=v.wheels;
                float maxHeat=Math.Max(w[0].brakeHeat,w[1].brakeHeat);
                float lift=(w[0].liftFraction+w[1].liftFraction)*.5f;
                output.WriteLine(FormattableString.Invariant($"{s.time:F2},{e.id},{v.spec.model.code},{v.s:F2},{v.d:F2},{v.current.line:F2},{e.ai.lane:F2},{v.current.width:F2},{v.Kmh:F1},{3.6*e.ai.desired:F1},{v.steer:F3},{v.brake:F2},{v.throttle:F2},{SMath.WrapAngle(v.yaw-v.current.t.Angle):F3},{v.vr:F3},{v.yawRate:F3},{v.Wear:F3},{v.Temp:F1},{lift:F3},{maxHeat:F0},{e.contacts},{e.resets},{v.wallHits},{(int)e.service},{(int)v.tyre},{.5f*(w[0].wear+w[1].wear):F3},{.5f*(w[2].wear+w[3].wear):F3},{MathF.Atan2(v.vr-v.yawRate*v.spec.rear,MathF.Max(1,v.vf)):F4}"));
            }
        }
        foreach(var e in s.field)Console.WriteLine($"{e.id} {e.car.spec.model.code} lap {e.completed} {e.car.s:F1}m contacts {e.contacts} resets {e.resets} wall {e.car.wallHits} stops {e.stops}");
    }
}
