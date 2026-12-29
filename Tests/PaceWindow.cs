using System;
using System.IO;
using SimGT;

partial class Probe
{
    // pacewindow checks a rotating field at every track. pacewindow all
    // evaluates every model at every track, including both sides of start.
    static void PaceWindow(string[] args){
        var pro=File.ReadAllBytes("Assets/Resources/School/ProLines.bytes");
        bool all=args.Length>1&&args[1]=="all";
        var random=new Random(813);
        int checks=0;
        for(int course=0;course<Tracks.Count;course++){
            var road=Course(Tracks.Code[course]);
            int n=road.length,num=all?Model.All.Length:8;
            for(int i=0;i<num;i++){
                int id=(course*8+i)%Model.All.Length;
                if(i==num/3)road.LoadProLine(pro);
                var car=new Vehicle(road,Setup.Factory(id),new Assists());
                var full=new Pace(car,1);var table=full.speed;
                var local=new Pace(car,1);
                void Check(float a,float b,float at){
                    if(BitConverter.SingleToInt32Bits(a)!=BitConverter.SingleToInt32Bits(b))
                        throw new Exception($"{road.code} {id} at {at:R} m, expected {a:R}, got {b:R}");
                    checks++;
                }
                void Sample(float at)=>Check(full.At(at),local.At(at),at);
                for(int run=0;run<6;run++){
                    car.Reset(n-40,0,25);
                    float skill=.65f+.0825f*((run+id)%5);
                    float attack=new[]{0f,.116f,.52f,.98f,1f}[(run*3+id)%5];
                    float reserve=run%3==2?.43f:0;
                    car.tyre=(Tyre)((id*5+run)%Compound.All.Length);
                    car.fuel=run==1?0:car.Capacity*(float)random.NextDouble();
                    car.rain=run==0?0:run==2?1:(float)random.NextDouble();
                    car.flood=run==2?1:car.rain*(float)random.NextDouble();
                    foreach(var w in car.wheels){
                        w.temperature=run==0?75:12+(float)random.NextDouble()*129;
                        w.livePressure=161+(float)random.NextDouble()*135;
                        w.wear=run==0?0:(float)random.NextDouble();
                    }
                    full.Qualify(car,skill,attack,reserve);
                    local.Qualify(car,skill,attack,reserve);
                    Check(full.estimate,local.estimate,-1);
                    // No later query may silently sample the next tick's
                    // weather, fuel, wear or temperature before a rebuild.
                    car.fuel=33;car.rain=1-car.rain;car.flood=0;
                    car.wheels[0].wear=.75f;car.wheels[1].temperature=120;
                    Sample(-1.2f);Sample(-.001f);Sample(.5f);Sample(n+.5f);
                    Sample(n-50.4f);Sample(n*2-.2f);Sample(-n-.75f);
                    for(int j=0;j<n;j++){
                        int k=(run&1)==0?j:n-1-j;
                        Sample(k);Sample(k+.627f);
                    }
                    for(int j=0;j<12;j++)Sample((float)(random.NextDouble()*4-2)*n);
                }
                var localTable=local.speed;
                full.Build(car,.91f);local.Build(car,.91f);
                if(table!=full.speed||localTable!=local.speed)throw new Exception("Pace table replaced");
                for(int j=0;j<n;j++)Check(table[j],localTable[j],j);
            }
            Console.WriteLine($"{road.code} {num} cars, cumulative {checks} exact checks");
        }
    }
}
