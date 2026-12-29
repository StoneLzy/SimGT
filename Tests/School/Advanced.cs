using System;
using System.Linq;
using SimGT;
using static SimGT.DrivingSchool;
using static System.MathF;

static partial class SchoolProbe
{
    // These are the old gold records in lesson order. Neither a new target
    // nor a different physical exercise can reissue their original rewards.
    static readonly float[] BeforeRevision={
        21.50f,29.05f,19.98f,19.06f,25.07f,27.36f,20.21f,18.96f,22.47f,26.70f,
        13.25f,28.95f,22.70f,27.30f,36.66f,20.39f,26.34f,45.73f,25.75f,28.68f,
        73.90f,110.50f,123,126,161,119.20f,124.10f,126.40f,123.55f,132.90f
    };
    static readonly float[] SingleBook={
        13.65f,11.98f,11.94f,18.99f,15.90f,11.50f,14.76f,19.69f,14.83f,23.38f,
        17.75f,16.20f,24.30f,11.73f,12.98f,20.82f,19.21f,22.89f,20.20f,25.07f,
        38.54f,35.20f,41.72f,35.91f,32.48f,46.98f,39.31f,34.62f,32.93f,57.28f,
        45.80f,50.16f,25.11f,51.38f,48.29f,18.05f,52.33f,50.06f,48.34f,40.38f,
        73.69f,110.40f,122.28f,125.10f,160.82f,118.20f,123.68f,124.84f,122.63f,132.68f
    };
    static bool ChangedAgain(int id)=>id is 2 or 13 or 14 or 15 or 17 or 18 or 19 or 25 or 27 or 39 or 49;
    static bool Replaced(int id)=>id>=20&&id<40||id==43||id==45||id==46||ChangedAgain(id);

    static void BookTransitions()
    {
        Must(Count==100&&PageStages==5&&Stages==2*PageStages&&Codes.Distinct().Count()==Stages&&
            Grades.Length==Stages&&Themes.Length==Stages,"two distinct books");
        var earned=new SchoolBook{syllabus=1,times=(float[])SingleBook.Clone(),medals=Enumerable.Repeat(3,50).ToArray(),
            archived=new float[50],acquired=1023,lesson=49};
        earned.archived[25]=BeforeRevision[5];
        earned.Validate();earned.Validate();
        Must(earned.archived[25]==SingleBook[25]&&earned.firstEdition[25]==BeforeRevision[5]&&
            earned.Unlocked==5&&earned.Next(49)==50&&earned.lesson==49&&earned.acquired==1023,"two archived generations");
        for(int j=0;j<50;j++){
            Must(earned.medals[j]==3&&earned.times[j]==(ChangedAgain(j)?0:SingleBook[j])&&
                earned.archived[j]==(ChangedAgain(j)?SingleBook[j]:0),"single book record "+j);
            Must(earned.medals[j+50]==0&&earned.times[j+50]==0&&earned.archived[j+50]==0,"new master slots empty");
            if(!ChangedAgain(j))Must(Marks[j].gold==SingleBook[j],"retain unchanged mark "+j);
        }
        var fleet=Enumerable.Range(0,Stages).SelectMany(g=>new[]{SchoolBook.Gift(g,false),SchoolBook.Gift(g,true)}).ToArray();
        Must(fleet.Distinct().Count()==20&&fleet.All(i=>i>=0&&i<Model.All.Length),"twenty unique prize cars");
        for(int g=0;g<Stages;g++){
            int start=g*PerStage,final=start+PerStage-1;
            var b=new SchoolBook();b.Validate();
            for(int k=0;k<start;k++){b.medals[k]=1;b.times[k]=Marks[k].bronze;}
            for(int mask=0;mask<(1<<PerStage);mask++){
                for(int j=start;j<=final;j++){
                    b.medals[j]=(mask>>(j-start))&1;
                    b.times[j]=b.medals[j]==0?0:Marks[j].bronze;
                }
                b.lesson=final;b.Validate();
                bool passed=(mask&511)==511;
                Must(b.Available(final)==(passed||mask>=512)&&b.Available(b.lesson),"final eligibility "+g+" "+mask);
                if(mask!=1023){
                    int next=b.Next(final);
                    Must(next>=start&&next<=final&&b.Available(next)&&b.medals[next]==0,"next incomplete "+g+" "+mask);
                }else Must(b.Next(final)==(g+1<Stages?final+1:-1),"completed grade "+g);
            }
        }
    }

    static SchoolBook PreviousSchool()
    {
        float[] prior=SingleBook.Take(20).Concat(BeforeRevision).ToArray();
        var old=new SchoolBook{
            times=(float[])prior.Clone(),medals=Enumerable.Repeat(3,prior.Length).ToArray(),
            acquired=1023,lesson=49,advance=9,reference=2,follow=false
        };
        old.standard[0]=80.012f;
#if NET8_0_OR_GREATER
        var options=new System.Text.Json.JsonSerializerOptions{IncludeFields=true,IgnoreReadOnlyProperties=true};
        // Omit both new fields exactly as a previous JSON save would.
        var json=System.Text.Json.JsonSerializer.Serialize(new{
            old.times,old.medals,old.acquired,old.lesson,old.advance,old.reference,old.follow,old.standard
        });
        old=System.Text.Json.JsonSerializer.Deserialize<SchoolBook>(json,options);
#endif
        old.Validate();
#if NET8_0_OR_GREATER
        var saved=System.Text.Json.JsonSerializer.Serialize(old,options);
        old=System.Text.Json.JsonSerializer.Deserialize<SchoolBook>(saved,options);
#endif
        old.Validate();
        Must(old.Unlocked==5&&old.acquired==1023&&old.Next(49)==50&&old.lesson==49&&
            old.advance==9&&old.reference==2&&!old.follow&&old.standard[0]==80.012f,"old school preferences");
        for(int i=0;i<prior.Length;i++){
            bool changed=Replaced(i);
            Must(old.ArchivedOnly(i)==changed&&old.medals[i]==3&&
                old.times[i]==(changed?0:prior[i])&&old.archived[i]==(changed?prior[i]:0),"old best "+i);
            if(i>=40&&!ChangedAgain(i))Must(Marks[i].gold<prior[i],"faster final target "+i);
        }
        var broken=new SchoolBook();
        broken.times[20]=float.NaN;broken.times[21]=float.PositiveInfinity;broken.times[22]=75;
        broken.medals[20]=broken.medals[21]=broken.medals[22]=3;
        broken.Validate();
        Must(broken.medals.All(m=>m==0)&&broken.archived.All(t=>t==0),"reject invalid old scores");
        return old;
    }

    static void PartialProgress(LessonRun run)
    {
        var book=new SchoolBook{lesson=20,acquired=15};
        for(int i=0;i<20;i++){book.times[i]=Marks[i].gold;book.medals[i]=3;}
        book.times[20]=26.8f;book.medals[20]=1;
        // The prior A06 allowed 42.84 s. A non-medal best must survive
        // its shorter replacement without counting towards advancement.
        book.times[35]=40;
        book.Validate();
        Must(book.Unlocked==2&&book.lesson==20&&book.Next(20)==21&&book.CountAt(2,1)==1&&
            book.ArchivedOnly(20)&&book.ArchivedOnly(35)&&book.medals[35]==0,"partial progress");
        var award=book.Record(20,run);book.Validate();
        var again=book.Record(20,run);
        Must(award.paid==SchoolBook.Credit(2,2)+SchoolBook.Credit(2,3)&&award.rank==3&&
            award.previous==0&&award.gift<0&&award.goldGift<0&&again.paid==0&&
            !book.ArchivedOnly(20)&&book.archived[20]==26.8f&&book.times[20]==run.seconds&&
            book.medals[20]==3&&book.Unlocked==2&&book.acquired==15,"only unpaid medal increments");
    }

    // Exercise both sides of every rendered gate, using the car's physical
    // centre, its yaw at this station and the same sub-step intersection test.
    static int GateEdges(int id,Road road)
    {
        var job=Lessons[id];
        var sim=new Session(road,job.Loan(),Instructor.Controls,Discipline.TimeTrial,job.sky,1,3,period:job.period);
        job.Grid(sim);
        var v=sim.player.car;
        int checks=0;
        for(int gate=0;gate<job.gates.Length;gate++){
            Must(job.gates[gate]-(gate==0?job.start:job.gates[gate-1])>=36&&
                job.finish-job.gates[gate]>=75,"gate spacing "+id);
            foreach(float side in new[]{-1f,1f})foreach(float error in new[]{-.18f,.18f}){
                var run=new LessonRun(job);
                for(int i=0;i<=gate;i++){
                    float s=job.gates[i]-v.bodyCenter;
                    float lane=job.GateCentre(road,i)+(i==gate?side*(job.HalfWindow+error):0);
                    for(int n=-15;n<=15&&run.passed==i&&!run.Done;n++){
                        float station=s+n*.1f;
                        v.Reset(station,lane,20);run.Sample(sim,station-.1f,100);
                    }
                }
                Must(error>0?run.reason==Verdict.Gate&&run.passed==gate&&run.gap*side>0:
                    run.reason==Verdict.Running&&run.passed==gate+1,
                    $"{Code(id)} gate {gate} side {side} error {error} gap {run.gap} verdict {run.reason}");
                checks++;
            }
        }
        return checks;
    }

    static void Delay(int id,GuideTrace tape,int begin,int end,int expected)
    {
        var job=Lessons[id];var mark=Marks[id];
        var sim=new Session(Course(job.course),job.Loan(),Instructor.Controls,
            Discipline.TimeTrial,job.sky,1,3,period:job.period);
        job.Grid(sim);var v=sim.player.car;var coach=mark.Teacher(v);
        var run=new LessonRun(job);
        Command pad=default;
        while(!run.Done){
            float from=v.s;
            if(sim.ticks%4==0){
                pad=coach.Drive(sim);
                if(from>=begin&&from<end)pad.throttle*=.34f;
            }
            sim.StepOnce(pad);run.Sample(sim,from,mark.Timeout);
        }
        bool found=run.LargestLoss(tape,out var section,out var loss);
        Must(run.Valid&&found&&section==expected,$"{Code(id)} delayed {begin}-{end} {run.reason} part {section} vs {expected} loss {loss:F3}");
        Console.WriteLine($"{Code(id)}  throttle reduced at {begin}-{end}m: leg {section+1}, +{loss:F3} s");
    }

    static void ReviewIntervals(int id,LessonRun run,GuideTrace tape,Road road)
    {
        var job=Lessons[id];
        int count=job.Lap?3:job.gates.Length+1;
        Must(job.review.Length==count&&job.review.All(t=>!string.IsNullOrEmpty(t)&&t.Length<=28),"local advice "+id);
        Must(!run.LargestLoss(tape,out _,out _),"teacher does not lose time to itself "+id);
        float sum=0;
        for(int i=0;i<count;i++){
            float time=run.Interval(i);
            Must(time>0&&time==tape.Witness.Interval(i),"identical intervals "+id);
            if(job.Lap)Must(Abs(time-tape.Sector(road,i+1))<.0001f,"matching flying sector "+id);
            sum+=time;
        }
        Must(Abs(sum-run.seconds)<.0001f,"interval sum "+id);
        if(id==20){PartialProgress(run);Delay(id,tape,350,450,0);Delay(id,tape,870,1000,2);Delay(id,tape,1300,1390,3);}
        if(id==32)Delay(id,tape,1560,1920,5);
        if(id==40)Delay(id,tape,1540,1670,2);
    }
}
