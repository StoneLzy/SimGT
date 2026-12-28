using System;
using System.Linq;
using SimGT;
using static SimGT.DrivingSchool;
using static System.MathF;
using static SimGT.SMath;

static partial class SchoolProbe
{
    static LessonRun Trial(int id,float skill,float brakeAt)
    {
        var job=Lessons[id];
        var road=Course(job.course);
        var s=new Session(road,job.Loan(),Instructor.Controls,Discipline.TimeTrial,job.sky,1,3,period:job.period);
        job.Grid(s);var v=s.player.car;var coach=new Instructor(v,skill,brakeAt);
        var run=new LessonRun(job);
        while(!run.Done){
            float from=v.s;
            s.StepOnce(coach.Drive(s));
            run.Sample(s,from,job.Lap?430:75);
            if(job.Stop&&v.s>=brakeAt&&v.Speed<.085f&&!run.Done)break;
        }
        return run;
    }
    static float BrakePoint(int id)
    {
        var job=Lessons[id];
        float a=job.start,b=job.finish;
        for(int n=0;n<13;n++){
            float mid=(a+b)*.5f;var test=Trial(id,1,mid);
            if(test.endpoint<job.finish+job.box*.21f)a=mid;
            else b=mid;
        }
        return Round(b*10)/10;
    }
    static void Search()
    {
        for(int id=0;id<Count;id++){
            var job=Lessons[id];
            var pair=job.Stop?BrakePoint(id):-1;
            foreach(float skill in job.Stop?new[]{1f}:new[]{.2f,.64f,1f,1.21f,1.4f,1.6f,1.75f,1.85f,1.95f,2f,2.1f,2.2f,2.3f,2.4f}){
                var probe=Trial(id,skill,pair);
                Console.WriteLine($"{id} {Tracks.Code[job.course]} {Model.All[job.car].file} {skill:F2} {pair:F1} {probe.reason} {probe.seconds:F4} {probe.endpoint:F2} {probe.peak:F1} {probe.exit:F1} {probe.firstBrake:F1}");
            }
        }
    }

    static void Academy()
    {
        Must(Lessons.Length==Count&&Marks.Length==Count&&Lessons.Select(j=>j.title).Distinct().Count()==Count,"catalog");
        Must(Lessons.Select(j=>j.course).Distinct().Count()==Tracks.Count,"all tracks");
        var book=new SchoolBook{times=null,medals=null,standard=null,lesson=999,reference=-1,advance=22};
        book.Validate();
        Must(book.times.Length==Count&&book.standard.Length==Tracks.Count&&book.medals.Length==Count&&
            book.Unlocked==0&&!book.Available(PerStage)&&book.lesson==PerStage-1&&book.reference==0&&book.advance==20,"legacy and range");
        int funds=0,cars=0,gates=0;
        float smallest=99;
        for(int id=0;id<Count;id++){
            var job=Lessons[id];var mark=Marks[id];var road=Course(job.course);
            int g=id/PerStage;
            Must(book.Available(id)&&book.Unlocked==g,"grade "+id);
            Must(job.finish>job.start&&job.finish+job.box<=road.length&&job.Loan().car==job.car,"bounds "+id);
            Must(!job.Lap||job.start==road.TrialEntry&&job.finish==road.length,"final turn "+id);
            for(int j=0;j<job.gates.Length;j++){
                int station=job.gates[j];
                Must(station>(j==0?job.start:job.gates[j-1])&&station<job.finish,"order");
                Must(Abs(job.GateCentre(road,j))+job.HalfWindow<=road.nodes[station].width+.001f,"window on road");
                gates++;
            }
            Must(mark.gold<mark.silver&&mark.silver<mark.bronze&&mark.Medal(mark.gold)==3&&mark.Medal(mark.gold+.001f)==2&&
                mark.Medal(mark.silver+.001f)==1&&mark.Medal(mark.bronze+.001f)==0,"millisecond boundaries");
            var run=Trial(id,mark.skill,mark.brakeAt);
            var trace=GuideTrace.Example(road,id);
            Must(run.Valid&&run.passed==job.gates.Length&&mark.Medal(run.seconds)==3,$"{Code(id)} {run.reason} {run.seconds:F4} / {mark.gold:F4}");
            Must(trace!=null&&trace.duration==run.seconds&&trace.Count>200&&trace.TimeAt(Max(job.start,0))==0,"same clock "+id);
            Must(!trace.Pair(-.001f,out _,out _,out _)&&!trace.Pair(trace.duration,out _,out _,out _),"hide before and after");
            Must(trace.Pair(0,out var a,out var b,out var t)&&Abs(Lerp(a.s,b.s,t)-Max(job.start,0))<.085f,"launch interpolation "+id);
            if(job.Lap)Must(Abs(trace.Sector(road,1)+trace.Sector(road,2)+trace.Sector(road,3)-run.seconds)<.0001f,"lap sum");
            var receipt=book.Record(id,run);var twice=book.Record(id,run);
            int expected=SchoolBook.Credit(g,1)+SchoolBook.Credit(g,2)+SchoolBook.Credit(g,3);
            Must(receipt.paid==expected&&receipt.rank==3&&receipt.improved,"first award");
            Must(!twice.improved&&twice.paid==0&&twice.gift<0&&twice.goldGift<0,"one-time credit");
            funds+=receipt.paid;
            if(id%PerStage==PerStage-1){
                Must(receipt.gift==SchoolBook.Gift(g,false)&&receipt.goldGift==SchoolBook.Gift(g,true),"two deliveries");
                cars+=2;
            }else Must(receipt.gift<0&&receipt.goldGift<0,"no early delivery");
            if(id==0){
                var overshoot=Trial(id,1,job.finish-1);
                Must(overshoot.reason==Verdict.Overshoot&&book.Record(id,overshoot).paid==0,"overshoot");
            }
            if(id==4){
                var sim=new Session(road,job.Loan(),Instructor.Controls,Discipline.TimeTrial,job.sky,1,3,period:job.period);
                job.Grid(sim);
                sim.player.car.Reset(job.gates[0]+.02f,job.GateCentre(road,0)+job.HalfWindow+.5f,20);
                var missed=new LessonRun(job);missed.Sample(sim,job.gates[0]-.001f,60);
                Must(missed.reason==Verdict.Gate,"missed gate");
            }
            smallest=Min(smallest,mark.gold-run.seconds);
            Console.WriteLine($"{Code(id)}  {road.code}  {run.seconds:F4} / {mark.gold:F3}  {run.passed} gates");
        }
        book.Validate();
        Must(book.medals.All(m=>m==3)&&book.acquired==(1<<(2*Stages))-1&&book.Next(Count-1)==-1,"saved grades");
        Console.WriteLine($"{Count} gold runs, {gates} gates, min gold margin {smallest:F4} s, {funds} cr., {cars} deliveries.");
        // The little FF hatch can overrun the first Rivazza on a hard
        // approach. If a lift is needed, verify that the clean retry has a
        // single continuous clock from the control line through the finish.
        float last=600;
        for(int k=0;k<3;k++){
            var road=Course(8);
            var tape=GuideTrace.Benchmark(road,Setup.Factory(22),Sky.Day,DayPart.Noon,-1,k);
            Must(tape!=null&&tape.duration<last&&tape.TimeAt(0)==0&&tape.TimeAt(road.length)==tape.duration,"Imola lift "+k);
            for(int s=1;s<=road.length;s++)Must(tape.TimeAt(s)>tape.TimeAt(s-1),"continuous time "+s);
            last=tape.duration;
            Console.WriteLine($"Abarth IM {k} {last:F3} s");
        }
    }

    static void Fleet(bool exhaustive=false,int only=-1)
    {
        Must(only>=-1&&only<Model.All.Length,"unknown model");
        int failed=0,laps=0;
        for(int round=0;round<(exhaustive?Tracks.Count:1);round++)
        for(int i=Math.Max(0,only);i<(only<0?Model.All.Length:only+1);i++)foreach(var sky in new[]{Sky.Day,Sky.Storm}){
            int id=(i*7+3+round)%Tracks.Count;
            var road=Course(id);
            var tune=Setup.Factory(i);
            if(sky==Sky.Storm)tune.tyre=(int)Tyre.Rain;
            Console.Write($"{i} {Model.All[i].file} {road.code} {sky}");
            float prior=600;
            for(int k=0;k<3;k++){
                var g=GuideTrace.Benchmark(road,tune,sky,DayPart.Noon,-1,k);
                laps++;
                if(g==null||!(g.duration>0&&g.duration<prior)){
                    failed++;
                    Console.Write(" FAIL");
                    if(g==null)continue;
                }
                Console.Write($" {g.duration:F3}");
                prior=g.duration;
            }
            Console.WriteLine();
        }
        Must(failed==0,$"{failed}/{laps} failed, see preceding FAIL rows");
        Console.WriteLine($"Verified {laps} factory-car laps across rotating venues.");
    }

    static void DriftEntries()
    {
        int checks=0,failed=0;
        for(int i=0;i<Model.All.Length;i++){
            if(!DriftGarage.Includes(i))continue;
            var tune=DriftGarage.Make(i);
            Must(tune.tyre==(int)Tyre.Drift&&tune.driftControls,"drift delivery");
            for(int j=0;j<Tracks.Count;j++){
                var road=Course(j);float last=600;
                Console.Write($"{Model.All[i].file} {road.code}");
                for(int k=0;k<3;k++){
                    var g=GuideTrace.Benchmark(road,tune,Sky.Day,DayPart.Dusk,-1,k);
                    checks++;
                    if(g==null||!(g.duration>0&&g.duration<last)){
                        failed++;Console.Write($" FAIL L{k+1}");continue;
                    }
                    last=g.duration;
                    Console.Write($" {last:F3}");
                }
                Console.WriteLine();
            }
        }
        Must(checks==DriftGarage.Models.Length*Tracks.Count*3&&failed==0,$"{failed}/{checks} DR references");
        Console.WriteLine($"Verified {checks} dry time-trial laps on drift editions.");
    }
    static void Modified()
    {
        int failed=0,count=0;
        for(int i=0;i<Model.All.Length;i++)
        foreach(bool wet in new[]{false,true}){
            var road=Course((i*5+(wet?7:2))%Tracks.Count);
            var tune=Setup.Factory(i);
            tune.Preset(wet?3:1);
            tune.ecu=2;tune.brakes=1;tune.weight=1;
            tune.splitter=1;tune.wing=1;
            tune.tyre=(int)(wet?Tyre.Rain:Tyre.Hard);
            var sky=wet?Sky.Rain:Sky.Day;
            var period=wet?DayPart.Night:DayPart.Morning;
            var line=GuideTrace.Benchmark(road,tune,sky,period,24,2);
            bool valid=line!=null&&line.duration>0&&line.duration<515&&
                line.TimeAt(road.sector1)>0&&line.TimeAt(road.sector2)>line.TimeAt(road.sector1)&&
                line.TimeAt(road.sector2)<line.duration;
            count++;
            if(!valid)failed++;
            Console.WriteLine($"{i} {Model.All[i].file} {road.code} {sky} {(valid?"OK":"FAIL")} {line?.duration:F3}");
        }
        Must(failed==0,$"{failed}/{count} invalid advanced references after tuning");
        Console.WriteLine($"Verified {count} high references after tuning.");
    }

    static void Evolving()
    {
        int failures=0,n=0;
        for(int course=0;course<Tracks.Count;course++)
        foreach(int i in new[]{2,20,33,35})
        foreach(var sky in new[]{Sky.Dynamic,Sky.Showers,Sky.Clearing}){
            var road=Course(course);
            var tune=Setup.Factory(i);
            tune.tyre=Weather.GridTyre(sky,tune.tyre);
            var line=GuideTrace.Benchmark(road,tune,sky,DayPart.Cycle,-1,2);
            bool valid=line!=null&&line.duration>0&&line.duration<515;
            n++;if(!valid)failures++;
            Console.WriteLine($"{i} {Model.All[i].file} {road.code} {sky} {(Tyre)tune.tyre} {(valid?"OK":"FAIL")} {line?.duration:F3}");
        }
        Must(failures==0,$"{failures}/{n} invalid high references in evolving conditions");
        Console.WriteLine($"Verified {n} high references in evolving conditions.");
    }
}
