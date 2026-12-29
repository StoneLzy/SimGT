using System;
using System.IO;
using System.Linq;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    // Exercise the same powertrain inputs as CarPose and DriveSound, with
    // ambience and tyres muted to expose changes in the engine layer.
    static void PrintFieldPass(EngineOrders bank,string dest){
        const int hz=48000,seconds=9,quantum=hz/60;
        Directory.CreateDirectory(dest);
        using var log=new StreamWriter(Path.Combine(dest,"voices.csv"));
        float[][] red=null;
        log.WriteLine("model,t,gear,rpm,kph,gas,charge,rotor,electrical,exteriorDb,interiorDb,trafficDb");
        foreach(string key in new[]{"Evo3","Evo9","Evo9Wide","EvoX","Mazda787B","Ferrari499P","Porsche963",
                 "Z432","Z240","AZ1","Prius","FerrariGT3","FerrariGT3_69","Altezza","AltezzaAttack"}){
            bool kit=key=="AltezzaAttack",wrap=key=="FerrariGT3_69";
            string modelKey=kit?"Altezza":wrap?"FerrariGT3":key;
            int id=Array.FindIndex(Model.All,m=>m.file==modelKey);
            var model=Model.All[id];
            var setup=kit?Coachbuilder.Attack(id):Setup.Factory(id);
            if(setup.SupportsTeam69){setup.SelectTeamWrap(wrap);Check(setup.Team69==wrap,key+" wrap");}
            var v=new Vehicle(straight,setup,new Assists{automatic=true});
            if(kit)Check(setup.Built3S&&setup.TurboFitted&&v.spec.PP>=700,"700 PP track preset");
            v.Reset(500,0,model.eCVT?0:model.PrototypeERS?47:17);
            MotorDSP Build(bool cab,bool traffic)=>new MotorDSP{
                car=id,Orders=bank,level=.78f,engineMix=traffic?0:1,roadMix=0,tyreMix=0,
                trafficMix=traffic?1:0,cockpit=cab?1:0,micAxis=cab?0:-.86f,redline=v.spec.limit,
                turbo=setup.TurboFitted,turboStage=setup.turbo,antiLag=setup.antiLag,built3S=setup.Built3S,
                exhaust=setup.exhaust,intake=setup.intake};
            var motors=new[]{Build(false,false),Build(true,false),Build(false,true)};
            var buses=motors.Select(x=>new float[seconds*hz*2]).ToArray();
            var block=new float[quantum*2];var levels=new float[3];
            int minRPM=int.MaxValue,maxRPM=0;
            float recovery=0,delivery=0;
            for(int i=0;i<60*seconds;i++){
                float t=i/60f;
                float throttle=t<.45f?0:t<2.05f&&model.eCVT?.13f:t<4.65f?1:t<7.4f?0:.74f;
                float brake=t>=5.4f&&t<6.85f?.72f:0;
                var control=new Command{analog=true,autoDriver=true,throttle=throttle,brake=brake};
                for(int k=0;k<4;k++)v.Tick(control);
                minRPM=Math.Min(minRPM,(int)v.rpm);maxRPM=Math.Max(maxRPM,(int)v.rpm);
                float amps=0,rotor=0;
                if(model.PrototypeERS||model.eCVT){
                    amps=v.kers.Display*1000/v.kers.Power;
                    rotor=model.rearERS?v.rpm:.5f*(v.wheels[0].omega+v.wheels[1].omega)*Rpm*(model.eCVT?v.spec.ratios[1]:6);
                    recovery=Min(amps,recovery);delivery=Max(amps,delivery);
                }
                for(int bus=0;bus<3;bus++){
                    var m=motors[bus];
                    m.rpm=v.rpm;m.boost=v.boost;m.throttle=v.throttle;m.speed=v.Speed;
                    m.electrical=amps;m.rotorSpeed=rotor;
                    if(bus==2){
                        var other=m.left;
                        other.car=id;other.entrant=1;other.distance=6;other.pan=-.35f;other.gain=.88f;
                        other.rpm=m.rpm;other.load=m.throttle;other.boost=m.boost;other.speed=m.speed;
                        other.turbo=m.turbo;other.turboStage=m.turboStage;other.antiLag=m.antiLag;other.redline=m.redline;
                        other.exhaust=m.exhaust;other.intake=m.intake;other.built3S=m.built3S;
                        other.electrical=amps;other.rotorSpeed=rotor;other.micAxis=.82f;
                    }
                    m.Process(block,2,hz);
                    Array.Copy(block,0,buses[bus],i*block.Length,block.Length);
                    levels[bus]=10*Log10(1e-12f+block.Average(x=>x*x));
                }
                log.WriteLine(FormattableString.Invariant($"{key},{t:F4},{v.gear},{v.rpm:F0},{v.Kmh:F2},{v.throttle:F3},{v.boost:F3},{rotor:F1},{amps:F3},{levels[0]:F3},{levels[1]:F3},{levels[2]:F3}"));
            }
            if(model.eCVT)Check(minRPM<1&&maxRPM>2300,"electric coast and combustion");
            if(model.eCVT||model.PrototypeERS)Check(recovery<-.01f&&delivery>.01f,key+" electric boost and recovery");
            if(key=="FerrariGT3")red=buses;
            for(int k=0;k<3;k++){
                var wave=buses[k];
                if(wrap){
                    Check(red!=null&&red[k].SequenceEqual(wave),"Team 69 keeps 296 GT3 powertrain "+k);
                    continue;
                }
                string path=Path.Combine(dest,key+new[]{".outside",".cabin",".rival"}[k]+".wav");
                Check(wave.All(x=>float.IsFinite(x)&&Abs(x)<.95f)&&wave.Max(x=>Abs(x))>.003f,key+" unclipped microphone "+k);
                WritePcm(path,wave);
            }
            Console.WriteLine($"{key,-16} rpm {minRPM,4}..{maxRPM,5}, current {recovery:F2}..{delivery:F2}");
        }
    }
}
