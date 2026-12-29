using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // These IDs are saved in season progress. Rosters use the same immutable
    // model numbers as the garage. The open series keeps the original route.
    public sealed partial class Championship
    {
        public readonly string title,category;
        public readonly int target;
        public readonly int[] models,tracks;
        public readonly Sky[] weather;
        public readonly DayPart[] hours;
        public readonly int[] laps;
        public bool Open=>models.Length==0;
        // The selectable car list may be larger than the eight timing slots.
        public int Count=>Open?8:Math.Min(8,models.Length);
        public bool Allows(int car)=>car>=0&&car<Model.All.Length&&(Open||Array.IndexOf(models,car)>=0);
        Championship(string title,string category,int pp,int[] list,int[] track,int[] laps,Sky[] weather,DayPart[] hours){
            this.title=title;this.category=category;target=pp;models=list;tracks=track;
            this.laps=laps;this.weather=weather;this.hours=hours;
        }
        public static readonly Championship[] All=WithInvitations(new Championship[]{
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
        });
        public static Championship Get(int id)=>All[Limit(id,0,All.Length-1)];
    }

    // Build the lineup once at entry. Neither the player's position nor
    // elapsed race time changes an opponent's hardware or available grip.
    public static class EntryList
    {
        static readonly int[] Colours={0,6,1,4,7,3,5,8};
        static readonly float[] ratings=Ratings();
        internal static float StockPP(int id)=>ratings[id];
        static float[] Ratings(){
            var a=new float[Model.All.Length];
            for(int i=0;i<a.Length;i++)a[i]=new Spec(Setup.Factory(i)).PP;
            return a;
        }
        public static int[] Roster(int car,int cup,int count){
            var group=Championship.Get(cup);
            int size=group.Open?Limit(count,1,8):group.RegisteredCount(car,count);
            if(!group.Allows(car))throw new ArgumentException("Ineligible car for "+group.category);
            var ids=new int[size];ids[0]=car;
            if(!group.Open){
                int j=1;
                // Keep the original registered field in the same order. A
                // newly selectable car beyond the grid cap brings in the
                // preceding seven eligible rivals, never an extra driver.
                int offset=Math.Max(0,Array.IndexOf(group.models,car)+1-size);
                for(int i=offset;i<offset+size;i++)if(group.models[i]!=car)ids[j++]=group.models[i];
                return ids;
            }
            var model=Model.All[car];
            for(int i=1;i<size;i++){
                int pick=-1;float best=float.MaxValue;
                for(int j=0;j<ratings.Length;j++){
                    if(Array.IndexOf(ids,j,0,i)>=0)continue;
                    var rival=Model.All[j];
                    float score=Abs(ratings[j]-ratings[car])+Min(14,Abs(model.year-rival.year)*.42f);
                    score+=GTClasses.Separation(model.file,rival.file);
                    if(score<best){pick=j;best=score;}
                }
                ids[i]=pick;
            }
            return ids;
        }
        public static float Target(Setup setup,int cup,int preferredDry=-1)
            =>Target(setup,cup,preferredDry,out _);
        internal static float Target(Setup setup,int cup,int preferredDry,out Spec entry){
            entry=null;
            var group=Championship.Get(cup);
            if(!group.Open&&cup<10)return group.target;
            var dry=setup.Copy();
            if(Compound.All[dry.tyre].rain)
                dry.tyre=group.Invitation&&(uint)preferredDry<Compound.All.Length&&!Compound.All[preferredDry].rain?
                    preferredDry:Setup.Factory(dry.car).tyre;
            entry=new Spec(dry);
            float value=entry.PP;
            // The historic field includes a 34 PS Beetle. Homologate the
            // opposition once at sign-on, never by a driver's race position.
            return group.Open||group.Invitation?value:Clamp(value+4,group.target-43,group.target);
        }
        // Search a progression of legal garage builds. A small distance to
        // the nominal rating is preferable to an extreme tyre mismatch.
        static int Dry(bool race,int step)=>(int)(race?
            (step<0?Tyre.Hard:step>0?Tyre.Soft:Tyre.RaceMedium):
            (step==-3?Tyre.ComfortHard:step==-2?Tyre.ComfortSoft:step==-1?Tyre.SportHard:step==0?Tyre.Sport:
             step==1?Tyre.SportSoft:step==2?Tyre.RaceMedium:Tyre.Soft));
        // Cache only immutable, factory-derived AI test results. No Setup
        // objects or user tunes are shared between weekends. Each cell has
        // the same value even when two offline simulations fill it at once.
        const int Stages=13,ModCells=Stages*5,TrimCells=121,Variants=ModCells+4*TrimCells;
        static readonly float[] catalogue=new float[Model.All.Length*Variants];
        static Setup Build(int model,int stage,int step,int cut){
            var t=Setup.Factory(model);
            bool race=Model.All[model].Competition;
            t.tyre=Dry(race,step);
            if(cut<0){
                t.ecu=Math.Min(3,(stage+2)/4);t.intake=Math.Min(3,stage/4);
                t.exhaust=Math.Min(3,(stage+1)/4);t.turbo=Math.Min(3,stage/4);
                t.brakes=Math.Min(3,(stage+2)/4);t.weight=Math.Min(3,stage/3);
                t.flywheel=Math.Min(3,stage/5);t.cooling=Math.Min(2,stage/6);
                if(stage>=6&&!race){t.splitter=1;t.wing=stage>9?2:1;}
            }else{
                int maxCut=Model.All[model].Electric?50:80;
                t.powerCut=Math.Min(cut,50);t.restrictor=Math.Max(Math.Min(cut,maxCut)-50,0);
                t.ballast=Math.Max(0,cut-maxCut)*5;
            }
            return t;
        }
        static float Rating(int model,int stage,int step,int cut){
            int cell=model*Variants+(cut<0?stage*5+step+1:ModCells+(step+3)*TrimCells+cut);
            float pp=catalogue[cell];
            if(pp==0)catalogue[cell]=pp=new Spec(Build(model,stage,step,cut)).PP;
            return pp;
        }
        // At compact-car outputs a similar PP can hide a large launch
        // advantage. Compare the two legal dry builds once at sign-on.
        // A bounded ECU cut only partly closes the larger of the power /
        // weight and standing quarter-mile gaps. Keep the roster intact.
        internal static void MatchCompact(Setup rival,Spec entry,float aim){
            if(aim>=460||entry.model.Competition||Model.All[rival.car].Competition||rival.powerCut>0)return;
            float ratio=entry.hp/entry.mass;
            float weight=Smooth((460-aim)/40)*Smooth((.110f-ratio)/.020f);
            if(weight<=0)return;
            var candidate=new Spec(rival);
            float excess=1-1.015f*ratio*candidate.mass/candidate.hp;
            float launch=1-candidate.Test.quarter/entry.Test.quarter;
            float margin=Max(excess,2.1f*launch);
            rival.powerCut=Limit((int)Round(84*margin*weight),0,22);
        }
        public static Setup Opponent(int model,int id,float target,Sky sky,int cup=0){
            int stage=0,tyre=0,cut=-1;
            float best=float.MaxValue;
            bool invite=Championship.Get(cup).Invitation;
            float aim=target+((id*3)%7-3)*(invite?1.2f:2.3f);
            bool race=Model.All[model].Competition;
            for(int i=0;i<Stages;i++){
                int maxStep=invite&&!race&&i>=8&&aim>ratings[model]+65?3:1;
                for(int step=-1;step<=maxStep;step++){
                    float difference=Abs(Rating(model,i,step,-1)-aim)+Abs(step)*2.9f+i*.23f;
                    if(difference>=best)continue;
                    stage=i;tyre=step;best=difference;
                }
            }
            if((cup>=10||cup==0&&race)&&ratings[model]>aim){
                // Cut torque first, then add an inlet restrictor for the
                // widest power spreads. Both parts are available in the shop.
                int maxCut=Model.All[model].Electric?50:80;
                int minStep=-1;
                if(invite&&!race&&aim<ratings[model]-90)
                    minStep=aim<ratings[model]-160?-3:-2;
                for(int step=minStep;step<=0;step++){
                    int lo=0,hi=maxCut+(invite?40:0);
                    while(lo<=hi){
                        int k=(lo+hi)/2;
                        float delta=Rating(model,0,step,k)-aim;
                        float score=Abs(delta)+Abs(step)*1.1f+k*.015f;
                        if(score<best){cut=k;tyre=step;best=score;}
                        if(delta>0)lo=k+1;else hi=k-1;
                    }
                }
            }
            var chosen=Build(model,stage,tyre,cut);
            chosen.tyre=Weather.GridTyre(sky,chosen.tyre);
            chosen.paint=Colours[id];chosen.rimPaint=id%3;
            chosen.stripes=(id+1)%5;chosen.accent=id%2==0?2:1;chosen.number=12+id*9;
            return chosen;
        }
    }
}

