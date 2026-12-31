using System;
using SimGT;

// The lesson owns its vehicle, approved tyres, clock and verdict. It never
// becomes an ordinary weekend or uses the garage's tuned/rented car.
internal sealed unsafe partial class Weekend
{
    internal readonly int SchoolId=-1;
    internal readonly LessonRun Attempt;
    internal readonly Instructor Teacher;
    internal readonly float SchoolLimit;
    internal readonly bool Watching;
    internal readonly int GuideLevel=-1;
    internal bool Standard=>Attempt!=null && GuideLevel>=0;
    internal bool SchoolReady {get;private set;}
    internal void ReleaseStudy()=>SchoolReady=false;
    internal Weekend(Road road,int lesson,bool watching,Assists assists)
        :this(road,DrivingSchool.Lessons[lesson],lesson,-1,watching,assists){}
    internal static Lesson StandardCourse(Road road,int course)=>new Lesson(course,DrivingSchool.ReferenceCar,
        road.TrialEntry,road.length,Road.EntrySpeed(Tracks.Code[course],Sky.Day),
        "基准挑战","用原厂车完成一圈","通过起跑线后计时，完整跑完一圈。");
    internal Weekend(Road road,Lesson task,int lesson,int level,bool watching,Assists assists)
    {
        if(road.code!=Tracks.Code[task.course])throw new ArgumentException("Wrong school circuit");
        course=task.course;SchoolId=lesson;GuideLevel=level;Watching=watching;
        var loan=task.Loan();
        Run=new Session(road,loan,watching?Instructor.Controls:assists,
            Discipline.TimeTrial,task.sky,1,3,entries:1,period:task.period);
        task.Grid(Run);
        Attempt=new LessonRun(task);
        if(level>=0){
            if((uint)level>=3||!task.Lap||task.car!=DrivingSchool.ReferenceCar||road.GhostTime(level)<=0)
                throw new ArgumentException("No benchmark");
            SchoolLimit=road.GhostTime(0)*1.72f+8;
            if(watching)Teacher=new Instructor(Run.player.car,Instructor.Skill(level),level:level);
        }else{
            var goals=DrivingSchool.Marks[lesson];SchoolLimit=goals.Timeout;
            if(watching)Teacher=goals.Teacher(Run.player.car);
        }
        remaining=3.27;SchoolReady=true;
        samples=new[]{new FrameSampler()};
        Capture(true);
    }
    void WriteStudy(float* p)
    {
        if(Attempt==null){new Span<float>(p,8).Clear();return;}
        var task=Attempt.job;var v=Run.player.car;
        p[0]=Standard?-1:SchoolId+1;p[1]=SchoolReady?1:0;p[2]=(int)Attempt.reason;
        p[3]=Attempt.seconds;p[4]=Attempt.passed;
        float target=Attempt.passed<task.gates.Length?task.gates[Attempt.passed]:task.finish;
        p[5]=target-v.s;p[6]=task.box;p[7]=task.gates.Length;
    }
}
