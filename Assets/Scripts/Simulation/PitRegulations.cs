using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // One sporting rule for the whole field. No per-car limit, even in a
    // mixed class race. See Docs/Tests/PitLane.md for the event references
    // and for the interpretation of the surveyed (signed) course stations.
    public static class PitRegulations
    {
        public static float Speed(string course,Discipline mode,int cup)
        {
            switch(course){
                case "DY":return 55*.44704f; // oval, mph
                case "PI":case "TC":return 40/3.6f;
                case "BH":case "TK":return 50/3.6f;
            }
            if(mode==Discipline.Cup&&cup==Championship.InternationalGT)return 50/3.6f;
            if(mode==Discipline.Endurance||mode==Discipline.Cup)return 60/3.6f;
            // Grand Prix procedures for open sessions on GP layouts.
            return course is "SZ" or "MN" or "IM" or "RB" or "SP" or "YM" or "NG"?80/3.6f:60/3.6f;
        }

        public static string Label(string course,Discipline mode,int cup)=>
            course=="DY"?"55 mph · 89 km/h":System.MathF.Round(Speed(course,mode,cup)*3.6f)+" km/h";

        // Speed control lines, not the Blender gaps in the guardrail. These
        // locations belong to the pit route, including its own bends/links.
        internal static (int,int) Lines(string code,int entry,int exit)=>code switch {
            "TC"=>(-87,111),
            "LS"=>(-319,144),
            "SZ"=>(-90,356),
            "FJ"=>(-128,430),
            "BH"=>(-270,17),
            "MN"=>(-74,319),
            "SP"=>(-81,282),
            "RB"=>(-121,300),
            "IM"=>(-316,211),
            "YM"=>(-102,292),
            "TK"=>(-170,185),
            "PI"=>(-697,29), // two boards and transverse paint baked into the track
            "DY"=>(-299,300),
            "NN"=>(-84,159),
            "NG" or "NE"=>(-89,388),
            _=>(entry,exit)
        };
    }

    public sealed partial class Road
    {
        // Measured along the separate service route. The access lane can
        // bend around a building or drop below the racing surface.
        readonly float[] pitBendSpeed2;
        internal const float PitBraking=9.4f;
        internal V2 PitPath(float s)=>ServicePoint(s,FastLane(s,At(s).lane));

        float[] PitBends(){
            var speeds=new float[pitArc.Length];
            // Use chords spanning several metres so mesh seam noise cannot
            // steer the speed controller. Include the turn after hand-off.
            float next=Sq(44f);
            for(int i=speeds.Length-1+52;i>=0;i--){
                float s=entry+i;
                var mid=PitPath(s);
                var a=mid-PitPath(s-5);var b=PitPath(s+5)-mid;
                float length=Max(.1f,(a.Length+b.Length)*.5f);
                float curve=(b.Unit-a.Unit).Length/length;
                float corner=Max(Sq(7.2f),7.1f/Max(.0001f,curve));
                float ds=i<speeds.Length-1?pitArc[i+1]-pitArc[i]:1;
                next=Min(corner,Min(next+2*7.3f*ds,i>=speeds.Length-1?Sq(36f):Sq(54f)));
                if(i<speeds.Length)speeds[i]=next;
            }
            return speeds;
        }

        public bool Limited(float station)=>station>=limitIn&&station<limitOut;
        // The limiter operates only across the two transverse lines.
        // Look ahead to the nose reaching the first line. The rest of
        // the approach uses its actual curve radii and current speed.
        internal float PitTarget(float station,float limit){
            float t=SMath.Clamp(station-entry,0,pitBendSpeed2.Length-1);
            int i=System.Math.Min((int)t,pitBendSpeed2.Length-2);
            float v2=Lerp(pitBendSpeed2[i],pitBendSpeed2[i+1],t-i);
            if(station<limitOut){
                float left=Max(0,PitArc(limitIn)-PitArc(station)-2.6f);
                v2=Min(v2,limit*limit+2*PitBraking*left);
            }
            return Sqrt(v2);
        }
    }
}
