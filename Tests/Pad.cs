using System;
using System.IO;
using SimGT;
using static System.MathF;
partial class Probe
{
    static void TestPad(){
        var tune=new PadTuning();
        var feel=new PadFeel();
        var v=New(6,speed:70,aids:new Assists{automatic=false});
        for(int i=0;i<101;i++){
            float t=i*.01f;
            Check(tune.Pedal(t)==t,"unmodified trigger");
            v.Tick(new Command{analog=true,directThrottle=true,directBrake=true,throttle=t,brake=1-t});
            Check(Abs(v.requestedThrottle-t)<.00001f&&Abs(v.brake-(1-t))<.00001f,"one-step pedal");
        }
        v.Tick(new Command{analog=true,directThrottle=true,directBrake=true});
        Check(v.requestedThrottle==0&&v.brake==0,"immediate release");
        v.Tick(new Command{throttle=1,brake=1});
        Check(v.requestedThrottle<.1f&&v.brake<.1f,"keyboard keeps ramp");
        Check(PadTuning.Axis(-.04f,9)==0&&PadTuning.Axis(-1,15)==-1&&PadTuning.Axis(.21f,9)>0,"stick");
        Check(new PadForces(.2f,.5f,0,0).Change(new PadForces(.5f,.2f,0,0))>.29f,"independent channels");
        var report=new System.Text.StringBuilder("scenario,low,high,LT,RT,mean,peak,last\n");
        PadForces Test(string name,Action<Vehicle> set,int steps=480,bool live=false,Command cmd=default){
            feel.Reset();v=New(6,speed:name=="idle"?0:112,aids:new Assists{automatic=false,abs=true});
            for(int i=0;i<40;i++){if(live)v.Tick(default);feel.Sample(v,tune);}
            set(v);
            float lo=0,hi=0,l=0,r=0,sum=0;
            for(int i=0;i<steps;i++){
                if(live)v.Tick(cmd);
                feel.Sample(v,tune);
                var f=feel.Current;
                lo=Max(lo,f.low);hi=Max(hi,f.high);l=Max(l,f.lt);r=Max(r,f.rt);
                Check(f.Peak<=1&&float.IsFinite(f.Peak)&&f.Output(.6f,false).Peak<=.6f,"limits");
                sum+=f.Peak;
            }
            var p=new PadForces(lo,hi,l,r);
            var s=FormattableString.Invariant($"{name},{lo:F3},{hi:F3},{l:F3},{r:F3},{sum/steps:F3},{p.Peak:F3},{feel.Current.Peak:F3}");
            report.AppendLine(s);Console.WriteLine(s);return p;
        }
        Check(Test("idle",_=>{},live:true).Peak==0,"idle quiet");
        Check(Test("coast",_=>{},live:true).Peak<.01f,"flat at speed quiet");
        Check(Test("cruise",_=>{},live:true,cmd:new Command{throttle=.24f}).Peak<.01f,"steady dry throttle quiet");
        Check(Test("ABS",x=>{x.absActive=true;x.brake=1;x.wheels[0].abs=.52f;}).lt>.47f&&feel.Current.rt==0,"brake to left");
        Check(Test("TC",x=>{x.tcActive=true;x.requestedThrottle=.8f;x.throttle=.15f;}).rt>.24f&&feel.Current.lt==0,"tc to right");
        Check(Test("drive slip",x=>{x.requestedThrottle=1;x.wheels[2].drive=300;x.wheels[2].slip=.5f;}).rt>.25f,"unassisted drive wheel slip");
        Check(Test("front scrub",x=>{x.wheels[1].alpha=.34f;x.wheels[1].utilisation=1.04f;}).high>.15f,"front");
        Check(Test("rear slide",x=>{x.wheels[3].alpha=.34f;x.wheels[3].utilisation=1.04f;}).low>.145f,"rear");
        Check(Test("body",x=>x.impact=9).low>.3f&&feel.Current.Peak==0,"one strike");
        Check(Test("shift",x=>x.gear=x.gear==1?2:1).low>.015f&&feel.Current.Peak==0,"one shift");
        Check(Test("kerb",x=>x.wheels[1].contact.kerb=1).low>.21f,"kerb");
        Check(Test("air",x=>{x.wheels[0].load=0;x.wheels[0].contact.kerb=1;}).Peak==0,"unloaded");
        var gravel=Test("gravel",x=>x.wheels[0].contact.gravel=1);
        var grass=Test("grass",x=>x.wheels[0].contact.grass=1);
        var sand=Test("sand",x=>x.wheels[0].contact.sand=1);
        Check(gravel.high>grass.high&&grass.high>sand.high,"different textures");
        Check(Test("braking 112",_=>{},750,true,emergency).lt>.01f,"physics live ABS");
        tune.surface=tune.shock=tune.triggers=tune.grip=0;
        Check(Test("muted",x=>{x.impact=11;x.wheels[0].contact.kerb=1;x.absActive=true;x.brake=1;x.wheels[0].abs=.15f;}).Peak==0,"muted");
        feel.Reset();Check(feel.Current.Peak==0,"clear on pause");
        Complete();
        File.WriteAllText("Docs/Tests/Pad.csv",report.ToString());
    }
}
