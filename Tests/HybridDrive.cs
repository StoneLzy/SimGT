using System;
using System.IO;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    static void HybridDriveChecks(){
        int prius=Array.FindIndex(Model.All,m=>m.eCVT);
        int ferrari=Array.FindIndex(Model.All,m=>m.frontERS);
        int porsche=Array.FindIndex(Model.All,m=>m.rearERS);
        using var csv=new StreamWriter(".work/logs/HybridDrive.csv");
        csv.WriteLine("car,setup,s,kmh,gear,engineRPM,axleKW,frontNm,rearNm,bufferKJ,assistKW,recoveredKW,generatedKW,litres");
        foreach(int id in new[]{prius,ferrari,porsche}){
            Model m=Model.All[id];
            var pair=BuildBook.For(m.file);
            var designs=new[]{Setup.Factory(id),pair.one.Assemble(id),pair.two.Assemble(id),Coachbuilder.Make(id)};
            for(int variant=0;variant<designs.Length;variant++){
                var t=designs[variant];
                var v=new Vehicle(straight,t,new Assists());
                v.Reset(500,0);
                float when100=0,when60=0,first=999,peak=0,peakRegen=0,highest=0;
                float maxPower=0,workOut=0,workIn=0,initial=v.kers.energy;
                int tick=0;
                void Measure(Command driver){
                    float prior=v.Kmh,previous=v.rpm;
                    var wheels=v.wheels;
                    float front=(wheels[0].omega+wheels[1].omega)*.5f;
                    float rear=(wheels[2].omega+wheels[3].omega)*.5f;
                    v.Tick(driver);
                    var k=v.kers;var c=v.coupling;
                    float total=c.frontTorque*front+c.rearTorque*rear;
                    float rated=(m.eCVT?PowerSplit.Budget(v.spec):v.spec.hp*735.49875f);
                    Check(total<=rated*v.spec.transmissionEfficiency+1,m.file+" net output");
                    if(m.eCVT){
                        Check(v.gear==1&&v.shifts==0&&v.shift==0&&c.rearTorque==0,"single continuous front drive");
                        Check(Abs(v.rpm-previous)<28&&v.rpm<=v.spec.peak+.01f,"crank slew without gear changes");
                    }else{
                        Check(c.pressure==0&&(!m.rearERS||c.frontTorque==0),"no mechanical centre shaft");
                        float net=v.shaftTorque*v.spec.ratios[v.gear]*rear*v.spec.transmissionEfficiency;
                        Check(Abs(total-net)<.5f,"hybrid axle work equals single gearbox budget");
                        Check(c.frontTorque==0||v.vf>Kers.FrontThreshold&&v.brake<=.01f&&m.frontERS,"190 km/h front threshold");
                    }
                    Check(k.assist*k.recovered==0&&k.energy>=0&&k.energy<=k.Window&&k.assist<=k.Power+.1f&&k.recovered<=k.Power+.1f,"energy and power bounds");
                    workOut+=k.assist*Step;workIn+=(k.recovered+k.exhaust)*Step;
                    peak=Max(peak,k.assist);peakRegen=Max(peakRegen,k.recovered);
                    if(c.frontTorque>0)first=Min(first,v.vf*3.6f);
                    maxPower=Max(maxPower,total);highest=Max(highest,v.Kmh);
                    if(when100==0&&v.Kmh>=100)when100=(tick+Inverse(prior,v.Kmh,100))*Step;
                    if(when60==0&&v.Kmh>=96.56064f)when60=(tick+Inverse(prior,v.Kmh,96.56064f))*Step;
                    if(tick%12==0)
                        csv.WriteLine($"{m.file},{variant},{tick*Step:F3},{v.Kmh:F3},{v.gear},{v.rpm:F1},{total*.001f:F2},{c.frontTorque:F2},{c.rearTorque:F2},{k.energy*.001f:F3},{k.assist*.001f:F3},{k.recovered*.001f:F3},{k.exhaust*.001f:F3},{v.fuel:F5}");
                    tick++;
                }
                Grid(v);
                for(int j=0;j<(m.eCVT?48:14)*240;j++)Measure(floorIt);
                Check(when100>0&&highest>(m.eCVT?144:214)&&peak>1000&&v.fuel<v.Capacity,m.file+" drive and deployment");
                Check(!m.frontERS||first>=190&&first<195,"frontend starts only at speed");
                if(m.eCVT&&variant==0)Check(when100>10&&when100<10.8f&&highest>175&&highest<181,"stock e-CVT performance");
                for(int j=0;j<240*7&&v.Kmh>7;j++)Measure(emergency);
                Check(peakRegen>15000,m.file+" braking recovery");
                float residual=Abs(initial+workIn*Kers.ChargeEfficiency-workOut/Kers.DriveEfficiency-v.kers.energy);
                Check(residual<350,m.file+" conservation over acceleration and stop");
                float charged=v.kers.energy;v.Reset(500,0);
                Check(v.kers.energy==charged&&v.kers.assist==0&&v.kers.recovered==0,"no recharge on reset");
                Console.WriteLine($"{m.file} {variant} 0-60mph {when60:F2}s 0-100 {when100:F2}s peak {highest:F1} km/h axle {maxPower/1000:F2} kW electric {peak/1000:F2} recovery {peakRegen/1000:F2} kW front {(first<999?first.ToString("F3")+" km/h":"off")} balance {residual:F1} J");
            }
        }

        var pedal=new Command{autoDriver=true,throttle=.14f,analog=true};
        var light=New(prius);
        var start=light.kers.energy;
        for(int j=0;j<480;j++)light.Tick(pedal);
        Check(light.rpm==0&&light.Kmh>2&&light.fuel==light.Capacity&&light.kers.energy<start,"low-speed EV and no petrol idle");
        var reverse=New(prius,aids:new Assists{automatic=false});
        for(int j=0;j<480;j++)reverse.Tick(new Command{down=true,throttle=.32f});
        Check(reverse.gear==0&&reverse.vf<-.5f&&reverse.rpm==0&&reverse.fuel==reverse.Capacity,"electric reverse");
        var manual=New(prius,aids:new Assists{automatic=false});
        for(int j=0;j<240*14;j++)manual.Tick(new Command{up=(j&3)==0,throttle=1,analog=true});
        Check(manual.Kmh>100&&manual.gear==1&&manual.shifts==0,"manual upshift does not make a synthetic ratio");

        var coast=New(prius,speed:92);
        var glide=New(prius,speed:92);
        var full=New(prius,speed:92);full.kers.energy=full.kers.Window;
        var off=New(prius,speed:92,edit:t=>t.response=0);
        float stored=coast.kers.energy;
        for(int j=0;j<480;j++){
            coast.Tick(default);off.Tick(default);full.Tick(default);
            glide.Tick(new Command{throttle=.052f,directThrottle=true,autoDriver=true});
        }
        Check(coast.Kmh<off.Kmh&&off.Kmh<glide.Kmh,"coast, compression and neutral pedal");
        Check(coast.kers.energy>stored&&glide.kers.energy==stored&&full.kers.recovered==0,"lift recovery headroom");
        Check(full.DriveTorque<0&&full.Kmh<glide.Kmh&&Abs(full.Kmh-off.Kmh)<.02f,"engine braking without charging");
        Console.WriteLine($"Prius 92 km/h after 2s lift {coast.Kmh:F2} compression {off.Kmh:F2} glide {glide.Kmh:F2} km/h recharge {(coast.kers.energy-stored)/1000:F1} kJ");

        var restart=New(prius,speed:12);
        restart.kers.energy=0;
        for(int j=0;j<480;j++)restart.Tick(pedal);
        Check(restart.rpm>900&&restart.kers.energy>2000&&restart.fuel<restart.Capacity,"MG1 restores the depleted pack under low load");
        var legacy=Setup.Factory(prius);
        legacy.gear3=117;legacy.gear7=83;
        legacy.NormaliseSpec();
        var savedSpec=new Spec(legacy);
        Check(savedSpec.ratios.Length==2&&savedSpec.setup.gear3==117&&savedSpec.setup.gear7==83&&
            savedSpec.PP==new Spec(Setup.Factory(prius)).PP,"old ratio fields persist without synthetic gears");

        var limit=New(ferrari,9,speed:220,edit:t=>{t.centre=1;t.driveSplit=9;});
        var below=New(ferrari,9,speed:143,edit:t=>{t.centre=1;t.driveSplit=75;});
        var depleted=New(ferrari,9,speed:220);depleted.kers.energy=0;
        float ratio=0;
        for(int j=0;j<144;j++){
            limit.Tick(floorIt);below.Tick(floorIt);depleted.Tick(floorIt);
            Check(below.coupling.frontTorque==0&&depleted.coupling.frontTorque==0,"manual override and depleted buffer");
            ratio=Max(ratio,limit.coupling.share);
        }
        Check(ratio>.08f&&ratio<.091f,"LMH manual torque cap");
        var empty=New(porsche,9,speed:165);empty.kers.energy=0;
        var chargedP=New(porsche,9,speed:165);
        for(int j=0;j<240*3;j++){empty.Tick(floorIt);chargedP.Tick(floorIt);}
        Check(Abs(empty.Kmh-chargedP.Kmh)<.15f&&chargedP.fuel>empty.fuel,"963 electric share replaces fuel");
        foreach(int id in new[]{prius,ferrari,porsche}){
            var hand=New(id,speed:100);
            var saved=hand.kers.energy;
            for(int i=0;i<240;i++)hand.Tick(new Command{handbrake=1});
            Check(hand.kers.energy==saved&&hand.kers.recovered==0,"parking brake cannot charge");
        }
        var bank=new EngineOrders(File.ReadAllBytes("Assets/Resources/Audio/Orders.bytes"),
            File.ReadAllBytes("Assets/Resources/Audio/Trackside.bytes"));
        float[] Engine(int car,bool rival,float rpm,float rotor,float power){
            var m=new MotorDSP{car=car,Orders=bank,roadMix=0,tyreMix=0,engineMix=rival?0:1,
                level=.75f,rpm=rpm,rotorSpeed=rotor,electrical=power,throttle=.12f};
            var other=m.left;
            other.entrant=1;other.gain=rival?.8f:0;other.car=car;other.load=m.throttle;
            other.rpm=rpm;other.rotorSpeed=rotor;other.electrical=power;
            var block=new float[4800];
            m.Process(block,1,48000);
            m.Process(block,1,48000);
            return block;
        }
        float Rms(float[] a,float[] b=null){
            float power=0;
            for(int i=0;i<a.Length;i++)power+=Sq(a[i]-(b==null?0:b[i]));
            return Sqrt(power/a.Length);
        }
        foreach(bool rival in new[]{false,true}){
            float[] still=Engine(prius,rival,0,0,0);
            float[] roll=Engine(prius,rival,0,1800,.5f);
            float[] brake=Engine(prius,rival,0,1800,-.5f);
            float[] firing=Engine(prius,rival,3200,1800,.5f);
            Check(Rms(still)<.00001f&&Rms(roll)>.0001f&&Rms(roll,brake)>.00001f,"EV roll, recovery and parked silence");
            Check(Rms(firing)>Rms(roll)*2,"engine restart layer");
            foreach(int id in new[]{ferrari,porsche}){
                var on=Engine(id,rival,6800,6200,.75f);
                var silent=Engine(id,rival,6800,6200,0);
                Check(Rms(on,silent)>.00001f&&Rms(on,silent)<Rms(silent)*.25f,"blended prototype assist");
            }
            Console.WriteLine($"Prius {(rival?"rival":"driver")} RMS stop {Rms(still):F6} roll {Rms(roll):F6} firing {Rms(firing):F6}");
        }
    }
}
