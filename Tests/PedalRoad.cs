using System;
using SimGT;
using static System.MathF;

partial class Probe
{
    // Exercise the powertrain independently of the input devices and HUD.
    // The last pass releases a fully held throttle on the frame containing GO.
    static void PedalRoad()
    {
        var road=Course("TK");
        int runs=0,electrics=0;
        float[] steps={0,.25f,.5f,1};
        int[] rates={24,30,60,75,120,144,165,240};
        for(int i=0;i<Model.All.Length;i++){
            bool ev=Model.All[i].Electric;
            if(ev)electrics++;
            foreach(int hz in rates)for(int test=0;test<=steps.Length;test++){
                var v=new Vehicle(road,Setup.Factory(i),new Assists());
                var rpm=new float[steps.Length];
                bool lift=test==steps.Length;
                float pedal=lift?0:steps[test];
                float dt=1f/hz,remaining=3.27f;
                void Check(bool pass,string cause){
                    if(!pass)throw new InvalidOperationException(
                        $"Grid model {i}, {hz} Hz, pass {test}, {remaining:F4}s remaining. {cause}");
                }
                while(remaining>0){
                    int slot=(int)Floor((3.27f-remaining)/.61f);
                    remaining-=dt;
                    float gas=slot<steps.Length?steps[slot]:lift&&remaining>0?1:pedal;
                    v.Stage(gas,Min(dt,Max(0,dt+remaining)));
                    if(slot<steps.Length)rpm[slot]=v.rpm;
                    Check(v.throttle==gas&&v.requestedThrottle==gas,"Incorrect staged throttle");
                    Check(v.Speed==0&&v.shaftTorque==0,"Driven wheels engaged before GO");
                    if(v.spec.model.Direct)Check(v.rpm==0,"Stationary traction motor spinning");
                }
                if(!v.spec.model.Direct){
                    Check(Abs(rpm[0]-980)<1,"Idle speed");
                    for(int j=1;j<rpm.Length;j++)Check(rpm[j]>rpm[j-1],"Missing engine response");
                    if(lift)Check(v.rpm>rpm[1],"Lost crank inertia on release");
                    else Check(Abs(v.rpm-rpm[test])<1,"Inconsistent launch speed");
                }
                v.Tick(new Command{throttle=pedal,directThrottle=true,analog=true});
                Check(v.requestedThrottle==pedal,"Throttle changed on the first driving tick");
                if(pedal==0)Check(v.throttle==0&&v.shaftTorque==0,"Torque supplied at zero pedal");
                runs++;
            }
        }
        Console.WriteLine($"Grid pedal passed {runs} runs across {Model.All.Length} cars ({electrics} EV), {rates.Length} frame rates and {steps.Length+1} launch inputs.");
    }
}
