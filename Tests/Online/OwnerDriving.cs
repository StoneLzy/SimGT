#if SIMGT_ONLINE
using System;
using SimGT;

static partial class Loopback
{
    // Run three owners on the same straight with independent jitter, loss
    // and reordering. The only difference from the solo car is the network.
    // Include short taps that fall entirely between two outgoing datagrams.
    static void LocalDrive(Road road,int hz){
        var rooms=new LanRoom[4];var links=new FormationLink[4];var live=new Session[4];
        var prior=new V2[4];var speed=new V2[4];var peak=new float[4];var straight=new float[4];var maxOffset=new float[4];
        var inputs=new Command[4];var solo=new Vehicle[4];var error=new float[4];var yaw=new float[4];var hostErr=new float[4];
        double now=0;var localClock=new double[4];
        void Poll(){foreach(var l in links)l.now=now;foreach(var r in rooms)r.Poll(now);}
        float dt=1f/hz;double lag=0;int stride=240/hz;
        int[] ids={5,5,5,5};
        if(hz>120){ids[2]=Array.FindIndex(Model.All,x=>x.file=="Porsche963");ids[3]=Array.FindIndex(Model.All,x=>x.file=="Ferrari499P");}
        for(int i=0;i<4;i++){
            var l=links[i]=new FormationLink(i);l.lines=links;
            var room=rooms[i]=new LanRoom();
            room.Open(i==0?null:"127.0.0.1",31220,Tracks.Count,3,1,Sky.Day,DayPart.Noon,"Seat"+i,Setup.Factory(ids[i]),new Assists(),now,route:l,noContact:true);
        }
        var host=rooms[0];
        for(int j=0;j<30;j++){now+=dt;Poll();}
        host.Start(now);
        for(int j=0;j<60;j++){now+=dt;Poll();}
        for(int i=0;i<4;i++){
            var r=rooms[i];if(!r.Racing||r.Slot!=i)throw new Exception("driver "+i);
            var s=new Session(road,r.Tune(i),r.Aid(i),Discipline.Sprint,Sky.Day,1,2,entries:4);
            live[i]=s;s.PlaceDrivers(r);r.Ready(now);
            foreach(var e in s.field){e.started=true;e.car.Reset(100,0,38);}
        }
        var session=live[0];
        for(int j=0;j<hz;j++){
            now+=dt;Poll();
            for(int i=1;i<4;i++)rooms[i].Submit(default,false,false,now);
            host.Publish(session,.1f,now);
            for(int i=1;i<4;i++)if(rooms[i].Running)rooms[i].Receive(live[i],now,default,dt);
        }
        foreach(var l in links)l.driving=l.allSeats=true;
        int frames=hz*8;
        for(int j=0;j<frames;j++){
            now+=dt;Poll();
            for(int i=1;i<4;i++){
                int a=j-hz*3, b=j-hz*5;
                var c=new Command{analog=true,directThrottle=true,throttle=.28f};
                if(hz==144&&i==1){c.analog=c.directThrottle=false;c.keyboard=true;}
                if(a>=0&&a<stride+1)c.steer=.11357f;
                if(a>=hz/5&&a<hz/5+stride+1)c.steer=-.11357f;
                if(a==hz/2+1)c.steer=.27f;
                if(a==hz/2+5)c.steer=-.27f;
                if(b>=0&&b<hz/2)c.steer=(float)Math.Sin(4*Math.PI*b/hz)*.0573f;
                if(hz==144&&a>0&&a<hz)c.throttle=.28f+.11f*(float)Math.Sin(.13f*a);
                if(hz==144&&b>hz&&b<hz*1.3f){c.throttle=0;c.brake=.4315f;}
                inputs[i]=c;rooms[i].Submit(c,false,false,now);
            }
            lag+=dt;
            while(lag>=SMath.Step){
                lag-=SMath.Step;
                session.ticks++;session.time=session.ticks*SMath.Step;
                for(int i=1;i<4;i++){
                    var car=session.field[i].car;var c=host.Remote(i,session);car.Wetness(Sky.Day,session.time);car.Tick(c);
                }
            }
            host.Publish(session,0,now);
            for(int i=1;i<4;i++){
                var room=rooms[i];
                if(room.Receive(live[i],now,inputs[i],dt)<=0)localClock[i]+=dt;
                while(localClock[i]>=SMath.Step){
                    localClock[i]-=SMath.Step;
                    if(solo[i]!=null){solo[i].Wetness(Sky.Day,session.time);solo[i].Tick(inputs[i]);}
                }
                if(room.WaitingForHost||!room.Active)throw new Exception("link");
                var own=live[i].player.car;
                var at=own.position+room.prediction.Offset;
                if(j==hz*2){
                    solo[i]=new Vehicle(road,own.spec.setup,own.aids);
                    solo[i].CopyDrive(own);
                }
                if(j>hz*2){
                    if(Math.Abs(solo[i].steer-own.steer)>.00001f||Math.Abs(solo[i].brake-own.brake)>.00001f||
                        Math.Abs(solo[i].requestedThrottle-own.requestedThrottle)>.00001f)
                        throw new Exception($"Seat {i} input mismatch {hz} Hz, frame {j}");
                    float m=Math.Abs((at-prior[i]-(speed[i]+own.velocity)*(.5f*dt)).Dot(own.Right));
                    float side=Math.Abs(room.prediction.Offset.Dot(own.Right));
                    maxOffset[i]=Math.Max(maxOffset[i],side);peak[i]=Math.Max(peak[i],m);
                    if(j>5.75f*hz||j>3.75f*hz&&j<5*hz)straight[i]=Math.Max(straight[i],m);
                    error[i]=Math.Max(error[i],Math.Abs((solo[i].position-own.position).Dot(own.Right)));
                    yaw[i]=Math.Max(yaw[i],Math.Abs(SMath.WrapAngle(solo[i].yaw-own.yaw)));
                    hostErr[i]=Math.Max(hostErr[i],Math.Abs((session.field[i].car.position-at).Dot(own.Right)));
                }
                prior[i]=at;speed[i]=own.velocity;
            }
        }
        for(int i=1;i<4;i++){
            Console.WriteLine($"Local physics {hz} Hz seat {i} solo lateral {error[i]*1000:F3} mm, visual offset {maxOffset[i]*1000:F3} mm, straight kick {straight[i]*1000:F3} mm, server {hostErr[i]:F3} m");
            if(error[i]>.002f||yaw[i]>.0005f||maxOffset[i]>.003f||peak[i]>.001f||straight[i]>.0005f||
                hostErr[i]>.12f||rooms[i].LargestPacket>LanRoom.MaxPacket||rooms[i].prediction.MatchedTicks<240)
                throw new Exception($"Local drift at {hz} Hz in seat {i}, peak {peak[i]}, yaw {yaw[i]}");
        }
        foreach(var room in rooms)room.Dispose();
    }
}
#endif
