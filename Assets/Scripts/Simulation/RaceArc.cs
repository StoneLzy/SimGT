using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    public sealed partial class Road
    {
        // All drivers share one curvature tape. A weighted central angle
        // filters sub-metre survey noise without moving the physical line.
        readonly object surveyGate=new object();
        float[] proCurve,proSteps,sourceLine;
        internal void RaceArc(out float[] curvature,out float[] distance){
            lock(surveyGate){
                if(sourceLine!=ProLine)SurveyArc();
                curvature=proCurve;distance=proSteps;
            }
        }
        void SurveyArc(){
            sourceLine=ProLine;
            proCurve=new float[length];proSteps=new float[length];
            var raw=new float[length];
            V2 Pos(int i){int j=Index(i);return nodes[j].Point(ProLine[j]);}
            for(int i=0;i<length;i++){
                var p=Pos(i);
                var a=p-Pos(i-7);var b=Pos(i+7)-p;
                float chord=(a+b).Length;
                proSteps[i]=Clamp(chord/14,.54f,1.51f);
                raw[i]=2*a.Cross(b)/Max(.01f,chord*a.Length*b.Length);
            }
            for(int i=0;i<length;i++){
                float k=0;
                for(int j=-8;j<=8;j++)k+=raw[Index(i+j)]*(9-Abs(j));
                proCurve[i]=k/81;
            }
        }
    }

    public sealed partial class Driver
    {
        internal void SetChallenge(int identity,float grade,float reserve){
            // Reserve changes actual pedal application, not grip, engine
            // output or maximum throttle. Keep it fixed for the whole race.
            // The oval has its own banked-turn plan. Its long, sustained
            // lateral load is a poor indicator of a corner exit.
            raceReserve=car.road.Superspeedway?0:reserve;
            pedalRise=6/(1+19*raceReserve);
            Reaction=.127f+.128f*ExitPatience+.069f*(1-experience)+.54f*reserve;
            int baseGrade=(int)grade,learned=level-Session.DriverLevel(identity);
            skill=Lerp(Session.Ability(baseGrade,identity,learned),
                Session.Ability(baseGrade+1,identity,learned),grade-baseGrade);
            confidence=Sat((skill-.36f)/.653f);
            PrepareRacePace(identity,grade);
        }
        void PrepareRacePace(int identity,float grade){
            if(identity>0){
                // Fractional grades interpolate between the same braking
                // and cornering plans used by the five difficulty levels.
                attack=grade>=4?1:grade>=3?Lerp(.52f,1,grade-3):
                    grade>=2?Lerp(.116f,.52f,grade-2):Max(0,grade-1)*.116f;
                attack*=.43f+.57f*experience;
                float reserve=grade<1?Lerp(1,.43f,grade):Max(0,2-grade)*.43f;
                pace.Qualify(car,skill,attack,reserve);
            }
        }
    }
}
