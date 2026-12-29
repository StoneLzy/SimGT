using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    static void Rotors(){
        passed=failed=0;
        using var log=new StreamWriter(".work/logs/Brakes.csv");
        log.WriteLine("Model,Speed,Single100,FrontLeft,FrontRight,RearLeft,RearRight,Core,Fade60s");
        for(int i=0;i<Model.All.Length;i++){
            var cold=New(i);BrakeTest(cold);
            float light=cold.wheels.Max(w=>w.RotorTemperature);
            Check(light<400,cold.spec.model.code+" no glow after ordinary braking");
            var m=cold.spec.model;var v=New(i,Setup.Factory(i).tyre);
            float heat=0;
            int speed=m.hp>420?255:m.hp>200?215:135;
            for(int n=0;n<3;n++){
                v.Reset(200,0,speed/3.6f);
                for(int j=0;j<12*240&&v.Kmh>65;j++){
                    v.Tick(emergency);heat=Max(heat,v.wheels.Max(w=>w.RotorTemperature));
                }
            }
            var w=v.wheels;
            string row=$"{m.code},{speed},{light:F0},{w[0].RotorTemperature:F0},{w[1].RotorTemperature:F0},{w[2].RotorTemperature:F0},{w[3].RotorTemperature:F0},{w[0].brakeHeat:F0}";
            var original=w[0].RotorTemperature;
            v.Fit(Tyre.Rain);Check(w[0].RotorTemperature==original,"fit retains heat "+i);
            for(int j=0;j<60*240;j++)foreach(var t in w)t.BrakeEnergy(0,32,25,0,0,Step);
            Check(w.Max(t=>t.RotorTemperature)<heat*.4f,"cooling "+i);
            log.WriteLine(row+$",{w[0].RotorTemperature:F0}");
        }
        foreach(int id in new[]{5,11,17,30}){
            var road=Course("MN");
            var session=new Session(road,Setup.Factory(id),new Assists(),Discipline.TimeTrial,Sky.Day,1,2,true);
            var max=new float[4];float peakTime=0,s=0;int tick=0;
            while(session.player.completed<2&&session.time<400){
                session.StepOnce(default);
                var v=session.player.car;
                for(int j=0;j<4;j++){
                    var value=v.wheels[j].RotorTemperature;
                    if(value>max[j]){
                        if(value>max.Max()){peakTime=session.time;s=v.s;}
                        max[j]=value;
                    }
                }
                tick++;
            }
            Console.WriteLine($"BRAKE {id} {s:F0} m at {peakTime:F1}s front {max[0]:F1}/{max[1]:F1} rear {max[2]:F1}/{max[3]:F1}");
        }
        Complete();
    }
    static void TankChecks(){
        foreach(var item in new[]{("FD",76),("R35",71),("Abarth",35),("City",0),("Hako",100),
            ("E30",62),("Hybrid",62),("LMS",120),("Altezza",60),("Evo3",50),("Evo9",55),("Evo9Wide",55),("EvoX",55)})
            Check(Model.All.Single(m=>m.file==item.Item1).FuelLitres==item.Item2,"reference tank "+item.Item1);
        for(int id=0;id<Model.All.Length;id++){
            var v=New(id);var m=v.spec.model;
            int capacity=m.Electric?100:m.FuelLitres;
            Check(capacity>0&&m.Electric==(m.FuelLitres==0)&&v.Capacity==capacity,"capacity "+m.file);
            Check(v.Stored==capacity&&v.Remaining==1&&v.fuel==m.FuelLitres,"full grid "+m.file);
            Check(Abs(v.Mass-v.spec.mass-.741f*m.FuelLitres)<.001f,"full mass "+m.file);
            if(!m.Electric){
                for(int i=0;i<240;i++)v.Tick(default);
                if(m.eCVT)Check(v.rpm==0&&v.Stored==capacity,"automatic petrol stop "+m.file);
                else Check(Abs((capacity-v.Stored)-.00029f)<.00002f,"idle consumption "+m.file);
            }
            v.ServiceEnergy(capacity*.375f);
            v.Reset(500,0,0);
            Check(Abs(v.Remaining-.375f)<.00001f&&Abs(v.Stored-capacity*.375f)<.0001f,"reset retains supply "+m.file);
            Check(Abs(v.Mass-v.spec.mass-.741f*m.FuelLitres*.375f)<.001f,"part load mass "+m.file);
            v.ServiceEnergy(0);
            Check(v.Stored==0&&v.Mass==v.spec.mass&&v.Remaining==0,"empty "+m.file);
            v.ServiceEnergy(capacity+20);
            Check(v.Stored==capacity&&v.Remaining==1,"cap overfill "+m.file);
            v.ServiceEnergy(1);v.ServiceEnergy();
            Check(v.Stored==capacity&&v.Remaining==1,"refill "+m.file);
        }
        var s=new Session(Course("TC"),Setup.Factory(5),new Assists(),Discipline.Sprint,Sky.Day,4,3,
            entries:8,initialEnergy:11,directing:true);
        Check(s.player.car.Stored==11&&s.field.Length==8,"part-load directed grid");
        foreach(var e in s.field){
            int max=e.car.spec.model.EnergyCapacity;
            Check(e.energyOrder==max&&e.energyAtStart==e.car.Stored&&
                (e==s.player||e.car.Stored==max),"entrant supply "+e.car.spec.model.file);
        }
        Console.WriteLine($"Energy capacities: {Model.All.Length} cars, {Model.All.Select(m=>m.FuelLitres).Where(n=>n>0).Distinct().Count()} tank sizes");
    }
    static void FuelService(){
        passed=failed=0;
        TankChecks();
        foreach(int id in new[]{5,23,17,32}){
            var road=Course("TC");
            bool electric=Model.All[id].Electric;
            int energy=electric?48:13;
            foreach(int amount in new[]{0,9,Model.All[id].EnergyCapacity})foreach(int type in new[]{0,1,2}){
                if(type==1&&amount==0||type==2&&amount<9)continue;
                var s=new Session(road,Setup.Factory(id),new Assists(),Discipline.TimeTrial,Sky.Day,1,2,true,1,initialEnergy:energy);
                var p=s.player;var v=p.car;
                var original=v.tyre;
                Check(Abs(v.Stored-energy)<.0001f,"grid energy "+id);
                Check(Abs(v.Mass-v.spec.mass-(electric?0:.741f*energy))<.001f,"grid mass "+id);
                while(s.time<20)s.StepOnce(default);
                s.Request();s.SelectTyre(Tyre.SportSoft);
                p.keepSet=type==1;p.energyOrder=Math.Min(amount,v.Capacity);
                while(!p.InBox&&s.time<200)s.StepOnce(default);
                Check(p.InBox,"connected "+id);
                float wear=v.Wear,before=v.Stored,mass=v.Mass,expected=p.EstimateService();
                bool cut=false;float last=before;
                while(p.InBox&&s.time<240){
                    s.StepOnce(default);
                    Check(v.Stored>=last-.00001f&&v.Stored<=v.Capacity+.0001f,"meter");
                    last=v.Stored;
                    if(type==2&&!cut&&p.delivered>1.6f){s.EndFill();cut=true;}
                }
                float added=v.Stored-before;
                if(type!=2)Check(Abs(added-Min(amount,v.Capacity-before))<.001f&&Abs(expected-p.boxTime)<=Step+.0002f,"correct delivery and time");
                else Check(cut&&added>=1.6f&&added<1.7f&&p.boxTime<expected,"early cut");
                Check(p.stops==1&&p.service==Service.Exit,"exit");
                Check(Abs(v.Mass-mass-(electric?0:added*.741f))<.001f,"mass change");
                Check(type==1?v.Wear==wear&&v.tyre==original:v.Wear==0&&v.tyre==Tyre.SportSoft,"wheel work");
                Console.WriteLine($"{id} requested {amount} delivered {added:F3} tyres {!p.keepSet} time {p.boxTime:F2}s");
            }
        }
        Complete();
    }
}

