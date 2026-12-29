using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    static void EngineTakeTests(EngineOrders bank,string dest){
        const int size=Trackside.Size;
        var used=new HashSet<Trackside.Mic>();
        int grains=0;
        double worstJoin=0,maxDb=0;
        for(int id=0;id<(int)Trackside.Mic.Count;id++){
            var mic=(Trackside.Mic)id;
            var take=bank.field.Get(mic);
            Check(take!=null&&take.steps>0,"missing "+mic);
            grains+=1+take.steps;
            for(int k=0;k<=2*take.steps;k++){
                // Compare each recorded grain and the middle of every
                // adjacent crossfade. A low RMS catches phase cancellation.
                float band=k/(2f*take.steps);
                double power=0,delta=0;
                float last=take.Read(size-1,band),seam=take.Read(0,band)-last;
                for(int i=0;i<size;i++){
                    float v=take.Read(i,band);
                    power+=v*v;delta+=Sq(v-last);last=v;
                }
                double db=Math.Abs(10*Math.Log10(power/(size*.214*.214)));
                double ratio=Math.Abs(seam)/Math.Sqrt(delta/size);
                worstJoin=Math.Max(worstJoin,ratio);maxDb=Math.Max(maxDb,db);
                Check(db<.25&&ratio<6&&take.Read(0,band)==take.Read(size,band),mic+" loop "+k);
            }
        }
        Console.WriteLine($"Field bank: {(int)Trackside.Mic.Count} takes, {grains} grains. Worst join {worstJoin:F2} x RMS slope, level error {maxDb:F3} dB");
        var damaged=File.ReadAllBytes("Assets/Resources/Audio/Trackside.bytes");
        bool Rejected(byte[] bytes){
            try{new Trackside(bytes);return false;}catch(ArgumentException){return true;}
        }
        Check(Rejected(new byte[11])&&Rejected(damaged.Take(65536).ToArray()),"short recording pack rejected");
        damaged[16]=(byte)'?';
        Check(Rejected(damaged),"invalid recording name rejected");
        var dry=new EngineOrders(File.ReadAllBytes("Assets/Resources/Audio/Orders.bytes"));
        double Difference(float[] a,float[] b){
            double e=0;
            for(int i=0;i<a.Length;i++)e+=Sq(a[i]-b[i]);
            return 10*Math.Log10(1e-20+e/a.Length);
        }
        float[] Run(int id,bool rival,EngineOrders source,float axis=0,bool kit=false,float amps=.72f,
                    int stage=0,int lag=0,int hz=48000,float pitch=1){
            var m=new MotorDSP{car=id,Orders=source,engineMix=rival?0:1,roadMix=0,tyreMix=0,
                level=.78f,throttle=.84f,rpm=Model.All[id].limit*.69f,speed=20,boost=amps,
                turbo=stage>0,turboStage=stage,built3S=kit,antiLag=lag,micAxis=axis,doppler=pitch};
            var v=m.left;
            v.entrant=1;v.gain=rival?.81f:0;v.car=id;v.rpm=m.rpm;v.load=m.throttle;v.boost=amps;
            v.turbo=m.turbo;v.turboStage=stage;v.built3S=kit;v.antiLag=lag;v.speed=m.speed;
            v.micAxis=axis;v.doppler=pitch;
            var block=new float[hz/60];var a=new float[block.Length*16];
            for(int j=0;j<16;j++){
                if(j==7){m.throttle=v.load=0;m.rpm=v.rpm=m.rpm*.78f;}
                if(j==13){m.throttle=v.load=.68f;m.rpm=v.rpm=m.rpm*1.12f;}
                m.Process(block,1,hz);
                Array.Copy(block,0,a,j*block.Length,block.Length);
            }
            return a;
        }
        using var rows=new StreamWriter(dest+"/takes.csv");
        rows.WriteLine("model,pull,inlet,coast,idle,playerResidualDb,rivalResidualDb");
        for(int i=0;i<Model.All.Length;i++){
            var model=Model.All[i];
            var v=EngineVoicing.For(model.file);
            used.UnionWith(new[]{v.pull,v.induction,v.coast,v.idle});
            Check(v.level>0&&model.Electric==(v.pull==Trackside.Mic.Coil),model.file+" recorded layers");
            double own=Difference(Run(i,false,bank),Run(i,false,dry));
            double other=Difference(Run(i,true,bank),Run(i,true,dry));
            Check(own>-61&&other>-61,model.file+" real signal reaches both voices");
            rows.WriteLine(FormattableString.Invariant($"{model.file},{v.pull},{v.induction},{v.coast},{v.idle},{own:F3},{other:F3}"));
        }
        Check(used.Count==(int)Trackside.Mic.Count,"every take is routed");
        int car=Array.FindIndex(Model.All,m=>m.file=="Altezza");
        int ev=Array.FindIndex(Model.All,m=>m.Electric);
        foreach(bool rival in new[]{false,true}){
            float[] plain=Run(car,rival,bank);
            Check(Difference(plain,Run(car,rival,bank,kit:true))<-100,"forged bottom end without a turbo");
            var turbo=Run(car,rival,bank,stage:3);
            var built=Run(car,rival,bank,kit:true,stage:3);
            Check(Difference(turbo,built)>-36,"3S track build has a separate induction and exhaust");
            Check(Difference(built,Run(car,rival,bank,kit:true,stage:3,lag:2))>-65,"anti-lag under load");
            Check(Difference(Run(car,rival,bank,axis:-1),Run(car,rival,bank,axis:1))>-45,"front and rear microphones");
            Check(Difference(Run(ev,rival,bank,amps:-.8f),Run(ev,rival,bank,amps:.8f))>-63,"signed motor recovery");
            foreach(int rate in new[]{44100,48000,96000}){
                var approach=Run(car,rival,bank,hz:rate,pitch:1.28f);
                var leave=Run(car,rival,bank,hz:rate,pitch:.79f);
                Check(approach.All(float.IsFinite)&&leave.All(float.IsFinite)&&Difference(approach,leave)>-36,"Doppler "+rate);
            }
        }
        var stopped=new MotorDSP{Orders=bank,car=ev,level=1};
        stopped.left.car=ev;stopped.left.entrant=1;stopped.left.gain=1;
        var output=new float[1600];stopped.Process(output,2,48000);
        Check(output.All(x=>x==0),"stationary EV silence in the pack");
        // A second 12th-order carrier can cancel the measured winding tone.
        // Check a loaded sweep in four-frame windows for audible beating.
        var electric=new MotorDSP{Orders=bank,car=ev,level=.72f,engineMix=1,trafficMix=0,
            tyreMix=0,roadMix=0,boost=1,throttle=1,micAxis=-.85f};
        float lastDb=0;
        var change=new float[74];
        for(int j=0;j<80;j++){
            double power=0;
            for(int k=0;k<4;k++){
                electric.rpm=2500+14*(j*4+k);
                electric.Process(output,2,48000);
                foreach(float x in output)power+=x*x;
            }
            float db=10*Log10((float)(power/(4*output.Length))+1e-15f);
            if(j>=6)change[j-6]=Abs(db-lastDb);
            lastDb=db;
        }
        Array.Sort(change);
        float flutter=change[70];
        Console.WriteLine($"EV winding level: 95th percentile change over 67 ms {flutter:F2} dB");
        Check(flutter<2,"motor whine stays steady at fixed load");
        var one=new TrafficVoice{texture=bank,car=car,entrant=2,rpm=4777,load=.8f,gain=1};
        var two=new TrafficVoice{texture=bank,car=car,entrant=2,rpm=4777,load=.8f,gain=1};
        float error=0;
        for(int block=0;block<31;block++){
            one.Read(48000,0,false);two.Read(48000,0,block==5);
            for(int k=0;k<800;k++){
                one.Sample(1f/48000,1,out float a,out _);two.Sample(1f/48000,1,out float b,out _);
                if(block>=29)error=Max(error,Abs(a-b));
            }
        }
        Check(error<.0001f,"camera cut preserves phase "+error);
    }
}
