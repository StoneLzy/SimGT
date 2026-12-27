using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // These IDs are saved in season progress. Rosters use the same immutable
    // model numbers as the garage. The open series keeps the original route.
    public sealed class Championship
    {
        public readonly string title,category;
        public readonly int target;
        public readonly int[] models,tracks;
        public readonly Sky[] weather;
        public readonly DayPart[] hours;
        public readonly int[] laps;
        public bool Open=>models.Length==0;
        public int Count=>Open?8:models.Length;
        public bool Allows(int car)=>car>=0&&car<Model.All.Length&&(Open||Array.IndexOf(models,car)>=0);
        Championship(string title,string category,int pp,int[] list,int[] track,int[] laps,Sky[] weather,DayPart[] hours){
            this.title=title;this.category=category;target=pp;models=list;tracks=track;
            this.laps=laps;this.weather=weather;this.hours=hours;
        }
        public static readonly Championship[] All={
            new Championship("俱乐部巡回杯","CLUB SERIES",0,Array.Empty<int>(),
                new[]{0,1,3,2},new[]{2,3,2,2},
                new[]{Sky.Day,Sky.Day,Sky.Rain,Sky.Day},
                new[]{DayPart.Noon,DayPart.Dusk,DayPart.Noon,DayPart.Dusk}),
            new Championship("城市轻量杯","CITY COMPACT",422,new[]{18,19,20,21,22,23},
                new[]{0,4,1,3},new[]{3,2,2,2},
                new[]{Sky.Day,Sky.Cloudy,Sky.Showers,Sky.Day},
                new[]{DayPart.Morning,DayPart.Noon,DayPart.Dusk,DayPart.Morning}),
            new Championship("经典年代杯","HERITAGE",453,new[]{12,13,10,24,6,14,19,27},
                new[]{4,0,5,1},new[]{2,3,2,2},
                new[]{Sky.Cloudy,Sky.Day,Sky.Day,Sky.Clearing},
                new[]{DayPart.Dawn,DayPart.Morning,DayPart.Dusk,DayPart.Noon}),
            new Championship("性能街车杯","STREET PERFORMANCE",533,new[]{1,14,9,26,25,2,15,0},
                new[]{1,3,4,2},new[]{3,2,2,2},
                new[]{Sky.Day,Sky.Dynamic,Sky.Cloudy,Sky.Day},
                new[]{DayPart.Noon,DayPart.Morning,DayPart.Dusk,DayPart.Night}),
            new Championship("日本运动杯","JAPAN SPORT",515,new[]{6,7,25,8,1,0,2,24},
                new[]{0,3,1,2},new[]{3,2,2,2},
                new[]{Sky.Day,Sky.Showers,Sky.Day,Sky.Dynamic},
                new[]{DayPart.Dusk,DayPart.Morning,DayPart.Noon,DayPart.Cycle}),
            new Championship("跑车挑战杯","SPORTS CAR",567,new[]{0,8,4,15,9,25,26,28},
                new[]{4,1,2,6},new[]{3,3,2,2},
                new[]{Sky.Day,Sky.Cloudy,Sky.Clearing,Sky.Day},
                new[]{DayPart.Morning,DayPart.Dusk,DayPart.Noon,DayPart.Dawn}),
            new Championship("欧洲巡回杯","EUROPEAN TOUR",591,new[]{4,9,15,26,28,3,14},
                new[]{4,5,3,6},new[]{3,2,2,2},
                new[]{Sky.Showers,Sky.Day,Sky.Day,Sky.Dynamic},
                new[]{DayPart.Noon,DayPart.Morning,DayPart.Night,DayPart.Cycle}),
            new Championship("超级跑车杯","GRAND TOURING",652,new[]{3,5,11,16,28,29},
                new[]{3,5,1,6},new[]{2,2,3,2},
                new[]{Sky.Day,Sky.Day,Sky.Cloudy,Sky.Showers},
                new[]{DayPart.Dawn,DayPart.Noon,DayPart.Dusk,DayPart.Morning}),
            new Championship("世界赛车锦标赛","WORLD RACING",816,new[]{17,30,31,32,33,34},
                new[]{5,2,3,6},new[]{3,3,3,3},
                new[]{Sky.Day,Sky.Dynamic,Sky.Storm,Sky.Dynamic},
                new[]{DayPart.Noon,DayPart.Dusk,DayPart.Morning,DayPart.Cycle}),
            new Championship("山地挑战杯","HILL CIRCUITS",598,new[]{5,28,11,16,3,8,0,15},
                new[]{8,1,6,7},new[]{2,3,2,3},
                new[]{Sky.Day,Sky.Showers,Sky.Cloudy,Sky.Dynamic},
                new[]{DayPart.Morning,DayPart.Noon,DayPart.Dusk,DayPart.Cycle}),
            new Championship("小车耐力杯","LITTLE GIANTS",355,new[]{37,12,13,20,18,21},
                new[]{0,1,7,4},new[]{3,2,2,2},
                new[]{Sky.Day,Sky.Cloudy,Sky.Day,Sky.Clearing},
                new[]{DayPart.Morning,DayPart.Dusk,DayPart.Noon,DayPart.Morning}),
            new Championship("昭和与平成跑车杯","JAPAN COUPES",521,new[]{36,0,2,8,25,6,7,24},
                new[]{0,8,3,2},new[]{3,2,2,3},
                new[]{Sky.Day,Sky.Showers,Sky.Day,Sky.Dynamic},
                new[]{DayPart.Dawn,DayPart.Morning,DayPart.Dusk,DayPart.Night}),
            new Championship("公路大巡游","TOURING MASTERS",639,new[]{35,5,3,28,16,11,15,4},
                new[]{7,5,8,6},new[]{3,2,3,2},
                new[]{Sky.Cloudy,Sky.Day,Sky.Showers,Sky.Dynamic},
                new[]{DayPart.Noon,DayPart.Morning,DayPart.Dusk,DayPart.Cycle}),
        };
        public static Championship Get(int id)=>All[Limit(id,0,All.Length-1)];
    }

    // Build the lineup once at entry. Neither the player's position nor
    // elapsed race time changes an opponent's hardware or available grip.
    public static class EntryList
    {
        static readonly int[] Colours={0,6,1,4,7,3,5,8};
        static readonly float[] ratings=Ratings();
        static float[] Ratings(){
            var a=new float[Model.All.Length];
            for(int i=0;i<a.Length;i++)a[i]=new Spec(Setup.Factory(i)).PP;
            return a;
        }
        public static int[] Roster(int car,int cup,int count){
            var group=Championship.Get(cup);
            int size=group.Open?Limit(count,1,8):group.Count;
            if(!group.Allows(car))throw new ArgumentException("Ineligible car for "+group.category);
            var ids=new int[size];ids[0]=car;
            if(!group.Open){
                int j=1;
                foreach(int id in group.models)if(id!=car)ids[j++]=id;
                return ids;
            }
            var model=Model.All[car];
            for(int i=1;i<size;i++){
                int pick=-1;float best=float.MaxValue;
                for(int j=0;j<ratings.Length;j++){
                    if(Array.IndexOf(ids,j,0,i)>=0)continue;
                    var rival=Model.All[j];
                    float score=Abs(ratings[j]-ratings[car])+Min(14,Abs(model.year-rival.year)*.42f);
                    if(rival.Competition!=model.Competition)score+=124;
                    if(score<best){pick=j;best=score;}
                }
                ids[i]=pick;
            }
            return ids;
        }
        public static float Target(Setup setup,int cup){
            var group=Championship.Get(cup);
            if(!group.Open&&cup<10)return group.target;
            var dry=setup.Copy();
            if(Compound.All[dry.tyre].rain)dry.tyre=Setup.Factory(dry.car).tyre;
            float value=new Spec(dry).PP;
            // The historic field includes a 34 PS Beetle. Homologate the
            // opposition once at sign-on, never by a driver's race position.
            return group.Open?value:Clamp(value+4,group.target-43,group.target);
        }
        // Search a progression of legal garage builds. A small distance to
        // the nominal rating is preferable to an extreme tyre mismatch.
        public static Setup Opponent(int model,int id,float target,Sky sky,int cup=0){
            Setup chosen=null;var raw=Setup.Factory(model);
            float best=float.MaxValue;
            float aim=target+((id*3)%7-3)*2.3f;
            bool race=Model.All[model].Competition;
            for(int i=0;i<13;i++){
                var t=raw.Copy();
                t.ecu=Math.Min(3,(i+2)/4);t.intake=Math.Min(3,i/4);
                t.exhaust=Math.Min(3,(i+1)/4);t.turbo=Math.Min(3,i/4);
                t.brakes=Math.Min(3,(i+2)/4);t.weight=Math.Min(3,i/3);
                t.flywheel=Math.Min(3,i/5);t.cooling=Math.Min(2,i/6);
                if(i>=6&&!race){t.splitter=1;t.wing=i>9?2:1;}
                for(int step=-1;step<=1;step++){
                    t.tyre=Compound.Order[(race?7:4)+step];
                    float difference=Abs(new Spec(t).PP-aim)+Abs(step)*2.9f+i*.23f;
                    if(difference>=best)continue;
                    chosen=t.Copy();best=difference;
                }
            }
            if(cup>=10&&ratings[model]>aim){
                // Cut torque first, then add an inlet restrictor for the
                // widest power spreads. Both parts are available in the shop.
                for(int step=-1;step<=0;step++){
                    var t=raw.Copy();
                    t.tyre=Compound.Order[(race?7:4)+step];
                    int lo=0,hi=Model.All[model].Electric?50:80;
                    while(lo<=hi){
                        int k=(lo+hi)/2;
                        t.powerCut=Math.Min(k,50);t.restrictor=Math.Max(k-50,0);
                        float delta=new Spec(t).PP-aim;
                        float score=Abs(delta)+Abs(step)*1.1f+k*.015f;
                        if(score<best){chosen=t.Copy();best=score;}
                        if(delta>0)lo=k+1;else hi=k-1;
                    }
                }
            }
            chosen.tyre=Weather.GridTyre(sky,chosen.tyre);
            chosen.paint=Colours[id];chosen.rimPaint=id%3;
            chosen.stripes=(id+1)%5;chosen.accent=id%2==0?2:1;chosen.number=12+id*9;
            return chosen;
        }
    }
}

