using System;
using System.IO;
using SimGT;

// Runs in an empty, host-only folder. The integrated grid test checks the
// actual order across a complete race. Here we inject adjudicated results
// to exercise the manual-only reward path, including late penalties.
internal static class DriverBookTest
{
    static void Check(bool condition,string reason){
        if(!condition)throw new Exception(reason);
    }
    static void CheckStrategy(Road road,int id){
        var setup=Setup.Factory(id);
        int original=setup.tyre;
        var session=new Weekend(road,id,false,3,1,setup,1<<original,energy:42,tyre:(int)Tyre.Rain);
        var run=session.Run;
        var e=run.player;
        Check(run.NeedsPit && run.laps==4 && e.car.Stored==42,"Endurance grid");
        Check((int)e.car.tyre==original && run.TyreOptions.Length==1,"Unowned tyre fitted");
        session.Service(false,true);
        Check(e.keepSet && e.manualTyres && e.energyOrder>0,"Keep tyres");
        session.Service(false,true);
        Check(!e.keepSet && (int)e.order==original,"Fitting order");
        session.Service(true,false);
        Check(e.service==Service.Booked,"Request");
        session.Service(true,false);
        Check(e.service==Service.None,"Cancel");
        e.completed=3;
        session.Service(true,false);
        Check(e.service==Service.None,"Booked on last lap");
        e.service=Service.Entry;
        session.Service(true,false);
        Check(e.PlannedEnergy==0,"Disable fill");
        session.Service(true,false);
        Check(e.PlannedEnergy==e.car.Capacity,"Enable fill");
        e.service=Service.Stop;e.requested=8;e.delivered=3;e.boxTime=e.WheelService+1;
        session.Service(true,false);
        Check(e.supplyStopped&&e.requested==3,"End fill");
        int electric=Array.FindIndex(Model.All,c=>c.Electric);
        var ev=Setup.Factory(electric);
        var charge=new Weekend(road,electric,false,3,4,ev,1<<ev.tyre,energy:65).Run.player.car;
        Check(charge.Stored==65 && charge.Capacity==100,"EV percent");
        var demo=new Weekend(road,id,true,3,4);
        demo.Service(true,true);
        Check(!demo.Run.player.manualTyres&&demo.Run.player.service==Service.None,"Changed AI strategy");
        Console.WriteLine("Pit service OK. Stock, booking, cancel, last lap, skip / stop filling, EV charge and demo.");
    }
    static unsafe void Conditions(Road road,int id){
        var profile=new DriverBook(id);
        float* state=stackalloc float[Weekend.Size];
        float expected=40;
        foreach(var sky in Weather.Options)foreach(DayPart time in Enum.GetValues<DayPart>()){
            profile.Begin(id,0,sky,time);
            int tyre=profile.StartingTyre(sky);
            Check((profile.Tyres&(1<<tyre))!=0,"Automatic tyre outside stock");
            var options=new WeekendPlan{sky=sky,period=time};
            var weekend=new Weekend(road,id,false,0,1,profile.Tune,profile.Tyres,options,tyre:tyre);
            var e=weekend.Run.player;
            Check(weekend.Run.sky==sky && weekend.Run.period==time && (int)e.car.tyre==tyre,"Sky / tyres");
            weekend.Update(1,.1f,default);
            weekend.Write(state);
            float* w=state+Weekend.Climate;
            Check(w[0]==(int)sky && w[1]==(int)time && (w[3]>0)==weekend.Run.LightsAt(e),"Desk weather flags");
            if(w[31]>0){
                for(int i=0;i<32;i++)Check(float.IsFinite(w[i]),"Nonfinite climate");
                Check(MathF.Abs(w[4]*w[4]+w[5]*w[5]+w[6]*w[6]-1)<.0001f && w[12]>0,"Invalid light");
            }
            if(sky==Sky.Rain||sky==Sky.Storm)Check(e.car.tyre==Tyre.Rain && e.car.rain>.85f,"Wet start");
            if(time==DayPart.Cycle){
                weekend.Run.ticks=240*480-1;weekend.Run.StepOnce(default);
                weekend.Write(state);
                Check(w[7]>.9f && w[3]==1 && w[2]>21,"Running clock at night");
                weekend.Run.ticks=240*720-1;weekend.Run.StepOnce(default);
                weekend.Write(state);
                Check(MathF.Abs(w[2]-Weather.Hour(time))<.001f,"Day length");
            }
            e.completed=1;e.lastEligible=true;e.last=++expected;e.previous=Invalid.None;
            profile.Observe(weekend.Run);
        }
        profile.Checkpoint();
        profile=new DriverBook(id);
        expected=40;
        foreach(var sky in Weather.Options)foreach(DayPart time in Enum.GetValues<DayPart>()){
            profile.Begin(id,0,sky,time);
            Check(profile.Best(id)==++expected,"Weather records collided");
        }
        profile.Begin(id,0,Sky.Sunset);
        Check(profile.Best(id)==44,"Legacy dusk key");
        Check(profile.Tune.tyre==1 && profile.Balance==175000,"Weather touched garage");
        Console.WriteLine("Weather OK. All 42 starting conditions, wet inventory, sun direction, cycle, legacy dusk and reloaded records.");
    }
    internal static int CheckBook(Road road,int id){
        string dir=Environment.GetEnvironmentVariable("NX_DRIVER_DIR");
        Check(!string.IsNullOrWhiteSpace(dir)&&!Directory.Exists(dir),"Requires a fresh temporary path");
        string a=Path.Combine(dir,"driver-0.zst"),b=Path.Combine(dir,"driver-1.zst");
        CheckStrategy(road,id);
        var book=new DriverBook(id);
        var demo=new Weekend(road,id,true,1).Run;
        demo.ticks=100;demo.player.completed=1;
        book.Observe(demo);book.Checkpoint();
        Check(!Directory.Exists(dir)&&book.Races==0&&book.Balance==175000,"Demo touched save");
        book.Begin(id);
        var race=new Weekend(road,id,false,1).Run;
        book.Observe(race);
        Check(book.Races==0,"Counted a start before green");
        race.ticks=100;
        var e=race.player;
        e.completed=1;e.last=79.125f;e.lastEligible=true;e.previous=Invalid.None;
        book.Observe(race);
        Check(book.Races==1&&book.Award==0&&book.CleanLaps==1&&!Directory.Exists(dir),"Premature payout or IO");
        typeof(Session).GetProperty("Classified").SetValue(race,true);
        e.rank=1;
        book.Observe(race);book.Observe(race);book.Checkpoint();
        int first=ShowroomStock.Prize(new WeekendPlan{level=3,grid=8,laps=1},1,true);
        Check(book.Balance==175000+first&&book.Award==first&&book.Victories==1,"Payout mismatch");
        Check(File.Exists(a)&&!File.Exists(b),"Saved more than once");
        var saved=new DriverBook(0);
        Check(saved.Balance==book.Balance&&saved.Best(id)==79.125f&&saved.Selected==id&&saved.State==0,"Reload failed");
        saved.Begin(id);
        var second=new Weekend(road,id,false,1,2).Run;
        second.ticks=10;second.player.rank=5;second.player.contacts=1;
        second.player.completed=1;second.player.previous=Invalid.ShortStart;
        second.player.last=74;second.player.lastEligible=true;
        typeof(Session).GetProperty("Classified").SetValue(second,true);
        saved.Observe(second);saved.Checkpoint();
        int next=ShowroomStock.Prize(new WeekendPlan{level=3,grid=8,laps=2},5,false);
        var later=new DriverBook(0);
        Check(later.CleanLaps==1&&later.Best(id)==79.125f&&later.Races==2&&later.Balance==book.Balance+next,"Invalid lap or prize");
        byte[] raw=File.ReadAllBytes(b);raw[^1]^=1;File.WriteAllBytes(b,raw);
        var safe=new DriverBook(0);
        Check(safe.State==1&&safe.Balance==book.Balance,"Did not fall back");
        safe.Begin(0);safe.Checkpoint();
        Check(new DriverBook(id).Selected==0&&new DriverBook(id).Best(id)==79.125f&&safe.Best(0)==0,"Recovery lost record");
        long before=safe.Balance;
        Check(!safe.Buy(3)&&before==safe.Balance,"Overdraft");
        // Block the next inactive slot with a directory, leave the active slot intact.
        File.Move(a,a+".old");Directory.CreateDirectory(a);
        Check(!safe.Buy(1)&&safe.Copies(1)==0&&safe.Balance==before&&safe.State==3,"Write failure charged credits");
        Directory.Delete(a);File.Move(a+".old",a);
        Check(new DriverBook(id).Balance==before,"Failed order replaced good save");
        // Reuse the same failing slot to exercise tyre rights and tune rollback.
        var bench=safe.OpenWorkshop();
        Check(bench!=null,"Loan workshop blocked");
        var edit=bench.Edit.Copy();
        edit.tyre=(int)Tyre.Soft;edit.turbo=1;
        bench.Set(edit);
        int stock=safe.Tyres;
        File.Move(b,b+".old");Directory.CreateDirectory(b);
        Check(!bench.Store() && safe.Balance==before && safe.Tyres==stock && safe.Tune.turbo==0 &&
              bench.Dirty && bench.Price==Pilot.RubberPrice(edit.tyre),"Failed workshop commit leaked");
        Directory.Delete(b);File.Move(b+".old",b);
        Check(bench.Store() && !bench.Dirty && bench.Price==0,"Workshop retry");
        var after=new DriverBook(id);
        Check(after.Balance==before-Pilot.RubberPrice(edit.tyre) && WorkshopSession.Same(after.Tune,edit),"Failed retry reload");
        Check(after.Buy(0) && WorkshopSession.Same(after.Tune,edit),"First purchase reset loan tune");
        Check(after.Buy(0) && after.Vin==1 && after.Tune.turbo==0 && after.Tyres==stock,"Duplicate inherited setup");
        after.Next(0);
        Check(after.Tune.turbo==1 && after.Vin==0 && after.OpenWorkshop().Price==0,"Original lost tune");
        // The same shared reader must round-trip all factory models and gear counts.
        for(int model=0;model<Model.All.Length;model++){
            var t=Setup.Factory(model);
            t.Preset(2);t.turbo=2;t.NormaliseSpec();
            using var stream=new MemoryStream();
            using var writer=new BinaryWriter(stream);
            SetupBinary.WriteBuild(writer,t);
            stream.Position=0;
            using var reader=new BinaryReader(stream);
            var copy=Setup.Factory(model);
            SetupBinary.ReadBuild(reader,copy);
            Check(WorkshopSession.Same(copy,t)&&stream.Position==stream.Length,"Setup binary "+model);
        }
        // V10 card writes use the same journal as tuning and results.
        var cardBook=new DriverBook(id);
        int tunerOnly=Array.FindIndex(Model.All,x=>x.TunerOnly);
        Check(tunerOnly>=0&&!ShowroomCatalogue.all.Includes(tunerOnly)&&ShowroomCatalogue.all.Matches(tunerOnly),"Tuner-only garage/retail distinction");
        long catalogueBalance=cardBook.Balance;
        Check(!cardBook.Buy(tunerOnly)&&cardBook.Balance==catalogueBalance,"Tuner-only model sold through ordinary dealer");
        int ordinary=0;
        for(int model=0;model<Model.All.Length;model++){
            int memberships=0;
            foreach(var region in ShowroomCatalogue.brands)for(int i=1;i<region.Length;i++)if(region[i].Includes(model))memberships++;
            Check(memberships==(Model.All[model].TunerOnly?0:1),"Exact brand membership "+model);
            if(memberships>0)ordinary++;
        }
        Check(ordinary==66,"Dealer roster");
        Console.WriteLine("Shared dealer catalogue: all 66 retail models exactly one brand; tuner-only model excluded from direct purchase.");
        var card=cardBook.Card.Copy();card.name="TEST 71";card.number=71;
        card.plate=new Registration{style=4,region=2,text="1234"};card.helmet=3;card.decoration=4;card.ink=9;
        long cardBalance=cardBook.Balance;int cardVin=cardBook.Vin;
        Check(cardBook.SaveCard(card)&&new DriverBook(id).Card.Same(card),"Card save/reload");
        var oldCard=cardBook.Card.Copy();var newCard=oldCard.Copy();newCard.name="ROLLBACK";newCard.number=88;
        var active=(int)typeof(DriverBook).GetField("current",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(cardBook);
        string inactive=active==0?b:a;
        File.Move(inactive,inactive+".old");Directory.CreateDirectory(inactive);
        Check(!cardBook.SaveCard(newCard)&&cardBook.State==3&&cardBook.Card.Same(oldCard)&&
              cardBook.Balance==cardBalance&&cardBook.Vin==cardVin,"Failed card write changed original");
        Directory.Delete(inactive);File.Move(inactive+".old",inactive);
        Check(new DriverBook(id).Card.Same(oldCard),"Failed card write damaged valid journal");
        Check(cardBook.SaveCard(newCard)&&new DriverBook(id).Card.Same(newCard),"Card save recovery");
        Console.WriteLine("Driver identity journal: save/reload, blocked write rollback and retry OK.");
        File.WriteAllBytes(a,new byte[]{1});File.WriteAllBytes(b,new byte[]{2});
        var locked=new DriverBook(id);locked.Begin(0);locked.Checkpoint();
        Check(locked.State==2&&File.ReadAllBytes(a)[0]==1&&File.ReadAllBytes(b)[0]==2,"Damaged files replaced");
        File.Delete(a);File.Delete(b);
        // Span more than the old 128-record limit, including routes whose
        // first six car keys use the compact desktop numbering convention.
        var records=new DriverBook(id);
        var practice=new Weekend(road,id,false).Run;
        for(int model=0;model<10;model++)for(int venue=0;venue<Tracks.Count;venue++){
            records.Begin(model,venue);
            var lap=practice.player;
            lap.completed=1;lap.lastEligible=true;lap.previous=Invalid.None;
            lap.last=100+model*Tracks.Count+venue;
            records.Observe(practice);
        }
        records.Checkpoint();
        var recovered=new DriverBook(id);
        Check(recovered.State==0 && recovered.CleanLaps==160,"Record capacity");
        for(int model=0;model<10;model++)for(int venue=0;venue<Tracks.Count;venue++){
            recovered.Begin(model,venue);
            Check(recovered.Best(model)==100+model*Tracks.Count+venue,"Track records collided");
        }
        File.Delete(a);File.Delete(b);
        Conditions(road,id);
        File.Delete(a);File.Delete(b);
        CupTest.CheckCups(id,a,b);
        File.Delete(a);File.Delete(b);
        CareerTest.Run(id);
        File.Delete(a);File.Delete(b);
        Check(DriverBook.Probe(id,road),"Tuned grid / inventory probe");
        Console.WriteLine("Workshop OK: loan, duplicate VIN, stock, undo, rollback and tuned grid");
        Console.WriteLine($"Driver book OK: clean P1 {first}, P5 with contact {next}, one payout, two generations, corruption recovery, read-only fallback");
        return 0;
    }
}
