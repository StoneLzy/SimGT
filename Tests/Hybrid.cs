using System;
using System.IO;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    static void HybridLab(){
        passed=failed=0;
        int id=Array.FindIndex(Model.All,m=>m.hasKers);
        var v=New(id,3,0,true);
        Grid(v);
        Check(v.spec.model.transmission=="6SEQ"&&v.spec.split==0,"mechanical shaft is rear only");
        using var csv=new StreamWriter(".work/logs/Hybrid.csv");
        csv.WriteLine("sec,kph,gear,accel_g,front_nm,rear_nm,flywheel_kj,boost_kw,regen_kw,allowance_kj");
        int ticks=0;
        float first=999,peak=0,inWork=0,outWork=0,peakRegen=0,initial=v.kers.energy;
        void Sample(Command cmd){
            v.Tick(cmd);
            var m=v.kers;var c=v.coupling;
            Check(m.energy>=0&&m.energy<=Kers.Capacity&&m.delivered<=500000,"capacity and event bounds");
            Check(m.assist>=0&&m.recovered>=0&&m.assist<=160001&&m.recovered<=160001&&m.recovered*m.assist==0,"motor power");
            Check(c.pressure==0&&(c.frontTorque==0||v.vf>Kers.Threshold&&c.frontTorque>0&&v.brake<.016f),"threshold");
            inWork+=m.recovered*Step;outWork+=m.assist*Step;
            Check(Abs(m.energy-(initial+inWork*Kers.ChargeEfficiency-outWork/Kers.DriveEfficiency))<45,"energy balance");
            if(c.frontTorque>1)first=Min(first,v.vf*3.6f);
            peak=Max(peak,m.assist);peakRegen=Max(peakRegen,m.recovered);
            if(ticks++%12==0)csv.WriteLine($"{ticks*Step:F2},{v.Kmh:F2},{v.gear},{v.longitudinalG:F3},{c.frontTorque:F1},{c.rearTorque:F1},{m.energy/1000:F3},{m.assist/1000:F2},{m.recovered/1000:F2},{m.Available/1000:F2}");
        }
        for(int i=0;i<240*14&&v.Kmh<252;i++)Sample(floorIt);
        Check(v.Kmh>210&&first>120&&first<128&&peak>155000,"launch and boost");
        Check(v.kers.energy<2&&v.coupling.frontTorque==0,"empty flywheel");
        float use=v.kers.delivered;
        for(int i=0;i<240/2;i++)Sample(emergency);
        Check(v.kers.zones==0&&v.kers.delivered>=use&&v.kers.energy>1,"short braking retains allowance");
        int guard=0;
        while(v.Kmh>40&&guard++<960)Sample(emergency);
        Check(v.kers.zones==1&&v.kers.delivered==0&&v.kers.energy>155000&&peakRegen>131000,"sustained recovery");
        float charged=v.kers.energy;
        v.Reset(500,0,145*kph);
        Check(v.kers.energy==charged&&v.kers.assist==0&&v.kers.recovered==0,"reset preserves energy");
        for(int i=0;i<240*4;i++)Sample(floorIt);
        Check(outWork>520000&&v.kers.energy<1,"second straight");
        var hand=New(id,speed:162);
        hand.kers.energy=0;
        var manual=New(id,3,edit:s=>{s.centre=1;s.driveSplit=10;},speed:145);
        float maximum=0;
        for(int i=0;i<240;i++){
            hand.Tick(new Command{handbrake=1});manual.Tick(floorIt);
            maximum=Max(maximum,manual.coupling.share);
        }
        Check(hand.kers.energy==0&&hand.kers.recovered==0,"rear handbrake cannot charge");
        Check(maximum>.092f&&maximum<.101f,"electric torque limit");
        Console.WriteLine($"R18 deployment {first:F2} km/h, peak {peak/1000:F2} kW, regen {peakRegen/1000:F2} kW, shaft work out {outWork/1000:F1} kJ in {inWork/1000:F1} kJ, charged {charged/1000:F1} kJ, share {maximum:P2}");
        HybridDriveChecks();
        Complete();
    }
}
