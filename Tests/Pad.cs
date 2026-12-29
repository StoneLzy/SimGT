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
        Check(PadTuning.StepStrength(30,1)==60&&PadTuning.StepStrength(60,1)==85&&PadTuning.StepStrength(85,1)==30,"strength cycle");
        Check(PadTuning.StepStrength(67,-1)==60&&PadTuning.StepStrength(67,1)==85&&PadTuning.StepStrength(67,0)==67,"custom strength preserved");
        foreach(float gain in new[]{0,.3f,.6f,.85f,1}){
            var all=new PadForces(1,1,1,1);
            Check(all.Output(gain,false).Peak==gain&&all.Output(gain,true).Peak==gain,"master also caps folded triggers");
            var lt=new PadForces(0,0,1,0).Output(gain,false);
            var rt=new PadForces(0,0,0,1).Output(gain,false);
            Check(lt.lt==0&&rt.rt==0&&lt.low>=lt.high&&rt.high>=rt.low,"brake and drive stay distinct on grips");
        }
        var report=new System.Text.StringBuilder("scenario,low,high,LT,RT,mean,peak,last,first250ms,last250ms,grips_60pct,four_60pct\n");
        PadForces Test(string name,Action<Vehicle> set,int steps=480,bool live=false,Command cmd=default){
            feel.Reset();v=New(6,speed:name=="idle"?0:112,aids:new Assists{automatic=false,abs=true});
            for(int i=0;i<40;i++){if(live)v.Tick(default);feel.Sample(v,tune);}
            set(v);
            float lo=0,hi=0,l=0,r=0,sum=0,early=0,late=0,pair=0;
            int window=Math.Min(steps,60);
            for(int i=0;i<steps;i++){
                if(live)v.Tick(cmd);
                feel.Sample(v,tune);
                var f=feel.Current;
                lo=Max(lo,f.low);hi=Max(hi,f.high);l=Max(l,f.lt);r=Max(r,f.rt);
                Check(f.Peak<=1&&float.IsFinite(f.Peak)&&f.Output(.6f,false).Peak<=.6f,"limits");
                sum+=f.Peak;pair=Max(pair,f.Output(.6f,false).Peak);
                if(i<window)early+=f.Peak;
                if(i>=steps-window)late+=f.Peak;
            }
            if(name=="kerb"||name=="front scrub"||name=="rear slide"||name=="gravel"||name=="drive slip")
                Check(late<.71f*early,name+" sustained feedback eases");
            var p=new PadForces(lo,hi,l,r);
            var s=FormattableString.Invariant($"{name},{lo:F3},{hi:F3},{l:F3},{r:F3},{sum/steps:F3},{p.Peak:F3},{feel.Current.Peak:F3},{early/window:F3},{late/window:F3},{pair:F3},{p.Output(.6f,true).Peak:F3}");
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
        void Corner(Vehicle car,float fraction){
            var w=car.wheels[0];
            w.alpha=Compound.All[(int)car.tyre].angle*fraction;w.utilisation=fraction;
        }
        Check(Test("steady corner",x=>Corner(x,.66f)).Peak==0,"normal corner quiet");
        var edge=Test("grip approach",x=>Corner(x,.86f));
        var limit=Test("grip limit",x=>Corner(x,1));
        Check(edge.high>.02f&&limit.high>edge.high*1.8f,"warn progressively before peak grip");
        Check(Test("body",x=>x.impact=9).low>.3f&&feel.Current.Peak==0,"one strike");
        Check(Test("shift",x=>x.gear=x.gear==1?2:1).low>.015f&&feel.Current.Peak==0,"one shift");
        var up=Test("upshift",x=>{x.requestedThrottle=1;x.gear++;});
        var down=Test("downshift",x=>x.gear--);
        Check(up.low>up.high&&down.high>down.low&&feel.Current.Peak==0,"two shift signatures with no tail");
        Check(Test("reverse",x=>x.gear=0).Peak==0,"reverse selection quiet");
        Check(Test("kerb",x=>x.wheels[1].contact.kerb=1).low>.21f,"kerb");
        Check(Test("air",x=>{x.wheels[0].load=0;x.wheels[0].contact.kerb=1;}).Peak==0,"unloaded");
        var gravel=Test("gravel",x=>x.wheels[0].contact.gravel=1);
        var grass=Test("grass",x=>x.wheels[0].contact.grass=1);
        var sand=Test("sand",x=>x.wheels[0].contact.sand=1);
        Check(gravel.high>grass.high&&grass.high>sand.high,"different textures");
        Check(Test("braking 112",_=>{},750,true,emergency).lt>.01f,"physics live ABS");
        // Sample real surface patches on both sides. Leave the wheel load
        // and all four suspension calculations to Vehicle.Tick.
        var road=Course("FJ");
        foreach(int side in new[]{-1,1}){
            int station=0;
            for(int j=12;j<road.length-12;j++){
                if(road.HasKerb(j,side)&&road.HasKerb(j-4,side)&&road.HasKerb(j+8,side)){
                    station=j;break;
                }
            }
            Check(station>0,"FJ kerb section");
            v=New(6,speed:100,track:road);
            int wheel=side==1?1:0;
            v.Reset(station,side*(road.At(station).width+.51f)-v.wheels[wheel].x,100*kph);
            feel.Reset();float strongest=0,contact=0;
            for(int i=0;i<48;i++){
                v.Tick(default);feel.Sample(v,tune);
                strongest=Max(strongest,feel.Current.low);contact=Max(contact,v.wheels[wheel].contact.kerb);
            }
            Check(strongest>.18f&&contact>.75f&&v.wallHits==0,"live FJ kerb");
            Console.WriteLine($"FJ {station} side {side}: kerb {contact:F2}, low peak {strongest:F3}");
        }
        // Only the last predicted pose is visible between guest frames.
        // An unchanged pose must advance ABS on exactly the same clock.
        v=New(6,speed:124);v.brake=1;v.absActive=true;v.wheels[0].abs=.52f;
        for(int frame=2;frame<=8;frame*=2){
            var guest=new PadFeel();feel.Reset();
            int pulses=0;bool active=false;float peak=0;
            for(int tick=0;tick<480;tick+=frame){
                for(int i=0;i<frame;i++)feel.Sample(v,tune);
                guest.Sample(v,tune,frame);guest.Sample(v,tune,0);
                Check(feel.Current.Change(guest.Current)==0,"guest clock excludes replay");
                float force=guest.Current.lt;
                peak=Max(peak,force);
                if(force>.29f&&!active){pulses++;active=true;}
                if(force<.21f)active=false;
            }
            Console.WriteLine($"ABS {240/frame} fps: {pulses} pulses in 2 s, peak {peak:F3}");
            Check(pulses>=16&&pulses<=22&&peak>.42f,"ABS survives frame sampling");
        }
        feel.Reset();v.gear=0;feel.Sample(v,tune,10);
        Check(feel.Current.rt>0&&feel.Current.lt==0,"reverse automatic brake follows pedal");
        feel.Reset();v=New(6,speed:103);
        v.wheels[1].contact.kerb=1;feel.Sample(v,tune);
        Check(feel.Current.low>.08f,"kerb responds on first physics sample");
        v.wheels[1].contact.kerb=0;feel.Sample(v,tune,72);
        Check(feel.Current.Peak==0,"kerb release");
        tune.surface=0;
        Check(Test("surface off",x=>x.wheels[1].contact.kerb=1).Peak==0,"surface muted");
        tune=new PadTuning{shock=0};
        Check(Test("shock off",x=>{x.impact=9;x.gear++;}).Peak==0,"shock muted");
        tune=new PadTuning{grip=0};
        Check(Test("grip off",x=>Corner(x,1)).Peak==0,"grip muted");
        tune=new PadTuning{triggers=0};
        var grips=Test("triggers off",x=>{x.absActive=true;x.brake=1;x.wheels[0].abs=.52f;});
        Check(grips.lt==0&&grips.rt==0&&grips.high>0,"grips remain independent");
        tune.surface=tune.shock=tune.triggers=tune.grip=0;
        Check(Test("muted",x=>{x.impact=11;x.wheels[0].contact.kerb=1;x.absActive=true;x.brake=1;x.wheels[0].abs=.15f;}).Peak==0,"muted");
        feel.Reset();Check(feel.Current.Peak==0,"clear on pause");
        Complete();
        File.WriteAllText("Docs/Tests/Pad.csv",report.ToString());
    }
}
