using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    public sealed partial class Session
    {
        public bool CanCall=>directing&&!Ended&&!player.Guided&&player.rescueWait<=0;
        public bool BoxAvailable=>CanCall&&player.completed+1<laps;
        public bool Order(DriverOrder instruction){
            if(!CanCall||(uint)instruction>(uint)DriverOrder.Hard)return false;
            BeginCall(instruction);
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
            // Do not wait for the first distance sample when the driver
            // starts a multi-lap race on a critically low tank.
            bool warn=v.Remaining<.054f&&gate<Min(.68f*road.length,1670)||
                directing&&e.energyPerMetre<=0&&v.Remaining<.035f;
            bool coach=directing&&e==player;
            if(coach&&manualStrategy&&cancelledStop==e.completed)return;
            PitReason reason=urgent||warn?PitReason.Energy:PitReason.Manual;
            if(directing&&e.InspectionSeconds>0)reason=PitReason.Impact;
            else if(directing&&!e.keepSet&&gate>210&&gate<775){
                // Check every entrant in a directed race, including sprints.
                // A single locked wheel can be unsafe with low average wear.
                bool spent=v.Wear>.79f;
                if(!spent)foreach(var w in v.wheels)if(w.wear>.898f){spent=true;break;}
                if(spent)reason=PitReason.Tyres;
                else if(!e.manualTyres&&Weather.WetWeekend(sky)&&SwitchForWater(e))
                    reason=PitReason.Surface;
            }
            if(reason==PitReason.Manual)return;
            e.booking=reason;
            e.service=Service.Booked;e.energyOrder=v.Capacity;
            e.skipSupply=false;
            if(!e.manualTyres&&!e.keepSet&&Weather.WetWeekend(sky))e.order=Suggested(e);
        }
        bool SwitchForWater(Entrant e){
            Tyre current=e.car.tyre,next=Suggested(e);
            if(next==current)return false;
            var p=road.At(road.exit).p;
            float exit=PitOutTime(e);
            float mid=Weather.Film(sky,exit+27,p.x,p.z);
            bool dry=!Compound.All[(int)next].rain;
            if(dry)return Compound.All[(int)current].rain&&mid<.222f;
            if(!Compound.All[(int)current].rain)return mid>.436f;
            // Only cross between IM and W for a persistent difference. A
            // short storm often passes while the field is in the pit lane.
            float late=Weather.Film(sky,exit+65,p.x,p.z);
            return next==Tyre.Rain?Min(mid,late)>.815f:Max(mid,late)<.495f;
        }
        bool manualStrategy;
        int cancelledStop=-1;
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
