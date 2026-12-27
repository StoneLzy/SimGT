using System;
using System.IO;
using System.Text;
using System.Linq;
using static System.MathF;
using SimGT;
using static SimGT.SMath;

partial class Probe
{
    // The same road sampler and physical integration as both game circuits.
    // A long, level facility prevents banking and slope skewing the numbers.
    static Road Flat(float width=200,float guard=222,float grade=0,float bank=0,byte[] drainage=null,string name="LAB",float corner=0){
        int n=18000;
        using var bytes=new MemoryStream();
        using(var writer=new BinaryWriter(bytes,Encoding.UTF8,true)){
            writer.Write(0x32544753);
            foreach(var i in new[]{n,1,n-250,74,0,n/3,2*n/3})writer.Write(i);
            for(int i=0;i<n;i++){
                writer.Write(0f);writer.Write((float)i-500);writer.Write((i-500)*grade);
                writer.Write(0f);writer.Write(1f);writer.Write(corner);
                writer.Write(width);writer.Write(bank);writer.Write(grade);writer.Write(guard);writer.Write(guard);
                writer.Write(0f);writer.Write(0f);writer.Write(0f);writer.Write(0f);
            }
        }
        return new Road(bytes.ToArray(),name,drainage);
    }
    static readonly Road straight=Flat();
    const float kph=1f/3.6f;
    static readonly Command floorIt=new Command{throttle=1,analog=true,autoDriver=true};
    static readonly Command emergency=new Command{brake=1,analog=true,autoDriver=true};
    static Vehicle New(int id,int compound=1,float rain=0,bool warm=false,Assists aids=null,Action<Setup> edit=null,float speed=0,Road track=null){
        var t=Setup.Factory(id);t.tyre=compound;
        edit?.Invoke(t);
        var v=new Vehicle(track??straight,t,aids??new Assists(),rain);
        v.Reset(500,0,speed*kph);
        if(warm)foreach(var w in v.wheels)w.temperature=Compound.All[compound].ideal;
        return v;
    }
    static void Grid(Vehicle v){
        for(int k=0;k<2*240;k++)v.Stage(1,Step);
    }
    static float Accelerate(Vehicle v,float target=100,int seconds=38){
        Grid(v);
        for(int j=0;j<seconds*240;j++){
            float from=v.Kmh;
            v.Tick(floorIt);
            if(v.Kmh>=target)return (j+Inverse(from,v.Kmh,target))*Step;
        }
        return float.PositiveInfinity;
    }
    static float BrakeTest(Vehicle v,float speed=100){
        v.Reset(500,0,speed*kph);
        double sum=0;
        for(int i=0;i<15*240;i++){
            float u=v.Speed;
            v.Tick(emergency);sum+=.5*(u+v.Speed)*Step;
            if(v.Kmh<.15f)return (float)sum;
        }
        return float.PositiveInfinity;
    }
    static void Bench(string[] args){
        int first=args.Length>=2?int.Parse(args[1]):0;
        int end=args.Length>=2?first+1:Model.All.Length;
        float limit=args.Length>=3?float.Parse(args[2]):120;
        for(int id=first;id<end;id++){
            var m=Model.All[id];
            using var output=new StreamWriter($".work/logs/bench-{m.code.Replace('/','_')}.csv");
            output.WriteLine("time,kph,gear,rpm,tcs,drive,slipF,slipR,g,loadF,loadR,pitch,wear,temp,fuel");
            for(int k=0;k<6;k++){
                bool wet=k>=4,hot=k!=0;
                int tyre=k switch{2=>0,3=>2,5=>4,_=>1};
                var v=New(id,tyre,wet?1:0,hot);
                Grid(v);
                float t60=0,t100=0,t160=0,t200=0,m400=0,v400=0;
                for(int tick=0;tick<240*(k==0?limit:Math.Min(limit,75));tick++){
                    if(k!=0&&t100>0)break;
                    float before=v.Kmh;
                    v.Tick(floorIt);
                    float t=(tick+1)*Step;
                    float When(float target)=>(tick+Inverse(before,v.Kmh,target))*Step;
                    if(t60==0&&v.Kmh>=60)t60=When(60);
                    if(t100==0&&v.Kmh>=100)t100=When(100);
                    if(t160==0&&v.Kmh>=160)t160=When(160);
                    if(t200==0&&v.Kmh>=200)t200=When(200);
                    if(m400==0&&v.distance>=400){m400=t;v400=v.Kmh;}
                    if(k==0&&tick%(tick<2400?12:120)==0){
                        var a=v.wheels[0];var b=v.wheels[2];
                        output.WriteLine($"{t:F3},{v.Kmh:F3},{v.gear},{v.rpm:F1},{v.throttle:F3},{v.shaftTorque:F1},{a.slip:F3},{b.slip:F3},{v.longitudinalG:F3},{a.load:F1},{b.load:F1},{v.pitch/Rad:F2},{v.Wear:F4},{v.Temp:F2},{v.fuel:F2}");
                    }
                }
                var q=New(id,tyre,wet?1:0,hot);
                var d=BrakeTest(q);
                var d200=BrakeTest(New(id,tyre,wet?1:0,hot),200);
                string Time(float t)=>t>0?t.ToString("F2"):"n/a";
                Console.Write($"{m.code,-6} {(wet?"wet":hot?"hot":"std")} {(Tyre)tyre,-7} 0-60 {Time(t60)} 0-100 {Time(t100)} stop {d:F1}m   200-0 {d200:F1}m");
                if(k==0)Console.Write($" 0-160 {Time(t160)} 0-200 {Time(t200)} 400m {Time(m400)}s at {v400:F1}  max {v.topSpeed*3.6:F1} G{v.gear} {v.rpm:F0}rpm");
                Console.WriteLine();
            }
        }
    }
}
