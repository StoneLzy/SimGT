using System;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    // Tests/run shifts. Compare the crank with the driven wheels, not with
    // vehicle speed: genuine wheelspin must remain audible and measurable.
    static void GearChangeChecks(){
        var road=Course("FJ");
        int stock=0,modified=0,manual=0,down=0,cars=0,failures=0;
        float peak=0,otherPeak=0;
        void Check(bool ok,string message){
            if(ok)return;
            if(++failures<=10)Console.WriteLine(message);
        }
        float InputRPM(Vehicle v){
            var m=v.spec.model;var w=v.wheels;
            float front=(w[0].omega+w[1].omega)*.5f*m.radiusF;
            float rear=(w[2].omega+w[3].omega)*.5f*m.radiusR;
            return Lerp(rear,front,v.coupling.pressure)*v.spec.ratios[v.gear]*Rpm/m.radius;
        }
        for(int id=0;id<Model.All.Length;id++){
            var m=Model.All[id];
            if(m.Electric||m.Gears<2)continue;
            cars++;
            for(int test=0;test<4;test++){
                bool custom=test==1,stick=test==2,part=test==3;
                var t=custom?Coachbuilder.Make(id):Setup.Factory(id);
                var v=new Vehicle(road,t,new Assists{automatic=!stick,tc=stick?0:2});
                v.Reset(60,0,9);
                int window=0,shifts=0;
                float excess=0,prior=0;
                bool rising=false;
                for(int i=0;i<2160;i++){
                    int gear=v.gear;
                    float rpm=v.rpm;
                    bool lift=i>=1560;
                    v.Tick(new Command{throttle=lift?0:part?.48f:1,keyboard=!part&&!stick,
                        directThrottle=part||stick,brake=i>=1650?.67f:0,directBrake=true,
                        up=stick&&!lift&&v.shift<=0&&v.rpm>v.spec.peak*.96f});
                    if(v.vf<2||v.outside>1||v.wallHits>0)break;
                    if(v.gear!=gear){
                        rising=v.gear>gear;prior=rpm;window=54;excess=0;
                        if(rising)shifts++;
                    }
                    if(window==0||v.shift>0)continue;
                    if(!rising){
                        if(window==54&&InputRPM(v)>prior+300&&v.rpm>prior+150)down++;
                        window=0;continue;
                    }
                    excess=Max(excess,v.rpm-InputRPM(v));
                    if(--window!=0)continue;
                    if(custom)modified++;else if(stick)manual++;else if(!part)stock++;
                    if(test==0)peak=Max(peak,excess);else otherPeak=Max(otherPeak,excess);
                    Check(excess<(test==0?200:350),$"{m.file} run {test}, gear {v.gear}, flare {excess:F0} rpm");
                    Check(v.clutch>.95f,$"{m.file} clutch not re-engaged");
                    if(!lift&&!part)Check(v.requestedThrottle>.99f,$"{m.file} accelerator dropped");
                }
                if(test==0)Check(shifts>0,$"No full throttle upshift in {m.file}");
            }
        }
        Console.WriteLine($"SHIFTS {cars} cars. Stock {stock}, tuned {modified}, manual {manual}, downshift blips {down}. Peak excess {peak:F1} rpm stock or {otherPeak:F1} rpm in other runs.");
        Check(stock>=cars&&manual>0&&modified>0&&down>0,"Missing coverage");
        if(failures>0)throw new Exception($"Gear change regressions: {failures}");
    }
}
