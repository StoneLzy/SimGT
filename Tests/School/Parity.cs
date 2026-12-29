using System;
using SimGT;
using static SimGT.DrivingSchool;
using static SimGT.SMath;
using static System.MathF;

static partial class SchoolProbe
{
    // Drive the actual automatic and manual transmissions in lockstep. The
    // manual inputs follow the automatic's chosen shifts, never its car state.
    static void PedalParity()
    {
        for(int id=0;id<Count;id++){
            var lesson=Lessons[id];
            if(!lesson.Stop)continue;
            var road=Course(lesson.course);
            var marks=Marks[id];
            Session Make(bool automatic,bool learner=false){
                var settings=learner?new Assists():Instructor.Controls;
                settings.automatic=automatic;
                var s=new Session(road,lesson.Loan(),settings,Discipline.TimeTrial,lesson.sky,1,3,period:lesson.period);
                lesson.Grid(s);return s;
            }
            var at=Make(true);var mt=Make(false);var key=Make(true,true);
            var coach=marks.Teacher(at.player.car);
            var digital=marks.Teacher(key.player.car);
            var check=new LessonRun(lesson);
            var keyboard=new LessonRun(lesson);
            var tape=GuideTrace.Example(road,id);
            float largest=0,offset=0,fullStop=0,keyStop=0,oldLead=0,neutral=0;
            float firstPress=-1;
            int changes=0,comparisons=0;
            var a=at.player.car;var b=mt.player.car;var c=key.player.car;
            while(at.time<marks.Timeout&&(!check.Done||!keyboard.Done)){
                float from=a.s,other=c.s;
                var cmd=coach.Drive(at);
                var pad=digital.Drive(key);
                pad.directThrottle=pad.directBrake=pad.analog=false;pad.keyboard=true;
                if(pad.brake>0&&firstPress<0)firstPress=c.s;
                at.StepOnce(cmd);
                cmd.up=a.gear>b.gear;cmd.down=a.gear<b.gear;
                if(cmd.up||cmd.down)changes++;
                mt.StepOnce(cmd);
                key.StepOnce(pad);
                check.Sample(at,from,marks.Timeout);
                keyboard.Sample(key,other,marks.Timeout);
                largest=Max(largest,Max(Abs(a.s-b.s),Abs(a.Speed-b.Speed)));
                if(a.brake<.01f)offset=Max(offset,a.s-c.s);
                if(a.brake>.999f&&fullStop==0)fullStop=a.s;
                if(c.brake>.999f&&keyStop==0)keyStop=c.s;
                if(tape!=null&&!check.Done){
                    float Position(float time){
                        if(!tape.Pair(time,out var left,out var right,out var t))return a.s;
                        return Lerp(left.s,right.s,t);
                    }
                    neutral=Max(neutral,Abs(a.s-Position(at.time)));
                    oldLead=Max(oldLead,Position(at.time+.3f)-a.s);
                }
                comparisons++;
                if(cmd.brake>0&&a.Speed<.08f&&c.Speed<.08f)break;
            }
            Console.WriteLine($"{id+1} {a.spec.model.file} {changes} shifts / {comparisons} ticks. AT-MT max {largest:F6}, lead 0.0s {neutral:F3} m, 0.3s {oldLead:F2} m, keys lag {offset:F2} m, brake rise {keyStop-firstPress:F2} m. Stop AT {a.s:F2}, keys {c.s:F2}. {check.reason} {check.seconds:F3}s vs {keyboard.reason} {keyboard.seconds:F3}s, gold {marks.gold:F3}s");
            Must(check.Valid&&keyboard.Valid&&marks.Medal(check.seconds)==3&&marks.Medal(keyboard.seconds)==3,
                "stopping lesson gold with digital and analogue input at the same brake mark "+id);
            Must(largest<.0001f&&comparisons>100, "drive parity "+id);
            Must(tape!=null&&neutral<.05f&&oldLead>1, "time-aligned example "+id);
        }
    }
}
