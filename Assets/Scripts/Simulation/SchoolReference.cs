using System;
using System.Threading;
using static SimGT.SMath;

namespace SimGT
{
    public static partial class DrivingSchool
    {
        // Pure simulation. A caller may request an isolated lap of its own
        // tune while the scene is loading. Never tick the live race in here.
        public static Session Reference(Road road,Setup setup,Sky sky,DayPart period,int fuel,int level,
            Action<Session> capture=null,CancellationToken token=default,float warningAt=0,float cornerSpeed=0,
            float previousAt=0,float previousSpeed=0)
        {
            if((uint)level>=3)throw new ArgumentOutOfRangeException(nameof(level));
            var sim=new Session(road,setup,Instructor.Controls,Discipline.TimeTrial,sky,1,3,
                period:period,initialEnergy:fuel){guidanceLocked=true};
            var e=sim.player;var v=e.car;
            var teacher=new Instructor(v,Instructor.Skill(level),level:level);
            if(cornerSpeed>0)teacher.EarlierLift(warningAt,cornerSpeed,previousAt,previousSpeed);
            capture?.Invoke(sim);
            int budget=Tracks.LapWindow(road.length)-25;
            while(sim.time<budget){
                if((sim.ticks&127)==0)token.ThrowIfCancellationRequested();
                sim.StepOnce(teacher.Drive(sim));
                if(LessonRun.Check(e)!=Verdict.Running||v.Remaining<=0)return null;
                capture?.Invoke(sim);
                if(e.completed!=0)return e.last>0?sim:null;
                if(v.s<0&&sim.time>road.ApproachLimit)return null;
            }
            return null;
        }
    }
}
