using System;
using System.IO;
using static System.MathF;
using static SimGT.SMath;
using SimGT;
partial class Probe
{
    static Road FlatDriftTest(){
        using var bytes=new MemoryStream();
        using var w=new BinaryWriter(bytes);
        foreach(int i in new[]{0x32544753,3000,1,-200,150,-22,1000,2000})w.Write(i);
        for(int i=0;i<3000;i++)
            foreach(float f in new float[]{0,i,0,0,1,0,500,0,0,550,550,525,1,0,0})w.Write(f);
        return new Road(bytes.ToArray(),"PAD");
    }
    static Setup DriftTune(string model)=>DriftGarage.Make(Array.FindIndex(Model.All,m=>m.file==model));
    static float Sideslip(Vehicle c)=>-Atan2(c.vr,c.vf);
    // Test driver. Only the normal pad command enters the simulation, at
    // 15 or 20 Hz plus an explicit input delay. No pose/velocity writes
    // after the start, no AI flags, external yaw torques or tyre shortcuts.
    struct SlideRun{
        public float first,second,peak,firstSpeed,secondSpeed,exit,time,distance,margin,settled,meanSlip,driftMetres;
        public int wall,outside;
        public float frontSmoke,rearSmoke,tail;
        public bool spin;
        public string Summary=>$"first {first:F2} second {second:F2}  peak {peak:F1}°  final {exit:F1}°  speeds {firstSpeed:F1}/{secondSpeed:F1}  m {driftMetres:F1}  margin {margin:F2}  settled {settled:F2}  time {time:F2}  outside {outside} hit {wall}";
    }
    static SlideRun Slide(Road pad,string model,int side,float initial,float beta,int delay,int period,int method,
                         int assistance=1,bool automatic=true,float start=1500,float offset=0,float release=0,float approach=0,TextWriter csv=null){
        var t=DriftTune(model);
        var a=Setup.Sideways(automatic);a.steer=assistance;
        var c=new Vehicle(pad,t,a);
        bool circuit=release>0;
        c.Reset(start,offset,initial);
        var driver=new SlideTestDriver(side,initial,beta,delay,period,method,release,approach);
        var result=new SlideRun{margin=999};
        for(int i=0;i<240*12;i++){
            float now=i*Step;
            float angle=Sideslip(c)*side;
            float exit=circuit?Smooth((c.s-release)/24f):Smooth((now-8.3f)/1.44f);
            float v=c.Speed,r=c.yawRate*side;
            float rearSlip=(c.wheels[2].slip+c.wheels[3].slip)*.5f;
            var actual=driver.Sample(c,i);
            c.Tick(actual);
            result.peak=Max(result.peak,Abs(angle)/Rad);
            float mag=Abs(angle)/Rad;
            bool held=mag>=beta-9&&mag<=beta+9&&angle*c.steer*side<0&&v>7&&angle*r>.018f&&c.handbrake<.05f;
            if(held&&angle>0&&(circuit||now>=1.5f&&now<4.1f)){
                result.first+=Step;result.firstSpeed+=v*Step;
                result.meanSlip+=rearSlip*Step;
            }
            if(!circuit&&now>=5.9f&&now<8.3f&&held&&angle<0){result.second+=Step;result.secondSpeed+=v*Step;}
            if((circuit?exit>.95f:now>10.5f)&&Abs(angle)<4*Rad&&Abs(r)<.23f)result.settled+=Step;
            if(circuit){
                result.frontSmoke=Max(result.frontSmoke,Max(c.wheels[0].tread.smoke,c.wheels[1].tread.smoke));
                result.tail=Max(c.wheels[2].tread.Residue,c.wheels[3].tread.Residue);
                if(held)result.rearSmoke+=Step*result.tail;
                result.margin=Min(result.margin,c.current.width-Abs(c.d));result.outside=System.Math.Max(result.outside,c.outside);
            }
            if(csv!=null&&i%4==0)
                csv.WriteLine($"{pad.code},{model},{now:F3},{c.s:F3},{c.d:F3},{c.position.x:F4},{c.position.z:F4},{c.yaw:F4},{c.Speed*3.6f:F2},{angle*side/Rad:F3},{c.steer/Rad:F3},{actual.steer:F3},{actual.throttle:F3},{actual.handbrake:F3},{c.gear},{rearSlip:F4},{c.wheels[2].temperature:F2},{c.wheels[2].wear:F5},{c.outside},{Max(c.wheels[0].tread.smoke,c.wheels[1].tread.smoke):F4},{c.wheels[2].tread.smoke:F4},{c.wheels[3].tread.smoke:F4},{c.wheels[2].tread.work:F1},{c.wheels[2].drive:F1},{c.wheels[2].omega*c.wheels[2].radius-c.wheels[2].contactSpeed:F2},{c.wheels[2].lateralSpeed:F2},{c.wheels[2].fx:F1},{c.wheels[2].fy:F1}");
            result.time=now;
            if(Abs(angle)>78*Rad||v<4){result.spin=true;break;}
            if(circuit&&c.s>release+59)break;
        }
        result.driftMetres=result.firstSpeed+result.secondSpeed;
        result.firstSpeed*=3.6f/Max(.01f,result.first);
        result.secondSpeed*=3.6f/Max(.01f,result.second);
        result.meanSlip/=Max(.01f,result.first);
        result.wall=c.wallHits;result.exit=Sideslip(c)/Rad;result.distance=c.s-start;
        return result;
    }
    static void DriftLab(string[] args){
        int checks=0,failures=0;
        void Expect(bool condition,string name){
            checks++;
            if(!condition){Console.WriteLine("FAIL "+name);failures++;}
        }
        string path=".work/logs";
        Directory.CreateDirectory(path);
        using var trace=new StreamWriter(path+"/DriftPath.csv");
        using var results=new StreamWriter(path+"/DriftSummary.csv");
        trace.WriteLine("Course,Model,t,s,d,x,z,yaw,kph,beta_deg,steer_deg,stick,gas,handbrake,gear,rear_slip,temp_C,wear,outside,front_smoke,rl_smoke,rr_smoke,rl_work,drive_nm,scrub,lateral,fx,fy");
        results.WriteLine("Course,Model,assist,automatic,initial,delay,hz,angle,lever,side,first_s,second_s,peak_deg,exit_deg,settled_s,drift_m,slip,margin_m,outside,hit,spin");
        var pad=FlatDriftTest();
        int linked=0,corners=0,clean=0;
        var tsukuba=Course("TC");var fuji=Course("FJ");
        foreach(string name in DriftGarage.Models){
            void Save(Road road,int assist,bool at,float v,int delay,int period,int beta,int pull,int side,SlideRun r){
                results.WriteLine($"{road.code},{name},{assist},{at},{v:F2},{delay/240f:F3},{240/period},{beta},{pull},{side},{r.first:F3},{r.second:F3},{r.peak:F2},{r.exit:F2},{r.settled:F3},{r.driftMetres:F2},{r.meanSlip:F3},{r.margin:F3},{r.outside},{r.wall},{r.spin}");
            }
            var t=DriftTune(name);
            Expect(t.driftControls&&t.rack>0&&t.clutchLsd==2&&t.tyre==(int)Tyre.Drift,name+" setup");
            var car=new Vehicle(pad,t,Setup.Sideways());
            var rubber=Compound.All[(int)Tyre.Drift];
            Expect(rubber.grip>Compound.All[(int)Tyre.ComfortHard].grip&&rubber.BaseGrip(.98f)<rubber.grip*.77f&&
                rubber.Thermal(29)<rubber.Thermal(87)&&rubber.Thermal(160)<rubber.Thermal(110),name+" hot/wet behaviour");
            // The differential is a dissipative, equal-and-opposite
            // exchange. No sign reversal or artificial wheel energy.
            foreach(float dt in new[]{Step,Step*.5f,Step*2})foreach(float torque in new[]{-2400f,0f,1750f})
            foreach(float delta in new[]{-123f,-.035f,0f,.035f,123f}){
                float drag=car.coupling.Differential(car,1,torque,delta,dt);
                float after=delta-drag*dt*(1/car.wheels[2].inertia+1/car.wheels[3].inertia);
                Expect(delta*drag>=0&&delta*after>=-.001f&&Abs(after)<=Abs(delta)+.0001f,"clutch work "+name);
            }
            for(int side=-1;side<=1;side+=2){
                var probe=new Vehicle(pad,t,Setup.Sideways());
                for(int i=0;i<160;i++)probe.Tick(new Command{analog=true,steer=side,brake=1});
                float mean=.5f*(probe.wheels[0].steer+probe.wheels[1].steer);
                Expect(Abs(probe.steer/Rad*side-t.LockDegrees)<.1f&&Abs(mean-probe.steer)<1.2f*Rad&&
                    Max(Abs(probe.wheels[0].steer),Abs(probe.wheels[1].steer))<57*Rad,"rack "+name);
                foreach(var test in new[]{(16f,24,12,12,1,1,true),
                    (16f,30,12,12,0,1,true),(16f,34,12,16,1,2,true),(18f,30,12,12,1,0,false),
                    (16f,24,24,12,1,1,true)}){
                    var (v,beta,delay,period,pull,assist,at)=test;
                    var r=Slide(pad,name,side,v,beta,delay,period,pull,assist,at,csv:side==1&&beta==24&&delay==12?trace:null);
                    bool accepted=!r.spin&&r.wall==0&&r.peak<52&&Abs(r.exit)<4&&r.settled>.57f&&
                        r.first>1.4f&&r.second>1.25f&&r.meanSlip>.04f&&r.driftMetres>39;
                    Expect(accepted,name+" "+side+" "+test+" "+r.Summary);
                    Save(pad,assist,at,v,delay,period,beta,pull,side,r);
                    if(accepted)linked++;
                }
            }
            // Identical start pose and speed on each circuit, plus/minus
            // 1.8 km/h. Verify every tyre against the original track edges.
            foreach(var road in new[]{tsukuba,fuji})for(int change=-1;change<=1;change++){
                bool tc=road==tsukuba;
                float v=(tc?16.75f:15f)+.5f*change;
                var r=Slide(road,name,1,v,25,12,12,1,1,true,tc?204:713,tc?-1:-3,tc?283:765,tc?16.75f:15f,
                    csv:change==0?trace:null);
                bool accepted=!r.spin&&r.wall==0&&r.outside==0&&r.peak<42&&Abs(r.exit)<5&&r.settled>.6f&&
                    r.first>(tc?3.7f:2.55f)&&r.meanSlip>.04f&&r.driftMetres>(tc?65:40);
                Expect(accepted,road.code+" "+name+" speed "+v+" "+r.Summary);
                Expect(r.rearSmoke>r.first*.5f&&r.frontSmoke<.001f&&r.tail<.001f,
                    $"{road.code} {name} rear drift wake {r.rearSmoke:F3}, fronts {r.frontSmoke:F3}, exit {r.tail:F3}");
                Save(road,1,true,v,12,12,25,1,1,r);
                if(change==0)Console.WriteLine($"{road.code} {name,-10} "+r.Summary);
                corners++;if(accepted)clean++;
            }
        }
        var street=Setup.Factory(1);
        street.rack=2;street.clutchLsd=2;street.driftControls=true;street.NormaliseEngineering();
        Expect(street.rack==0&&street.clutchLsd==0&&!street.driftControls,"front-drive exclusion");
        Console.WriteLine($"DRIFT {checks} checks, {failures} failures, {linked}/50 transitions, {clean}/{corners} track corners");
        if(failures!=0)throw new InvalidOperationException("Drift regression");
    }
}
