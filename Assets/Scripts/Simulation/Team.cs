using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    public sealed partial class Session
    {
        public bool CanCall=>directing&&!Ended&&!player.Guided&&player.rescueWait<=0;
        public bool BoxAvailable=>CanCall&&player.completed+1<laps;
        public bool Order(DriverOrder instruction){
            if(!CanCall||(uint)instruction>(uint)DriverOrder.Save)return false;
            player.ai.Radio(instruction);
            return true;
        }
        public float RaceRemaining=>Max(0,laps*road.length-player.car.s);
        public bool CriticalRange=>directing&&!Ended&&player.Range<RaceRemaining*1.055f;
        public float RescueDelay=>player.rescueWait;
        void PlanStint(Entrant e)
        {
            // Estimate remaining range using actual consumption. Sample by
            // distance so a stopped car cannot divide by a tiny speed. The
            // running average permits energy recovery and negative deltas.
            var v=e.car;
            float meters=v.distance-e.rangeAtReading;
            if(meters>=362){
                float usage=Max(0,e.energyAtReading-v.Stored)/meters;
                e.energyPerMetre=e.energyPerMetre<=0?usage:Lerp(e.energyPerMetre,usage,.174f);
                e.rangeAtReading=v.distance;e.energyAtReading=v.Stored;
            }
            if(e.completed+1>=laps||e.service!=Service.None)return;
            float gate=road.Wrap(road.entry-v.s);
            float toFinish=laps*road.length-v.s;
            bool urgent=e.Range<Min(gate+road.length*1.13f,toFinish*1.09f);
            bool warn=v.Remaining<.054f&&gate<Min(.68f*road.length,1670);
            if(!(urgent||warn))return;
            if(directing&&e==player&&manualStrategy)return;
            e.service=Service.Booked;e.energyOrder=v.Capacity;
            e.skipSupply=false;
            if(!e.manualTyres&&!e.keepSet&&Weather.WetWeekend(sky))e.order=Suggested(e);
        }
        bool manualStrategy;
        public int NextFinisher()
        {
            int who=-1;float at=-float.MaxValue;
            for(int i=0;i<field.Length;i++){
                var q=field[i];if(q.done||q.car.s<=at)continue;
                at=q.car.s;who=i;
            }
            return who;
        }
    }
}
