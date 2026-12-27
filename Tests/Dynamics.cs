using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    static int passed,failed;
    static void Check(bool ok,string name){
        if(ok)passed++;else{failed++;Console.WriteLine($"FAIL {name}");}
    }
    static void Complete(){
        Console.WriteLine($"Verified {passed+failed} conditions, {failed} failures");
        if(failed>0)Environment.ExitCode=1;
    }
    static void Safe(Vehicle v,string label){
        Check(float.IsFinite(v.Speed+v.rpm+v.height+v.roll+v.yaw+v.pitch+v.s+v.steer)&&
            v.wheels.All(w=>w.load>=0&&float.IsFinite(w.omega+w.wear+w.load+w.temperature+w.fx+w.fy+w.travel))&&
            v.Speed<153&&Abs(v.roll)<1&&Abs(v.pitch)<1,label+" finite and bounded");
    }

    static void Lab(string[] args){
        passed=failed=0;
        using var csv=new StreamWriter(".work/logs/measured.csv");
        csv.WriteLine("Car,ZeroTo100s,Top120kmh,Stop100m,StopRainSportm,StopWetm,ABSoffWetm,TCSmax,TCSoffMax,ForwardG,FrontBrakingPct,PeakLatG,PeakRollDeg,PeakPitchDeg,SteeringDeg,ReturnDeg");
        for(int id=0;id<Model.All.Length;id++){
            var model=Model.All[id];
            string m=model.code;
            // The original six-car suite assumed a petrol performance car.
            // Keep those targets and evaluate city cars, the speed-limited
            // EV and aero race cars against their respective constraints.
            bool lightPower=model.hp/model.mass<.148f;
            bool competition=model.Competition;
            // VW quotes 35 s for the 34 PS 1200. A 133 km/h minimum and
            // 21 s maximum for hatchbacks are not applicable to this car.
            bool type1=model.file=="Bug";
            var v=New(id);
            for(int i=0;i<240;i++)v.Tick(new Command{autoDriver=true});
            Safe(v,m+" idle");
            float mass=v.Mass;
            Check(Abs(v.wheels.Sum(w=>w.load)-mass*G)<.01*mass*G,m+" static loads equal vehicle weight");
            Check(Abs(v.wheels[0].load-v.wheels[1].load)<.01f*mass*G,m+" side balance");
            Check(Abs(v.wheels.Take(2).Sum(w=>w.load)/(mass*G)-v.spec.model.front)<.004f,m+" front weight");
            var a=New(id);
            float time=Accelerate(a);
            float upper=lightPower?Min(21,1.355f*model.mass/model.hp+1.21f):9.4f;
            Check(type1?time>33&&time<37:time>(competition?1.92f:2.4f)&&time<upper,m+" 100 km/h");
            Check(a.shifts>=1||a.spec.SpeedInGear(1,a.spec.limit)*3.6>100,m+" automatic gear shift");
            Check((model.Electric?a.battery.Charge>.92f&&a.battery.Charge<1:a.fuel>31&&a.fuel<34)&&a.Wear>0,m+" energy & tyre usage");
            float straightYaw=Abs(a.yaw);
            Check(straightYaw<.01&&Abs(a.d)<.22,m+" straight launch symmetry");
            for(int i=0;i<(120-time)*240;i++)a.Tick(floorIt);
            float vmax=a.topSpeed*3.6f;
            Check((type1?vmax>108&&vmax<120:model.Electric?vmax>139&&vmax<148:vmax>(lightPower?133:193)&&vmax<357)&&a.wallHits==0,m+" full-throttle stability");
            Safe(a,m+" Vmax");

            float dry=BrakeTest(New(id));
            float wet=BrakeTest(New(id,rain:1));
            float rain=BrakeTest(New(id,4,1));
            float noabs=BrakeTest(New(id,1,1,aids:new Assists{abs=false}));
            Check(dry>(competition?22:28)&&dry<(competition?34:49)&&wet>dry*1.12f&&rain<wet*.94f,m+" surface and wet tyre separation");
            Check(noabs>wet*1.04f,m+" ABS benefit on wet asphalt");
            var stop=New(id,speed:100);
            bool abs=false;
            float front=0,pitch=0;
            for(int i=0;i<480;i++){
                stop.Tick(emergency);
                front=Max(front,stop.wheels.Take(2).Sum(w=>w.load)/Max(1,stop.wheels.Sum(w=>w.load)));
                pitch=Max(pitch,-stop.pitch/Rad);abs|=stop.absActive;
            }
            Check(abs,m+" anti-lock engagement");
            Check(front>stop.spec.model.front+.096f&&front<.986f&&pitch>.36f,m+" forward transfer");
            Check(stop.wheels.Max(w=>w.brakeHeat)>50,m+" heat under braking");
            var launch=New(id);Grid(launch);
            float thrust=0;
            for(int i=0;i<180;i++){
                launch.Tick(floorIt);thrust=Max(launch.longitudinalG,thrust);
            }
            Check(thrust>.236&&launch.pitch>0,m+" squat under power");
            float Spin(int level){
                var car=New(id,1,1,aids:new Assists{tc=level});
                Grid(car);float largest=0;
                for(int i=0;i<600;i++){
                    car.Tick(floorIt);
                    foreach(var w in car.wheels)largest=Max(largest,w.slip);
                }
                Safe(car,m+" wet launch");
                return largest;
            }
            float limited=Spin(2),loose=Spin(0);
            Check(limited<.68f&&limited<=loose+.041f,m+" controllable wet wheelspin");
            var turn=New(id,speed:91);
            float roll=0,lat=0;
            for(int i=0;i<285;i++){
                turn.Tick(new Command{steer=1,throttle=.173f});
                roll=Max(roll,turn.roll/Rad);lat=Max(lat,turn.lateralG);
            }
            Check(roll>.37f&&roll<9.4f&&lat>.56f&&lat<1.62f,m+" roll and lateral acceleration");
            Check(turn.wheels[0].load+turn.wheels[2].load>turn.wheels[1].load+turn.wheels[3].load,m+" transfer to outside wheels");
            Check(turn.wheels[1].steer>turn.wheels[0].steer&&turn.steer<.36f,m+" speed steering and Ackermann");
            float sweep=turn.steer/Rad;
            for(int i=0;i<285;i++)turn.Tick(default);
            float returned=turn.steer/Rad;
            Check(Abs(returned)<1&&Abs(turn.yawRate)<.39f&&Abs(turn.vr)<2.4f,m+" keyboard unwind and lift off");
            Safe(turn,m+" step steer");
            var analog=New(id,speed:91);
            var digital=New(id,speed:91);
            for(int i=0;i<35;i++){
                analog.Tick(new Command{steer=.2f,analog=true});
                digital.Tick(new Command{steer=1});
            }
            Check(analog.steer>0&&analog.steer<digital.steer*.56f,m+" gamepad fine travel");
            var reverse=New(id);
            for(int i=0;i<480;i++)reverse.Tick(new Command{brake=1});
            Check(reverse.gear==0&&reverse.vf< -1,m+" reverse from rest");
            for(int i=0;i<850;i++)reverse.Tick(new Command{throttle=1});
            Check(reverse.gear>=1&&reverse.vf>1,m+" return from reverse");
            var noFuel=New(id);if(model.Electric)noFuel.battery.joules=0;else noFuel.fuel=0;
            for(int i=0;i<480;i++)noFuel.Tick(floorIt);
            Check(noFuel.Speed<.1f,m+" no energy no launch");
            Console.WriteLine($"{m,-6} {time:F2}s {vmax,5:F1}km/h brake {dry:F1}/{wet:F1}/{rain:F1}/{noabs:F1}m  spin {limited:F2}/{loose:F2}  lat {lat:F2}g roll {roll:F1} front {front*100:F0}%  rack {sweep:F2} -> {returned:F2}");
            csv.WriteLine(FormattableString.Invariant($"{m},{time:F3},{vmax:F1},{dry:F2},{wet:F2},{rain:F2},{noabs:F2},{limited:F3},{loose:F3},{thrust:F3},{front*100:F1},{lat:F3},{roll:F2},{pitch:F2},{sweep:F2},{returned:F2}"));
        }
        Complete();
    }
}
