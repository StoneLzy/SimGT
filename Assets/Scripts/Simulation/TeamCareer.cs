using System;
using static SimGT.SMath;

namespace SimGT
{
    public enum TeamObjective { Push, Pass, Clean, Save, Battle, Box, Win, Safety }
    // An ordered calendar, separate from both the four-round owner cups and
    // the radio option on a regular grid. The index is a persistent save ID.
    public sealed class TeamRound
    {
        public const int PerChapter=3,Chapters=5;
        public static readonly string[] Titles={"新秀车队","地区巡回","洲际挑战","职业车队","世界总决赛"};
        public static readonly TeamRound[] Calendar={
            new("初次通话",0,1,6,0,5,TeamObjective.Push,8,"直道出弯后下达「追击」，让车手逐步提速。"),
            new("追逐尾流",3,1,6,0,4,TeamObjective.Pass,1,"利用富士长直道的尾流，在出弯前安排超车。",rolling:true),
            new("保持节奏",4,2,6,1,4,TeamObjective.Clean,1,"通过盲弯时改回常规节奏，优先保护干净圈。",Sky.Cloudy),
            new("山谷冲刺",7,2,8,1,4,TeamObjective.Push,20,"把追击节奏留给上坡长直道，入弯前让车手回稳。",hour:DayPart.Morning),
            new("弯道攻防",1,2,8,1,4,TeamObjective.Battle,1,"在安全距离内下达「超车」，被追近时也可以「防守」。",hour:DayPart.Dusk),
            new("铃鹿节奏",2,2,8,2,3,TeamObjective.Clean,1,"连续弯容易损失重心。先稳住节奏，再选择出手时机。",Sky.Showers),
            new("弯道与风",11,2,8,2,4,TeamObjective.Pass,2,"提前选定超车侧，留意风向变化和高速弯的出口。",Sky.Cloudy,rolling:true),
            new("耐力初试",0,4,8,2,3,TeamObjective.Box,1,"终圈前必须进站。预约后可选胎，也可提前停止补给。",Sky.Dynamic),
            new("夜间追击",10,2,8,2,3,TeamObjective.Push,28,"长直道适合追击。隧道出口前留出制动空间。",hour:DayPart.Night,rolling:true),
            new("雨线博弈",8,2,8,2,3,TeamObjective.Save,15,"用「保胎省油」应对湿地，查看预报再切回常规。",Sky.Clearing,DayPart.Dawn),
            new("高速轮换",12,4,8,3,3,TeamObjective.Save,24,"利用尾流减少消耗，别忘记在终圈前进站。",hour:DayPart.Dusk,rolling:true),
            new("灯下攻防",9,2,8,3,3,TeamObjective.Battle,1,"在最长直道发起攻势。短暂指令结束后会恢复基础节奏。",hour:DayPart.Night),
            new("极速之战",5,2,8,3,3,TeamObjective.Pass,2,"从尾流中抽出，在减速弯前完成两次干净超越。",hour:DayPart.Dawn,rolling:true),
            new("山间天气",6,3,8,3,3,TeamObjective.Safety,2,"雨势变化时可以进站。只要不出界或碰撞，进出站圈也算。",Sky.Dynamic),
            new("富士决战",3,5,8,4,3,TeamObjective.Win,1,"昼夜交替，终圈前必须进站。为最后冲刺保留一副好胎。",Sky.Day,DayPart.Cycle,true)
        };
        public readonly string title,brief;
        public readonly int venue,laps,grid,difficulty,target,goal;
        public readonly TeamObjective task;
        public readonly Sky weather;
        public readonly DayPart hour;
        public readonly bool rolling;
        public Discipline Mode=>laps>=4?Discipline.Endurance:Discipline.Sprint;
        TeamRound(string name,int track,int laps,int grid,int difficulty,int rank,TeamObjective task,int amount,
                  string brief,Sky sky=Sky.Day,DayPart hour=DayPart.Noon,bool rolling=false){
            title=name;venue=track;this.laps=laps;this.grid=grid;this.difficulty=difficulty;
            target=rank;this.task=task;goal=amount;this.brief=brief;weather=sky;this.hour=hour;this.rolling=rolling;
        }
        public string Task=>task switch{
            TeamObjective.Push=>"累计追击 "+goal+" 秒",
            TeamObjective.Save=>"累计保胎省油 "+goal+" 秒",
            TeamObjective.Pass=>"干净超车 "+goal+" 次",
            TeamObjective.Clean=>"完成 "+goal+" 个干净圈",
            TeamObjective.Battle=>"成功指挥一次攻防",
            TeamObjective.Box=>"完成进站并跑出干净圈",
            TeamObjective.Safety=>"完成 "+goal+" 个安全圈（含进出站）",
            _=>"赢得比赛"
        };
        public int Progress(Session race){
            var e=race.player;
            return task switch{
                TeamObjective.Push=>race.PushingSeconds,
                TeamObjective.Save=>race.SavingSeconds,
                TeamObjective.Pass=>race.CleanPasses,
                TeamObjective.Clean=>race.learning?.results[0].clean??0,
                TeamObjective.Battle=>race.SuccessfulCalls,
                TeamObjective.Safety=>e.safeLaps,
                TeamObjective.Box=>e.stops>0?race.learning?.results[0].clean??0:0,
                _=>race.Classified&&e.rank==1?1:0
            };
        }
        public int Marks(Session race){
            if(!race.Classified||!race.player.done||!race.directing||race.demo||
               race.mode!=Mode||race.road.code!=Tracks.Code[venue]||race.laps!=laps||
               race.difficulty!=difficulty||race.sky!=weather||race.period!=Weather.ClockFor(weather,hour)||
               Mode==Discipline.Endurance&&race.player.stops==0)return 0;
            return 1|(race.player.rank<=target?2:0)|(Progress(race)>=goal?4:0);
        }
    }

    [Serializable]
    public sealed class TeamCareer
    {
        // Independent badges can be earned over multiple drives. Only new
        // ones pay bonuses, and only on the final classification of the field.
        public int[] marks=new int[TeamRound.Calendar.Length],best=new int[TeamRound.Calendar.Length];
        public int selected;
        public static int Count(int mask)=>(mask&1)+((mask>>1)&1)+((mask>>2)&1);
        public static int Required(int chapter)=>chapter<2?5:6;
        public static int Bonus(int id)=>1500+1000*(id/TeamRound.PerChapter);
        public int Completed{get{int n=0;foreach(int m in marks)n+=m&1;return n;}}
        public int Points{get{int n=0;foreach(int m in marks)n+=Count(m);return n;}}
        public int ChapterScore(int c){
            int n=0;
            for(int j=c*3;j<c*3+3;j++)n+=Count(marks[j]);
            return n;
        }
        public bool Passed(int c)=>marks[c*3]!=0&&marks[c*3+1]!=0&&marks[c*3+2]!=0&&ChapterScore(c)>=Required(c);
        public int Grade{
            get{
                int i=0;while(i<TeamRound.Chapters&&Passed(i))i++;
                return i;
            }
        }
        public bool Champion=>Grade==TeamRound.Chapters;
        public bool Open(int id)=>id>=0&&id<marks.Length&&id/3<=Grade&&(id%3==0||marks[id-1]!=0);
        public int Next{
            get{
                for(int i=0;i<marks.Length;i++){
                    if(!Open(i))break;
                    if(marks[i]==0)return i;
                    if(i%3==2&&!Passed(i/3)){
                        int target=i-2;
                        for(int j=i-1;j<=i;j++)if(Count(marks[j])<Count(marks[target]))target=j;
                        return target;
                    }
                }
                int first=Array.FindIndex(marks,m=>m!=7);
                return first<0?marks.Length-1:first;
            }
        }
        public void Validate(){
            int n=TeamRound.Calendar.Length;
            Array.Resize(ref marks,n);Array.Resize(ref best,n);
            for(int i=0;i<n;i++){
                marks[i]=(marks[i]&1)!=0?marks[i]&7:0;
                if(marks[i]==0||best[i]<1||best[i]>Session.RosterSize)best[i]=0;
            }
            selected=Limit(selected,0,n-1);
        }
        public int Record(int id,Session race,out int gained){
            gained=0;
            if(race?.learning==null||!race.learning.settled||race.learning.careerLogged||!Open(id))return 0;
            int result=TeamRound.Calendar[id].Marks(race);
            if(result==0)return 0;
            race.learning.careerLogged=true;
            int grade=Grade;
            gained=result&~marks[id];
            marks[id]|=result;
            if(best[id]==0||race.player.rank<best[id])best[id]=race.player.rank;
            selected=Next;
            return Count(gained)*Bonus(id)+(Grade>grade?(grade+1)*5000:0);
        }
    }

    public sealed partial class TeamBook
    {
        public const int MaxTraining=5;
        public int[] training=new int[3];
        public int Earned=>drivers[0].starts>0?Math.Min(15,1+drivers[0].xp/90):0;
        public int Available=>Earned-training[0]-training[1]-training[2];
        public int NextTraining=>Earned==0?0:Earned==15?0:90-drivers[0].xp%90;
        void ValidateTraining(){
            Array.Resize(ref training,3);
            int remaining=Earned;
            for(int i=0;i<training.Length;i++){
                training[i]=Limit(training[i],0,Math.Min(MaxTraining,remaining));
                remaining-=training[i];
            }
        }
        public bool Train(int branch){
            if((uint)branch>=3||Available<1||training[branch]>=MaxTraining)return false;
            training[branch]++;return true;
        }
        public void ResetTeamDriver(){
            drivers[0]=default;
            Array.Clear(training,0,training.Length);
        }
    }
    public sealed partial class Driver
    {
        internal float lineTraining,battleTraining,stintTraining;
        internal void PrepareDriver(TeamBook book){
            lineTraining=book.training[0]/(float)TeamBook.MaxTraining;
            battleTraining=book.training[1]/(float)TeamBook.MaxTraining;
            stintTraining=book.training[2]/(float)TeamBook.MaxTraining;
        }
    }
}
