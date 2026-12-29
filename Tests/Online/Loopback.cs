#if SIMGT_ONLINE
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using SimGT;

static partial class Loopback
{
    static void PenaltySnapshots(Road road,LanRoom host){
        var s=new Session(road,Setup.Factory(2),new Assists(),Discipline.Sprint,Sky.Day,5,2,entries:1);
        var e=s.player;
        e.started=true;e.completed=1;e.penalties.recoveries=2;e.penalties.excursions=1;
        using var packet=new MemoryStream();
        using var writer=new BinaryWriter(packet);
        LanSnapshot.Write(writer,s,0,0,0,0,0);
        packet.Position=0;
        using var reader=new BinaryReader(packet);
        var snap=new LanSnapshot();
        if(!snap.Read(reader,1,0,1,0))throw new Exception("penalty packet");
        e.penalties=default;e.completed=0;
        snap.Apply(s,host,snap,1);
        snap.Apply(s,host,snap,1);
        if(e.penalty!=8||e.penalties.excursions!=1||e.penalties.recoveries!=2)
            throw new Exception("host penalties re-applied or missed");
        var p=e.penalties;
        p.Receive(14,3); // ambiguous: two recoveries or three invalid laps
        if(p.other!=6||p.Seconds!=14)throw new Exception("ambiguous penalties");
        p.Receive(17,0);
        if(p.recoveries!=3||p.Seconds!=17)throw new Exception("next host recovery");
        Console.WriteLine("Penalty snapshots: mixed, repeated and ambiguous host deltas passed");
    }
    static void EnergySnapshots(Road road,LanRoom host){
        // Slot 23 on the wire is a fraction for all powertrains.
        for(int id=0;id<Model.All.Length;id++){
            var s=new Session(road,Setup.Factory(id),new Assists(),Discipline.TimeTrial,Sky.Day,1,2);
            var car=s.player.car;
            LanSnapshot Sample(float fraction,int number){
                car.ServiceEnergy(fraction*car.Capacity);
                using var packet=new MemoryStream();
                using var writer=new BinaryWriter(packet);
                LanSnapshot.Write(writer,s,0,0,0,0,0);
                packet.Position=0;
                using var reader=new BinaryReader(packet);
                var snap=new LanSnapshot();
                if(!snap.Read(reader,1,0,number,0))throw new Exception("energy packet "+id);
                return snap;
            }
            var first=Sample(.25f,1);var second=Sample(.75f,2);
            car.ServiceEnergy(0);
            second.Apply(s,host,first,.5f);
            if(Math.Abs(car.Stored-.5f*car.Capacity)>.0001f)throw new Exception("remote energy "+id);
            second.Apply(s,host,first,.5f,predict:true);
            if(Math.Abs(car.Stored-.75f*car.Capacity)>.0001f)throw new Exception("owner energy "+id);
        }
        Console.WriteLine($"Energy snapshots: {Model.All.Length} cars, interpolated and owner values passed");
    }
    static void Main(){
        NetworkChecks();
        int checks=0;
        void Check(bool b,string label){
            if(!b)throw new Exception(label);
            checks++;
        }
        byte[] Data(string suffix)=>File.ReadAllBytes("Assets/Resources/Courses/FJ"+suffix+".bytes");
        var road=new Road(Data(""),"FJ",Data("Drain"),Data("Space"));
        ContactRules(road);
        Formation(road);
        foreach(int hz in new[]{60,120,144})LocalDrive(road,hz);
        OwnerLaps();
        var r=new LanRoom[5];
        for(int i=0;i<5;i++)r[i]=new LanRoom();
        int port=0;
        using(var test=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))
            port=((IPEndPoint)test.Client.LocalEndPoint).Port;
        double now=0;
        void Join(int i){
            var t=Setup.Factory(i);t.paint=i;t.enamel=202610+i;
            r[i].Open(i==0?null:"127.0.0.1",port,4,2,1,Sky.Day,DayPart.Noon,"测试<"+i+">",t,new Assists(),now);
        }
        void Pump(int n=1){
            for(int i=0;i<n;i++){
                now+=1d/120;
                foreach(var room in r)room.Poll(now);
            }
        }
        try{
            var host=r[0];
            for(int i=0;i<4;i++)Join(i);
            EnergySnapshots(road,host);
            PenaltySnapshots(road,host);
            for(int j=0;j<1000&&(!r[1].Connected||!r[2].Connected||!r[3].Connected);j++)Pump();
            Check(host.Count==4&&host.CanStart,"join "+host.Count);
            Check(now<.15,"simultaneous handshake should not need a retry");
            Console.WriteLine("All 4 joined at "+now);
            Join(4);Pump(5);Check(!r[4].Active,"full");
            using(var bad=new UdpClient()){
                var endpoint=new IPEndPoint(IPAddress.Loopback,port);
                foreach(int size in new[]{0,2,16,27,1199,1201,2000}){
                    var bytes=new byte[size];bad.Send(bytes,size,endpoint);
                }
                Pump(5);Check(host.Active&&host.Count==4,"malformed packets");
            }
            host.Start(now);Pump(30);
            var sessions=new Session[4];
            for(int i=0;i<4;i++){
                var room=r[i];
                Check(room.Slot>=0&&room.Racing&&room.Count==4&&room.Course==2&&room.Laps==1,"race roster "+i);
                Check(room.Car(room.Slot)==i&&room.Name(room.Slot)=="测试"+i,"name/slot");
                sessions[i]=new Session(road,room.Tune(room.Slot),new Assists(),Discipline.Sprint,Sky.Day,1,2,entries:4,driverName:room.Name(room.Slot));
                sessions[i].PlaceDrivers(room);
                room.Ready(now);
                Check(sessions[i].player.car.spec.setup.paint==i,"local paint");
                if(i>0)Check(!host.Running,"wait for ready");
            }
            var live=sessions[0];
            for(int frame=0;frame<720;frame++){
                for(int k=1;k<4;k++){
                    r[k].Submit(new Command{throttle=k/3f,directThrottle=true,steer=k==1?.1f:0,analog=true},k==1,false,now);
                }
                Pump();
                if(!host.Running)continue;
                if(frame<120)live.LanStage(default,1/120f);
                else for(int j=0;j<2;j++)live.LanStep(new Command{throttle=1});
                host.Publish(live,Math.Max(0,1-frame/120f),now);
                for(int i=1;i<4;i++){
                    if(!r[i].Running)continue;
                    var client=sessions[i];
                    r[i].Receive(client,now);
                    for(int j=0;j<4;j++){
                        var peer=live.field[r[i].Index(j)];var remote=client.field[j];
                        Check(remote.car.spec.setup.car==peer.car.spec.setup.car&&remote.car.spec.setup.paint==peer.car.spec.setup.paint,"model");
                        Check(Math.Abs(remote.car.s-peer.car.s)<4,"smooth "+frame+" / "+i+" / "+j);
                    }
                }
            }
            Check(host.Running&&live.ticks>1000,"live ticks");
            for(int i=1;i<4;i++){
                var remote=live.field[r[i].Slot];
                Check(remote.car.Speed>1&&Math.Abs(remote.car.requestedThrottle-i/3f)<.005f,"authority "+i);
                Console.WriteLine($"seat {r[i].Slot} {remote.car.spec.model.file} {remote.car.Kmh:F1} km/h");
            }
            int dropped=r[3].Slot;r[3].Close("");Pump(4);live.LanStep(default);
            Check(host.Gone(dropped)&&live.field[dropped].done,"disconnect");
            Check(live.field[dropped].car.Speed==0&&live.field[dropped].car.position.x>20000,"retired off track");
            // Hold the recovery request across two inputs. The host's next
            // published snapshot will also contain a finish-line charge.
            for(int j=0;j<2;j++){r[1].Submit(default,false,true,now);Pump(3);live.LanStep(default);}
            var penalised=live.field[r[1].Slot];
            Check(penalised.penalty==3,"one remote recovery");
            penalised.wide=true;
            foreach(var e in live.field){
                if(e.done)continue;
                e.car.Reset(road.length-.01f,e.id*2-3,21);e.sector=2;e.started=true;e.lapStart=0;
            }
            for(int j=0;j<20;j++)live.LanStep(default);
            Check(live.Classified&&live.Finishers==4,"finish");
            Pump(5);host.Publish(live,0,now);Pump(5);
            for(int i=1;i<3;i++){
                r[i].Receive(sessions[i],now);
                Check(sessions[i].Classified&&sessions[i].player.rank==live.field[r[i].Slot].rank,"results");
                Check(sessions[i].field[r[i].Index(dropped)].rank==4,"DNF behind finishers");
                var result=sessions[i].field[r[i].Index(r[1].Slot)];
                Check(result.penalty==5&&result.penalties.recoveries==1&&result.penalties.excursions==1&&
                    result.finish==penalised.finish,"official charges on owner and observer");
            }
            host.Close("");Pump(3);Check(!r[1].Active&&!r[2].Active,"host leave");
            Console.WriteLine("LAN "+checks+" checks passed");
        }finally{foreach(var room in r)room.Dispose();}
        RuleChecks(port);
        Paddock(port,RoomEvent.Sprint,false);
        Paddock(port,RoomEvent.Free,true);
        Paddock(port,RoomEvent.Championship,true);
        Paddock(port,RoomEvent.Free,false,true);
        Paddock(port,RoomEvent.Championship,true,true);
        FullLap(port);
        FullLap(port,4);
        FullLap(port,4,true);
        Impairment(port);
        Impairment(port,false,true,uphill:true);
        foreach(bool hit in new[]{false,true})
            foreach(bool jitter in new[]{false,true})Impairment(port,hit,jitter);
    }
}
#endif
