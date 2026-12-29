#if SIMGT_ONLINE
using System;
using System.IO;
using SimGT;

static partial class Loopback
{
    // Drive a full lap without moving the cars to a checkpoint. Each pilot
    // reads only its own locally rendered session, including network latency.
    static void FullLap(int port,int bots=0,bool noContact=false){
        byte[] Track(string part)=>File.ReadAllBytes("Assets/Resources/Courses/TC"+part+".bytes");
        var road=new Road(Track(""),"TC",Track("Drain"),Track("Space"));
        int[] models={5,55,2,1};
        var rooms=new LanRoom[4];
        var views=new Session[4];
        var inputs=new Command[4];
        double now=0;
        const float dt=1f/60;
        void Require(bool ok,string message){
            if(!ok)throw new Exception($"TC at {now:F3} s: {message}");
        }
        void Poll(){
            now+=1d/60;
            foreach(var room in rooms)room.Poll(now);
        }
        try{
            for(int i=0;i<4;i++){
                var room=rooms[i]=new LanRoom();
                room.Open(i==0?null:"127.0.0.1",port,Tracks.Count,0,1,Sky.Day,DayPart.Noon,
                    "车手 "+i,Setup.Factory(models[i]),noContact?Instructor.Controls:new Assists(),now,bots,3,noContact:i==0&&noContact);
                Require(room.Active,room.Status);
            }
            var host=rooms[0];
            for(int j=0;j<30;j++)Poll();
            Require(host.CanStart&&host.Count==4,"incomplete grid");
            host.Start(now);
            for(int j=0;j<30;j++)Poll();
            for(int i=0;i<4;i++){
                var room=rooms[i];
                Require(room.Racing&&room.Slot>=0&&room.Count==4&&room.Bots==bots&&room.Difficulty==3&&room.Seed==host.Seed,"missing start");
                var race=views[i]=new Session(road,room.Tune(room.Slot),room.Aid(room.Slot),
                    Discipline.Sprint,room.Weather,room.Laps,room.Difficulty,entries:room.Total,driverName:room.Name(room.Slot));
                race.PlaceDrivers(room);
                Require(race.noContact==noContact,"wrong contact rule");
                room.Ready(now);
            }
            var live=views[0];
            int[] lineup=Session.LanLineup(host);
            for(int k=0;k<4;k++){
                Require(views[k].field.Length==host.Total,"mixed grid");
                for(int i=0;i<host.Total;i++){
                    int j=rooms[k].Index(i);
                    var e=views[k].field[i];
                    Require(e.car.spec.model.file==Model.All[lineup[j]].file&&e.manualDriver==(j<4),"mixed entry");
                    if(j>=4)Require(e.name==Session.LanBotName(j)&&Array.IndexOf(lineup,lineup[j])==j,"unique AI name and car");
                }
            }
            for(int frame=0;frame<180*60;frame++){
                for(int i=0;i<4;i++){
                    var p=views[i].player;
                    inputs[i]=p.done?default:p.ai.Race(dt,p,views[i].field,views[i].noContact);
                    if(noContact){
                        // The server never accepts autoDriver from guests. Match the
                        // instructor's stick curve so both ends drive the same controls.
                        float rack=inputs[i].steer,x=rack;
                        for(int j=0;j<4;j++)x-=(x*(.63f+.37f*x*x)-rack)/(.63f+1.11f*x*x);
                        inputs[i].steer=x;inputs[i].autoDriver=false;
                        inputs[i].directBrake=inputs[i].directThrottle=true;
                    }
                    if(i!=0)rooms[i].Submit(inputs[i],p.lowBeam,false,now);
                }
                Poll();
                if(!host.Running)continue;
                for(int j=0;j<4&&!live.Classified;j++)live.LanStep(inputs[0]);
                host.Publish(live,0,now);
                for(int i=1;i<4;i++){
                    var room=rooms[i];
                    room.Poll(now);
                    Require(room.Active,"lost driver "+i);
                    if(room.Running)room.Receive(views[i],now,inputs[i],dt);
                }
                if(Array.TrueForAll(views,s=>s.Classified))break;
            }
            int ranks=0;
            foreach(var p in live.field){
                Console.WriteLine($"TC {p.name} {p.car.spec.model.file} P{p.rank} {p.finish:F3}s, {p.completed} lap");
                Require(p.done&&p.completed==1&&p.finish>30&&p.finish<180,"invalid finish");
                if(noContact)Require(p.contacts==0&&p.resets==0&&p.car.wallHits==0,"contact, reset or barrier");
                ranks|=1<<p.rank;
            }
            Require(ranks==(2<<host.Total)-2,"duplicate positions");
            Require(host.LargestPacket<=LanRoom.MaxPacket,"over budget datagram");
            for(int i=1;i<4;i++)Require(rooms[i].prediction.Confirmations>200,"no prediction");
            for(int i=0;i<4;i++){
                Require(views[i].Classified&&views[i].Finishers==host.Total,"missing final classification "+i);
                for(int j=0;j<host.Total;j++){
                    var local=views[i].field[j];
                    var original=live.field[rooms[i].Index(j)];
                    Require(local.name==original.name&&local.finish==original.finish&&local.rank==original.rank&&
                        local.completed==original.completed,"finish mismatch "+i+"/"+j);
                }
            }
            Console.WriteLine($"LAN 4+{bots} noContact={noContact} full lap passed, all four scoreboards match, max {host.LargestPacket} bytes");
        }finally{foreach(var room in rooms)room?.Dispose();}
    }
}
#endif
