using System;
using static System.Math;

namespace SimGT
{
    // The motor turns a crank which pushes a link and a short arm on the
    // bucket shaft. Measurements of the crank on each donor are unavailable.
    // Solve a four-bar with the observed open and shut angles as hard stops,
    // using model-specific packaging ratios for the short arm and pushrod.
    public static class HeadlampLinkage
    {
        const int Samples=256;
        sealed class Rocker {
            public readonly float[] position=new float[Samples+1];
            public readonly float rate;
            public Rocker(float degrees,double arm,double neutral,float seconds){
                rate=1f/seconds;
                double sweep=degrees*PI/180,mid=neutral*PI/180;
                double lo=mid-sweep/2,hi=mid+sweep/2;
                // Unit fixed span. The two dead centres are reached when
                // crank and rod are collinear, folded and extended.
                double Length(double a)=>Sqrt(1+arm*arm-2*arm*Cos(a));
                double Phase(double a)=>Atan2(arm*Sin(a),arm*Cos(a)-1);
                double crank=(Length(hi)-Length(lo))*.5,link=(Length(hi)+Length(lo))*.5;
                double start=Phase(lo)-PI,end=Phase(hi);
                for(int i=1;i<Samples;i++){
                    double phi=start+(end-start)*i/Samples;
                    double x=1+crank*Cos(phi),y=crank*Sin(phi),dist=Sqrt(x*x+y*y);
                    double c=(dist*dist+arm*arm-link*link)/(2*arm*dist);
                    double angle=Atan2(y,x)+Acos(Max(-1,Min(1,c)));
                    position[i]=(float)Max(position[i-1],Min(1,(angle-lo)/sweep));
                }
                position[Samples]=1;
            }
        }
        static readonly Rocker[] cams=Build();
        static Rocker[] Build(){
            var rows=new Rocker[Model.All.Length];
            for(int i=0;i<rows.Length;i++){
                if(!MotorPool.Retractable(i))continue;
                float stroke=i==0?31:MotorPool.Raise[i-MotorPool.First];
                rows[i]=Model.All[i].file switch{
                    "Trueno"=>new Rocker(stroke,.61,78,.534f),
                    "Roadster"=>new Rocker(stroke,.54,82,.408f),
                    "MR2"=>new Rocker(stroke,.58,80,.463f),
                    "Savanna"=>new Rocker(stroke,.55,84,.446f),
                    "NSX"=>new Rocker(stroke,.49,88,.429f),
                    _=>new Rocker(stroke,.56,79,.452f)
                };
            }
            return rows;
        }
        public static float Speed(int car)=>cams[car]?.rate??8.9f;
        public static float Angle(int car,float phase){
            if(phase<=0)return 0;if(phase>=1)return 1;
            var cam=cams[car];
            if(cam==null)return phase*phase*(3-2*phase);
            float sample=Samples*phase;
            int i=(int)sample;
            return cam.position[i]+(sample-i)*(cam.position[i+1]-cam.position[i]);
        }
    }
}
