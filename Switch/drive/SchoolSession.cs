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
    internal bool SchoolReady {get;private set;}
    internal void ReleaseStudy()=>SchoolReady=false;
    internal Weekend(Road road,int lesson,bool watching,Assists assists)
    {
        var task=DrivingSchool.Lessons[lesson];
        if(road.code!=Tracks.Code[task.course])throw new ArgumentException("Wrong school circuit");
        course=task.course;SchoolId=lesson;Watching=watching;
        var loan=task.Loan();
        Run=new Session(road,loan,watching?Instructor.Controls:assists,
            Discipline.TimeTrial,task.sky,1,3,entries:1,period:task.period);
        task.Grid(Run);
        Attempt=new LessonRun(task);
        var goals=DrivingSchool.Marks[lesson];
        SchoolLimit=goals.Timeout;
        if(watching)Teacher=goals.Teacher(Run.player.car);
        remaining=3.27;SchoolReady=true;
        samples=new[]{new FrameSampler()};
        Capture(true);
    }
    void WriteStudy(float* p)
    {
        if(Attempt==null){new Span<float>(p,8).Clear();return;}
        var task=Attempt.job;var v=Run.player.car;
        p[0]=SchoolId+1;p[1]=SchoolReady?1:0;p[2]=(int)Attempt.reason;
        p[3]=Attempt.seconds;p[4]=Attempt.passed;
        float target=Attempt.passed<task.gates.Length?task.gates[Attempt.passed]:task.finish;
        p[5]=target-v.s;p[6]=task.box;p[7]=task.gates.Length;
    }
}
