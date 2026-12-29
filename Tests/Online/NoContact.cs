#if SIMGT_ONLINE
using System;
using SimGT;

static partial class Loopback
{
    static void ContactRules(Road road){
        void Require(bool ok,string issue){if(!ok)throw new Exception("Vehicle contact: "+issue);}
        Session Ghost()=>new Session(road,Setup.Factory(5),new Assists(),Discipline.Sprint,Sky.Day,2,2,entries:2,noContact:true);
        var standard=new Session(road,Setup.Factory(5),new Assists(),Discipline.Sprint,Sky.Day,2,2,entries:2);
        Require(!standard.noContact,"default off");
        foreach(var race in new[]{standard,Ghost()}){
            var a=race.player;var b=race.field[1];
            a.started=b.started=true;
            a.car.Reset(112,0,29);b.car.Reset(115.4f,0,6);
            int hits=0;race.impactObserver=(x,y,z)=>hits++;
            Require(Contacts.Overlap(a.car,b.car)>0,"overlapping bumpers");
            race.StepOnce(default);
            if(!race.noContact){
                Require(hits==1&&a.contacts==1&&b.contacts==1&&a.invalid==Invalid.Contact&&b.invalid==Invalid.Contact,"normal impact");
            }else{
                for(int i=0;i<120;i++)race.StepOnce(default);
                Require(a.car.s>b.car.s+4&&a.rank==1&&a.contacts+b.contacts+hits==0,"pass and classify");
                Require(a.invalid==Invalid.None&&b.invalid==Invalid.None&&a.penalty+b.penalty==0,"clean pass");
            }
        }
        // Keep a second car inside the AI through a straight and several bends.
        // Its reference runs the same setup with a distant, stationary player.
        var shared=Ghost();var alone=Ghost();
        var bot=shared.field[1];var target=alone.field[1];
        foreach(var e in new[]{bot,target}){
            e.started=true;e.car.Reset(120,road.At(120).line,30);
        }
        shared.player.started=true;
        for(int i=0;i<45*240;i++){
            if(i%8==0)shared.player.car.Reset(bot.car.s+.05f,bot.car.d,bot.car.GroundSpeed);
            shared.StepOnce(default);alone.StepOnce(default);
            Require(Contacts.Overlap(shared.player.car,bot.car)>.5f&&bot.ai.Target<0,"overlap and intent");
            Require((bot.car.position-target.car.position).Sq<.001f&&bot.car.yaw==target.car.yaw,"unobstructed line");
        }
        Require(bot.car.s>900&&!bot.wrongWay&&bot.contacts+bot.car.wallHits+bot.resets==0&&bot.invalid==Invalid.None,"progress");
        // Keep driving aids for corners, never brake solely for a ghost.
        foreach(var race in new[]{standard,Ghost()}){
            var v=race.player.car;
            v.aids.slowing=3;v.Reset(150,0,28);race.field[1].car.Reset(167,0);
            for(int j=0;j<30;j++)race.StepOnce(new Command{throttle=1});
            Require(race.noContact?race.BrakeAssist==0:race.BrakeAssist>.01f,"traffic braking aid");
        }
        var wall=Ghost();var driver=wall.player;driver.started=true;
        var car=driver.car;var sample=road.At(320);
        car.Reset(320,-road.CollisionLimit(320,-1,sample)+.4f,12);car.velocity-=car.Right*7;
        wall.StepOnce(default);
        Require(car.wallHits==1&&car.impact>2.3f&&driver.lapIncident&&driver.contacts==0,"barrier still solid");
        wall.Reposition(driver);
        Require(driver.penalty==3&&driver.resets==1,"recovery penalty");
        var off=Ghost();off.player.started=true;
        off.player.car.Reset(320,-sample.width-2.5f,8);
        off.StepOnce(default);
        Require(off.player.invalid==Invalid.Limits&&off.player.wide,"track limits");
        Console.WriteLine($"Vehicle contact: bumper, brakes, wall, limits, reset and 45 s overlap at {bot.car.s:F1} m passed");
        foreach(bool pass in new[]{false,true})ContactRoom(road,pass);
    }

    static void ContactRoom(Road road,bool pass){
        using var host=new LanRoom();using var guest=new LanRoom();
        var links=new[]{new FormationLink(0),new FormationLink(1)};
        double now=0;
        void Require(bool ok,string issue){if(!ok)throw new Exception($"LAN contact {pass}: {issue}");}
        void Pump(int count=1){
            while(count-->0){now+=1d/60;host.Poll(now);guest.Poll(now);}
        }
        foreach(var link in links)link.lines=links;
        host.Open(null,31220,Tracks.Count,3,1,Sky.Day,DayPart.Noon,"Host",Setup.Factory(5),new Assists(),now,route:links[0],noContact:pass);
        guest.Open("127.0.0.1",31220,Tracks.Count,3,1,Sky.Day,DayPart.Noon,"Guest",Setup.Factory(5),new Assists(),now,route:links[1],noContact:!pass);
        Require(host.NoContact==pass&&!guest.NoContact,"only host sets the rule");
        links[1].mutate=p=>p[3]=6;Pump(30);
        Require(host.Count==1&&!guest.Connected,"v6 join rejected");
        links[1].mutate=null;
        // v7 has a 17-byte header, Roster kind 3, and a room flag byte at 31.
        links[0].mutate=p=>{if(p[4]==3)p[31]|=128;};Pump(60);
        Require(host.Count==2&&!guest.Connected,"unknown flags rejected");
        links[0].mutate=null;Pump(45);
        Require(guest.Connected&&guest.NoContact==pass&&host.CanStart,"rule replicated");
        host.Start(now);
        links[0].mutate=p=>{if(p[4]==3)p[31]^=2;};Pump(24);
        Require(!guest.Racing&&guest.NoContact==pass,"no mid-room override");
        links[0].mutate=null;Pump(36);
        Require(guest.Racing&&guest.NoContact==pass,"grid");
        Session Enter(LanRoom r){
            var race=new Session(road,r.Tune(r.Slot),r.Aid(r.Slot),Discipline.Sprint,Sky.Day,1,2,
                entries:r.Total,multiplayer:true,noContact:!pass);
            race.PlaceDrivers(r);r.Ready(now);
            Require(race.noContact==pass,"local menu cannot change room rule");
            return race;
        }
        var live=Enter(host);var view=Enter(guest);
        foreach(var e in live.field){e.started=true;e.car.Reset(100,0);}
        // Authoritative overlap simulates two bodies predicting the same spot.
        // Normal lobbies separate their displayed poses, pass-through rooms do not.
        for(int j=0;j<100;j++){
            Pump();guest.Submit(default,false,false,now);
            live.ticks+=4;live.time=live.ticks*SMath.Step;
            host.Publish(live,0,now);
            if(guest.Running)guest.Receive(view,now,default,1/60f);
        }
        float gap=(view.field[1].car.Mid-view.player.car.Mid-guest.prediction.Offset).Length;
        Require(host.Running&&guest.Running&&(pass?gap<.08f:gap>1.3f),"prediction separation "+gap);
        live.player.car.Reset(112,0,29);live.field[1].car.Reset(115.4f,0,6);
        live.LanStep(default);
        Require(live.player.contacts==(pass?0:1),"authoritative physics");
        host.Close("");guest.Close("");
        Require(!host.NoContact&&!guest.NoContact,"close clears rule");
        Console.WriteLine($"LAN noContact={pass} predicted separation {gap:F3} m passed");
    }
}
#endif
