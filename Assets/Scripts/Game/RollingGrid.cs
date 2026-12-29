using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        static readonly string[] Departures={"静止发车","滚动发车 · 12 m","滚动发车 · 16 m","滚动发车 · 22 m"};
        void StartSelector(WeekendPlan p,float x,float y,float width,float h)
            =>Select(x,y,width,h,"发车方式",ref p.startMode,Departures);
        bool RollToFlag(float dt)
        {
            // Run the moving field and the rain at exactly the normal physics
            // frequency, including a display frame that straddles the flag.
            // The accumulator retains the live fraction of that frame.
            int before=StartCount;
            accumulator+=dt;
            int steps=(int)(accumulator/SMath.Step);
            for(int i=0;i<steps&&race.Forming;i++){
                if(i==steps-1||race.ticks+1==Session.RollIn*240)Snapshot(last);
                accumulator-=SMath.Step;
                race.StepOnce(default);
                tape.Record(race);
                if(race.ticks%(240/Replay.frames)==0)effects.Record();
            }
            if(steps>0)Snapshot(now);
            countdown=Mathf.Max(0,-race.GreenClock);
            if(StartCount!=before)sound.Cue(MotorDSP.Digit(race.Forming?StartCount:0));
            if(race.Forming)return false;
            lastKm=Machine.distance;
            started=true;
            if(!race.ComputerDriver)pilot.starts++;
            return true;
        }
        void FormationSignal()
        {
            float saved=opacity;
            opacity*=Smooth01(race.time/.22f)*Smooth01((countdown-3)/.23f);
            Type(race.ComputerDriver?"滚动发车    /    编队行进":"滚动发车    /    倒计时后接管",
                490,177,940,76,31,porcelain,Face.Medium,Align.C);
            opacity=saved;
        }
    }
}
