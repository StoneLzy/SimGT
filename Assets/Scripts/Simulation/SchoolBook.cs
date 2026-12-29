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
        public int syllabus;
        public float[] archived;
        public float[] firstEdition;
        const int CurrentSyllabus=2;

        // The old time belongs to the old exercise, even when the car or
        // venue happens to match. Awards stay attached to the lesson slot.
        // Use the original timeout when importing, before checking new marks.
        static readonly float[] PreviousBronze={
            27.15f,38.70f,26.50f,25.70f,31.30f,35.25f,26.05f,23.60f,28.25f,33.90f,
            15.60f,35.90f,27.00f,34.55f,48.20f,25.60f,36.40f,63.05f,35.10f,38.70f
        };
        static float PreviousLimit(int id)
        {
            float bronze=id>=20&&id<40?PreviousBronze[id-20]:
                id==43?156.20f:id==45?150.95f:id==46?164.35f:0;
            return bronze>0?bronze*1.4f+7:0;
        }
        // Edition 1 changed the last three grades. Edition 2 adds a
        // second book and changes a subset of existing practical exercises.
        // Store the most recent inactive record for display; a second change
        // of exercise must not erase the older result, or issue new prizes.
        static float RevisionLimit(int id)
        {
            float bronze=id switch{
                2=>14.55f,13=>14.40f,14=>17.40f,15=>26.05f,17=>28.35f,18=>24.70f,
                19=>31.50f,25=>60.55f,27=>44.00f,39=>54.50f,49=>174.40f,_=>0};
            return bronze>0?bronze*1.4f+7:0;
        }
        static bool Plausible(float time,float limit)=>time>0&&time<=limit;
        public bool ArchivedOnly(int id)=>times[id]==0&&archived!=null&&archived[id]>0;
        public int acquired,lesson,reference,advance=3;
        public bool resetAtSector,follow=true;
        static readonly int[] PassCar={7,25,14,5,32,56,43,51,50,62};
        static readonly int[] GoldCar={6,0,8,34,33,39,41,45,60,61};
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
        public bool Available(int id)
        {
            if((uint)id>=Count||id/PerStage>Unlocked)return false;
            // Completed final exams from earlier versions remain selectable.
            if(id%PerStage!=PerStage-1||medals[id]>0)return true;
            return CountAt(id/PerStage,1)==PerStage-1;
        }
        public int Next(int id)
        {
            int grade=id/PerStage;
            for(int n=1;n<=PerStage;n++){
                int k=grade*PerStage+(id+n)%PerStage;
                if(medals[k]<1&&Available(k))return k;
            }
            int next=(grade+1)*PerStage;
            return Available(next)?next:-1;
        }
        public void Validate()
        {
            if(times==null||times.Length!=Count)Array.Resize(ref times,Count);
            if(archived==null||archived.Length!=Count)Array.Resize(ref archived,Count);
            if(medals==null||medals.Length!=Count)Array.Resize(ref medals,Count);
            if(standard==null||standard.Length!=Tracks.Count)Array.Resize(ref standard,Tracks.Count);
            if(firstEdition!=null&&firstEdition.Length!=Count)Array.Resize(ref firstEdition,Count);
            for(int i=0;i<Count;i++){
                float v0=PreviousLimit(i),v1=RevisionLimit(i);
                float oldLimit=syllabus<1&&v0>0?v0:syllabus<2?v1:0;
                if(syllabus<2&&i>=PageStages*PerStage){
                    // Early saves had no results for the second book.
                    times[i]=0;medals[i]=0;
                }
                if(firstEdition!=null&&!Plausible(firstEdition[i],v0))firstEdition[i]=0;
                if(!Plausible(archived[i],syllabus<2?v0:Math.Max(v0,v1)))archived[i]=0;
                if(oldLimit>0){
                    if(Plausible(times[i],oldLimit)){
                        if(archived[i]>0&&syllabus==1&&v0>0){
                            if(firstEdition==null)firstEdition=new float[Count];
                            firstEdition[i]=archived[i];
                        }
                        archived[i]=times[i];
                    }
                    times[i]=0;
                }
                if(!Plausible(times[i],Marks[i].Timeout))times[i]=0;
                medals[i]=times[i]==0&&archived[i]==0?0:Limit(medals[i],0,3);
            }
            if(syllabus<2)acquired&=(1<<(2*PageStages))-1;
            syllabus=Math.Max(syllabus,CurrentSyllabus);
            for(int i=0;i<standard.Length;i++)if(!(standard[i]>0&&standard[i]<Math.Max(600,Tracks.LapWindow(Tracks.Metres[i]))))standard[i]=0;
            acquired&=(1<<(2*Stages))-1;
            lesson=Limit(lesson,0,(Unlocked+1)*PerStage-1);
            if(!Available(lesson)){
                int missing=Next(lesson);
                lesson=missing>=0?missing:0;
            }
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
            if(syllabus<CurrentSyllabus)Validate();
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
