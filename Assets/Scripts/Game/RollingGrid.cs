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
            float clock=race.GreenClock;
            float show=SMath.Smooth((1.17f-clock)*2.32f)*SMath.Smooth(race.time/.29f);
            if(show<.001f)return;
            float saved=opacity;opacity*=show;
            const float x=697,w=526;
            float y=166-18*(1-show);
            Panel(x,y,w,73,31,Shade(.841f));
            Rim(x,y,w,73,31,Snow(.23f));
            int lamps=3-Mathf.Clamp(Mathf.CeilToInt(-clock)-1,0,3);
            bool green=clock>=0;
            Color accent=green?mint:honey;
            for(int i=0;i<3;i++){
                float cx=x+40+34*i;
                bool lit=green||i<lamps;
                Color color=green?mint:ruby;
                if(lit)Image(pool,cx-31,y+6,62,62,A(color,.46f));
                Dot(cx,y+36,10.7f,lit?color:Snow(.19f));
                if(lit)Dot(cx-2.5f,y+33.5f,2.73f,Snow(.51f));
            }
            Box(x+144,y+19,1,35,Snow(.219f));
            string title=green?race.ComputerDriver?"绿灯   ·   比赛开始":"绿灯   ·   接管驾驶":
                race.ComputerDriver?"滚动发车   ·   编队行进":"滚动发车   ·   绿灯后接管";
            Type(title,x+164,y,320,73,20.3f,accent,Face.Medium);
            Timing(green?"GO":lamps==0?"—":(4-lamps).ToString(),x+421,y,76,73,26.5f,porcelain,Align.R);
            opacity=saved;
        }
    }
}
