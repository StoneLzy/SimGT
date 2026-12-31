using System;
using System.IO;
using SimGT;

// No authored grades. Both gold and overshoot below must come from samples
// taken after ordinary physics ticks; the fixture controls only player inputs.
internal static class SchoolTest
{
    static void Check(bool b,string what){if(!b)throw new Exception("School: "+what);}
    static Weekend RunLesson(Road road,int i,bool demo,bool skipBrake=false){
        var game=new Weekend(road,i,demo,Instructor.Controls);
        var mark=DrivingSchool.Marks[i];var job=DrivingSchool.Lessons[i];
        Check(game.Run.guidanceLocked && game.Run.field.Length==1 && game.Run.player.car.spec.setup.car==job.car &&
              game.Run.player.car.tyre==job.Rubber && game.Run.sky==job.sky && game.Run.period==job.period,"loan or conditions "+i);
        game.Update(1,.11f,default);
        Check(game.Run.ticks==0 && game.SchoolReady,"must wait for explicit start");
        game.ReleaseStudy();
        var driver=mark.Teacher(game.Run.player.car);
        var throttle=new Command{analog=true,throttle=1,directThrottle=true};
        for(int tick=0;tick<(mark.Timeout+game.Run.road.ApproachLimit+6)*240 && !game.Attempt.Done;tick++){
            game.Update(1,SMath.Step,skipBrake?throttle:default,demo||skipBrake?null:driver);
        }
        var prior=game.Run.ticks;
        game.Update(1,.1f,default);
        Check(game.Attempt.Done && game.Run.ticks==prior,"late scoring "+i);
        return game;
    }
    internal static int Guides(int car){
        var root=Environment.GetEnvironmentVariable("NX_DRIVER_DIR");
        Check(!string.IsNullOrWhiteSpace(root)&&!Directory.Exists(root),"requires new isolated profile");
        var b=new DriverBook(car);int clean=0, examples=0;const float dt=1f/30;
        for(int c=0;c<Tracks.Count;c++){
            var road=Drive.Course(c,true);var job=Weekend.StandardCourse(road,c);
            for(int level=0;level<3;level++){
                var t=road.GhostTime(level);Check(t>0 && road.GhostPace(road.sector1,level,out var s1)&&
                    road.GhostPace(road.sector2,level,out var s2)&&s1.elapsed<s2.elapsed&&s2.elapsed<t,"sector table");
                var game=new Weekend(road,job,-2,level,false,Instructor.Controls);game.ReleaseStudy();
                var driver=new Instructor(game.Run.player.car,Instructor.Skill(level),level:level);
                for(int f=0;f<30*(game.SchoolLimit+road.ApproachLimit+10)&&!game.Attempt.Done;f++)game.Update(1,dt,default,driver);
                Check(game.Attempt.Done,"benchmark stuck");
                var trace=GuideTrace.Benchmark(road,job.Loan(),Sky.Day,DayPart.Noon,-1,level);
                Check(trace!=null&&trace.duration>0&&trace.Count>=300,"desktop reference missing "+Tracks.Code[c]+" "+level);
                ++examples;
                if(game.Attempt.Valid){
                    Check(b.SettleStandard(c,game.Attempt,road,out var result)&&result.paid==0,"standard record");
                    var copy=new DriverBook(car);
                    Check(copy.School.standard[c]>0 && copy.School.standard[c]==b.School.standard[c]&&copy.Balance==175000&&copy.Races==0&&copy.CleanLaps==0,"isolated record");
                    ++clean;
                }
                Console.WriteLine($"{c},{Tracks.Code[c]},{level},{t:F3},{trace.duration:F3},{game.Attempt.reason},{game.Attempt.seconds:F3}");
            }
        }
        Check(clean>0&&examples==Tracks.Count*3,"benchmarks");Console.WriteLine($"GUIDES: {examples} references, {clean} clean live student runs, credits unchanged");return 0;
    }
    internal static int Run(int car,bool all,bool fixture=false){
        var root=Environment.GetEnvironmentVariable("NX_DRIVER_DIR");
        Check(!string.IsNullOrWhiteSpace(root)&&!Directory.Exists(root),"requires new isolated profile");
        var profile=new DriverBook(car);int id=0;
        var road=Drive.Course(DrivingSchool.Lessons[id].course,true);
        var demo=RunLesson(road,id,true);
        Check(demo.Attempt.Valid&&DrivingSchool.Marks[0].Medal(demo.Attempt.seconds)==3,"real instructor");
        Check(profile.Balance==175000 && !Directory.Exists(root),"demo wrote profile");
        var miss=RunLesson(road,id,false,true);
        Check(miss.Attempt.reason==Verdict.Overshoot && !profile.SettleSchool(id,miss.Attempt,out _) && !Directory.Exists(root),"overshoot scored");
        var ok=RunLesson(road,id,false);
        Check(ok.Attempt.Valid&&Math.Abs(ok.Attempt.seconds-demo.Attempt.seconds)<.001f,"student reference not reproduced");
        Check(profile.SettleSchool(0,ok.Attempt,out var pass)&&pass.rank==3&&pass.paid==4900,"first gold");
        var reload=new DriverBook(car);
        Check(reload.State==0&&reload.Balance==179900&&reload.School.times[0]==ok.Attempt.seconds&&reload.School.medals[0]==3 &&
            reload.School.lesson==0&&reload.Selected==car&&reload.Vin==0&&reload.Races==0&&reload.Victories==0&&reload.CleanLaps==0,"cold restart");
        Check(reload.SettleSchool(0,ok.Attempt,out var dup)&&dup.paid==0&&dup.gift<0&&dup.goldGift<0&&reload.Balance==179900,"repeat paid");
        Console.WriteLine($"FIRST: demo={demo.Attempt.seconds:F3} student={ok.Attempt.seconds:F3} stop_s={ok.Attempt.endpoint:F3} speed={ok.Attempt.exit:F4}km/h miss={miss.Attempt.reason}@{miss.Attempt.endpoint:F3} no-demo/overshoot credit; first={pass.paid} repeat={dup.paid} balance={reload.Balance}");
        if(!all)return 0;
        var cache=new Road[Tracks.Count];
        var b=reload;
        Console.WriteLine("id,code,course,car,elapsed_s,verdict,rank,paid,gift,gold_gift");
        for(int i=0;i<DrivingSchool.Count;i++){
            var job=DrivingSchool.Lessons[i];int stage=i/10;
            if(i%10==0){Check(!b.School.Available(i+9),"exam prematurely open");if(stage<9)Check(!b.School.Available(i+10),"grade open");}
            Check(b.School.Available(i),"unavailable "+i);
            var result=i==0?ok:RunLesson(cache[job.course]??=Drive.Course(job.course,true),i,false);
            b.RememberLesson(i);
            bool stored=b.SettleSchool(i,result.Attempt,out var r);
            Console.WriteLine($"{i},{DrivingSchool.Code(i)},{Tracks.Code[job.course]},{job.car},{result.Attempt.seconds:F3},{result.Attempt.reason},{r.rank},{r.paid},{r.gift},{r.goldGift}");
            Check(stored&&r.rank==3,"teacher, medal or disk "+i);
            Check((i%10==9)==(r.gift>=0) && (i%10==9)==(r.goldGift>=0),"stage rewards");
            if(i==98&&fixture){
                File.WriteAllBytes(Path.Combine(root,"academy99.bin"),b.ExportFixture());
                Console.WriteLine("99 physically earned results, final exam unattempted: academy99.bin");return 0;
            }
            if(i%10==9){
                long oldBalance=b.Balance;int count=b.Copies(r.gift);
                b=new DriverBook(car);
                Check(b.State==0&&b.Balance==oldBalance&&b.Selected==car&&b.Races==0&&b.CleanLaps==0&&b.School.lesson==i&&
                    b.School.CountAt(stage,3)==10&&count>0&&b.Copies(r.gift)==count&&b.Copies(r.goldGift)>0,"stage reload");
                Check(b.SettleSchool(i,result.Attempt,out var again)&&again.paid==0&&again.gift<0&&again.goldGift<0&&b.Copies(r.gift)==count,"repeat certificate");
            }
        }
        Check(b.School.Next(99)==-1,"last stage");
        Console.WriteLine($"ALL: {DrivingSchool.Count} physics results, 10 stages, 20 certificate rewards, final balance {b.Balance}");return 0;
    }
}
