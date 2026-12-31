using System;

namespace SimGT
{
    [Serializable]
    public sealed class WeekendPlan
    {
        public int course=0, laps=3, grid=8, level=2,startMode,startPosition;
        public bool directing,freeFly,freeConsumption;
        [NonSerialized] public int commandRound;
        [NonSerialized] public bool noContact; // A rule for this race only, never saved as a global default.
        public bool OpenLaps=>mode==Discipline.TimeTrial||mode==Discipline.Free;
        public Sky sky=Sky.Day;
        public DayPart period=DayPart.Noon;
        public DayPart TimeOfDay=>Weather.ClockFor(sky,period);
        public Discipline mode=Discipline.Sprint;
        public static WeekendPlan ForCommand(int id){
            var r=TeamRound.Calendar[id];
            return new WeekendPlan{course=r.venue,mode=r.Mode,grid=r.grid,laps=r.laps,level=r.difficulty,
                sky=r.weather,period=r.hour,directing=true,commandRound=id+1,startMode=r.rolling?1:0};
        }
        public WeekendPlan Copy()=>(WeekendPlan)MemberwiseClone();
        public int Count=>OpenLaps?1:grid;
        public int Length=>mode==Discipline.Endurance?Math.Max(laps,4):laps;
    }
    [Serializable]
    public sealed class Series
    {
        public int round,car,slot,level=2,vin,cup,startMode,startPosition;
        public Championship Group=>Championship.Get(cup);
        public int registered;
        public int Count=>Group.RegisteredCount(car,round>0?registered:0);
        public bool legacy,directing;
        public int[] points=new int[8];
        public int[] history=new int[4];
        public static readonly int[] Table={20,15,12,10,8,6,4,2};
        public bool Active=>round>0&&round<4;
        public int Position(int id){
            int p=1;
            for(int i=0;i<Count;i++)if(points[i]>points[id]||points[i]==points[id]&&i<id)p++;
            return p;
        }
        public WeekendPlan Plan(){var p=Round(round);p.directing=directing;return p;}
        public WeekendPlan Round(int index){
            int k=Math.Min(3,index);
            if(legacy){
                int venue=k%2;
                return new WeekendPlan{course=venue,grid=8,mode=Discipline.Cup,laps=k==0?2:3,level=level,startMode=startMode,startPosition=startPosition,
                    sky=k==1||k==3?Sky.Sunset:k==2?Sky.Rain:Sky.Day};
            }
            return new WeekendPlan{course=Group.tracks[k],grid=Count,mode=Discipline.Cup,laps=Group.laps[k],level=level,startMode=startMode,startPosition=startPosition,
                sky=Group.weather[k],period=Group.hours[k]};
        }
        public void Score(Session race){
            if(round>=4)return;
            if(round==0&&Group.Invitation)registered=race.field.Length;
            directing=race.directing;
            startMode=race.StartMode;
            foreach(var e in race.field)points[e.id]+=e.done?Table[e.rank-1]:0;
            history[round++]=race.player.rank;
        }
    }
}
