using System;
using static SimGT.DrivingSchool;
using static SimGT.SMath;

namespace SimGT
{
    public readonly struct ResultSlip
    {
        public readonly float previous;
        public readonly int rank,paid,gift,goldGift;
        public readonly bool improved;
        public ResultSlip(float previous,int rank,bool improved,int paid=0,int gift=-1,int goldGift=-1)
        {
            this.previous=previous;this.rank=rank;this.improved=improved;
            this.paid=paid;this.gift=gift;this.goldGift=goldGift;
        }
    }

    // Part of the same atomic profile write as balance, vehicle deliveries
    // and user options. A rebalanced target must not revoke an earned badge.
    [Serializable]
    public sealed class SchoolBook
    {
        public float[] times=new float[Count],standard=new float[Tracks.Count];
        public int[] medals=new int[Count];
        public int acquired,lesson,reference,advance=3;
        public bool resetAtSector,follow=true;
        static readonly int[] PassCar={7,25,14,5,32};
        static readonly int[] GoldCar={6,0,8,34,33};
        public static int Gift(int grade,bool gold)=>(gold?GoldCar:PassCar)[grade];
        public static int Credit(int grade,int rank)=>rank==0?0:
            (700+grade*400)*(rank==1?1:rank==2?2:4);
        public int CountAt(int grade,int min)
        {
            int n=0;
            for(int i=grade*PerStage;i<(grade+1)*PerStage;i++)if(medals[i]>=min)n++;
            return n;
        }
        public int Unlocked
        {
            get{
                for(int i=0;i<Stages-1;i++)if(CountAt(i,1)<PerStage)return i;
                return Stages-1;
            }
        }
        public bool Available(int id)=>(uint)id<Count&&id/PerStage<=Unlocked;
        public int Next(int id)
        {
            int grade=id/PerStage;
            for(int n=1;n<=PerStage;n++){
                int k=grade*PerStage+(id+n)%PerStage;
                if(medals[k]<1)return k;
            }
            return grade+1<Stages?PerStage*(grade+1):-1;
        }
        public void Validate()
        {
            if(times==null||times.Length!=Count)Array.Resize(ref times,Count);
            if(medals==null||medals.Length!=Count)Array.Resize(ref medals,Count);
            if(standard==null||standard.Length!=Tracks.Count)Array.Resize(ref standard,Tracks.Count);
            for(int i=0;i<Count;i++){
                if(!(times[i]>0&&times[i]<=Marks[i].Timeout))times[i]=0;
                medals[i]=times[i]==0?0:Limit(medals[i],0,3);
            }
            for(int i=0;i<standard.Length;i++)if(!(standard[i]>0&&standard[i]<600))standard[i]=0;
            acquired&=(1<<(2*Stages))-1;
            lesson=Limit(lesson,0,(Unlocked+1)*PerStage-1);
            reference=Limit(reference,0,3);advance=Limit(advance,0,20);
        }
        int Claim(int grade,bool full)
        {
            int flag=1<<(2*grade+(full?1:0));
            if((acquired&flag)!=0||CountAt(grade,full?3:1)!=PerStage)return -1;
            acquired|=flag;return Gift(grade,full);
        }
        public ResultSlip Record(int id,LessonRun run)
        {
            if(!Available(id)||run==null||!run.Valid||run.job!=Lessons[id])return new ResultSlip(0,0,false);
            int grade=id/PerStage,rank=Marks[id].Medal(run.seconds);
            float prior=times[id];
            bool improved=prior<=0||run.seconds<prior;
            if(improved)times[id]=run.seconds;
            int funds=0;
            for(int n=medals[id]+1;n<=rank;n++)funds+=Credit(grade,n);
            medals[id]=Math.Max(medals[id],rank);
            return new ResultSlip(prior,rank,improved,funds,Claim(grade,false),Claim(grade,true));
        }
        public ResultSlip Standard(int course,LessonRun run,Road road)
        {
            if(run==null||!run.Valid||!run.job.Lap||run.job.course!=course||
               run.job.car!=ReferenceCar||run.job.sky!=Sky.Day||run.job.period!=DayPart.Noon)
                return new ResultSlip(0,0,false);
            int rank=0;
            for(int i=0;i<3;i++)
                if(MathF.Round(run.seconds*1000)<=MathF.Round(road.GhostTime(i)*1000))rank=i+1;
            float prior=standard[course];bool improved=prior<=0||run.seconds<prior;
            if(improved)standard[course]=run.seconds;
            return new ResultSlip(prior,rank,improved);
        }
    }
}
