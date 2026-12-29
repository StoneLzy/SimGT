#if SIMGT_ONLINE
using System;
using System.IO;
using SimGT;

static partial class Loopback
{
    static void RuleChecks(int port){
        void Require(bool ok,string label){if(!ok)throw new Exception("Rules: "+label);}
        var rule=new RoomRules(RoomClass.Performance,500,550);
        Require(rule.InRange(500)&&rule.InRange(550)&&!rule.InRange(550.01f)&&!rule.InRange(499.99f),"inclusive thresholds");
        Require(!RoomRules.Decode(uint.MaxValue,out _)&&!new RoomRules(RoomClass.Any,600,500).Valid,"invalid bounds");
        for(int c=0;c<=(int)RoomClass.Prototype;c++){
            var option=new RoomRules((RoomClass)c,0,0);
            Require(option.Loans(0)>0,"catalogue "+c);
        }
        foreach(var mode in new[]{RoomEvent.Sprint,RoomEvent.Free,RoomEvent.Championship}){
            using var h=new LanRoom();using var g=new LanRoom();double now=0;
            void Pump(){for(int i=0;i<82;i++){now+=1d/120;h.Poll(now);g.Poll(now);}}
            var tune=Setup.Factory(2);tune.ecu=2;
            int cup=mode==RoomEvent.Championship?3:0;
            h.Open(null,port,Tracks.Count,0,1,Sky.Day,DayPart.Noon,"H",tune,new Assists(),0,4,
                mode:mode,garage:true,cup:cup,rules:rule);
            g.Open("127.0.0.1",port,Tracks.Count,0,1,Sky.Day,DayPart.Noon,"G",Setup.Factory(5),new Assists(),0);
            Pump();Require(g.Choosing&&g.Rules.Code==rule.Code&&!h.CanStart,"receive rules before ready");
            foreach(int id in new[]{0,1,52}){
                g.Choose(Setup.Factory(id),new Assists());Require(!g.AwaitingPick,"group or PP rejection "+id);
            }
            var over=Setup.Factory(2);over.ecu=3;over.turbo=3;over.tyre=(int)Tyre.Soft;
            Require(!rule.Allows(over,cup),"modified over limit");
            g.Choose(over,new Assists());Require(!g.AwaitingPick,"restrict modified");
            g.Choose(over,new Assists(),true);Pump();
            Require(h.CanStart&&h.Loan(1)&&!h.Loan(0)&&h.Tune(1).ecu==0&&g.Tune(0).ecu==2,"mixed garage/loan");
            foreach(int id in Session.LanLineup(h))Require(rule.LoanAllowed(id,cup),"restricted lineup");
            h.Start(now);Pump();Require(g.Racing,"start after compliance");
        }
        Console.WriteLine("PP rules: all groups, 3 modes, modified car + loan, 4 AI passed");
    }
    static void Paddock(int port,RoomEvent mode,bool garage,bool noContact=false){
        var rooms=new LanRoom[4];
        double now=0;
        bool cup=mode==RoomEvent.Championship,free=mode==RoomEvent.Free;
        int group=cup?1:0;
        var rules=Championship.Get(group);
        void Require(bool condition,string description){
            if(!condition)throw new Exception(mode+" garage="+garage+" "+description);
        }
        Setup Selection(int i){
            int id=cup?rules.models[i]:i;
            if(free&&garage){
                string key=i switch{0=>"Evo9Wide",1=>"Altezza",2=>"FerrariGT3",_=>"Evo3"};
                id=Array.FindIndex(Model.All,m=>m.file==key);
            }
            var t=free&&garage&&i==1?Coachbuilder.Attack(id):Setup.Factory(id);
            if(free&&garage&&i==2)t.SelectTeamWrap(true);
            t.ecu=3;t.exhaust=2;t.powerCut=17;t.enamel=0x121314+i;t.rims=6;t.rimFinish=2;
            t.tyre=(int)Tyre.SportSoft;t.gear1=109;
            t.marks=new Mark[Setup.MaxMarks];
            for(int j=0;j<t.Layers;j++){
                var m=Mark.New(0,Stencil.Type,j,0xdedede);
                m.text="ABCDEFGHIJKLMNOPQ"+i;m.x=i*30+j;m.reverse=j%2==0;
                t.marks[j]=m;
            }
            t.NormaliseSpec();return t;
        }
        void Pump(int ticks){
            for(int k=0;k<ticks;k++){
                now+=1d/120;
                foreach(var r in rooms)r.Poll(now);
            }
        }
        try{
            for(int i=0;i<rooms.Length;i++){
                rooms[i]=new LanRoom();
                var initial=i==0?Selection(0):Setup.Factory(0);
                rooms[i].Open(i==0?null:"127.0.0.1",port,Tracks.Count,3,2,Sky.Day,DayPart.Noon,
                    "DRIVER012345678"+i,initial,new Assists(),now,4,2,mode:mode,garage:garage,cup:group,chooseOnJoin:true,noContact:i==0?noContact:!noContact);
            }
            var host=rooms[0];Pump(95);
            Require(host.Count==4&&!host.CanStart,"all guests must confirm");
            for(int i=1;i<rooms.Length;i++){
                var r=rooms[i];
                Require(r.Choosing&&r.Garage==garage&&r.Mode==mode&&r.NoContact==noContact,"host rules precede pick");
                if(cup){
                    r.Choose(Setup.Factory(0),new Assists());
                    Require(!r.AwaitingPick,"outside class rejected");
                }
                r.Choose(Selection(i),new Assists());
            }
            Pump(118);
            Require(host.CanStart,"roster ready");
            foreach(var r in rooms){
                for(int i=0;i<rooms.Length;i++){
                    int slot=rooms[i].Slot;
                    var actual=r.Tune(slot);var expected=Selection(i);
                    Require(r.Confirmed(slot)&&actual.car==expected.car,"confirmed chassis");
                    if(garage){
                        Require(actual.SameDesign(expected)&&actual.SameBody(expected)&&actual.gear1==expected.gear1&&
                            actual.Built3S==expected.Built3S&&actual.Team69==expected.Team69&&
                            Math.Abs(new Spec(actual).PP-new Spec(expected).PP)<.01f,"complete setup including 48 decals");
                    }else Require(actual.ecu==0&&actual.Layers==0&&actual.powerCut==0,"factory only");
                }
                Require(r.LargestPacket<=LanRoom.MaxPacket,"bounded datagrams");
            }
            host.Start(now);
            for(int round=0;round<(cup?4:1);round++){
                if(round>0){host.Points[1]=round*20;host.NextRound(now);}
                Pump(85);
                string code=Tracks.Code[host.Course];
                byte[] Load(string suffix)=>File.ReadAllBytes("Assets/Resources/Courses/"+code+suffix+".bytes");
                var road=new Road(Load(""),code,Load("Drain"),Load("Space"));
                var races=new Session[4];
                for(int i=0;i<rooms.Length;i++){
                    var r=rooms[i];
                    Require(r.Racing&&!r.Running&&r.Round==round&&r.Total==8,"round handover");
                    if(cup)Require(r.Course==rules.tracks[round]&&r.Weather==rules.weather[round]&&
                        r.Period==rules.hours[round]&&r.Laps==rules.laps[round]&&r.Points[1]==20*round,"scheduled event");
                    var race=races[i]=new Session(road,r.Tune(r.Slot),r.Aid(r.Slot),free?Discipline.Free:Discipline.Sprint,
                        r.Weather,r.Laps,r.Difficulty,entries:r.Total,period:r.Period,multiplayer:true);
                    race.PlaceDrivers(r);r.Ready(now);
                    Require(race.FreeRun==free&&race.field.Length==8&&race.noContact==noContact,"grid and rules");
                    if(cup)foreach(var e in race.field)Require(rules.Allows(e.car.spec.setup.car),"all AI in class");
                }
                for(int k=0;k<110;k++){
                    for(int j=1;j<4;j++)rooms[j].Submit(new Command{throttle=.8f},false,false,now);
                    Pump(1);
                    if(host.Running){
                        var live=races[0];
                        if(free)live.player.completed=31;
                        live.LanStep(new Command{throttle=.8f});host.Publish(live,0,now);
                    }
                    for(int j=1;j<4;j++)if(rooms[j].Running)rooms[j].Receive(races[j],now);
                }
                for(int i=0;i<rooms.Length;i++){
                    Require(rooms[i].Running&&races[i].time>.2f&&rooms[i].LargestPacket<=1200,"green flag and fresh state");
                    if(free)Require(!races[i].Classified&&races[i].field[rooms[i].Index(0)].completed==31,"unlimited laps");
                }
            }
            Console.WriteLine("Paddock "+mode+" garage="+garage+" noContact="+noContact+" passed 4+4; largest "+host.LargestPacket+" B");
        }finally{foreach(var r in rooms)r?.Dispose();}
    }
}
#endif
