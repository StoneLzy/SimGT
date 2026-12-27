using System;
using System.IO;
using System.Linq;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    static void ElectricLab(){
        passed=failed=0;
        int id=Array.FindIndex(Model.All,m=>m.Electric);
        var stock=New(id);
        Grid(stock);
        Check(stock.spec.model.Gears==1&&stock.rpm==0&&stock.DriveTorque==0,"direct drive at rest");
        float mass=stock.Mass,full=stock.Remaining,highPower=0,t100=0;
        using var csv=new StreamWriter(".work/logs/Electric.csv");
        csv.WriteLine("sec,speed_kph,gear,rpm,motor_nm,motor_kw,regen_kw,charge_pct");
        int ticks=0;
        void Measure(Command cmd){
            double energy=stock.battery.joules;
            stock.Tick(cmd);ticks++;
            var e=stock.battery;
            highPower=Max(highPower,e.power);
            Check(e.joules>=0&&e.joules<=ElectricAxle.Capacity&&stock.Mass==mass,"battery bounds and mass");
            Check(e.power>=0&&e.regen>=0&&e.power*e.regen==0&&stock.coupling.frontTorque==0,"power direction");
            Check(e.regen<=46001&&e.power<115500,"power limits");
            double expected=(e.regen*.806-e.power/.902-427-2350*Sq(e.torque/315))*Step;
            Check(System.Math.Abs(e.joules-energy-expected)<.017,"electric work balance");
            if(ticks%12==0)csv.WriteLine($"{ticks*Step:F2},{stock.Kmh:F2},{stock.gear},{stock.rpm:F0},{e.torque:F1},{e.power/1000:F2},{e.regen/1000:F2},{stock.Remaining*100:F4}");
        }
        float peak=0;
        for(int j=0;j<34*240;j++){
            float before=stock.Kmh;
            Measure(floorIt);
            if(stock.Kmh>=100&&t100==0)t100=(j+Inverse(before,stock.Kmh,100))*Step;
            peak=Max(peak,stock.Kmh);
        }
        Check(t100>8&&t100<8.52f,"Advance reference acceleration");
        Check(peak>=144&&peak<147&&highPower>110000&&stock.Remaining<full&&stock.shifts==0,"speed governor and power");
        var tuned=New(id,edit:s=>{s.turbo=2;s.ecu=2;s.weight=2;s.exhaust=2;s.flywheel=2;});
        float fast=Accelerate(tuned);
        Check(fast<t100-.55f,"inverter, motor and mass upgrades");
        float beforeStop=stock.Remaining,regen=0;
        for(int j=0;j<5*240;j++){Measure(emergency);regen=Max(regen,stock.battery.regen);}
        Check(stock.Kmh<2&&stock.Remaining>beforeStop&&regen>26000,"regenerative braking");
        float energy0=stock.Remaining;
        stock.Reset(500,0,99*kph);
        Check(stock.Remaining==energy0,"reset keeps charge");
        var coast=New(id,speed:90,edit:s=>s.response=0);
        var one=New(id,speed:90,edit:s=>s.response=100);
        coast.battery.joules=one.battery.joules=ElectricAxle.Capacity*.77;
        for(int i=0;i<240;i++){coast.Tick(default);one.Tick(default);}
        Console.WriteLine($"lift0={coast.Kmh:F3} lamp={coast.stopLight:F3} lift100={one.Kmh:F3} lamp={one.stopLight:F3} regen={one.battery.regen:F3} decel={one.longitudinalG:F3} tq={one.battery.requestedRegen:F3}");
        Check(one.Kmh<coast.Kmh-4&&one.battery.regen>0&&one.stopLight>.9f&&coast.stopLight==0,"lift setting and lamps");
        var empty=New(id);empty.battery.joules=0;
        for(int j=0;j<240;j++)empty.Tick(floorIt);
        Check(empty.Kmh<.05f&&empty.DriveTorque==0,"empty cannot drive");
        stock.ServiceEnergy();
        Check(stock.Remaining==1,"pit service");
        var reverse=New(id);
        for(int i=0;i<4*240;i++)reverse.Tick(new Command{brake=1,analog=true});
        Check(reverse.gear==0&&reverse.vf< -4&&reverse.Kmh<42,"limited reverse");
        Console.WriteLine($"Honda e 0-100 {t100:F3} s, upgraded {fast:F3} s, max {peak:F2} km/h, motor {highPower/1000:F1} kW, regen {regen/1000:F1} kW, recovered {(energy0-beforeStop)*35500:F1} Wh");
        NoteTest();
        Complete();
    }
    static void NoteTest(){
        var data=new float[2048];
        foreach(var m in Model.All){
            var motor=new MotorDSP{car=Array.IndexOf(Model.All,m),rpm=m.peak,throttle=.74f,speed=19,level=.7f};
            for(int n=0;n<9;n++)motor.Process(data,2,48000);
            Check(data.All(x=>float.IsFinite(x)&&Abs(x)<=1.001f)&&data.Max()>.002f,"audio "+m.file);
        }
    }
}
