using System;

namespace SimGT
{
    // Credits are earned in offline events only. The price list is a game
    // balance choice, independent of historic or present-day transaction data.
    public static class ShowroomStock
    {
        static readonly int[] prices={63500,24800,98500,242000,168000,112000};
        public static int Price(int model)=>model<prices.Length?prices[model]:MotorPool.Price[model-MotorPool.First];
        public static int Prize(WeekendPlan plan,int place,bool clean){
            if(plan.OpenLaps)return 0;
            float baseAward=7200+Tracks.Metres[plan.course]*plan.Length*1.21f;
            float rank=1f-.58f*(place-1)/Math.Max(1,plan.Count-1);
            float level=.86f+plan.level*.07f;
            float prestige=plan.mode==Discipline.Cup?1.442f:plan.mode==Discipline.Endurance?1.25f:1;
            float field=.61f+.39f*plan.Count/8;
            return 100*(int)MathF.Round(baseAward*rank*level*prestige*field*(clean?1.25f:1)/100);
        }
    }
}
