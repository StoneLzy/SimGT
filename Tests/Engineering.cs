using System;
using System.IO;
using System.Linq;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    static void EngineeringTests(){
        passed=failed=0;
        using var csv=new StreamWriter(".work/logs/Engineering.csv");
        csv.WriteLine("model,stock_pp,ballasted_pp,front_at_minus50,front_at_plus50,limited_pp,stock_hp,limited_hp,stock_kg,modified_kg");
        var tc=Course("TC");
        foreach(var m in Model.All){
            int id=Array.IndexOf(Model.All,m);
            var clean=Setup.Factory(id);
            var stock=new Spec(clean);
            var f=clean.Copy();f.ballast=120;f.ballastPosition=-50;
            var r=f.Copy();r.ballastPosition=50;
            var sf=new Spec(f);var sr=new Spec(r);
            Check(sf.frontFraction>stock.frontFraction&&sr.frontFraction<stock.frontFraction,"load direction "+id);
            Check(Abs(sf.frontFraction*sf.mass-(m.front*stock.mass+120))<.001f,"front moment "+id);
            Check(Abs(sr.rear*sr.mass-stock.rear*stock.mass)<.002f,"rear moment "+id);
            Check(sf.cg<stock.cg&&sf.iz>stock.iz&&sf.mass==stock.mass+120,"inertial "+id);
            Check(sr.PP!=stock.PP&&sf.PP!=stock.PP,"mass PP "+id);
            Check(Abs(sr.front+sr.rear-m.wheelbase)<.0001f,"wheelbase "+id);
            var cut=clean.Copy();cut.powerCut=24;
            var table=new Spec(cut);
            Check(Abs(table.hp-.76f*stock.hp)<.001f&&table.PP<stock.PP,"ECU PP "+id);
            float rpm=m.peak*.41f;
            Check(Abs(table.Torque(rpm)-.76f*stock.Torque(rpm))<.01f,"torque reduction "+id);
            var choke=clean.Copy();choke.restrictor=24;
            var vent=new Spec(choke);
            if(m.Electric)Check(vent.hp==stock.hp&&vent.PP==stock.PP,"no EV restrictor");
            else {
                Check(Abs(vent.hp-table.hp)<.001f&&vent.Torque(rpm)>table.Torque(rpm),"partial flow "+id);
                Check(Abs(vent.Torque(m.peak)-table.Torque(m.peak))<.002f,"peak "+id);
            }
            var aero=clean.Copy();aero.splitter=1;
            float wing=new Spec(aero).clA;aero.frontAero=53;
            Check(new Spec(aero).clA>wing,"front device "+id);
            var trim=clean.Copy();
            trim.bumpF=400;trim.bumpR=-100;trim.reboundF=-70;trim.reboundR=81;
            trim.barF=65;trim.barR=-55;trim.ballast=400;trim.ballastPosition=550;
            trim.powerCut=72;trim.restrictor=-81;trim.turboBand=2;trim.antiLag=2;
            trim.pads=3;trim.handForce=40;trim.frontLock=100;trim.coastLock=-60;
            trim.driveLock=80;trim.preload=100;trim.lsd=95;trim.rearHeight=-44;
            trim.ride=-31;trim.NormaliseEngineering();
            Check(trim.bumpF==40&&trim.reboundF==-35&&trim.barR==-45&&trim.ballast==200&&
                trim.powerCut==50&&trim.restrictor==0&&trim.RearRide==-38&&trim.ballastPosition==50,"bounds "+id);
            Check(trim.Valve(true,true)>1&&trim.Valve(false,true)<1&&trim.Valve(true,false)<1,"valving "+id);
            Check(!trim.SameEngineering(clean)&&trim.SameEngineering(trim.Copy()),"copy "+id);
            var v=new Vehicle(tc,trim,new Assists(),.12f);
            Check(Abs(v.wheels[0].staticLoad/(v.Mass*G)*2-v.spec.frontFraction)<.0002f,"static "+id);
            Check(Abs(v.wheels.Sum(w=>w.staticLoad)-v.Mass*G)<.01f,"load sum "+id);
            v.Reset(253,0,25);v.throttle=.92f;
            float drive=v.coupling.Differential(v,1,1200,800);
            v.throttle=0;
            float coast=v.coupling.Differential(v,1,-1200,800);
            Check(drive>coast&&coast>0&&v.coupling.Differential(v,1,-1200,-800)<0,"lock ramps "+id);
            for(int j=0;j<650;j++){
                var c=j<300?floorIt:emergency;c.steer=.058f*Sin(j*.013f);
                v.Tick(c);
                if(j%17==0)Safe(v,"combined "+id);
            }
            Check(v.Kmh<59,"modified stop "+id);
            Check(trim.PadGrip(26)<1&&trim.PadGrip(536)>1&&trim.PadGrip(1120)<trim.PadGrip(500),"pad thermal "+id);
            trim.Preset(0);Check(trim.barF==0&&trim.rearHeight==0&&trim.preload==0&&trim.ballast==200&&trim.pads==3,"chassis reset");
            csv.WriteLine(FormattableString.Invariant($"{m.file},{stock.PP:F2},{sr.PP:F2},{sf.frontFraction*100:F2},{sr.frontFraction*100:F2},{table.PP:F2},{stock.hp:F2},{table.hp:F2},{stock.mass:F2},{sr.mass:F2}"));
        }
        Vehicle Recovery(int setting){
            var v=New(5,edit:a=>a.antiLag=setting,speed:126);
            v.gear=3;v.rpm=5470;v.boost=.8f;
            for(int j=0;j<121;j++)v.Tick(new Command{analog=true});
            return v;
        }
        var normal=Recovery(0);var assisted=Recovery(2);
        Check(assisted.boost>normal.boost+.07f&&assisted.fuel<normal.fuel,"turbo coast and fuel penalty");
        Console.WriteLine($"R35 lift boost {normal.boost:F3} vs {assisted.boost:F3} fuel penalty {(normal.fuel-assisted.fuel)*1000:F2} ml");
        Complete();
    }
}
