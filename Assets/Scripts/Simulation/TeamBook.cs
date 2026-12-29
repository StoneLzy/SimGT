using System;
using static SimGT.SMath;

namespace SimGT
{
    // Driver identities are the stable roster ids, not grid slots, the
    // order of the standings, or the car currently assigned by the cup.
    [Serializable]
    public struct DriverHistory
    {
        public int xp,starts,passes,cleanLaps,podiums,rounds,observations;
        public void ClampFields(){
            xp=Limit(xp,0,4000000);starts=Limit(starts,0,1000000);
            passes=Limit(passes,0,8000000);cleanLaps=Limit(cleanLaps,0,50000000);
            observations=Limit(observations,0,1000000);
            podiums=Limit(podiums,0,starts);rounds=Limit(rounds,0,starts+observations);
        }
    }
    [Serializable]
    public sealed partial class TeamBook
    {
        public DriverHistory[] drivers=new DriverHistory[Session.RosterSize];
        public void Validate(){
            if(drivers==null)drivers=new DriverHistory[Session.RosterSize];
            if(drivers.Length!=Session.RosterSize)Array.Resize(ref drivers,Session.RosterSize);
            for(int i=0;i<drivers.Length;i++)drivers[i].ClampFields();
            ValidateTraining();
        }

        static int Cost(int start,int gain){
            int level=start+gain;
            return 42+level/2+gain*9+Math.Max(0,level-88)*12;
        }
        public int Level(int id,out int value,out int needed){
            int level=Session.DriverLevel(id),start=level;
            value=drivers[id].xp;
            while(level<99){
                needed=Cost(start,level-start);
                if(value<needed)return level;
                value-=needed;level++;
            }
            value=needed=0;return level;
        }
        public int Level(int id)=>Level(id,out _,out _);
        public int Gained(int id)=>Level(id)-Session.DriverLevel(id);

        // The race is the unit of commitment. Replays and abandoned races
        // don't train anyone. Competitors never get changed halfway through
        // a race, including when the player watches the remaining finishers.
        public bool Settle(Session race,bool seasonFinal=false){
            if(race==null||!race.Classified||race.learning==null||race.learning.settled||
               race.learning.book!=this||race.demo||race.OpenLaps)return false;
            var lesson=race.learning;
            lesson.settled=true;
            bool season=race.mode==Discipline.Cup;
            foreach(var e in race.field){
                if(!e.done)continue;
                int id=e.id;
                ref var stats=ref drivers[id];
                ref var award=ref lesson.results[id];
                award.before=Level(id);
                award.observed=id==0&&!race.directing;
                if(award.observed){
                    // The team can study a human-driven race but does not
                    // claim the player's passes, podiums or personal records.
                    stats.observations++;
                    award.points=6+Math.Min(8,award.clean)*2+(season?7:0);
                    if(season&&seasonFinal)award.points+=10;
                }else{
                    stats.starts++;
                    stats.passes+=award.passes;
                    stats.cleanLaps+=award.clean;
                    if(e.rank<=3)stats.podiums++;
                    int result=e.rank==1?12:e.rank==2?8:e.rank==3?5:0;
                    int conduct=e.contacts==0&&e.resets==0&&e.penalty<.001f?6:0;
                    award.points=16+7*Math.Min(8,award.clean)+6*Math.Min(8,award.passes)+result+conduct;
                    if(season)award.points+=12+(seasonFinal?22:0);
                }
                if(season)stats.rounds++;
                stats.xp+=award.points;
                stats.ClampFields();
                award.after=Level(id);
            }
            return true;
        }
    }
    public struct DriverGain
    {
        public int points,before,after,passes,clean;
        public bool observed;
        public bool Promoted=>points>0&&after>before;
    }
    public sealed class RaceLessons
    {
        // Inspect longitudinal order at 12 Hz. Two cars must have been
        // separated by a whole car length on both sides of an overtake.
        // Only one credit per opponent per lap, even if they swap repeatedly.
        struct Pair
        {
            public int armed,clear;
            public int awardedLapA,awardedLapB;
        }
        readonly Pair[] pairs;
        readonly int[] lastIncident,incidents;
        readonly bool[] valid;
        readonly int[] ahead;
        internal readonly TeamBook book;
        public readonly DriverGain[] results;
        public bool settled{get;internal set;}
        internal bool careerLogged;
        public RaceLessons(TeamBook records,int size){
            book=records;
            pairs=new Pair[size*size];results=new DriverGain[size];
            valid=new bool[size];incidents=new int[size];lastIncident=new int[size];
            ahead=new int[size];Array.Fill(ahead,-1);
        }
        internal void Sample(Session race){
            var field=race.field;
            for(int i=0;i<field.Length;i++){
                var e=field[i];var v=e.car;
                int count=e.contacts+e.resets+v.wallHits;
                if(count!=incidents[i]||e.Guided||v.outside>0||e.cooldown>0||e.wrongWay){
                    lastIncident[i]=race.ticks;incidents[i]=count;
                }
                valid[i]=e.started&&!e.done&&!e.Guided&&v.GroundSpeed>6&&race.ticks-lastIncident[i]>=360;
            }
            for(int i=0;i<field.Length;i++){
                var a=field[i];
                for(int j=i+1;j<field.Length;j++){
                    var b=field[j];ref var pair=ref pairs[i*field.Length+j];
                    if(!valid[i]||!valid[j]){
                        pair.armed=pair.clear=0;continue;
                    }
                    // No modulo wrap: a lapped car and a pit lane pass do
                    // not change net position in the race.
                    float d=a.car.s-b.car.s;
                    float length=.5f*(a.car.spec.model.length+b.car.spec.model.length);
                    int side=d>length?1:d< -length?-1:0;
                    if(side==0||side==pair.armed){pair.clear=0;continue;}
                    if(pair.armed==0){pair.armed=side;pair.clear=0;continue;}
                    if(++pair.clear<8)continue;
                    pair.armed=side;pair.clear=0;
                    int winner=side>0?i:j,other=side>0?j:i;
                    ref int lap=ref (side>0?ref pair.awardedLapA:ref pair.awardedLapB);
                    int stint=field[winner].completed+1;
                    if(lap==stint)continue;
                    lap=stint;
                    results[winner].passes++;
                    ahead[winner]=other;
                }
            }
        }
        public int LastPassed(int id)=>ahead[id];
    }
}
