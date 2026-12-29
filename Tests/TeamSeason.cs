using System;
using System.IO;
using System.Linq;
using SimGT;

partial class Probe
{
    static void PitWallLab(){
        passed=failed=0;
        var book=new TeamBook();
        var season=new TeamCareer();
        var stock=Setup.Factory(2);
        Check(season.Next==0&&!season.Open(1)&&!season.Open(3)&&!book.Train(0),"rookie locks");
        var lines=File.ReadAllBytes("Assets/Resources/School/ProLines.bytes");
        Road Load(int id){
            var r=Course(Tracks.Code[id]);
            Check(r.LoadGhostPace(File.ReadAllBytes("Assets/Resources/School/"+r.code+".bytes")),r.code+" ghost");
            Check(r.LoadProLine(lines),r.code+" instructor line");
            return r;
        }
        var fuji=Load(3);
        Session Drive(DriverOrder order){
            var run=new Session(fuji,stock.Copy(),new Assists(),Discipline.Sprint,Sky.Day,1,2,false,1,directing:true);
            run.Order(order);
            for(int i=0;i<180;i++)run.Stage(0,1f/60);
            while(!run.Classified&&run.time<300)run.StepOnce(default);
            Check(run.Classified&&run.player.resets==0,"finish "+order);
            Console.WriteLine("Pace "+order+"  "+run.PlayerTime.ToString("F3")+"s   wear "+run.player.car.Wear.ToString("P1"));
            return run;
        }
        var normal=Drive(DriverOrder.Balance);
        var push=Drive(DriverOrder.Push);
        var fast=Drive(DriverOrder.Hard);
        Check(push.PlayerTime<normal.PlayerTime&&fast.PlayerTime<push.PlayerTime,"three distinct pace targets");
        Check(fast.PushingSeconds>30,"hard also counts as pushing");
        var manual=new Session(fuji,stock.Copy(),new Assists(),Discipline.Sprint,Sky.Day,2,2);
        var intervention=new PitWallInput(true,true,1,.88f,18);
        Check(intervention.lane==1&&!intervention.slipstream&&intervention.throttle==0,"bounded and exclusive inputs");
        manual.Intervene(intervention);
        Check(!manual.Intervention.Active,"human cannot receive radio override");
        var run=new Session(fuji,stock.Copy(),new Assists(),Discipline.Sprint,Sky.Day,2,2,false,1,directing:true);
        run.Intervene(intervention);
        Check(!run.Intervention.Active,"no live control before start");
        run.Order(DriverOrder.Push);
        for(int j=0;j<180;j++)run.Stage(0,1f/60);
        while((!run.player.started||run.player.car.GroundSpeed<23)&&run.time<40)run.StepOnce(default);
        run.Intervene(intervention);
        for(int j=0;j<58;j++)run.StepOnce(default);
        Console.WriteLine($"Live {run.time}s {run.player.car.s}m, AI brake {run.Intervention.brake} actual {run.player.car.brake} gas {run.player.car.throttle} speed {run.player.car.Kmh}");
        Check(run.player.car.brake>.6f&&run.player.car.throttle<.1f,"brake actually applied");
        run.Intervene(default);
        for(int j=0;j<180;j++)run.StepOnce(default);
        Check(!run.Intervention.Active&&run.PaceOrder==DriverOrder.Push&&run.player.car.brake<.05f,"release to pace");
        run.Request();run.Request();
        Check(run.player.service==Service.None,"booking cancellation");
        // A command must actually move the car, not just light the indicator.
        float Lateral(int side){
            var solo=new Session(fuji,stock.Copy(),new Assists(),Discipline.Sprint,Sky.Day,2,2,false,1,directing:true);
            for(int j=0;j<180;j++)solo.Stage(0,1f/60);
            while(solo.player.car.s<fuji.GridLine+125&&solo.time<40)solo.StepOnce(default);
            solo.Intervene(new PitWallInput(false,false,0,0,side));
            for(int j=0;j<395;j++)solo.StepOnce(default);
            Check(solo.player.car.outside==0&&solo.player.contacts==0,"remain on straight "+side);
            return solo.player.car.d;
        }
        float left=Lateral(-1),right=Lateral(1);
        Console.WriteLine($"Live lane request   left {left:F2} m  right {right:F2} m");
        Check(right-left>1.2f,"opposite line calls move the car");
        // Check the decision and the service itself. Set a peak normal
        // speed explicitly, independent of a particular collision solver.
        Session Practice(bool directing=true,Sky sky=Sky.Day){
            var s=new Session(fuji,stock.Copy(),new Assists(),Discipline.Sprint,sky,3,2,false,1,directing:directing);
            s.SetPitStock((1<<Compound.All.Length)-1);
            for(int j=0;j<180;j++)s.Stage(0,1f/60);
            for(int j=0;j<120;j++)s.StepOnce(default);
            return s;
        }
        void RunFor(Session s,int frames){for(int j=0;j<frames;j++)s.StepOnce(default);}
        var human=Practice(false);
        human.player.car.impact=12;RunFor(human,100);
        Check(human.player.InspectionSeconds==0&&human.player.service==Service.None,"inspection limited to directed events");
        var session=Practice();
        var vehicle=session.player;
        vehicle.car.impact=3;RunFor(session,120);
        Check(vehicle.InspectionSeconds==0&&vehicle.service==Service.None,"no unscheduled stop for a light touch");
        vehicle.car.impact=12;RunFor(session,120);
        Check(vehicle.InspectionSeconds>2&&vehicle.service==Service.Booked&&vehicle.booking==PitReason.Impact,"impact inspection booked");
        session.Request();RunFor(session,240);
        Check(vehicle.service==Service.None&&vehicle.InspectionSeconds>2,"cancellation respected");
        session.Request(true);
        bool inspected=false;
        while(session.time<245&&vehicle.service!=Service.Exit){
            if(vehicle.CanChooseSupply&&!vehicle.skipSupply)session.Supply(false);
            if(vehicle.Inspecting){
                if(!inspected)Check(!vehicle.TyreWork&&!vehicle.Fuelling,"separate inspection phase");
                inspected=true;
            }
            session.StepOnce(default);
        }
        Check(inspected&&vehicle.stops==1&&vehicle.InspectionSeconds==0&&vehicle.delivered==0,"repair cleared, fuel choice retained");
        var wear=Practice();
        wear.player.car.Reset(fuji.entry+fuji.length-528,0,25);
        wear.player.car.wheels[1].wear=.91f;RunFor(wear,125);
        Check(wear.player.booking==PitReason.Tyres&&wear.player.service==Service.Booked,"one worn corner");
        var rain=Practice(sky:Sky.Rain);
        rain.player.car.Reset(fuji.entry+fuji.length-512,0,25);RunFor(rain,125);
        Check(rain.player.booking==PitReason.Surface&&rain.player.order==Tyre.Rain,"standing water stop, full wet");
        var empty=Practice();empty.player.car.ServiceEnergy(1);RunFor(empty,121);
        Check(empty.player.booking==PitReason.Energy&&empty.player.service==Service.Booked,"energy shortage recognised");
        int money=0;
        int shark=Array.FindIndex(Model.All,m=>m.file=="Altezza");
        Check(shark>=0&&Coachbuilder.HasAttack(shark),"finale garage entry");
        for(int i=0;i<TeamRound.Calendar.Length;i++){
            var item=TeamRound.Calendar[i];
            var road=Load(item.venue);
            bool finale=i>=12;
            var spec=finale?Coachbuilder.Attack(shark):stock.Copy();
            int dry=spec.tyre;
            spec.tyre=Weather.GridTyre(item.weather,dry);
            var s=new Session(road,spec,new Assists(),item.Mode,item.weather,item.laps,item.difficulty,
                false,item.grid,item.hour,preferredDry:dry,directing:true,rolling:item.rolling,academy:book);
            s.SetPitStock((1<<Compound.All.Length)-1);
            s.BriefDrivers((finale?370:356)+i);
            s.Order(finale?DriverOrder.Hard:DriverOrder.Push);
            Check(!book.Settle(s)&&season.Record(i,s,out _)==0,"no early reward "+i);
            for(int j=0;j<180;j++)s.Stage(0,1f/60);
            bool first=true;
            int decisions=0,steps=0;
            while(!s.Classified&&s.time<1600&&steps++<650000){
                if(s.player.started&&!s.Ended){
                    if(first){first=false;if(item.task==TeamObjective.Save)s.Order(DriverOrder.Save);}
                    if(item.task==TeamObjective.Save&&s.SavingSeconds>=item.goal&&s.PaceOrder==DriverOrder.Save)s.Order(DriverOrder.Push);
                    if(finale){
                        var car=s.player;
                        if(item.Mode==Discipline.Endurance&&car.stops==0&&car.completed==1&&car.service==Service.None)s.Request(true);
                        if(car.service==Service.Entry&&!car.skipSupply&&car.Range>s.RaceRemaining*1.2f)s.Supply(false);
                    }
                    if((!finale||s.time>4&&s.player.rank>1&&s.CanCall)&&(int)s.time>=decisions&&!s.Tactical&&s.SavingSeconds>=(item.task==TeamObjective.Save?item.goal:0)&&s.PushingSeconds>=(item.task==TeamObjective.Push?item.goal:0)){
                        s.Order(s.player.rank>1?DriverOrder.Attack:DriverOrder.Defend);
                        decisions=(int)s.time+(finale?10:6);
                    }
                }
                s.StepOnce(default);
            }
            Check(s.Classified&&s.player.done,"classified "+i);
            Check(book.Settle(s)&&!book.Settle(s),"settle once "+i);
            int count=season.Points;
            bool open=season.Open(i);
            int paid=season.Record(i,s,out int gained);
            Console.WriteLine($"{i+1:00} {road.code} P{s.player.rank} {s.PlayerTime:F1}s {s.player.stops} stops  {item.task} {item.Progress(s)}/{item.goal}  earned {item.Marks(s)} open={open}  +{paid}Cr.  grade {season.Grade} Lv{book.Level(0)}  contacts {s.player.contacts}  resets {s.player.resets}");
            Check(!s.NeedsPit||s.player.stops>0,"regulation pit "+i);
            Check(open&&s.player.resets==0,"earned entry, no rescue "+i);
            Check(paid>=TeamCareer.Bonus(i)&&season.Points==count+TeamCareer.Count(gained),"first bonus "+i);
            Check(season.Record(i,s,out _)==0,"no duplicate payment "+i);
            if(book.Available>0)Check(book.Train(i%3),"training "+i);
            money+=paid;
        }
        Check(season.Champion,"champion without campaign overrides");
        Check(season.Completed==15&&book.drivers[0].starts==15&&money>0,"whole season");
        int rival=book.drivers[1].xp,goals=season.Points;
        book.ResetTeamDriver();
        Check(book.drivers[0].starts==0&&book.drivers[0].xp==0&&book.Available==0&&book.training.Sum()==0,"driver reset");
        Check(book.drivers[1].xp==rival&&rival>0&&season.Points==goals,"retain rivals and trophies");
        var legacy=new TeamBook{training=null,drivers=null};legacy.Validate();
        Check(legacy.training.Length==3&&legacy.Available==0,"old profile");
        season.marks=null;season.best=Array.Empty<int>();season.selected=-70;season.Validate();
        Check(season.Points==0&&season.Next==0&&season.Open(0)&&!season.Open(1)&&season.selected==0,"invalid season");
        Complete();
    }
}
