namespace SimGT
{
    // A lap's first invalidation reason and the time actually added to a
    // result are independent. Preserve every charge, including the pair
    // that can arrive together at the finish of an endurance race.
    public struct TimePenalties
    {
        public const int Recovery=3,Limits=2,MissedStop=60;
        public int recoveries,excursions,missedStops;
        public float other;
        public float Seconds=>Recovery*recoveries+Limits*excursions+MissedStop*missedStops+other;
        public static TimePenalties operator -(TimePenalties a,TimePenalties b)=>new TimePenalties{
            recoveries=a.recoveries-b.recoveries,excursions=a.excursions-b.excursions,
            missedStops=a.missedStops-b.missedStops,other=a.other-b.other
        };

#if SIMGT_ONLINE
        // The host sends cumulative seconds, including on retransmitted
        // frames. Online races have no mandatory stops. Each crossed lap
        // allows at most one limits charge. Never guess an ambiguous reason
        // after a gap, nor change the host's result to fit local predictions.
        internal void Receive(float total,int crossed){
            float added=total-Seconds;
            if(added==0)return;
            if(added<0){this=new TimePenalties{other=total};return;}
            int delta=(int)added;
            if(added!=delta){other+=added;return;}
            int count=-1;
            for(int laps=0;laps<=crossed&&laps*Limits<=delta;laps++){
                if((delta-laps*Limits)%Recovery!=0)continue;
                if(count>=0){other+=added;return;}
                count=laps;
            }
            if(count<0){other+=added;return;}
            excursions+=count;
            recoveries+=(delta-count*Limits)/Recovery;
        }
#endif
    }
}
