using System;
using System.IO;
using System.Linq;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    static void ExhaustLab(){
        const int hz=48000;
        var orders=new EngineOrders(File.ReadAllBytes("Assets/Resources/Audio/Orders.bytes"),
            File.ReadAllBytes("Assets/Resources/Audio/Trackside.bytes"));
        string dest=".work/qa/music/exhaust";
        Directory.CreateDirectory(dest);
        EngineTakeTests(orders,dest);
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"scenes")>=0)PrintFieldPass(orders,Path.Combine(dest,"scenes"));
        using var summary=new StreamWriter(dest+"/sound.csv");
        summary.WriteLine("id,model,cylinders,pulses,stockDb,peak,modifiedDb,cabinDb,highRatio,modifiedDeltaDb");
        float Db(double x)=>10*Log10((float)x+1e-16f);
        float Power(float[] x)=>Db(x.Average(z=>(double)z*z));
        float[] Pull(int car,bool tuned,bool cabin){
            var spec=Model.All[car];
            var motor=new MotorDSP{car=car,Orders=orders,level=.78f,exhaust=tuned?3:0,intake=tuned?3:0,cockpit=cabin?1:0,
                roadMix=0,trafficMix=0,tyreMix=0};
            float[] output=new float[hz*5],block=new float[hz/60];
            for(int j=0;j<300;j++){
                float t=j/60f;
                motor.rpm=Lerp(spec.Electric?0:950,.98f*spec.limit,Sat((t-.41f)*.303f)-.39f*Sat((t-3.8f)*.833f));
                motor.throttle=Smooth((t-.29f)*4.1f)*(1-Smooth((t-3.65f)*9));
                motor.boost=spec.Electric?motor.throttle*1.48f-.48f:spec.Turbo?motor.throttle*.98f:0;
                motor.Process(block,1,hz);
                Array.Copy(block,0,output,j*block.Length,block.Length);
            }
            return output;
        }
        for(int id=0;id<Model.All.Length;id++){
            var spec=Model.All[id];
            var stock=Pull(id,false,false);var tuned=Pull(id,true,false);var seat=Pull(id,false,true);
            float center=Power(stock),modified=Power(tuned),cabin=Power(seat);
            float difference=Db(stock.Select((x,j)=>Sq(x-tuned[j])).Average());
            float peak=stock.Max(z=>Abs(z));
            float treble=Db(stock.Skip(1).Select((x,j)=>Sq(x-stock[j])).Average())-center;
            int count=EngineOrders.Events(spec);
            Console.WriteLine($"{id,2} {spec.file,-10} {count,2}/720   stock {center,5:F1} peak {peak:F2} modified {modified,5:F1} cabin {cabin,5:F1} HF {treble,5:F1}");
            summary.WriteLine(FormattableString.Invariant($"{id},{spec.file},{spec.cylinders},{count},{center:F3},{peak:F3},{modified:F3},{cabin:F3},{treble:F3},{difference:F3}"));
            Check(peak>.01f&&peak<.73f&&float.IsFinite(center)&&float.IsFinite(cabin)&&float.IsFinite(modified),spec.file+" dynamic range");
            if(!spec.Electric){
                Check(modified>center+.15f&&difference>-56,spec.file+" modification audible");
                Check(cabin<center&&cabin>center-7,spec.file+" cabin loss");
                Check(center>-29&&center<-15,spec.file+" combustion mix");
            }else Check(difference<-100&&count==0,spec.file+" no combustion");
            if(EngineOrders.TwinRotor(spec))Check(count==4,spec.file+" two rotor timing");
            if(EngineOrders.FourRotor(spec))Check(count==8,spec.file+" four rotor timing");
            WritePcm(dest+"/"+spec.file+".wav",stock,hz,1);
        }
        Complete();
    }
}
