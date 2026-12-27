using System;
using static System.MathF;
using SimGT;
using static SimGT.SMath;

partial class Probe
{
    static void EnduranceDrive(){
        passed=failed=0;
        int Id(string key)=>Array.FindIndex(Model.All,m=>m.file==key);
        foreach(var name in new[]{"LeMans","LMP","LMS","Hybrid","GT1","EcoGT"}){
            var m=Model.All[Id(name)];
            Check(!m.hasPassenger&&m.sequential&&!m.dualClutch,name+" single seat and gearbox");
        }
        var r=New(Id("R8"),1,.53f,true);
        Grid(r);
        float max=0,atSpeed=0;
        for(int i=0;i<240*7;i++){
            r.Tick(floorIt);max=Max(r.coupling.pressure,max);
            if(r.Kmh>100)atSpeed=Max(atSpeed,r.coupling.share);
            Check(r.coupling.pressure>=0&&r.coupling.pressure<=.30001f,"R8 viscous coupling bounds");
        }
        Check(max>.149f&&atSpeed>.103f,"R8 front drive under load");
        for(int j=0;j<60;j++)r.Tick(emergency);
        Check(r.coupling.pressure<.01f,"R8 release under brakes");
        int id=Id("Hybrid");
        var v=New(id,3,0,true);
        var tc=Course("TC");
        v.kers.Start(true,tc.length);
        Check(Abs(v.kers.allowance-8e6f*tc.length/13629*1.55f)<1,"energy per lap");
        var full=new Vehicle(Course("SZ"),Setup.Factory(id),new Assists());
        Check(full.kers.allowance>v.kers.allowance*2.6f,"circuit scales allowance");
        Grid(v);
        float launch=300,peak=0,regen=0,heat=0;
        double store=v.kers.energy,spent=0,braking=0,exhaust=0;
        void Sample(Command cmd){
            v.Tick(cmd);var u=v.kers;
            Check(u.Fill>=0&&u.Fill<=1&&u.delivered<=u.allowance+.1f&&u.Available>=0,"919 energy limits");
            Check(u.recovered*u.assist==0&&u.assist<=Kers.MaxMGU+1&&u.recovered<=Kers.MaxMGU+1,"919 motor limits");
            Check(v.coupling.pressure==0&&v.coupling.frontTorque<=Kers.MaxHub+.5f,"919 mechanical isolation");
            if(v.coupling.frontTorque>10)launch=Min(launch,v.Kmh);
            spent+=u.assist*Step;braking+=u.recovered*Step;exhaust+=u.exhaust*Step;
            Check(Math.Abs(u.energy-(store+braking*Kers.ChargeEfficiency+exhaust-spent/Kers.DriveEfficiency))<125,"919 energy balance");
            peak=Max(peak,u.assist);regen=Max(regen,u.recovered);heat=Max(heat,u.exhaust);
        }
        for(int i=0;i<240*13;i++)Sample(floorIt);
        Check(launch<80&&launch>10&&peak>215000&&heat>2000,"919 independent deployment and exhaust regeneration");
        Check(v.kers.RemainingBudget<.00001f&&v.kers.Fill>.07f,"919 limited by lap budget first");
        for(int i=0;i<240*2;i++)Sample(emergency);
        Check(v.kers.zones==0&&regen>100000&&v.kers.Available<1,"heavy braking does not reset lap budget");
        float charge=v.kers.energy;
        v.Reset(500,0);
        Check(v.kers.energy==charge&&v.kers.Available<1,"car reset grants no electric credit");
        v.kers.CrossLine();
        Check(v.kers.zones==1&&v.kers.delivered==0&&v.kers.energy==charge&&v.kers.Available>5000,"crossing the line only resets deployment quota");
        v.kers.energy=0;v.Reset(800,0);
        for(int i=0;i<240;i++)v.Stage(1,Step);
        Check(v.kers.energy==0,"staging does not recharge");
        Console.WriteLine($"R8 peak front {max:P1}, 919 cut-in {launch:F1} km/h, TC quota {v.kers.allowance/1e6:F3} MJ, motor {peak/1000:F1} kW, brakes {regen/1000:F1} kW, turbine {heat/1000:F1} kW, recovered brake {braking*.001:F1} kJ + exhaust {exhaust*.001:F1} kJ");
        Complete();
    }
}
