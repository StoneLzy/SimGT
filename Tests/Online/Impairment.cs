#if SIMGT_ONLINE
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using SimGT;

static partial class Loopback
{
    // A loopback-only delay line. Use the actual transport and clock but
    // deliver packets with 100 ms round trip, optional loss and reordering.
    static void Impairment(int port, bool? crash=null, bool jitter=true, bool uphill=false){
        int hz=crash.HasValue?60:120;
        int bots=crash.HasValue?0:4;
        using var host=new LanRoom();
        using var guest=new LanRoom();
        using var delay=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        var server=new IPEndPoint(IPAddress.Loopback,port);
        IPEndPoint client=null;
        var queue=new List<(byte[] packet,IPEndPoint to,int due)>();
        int packets=0,dropped=0,frame=0,peak=0,deliveries=0;
        float dt=1f/hz;
        double now=0;
        bool rough=false,loseNextCommand=false;
        void Require(bool b,string why){
            if(!b)throw new Exception($"LAN prediction at {frame} ({now:F3}s): {why}");
        }
        void Pump(){
            for(int k=0;k<48&&delay.Available>0;k++){
                IPEndPoint from=null;
                var wire=delay.Receive(ref from);bool down=from.Equals(server);
                if(!down)client=from;
                if(!down&&loseNextCommand){loseNextCommand=false;continue;}
                peak=Math.Max(peak,wire.Length);
                int transit=hz/20;
                if(rough){
                    packets++;
                    if(packets%29==0){dropped++;continue;}
                    // Delay one segment beyond a subsequent snapshot, and
                    // deliver halves in reverse order when equally delayed.
                    if(packets%17==0)transit+=hz/20;
                    if(packets%7==0)transit+=hz/60;
                }
                queue.Add((wire,down?client:server,frame+transit));
            }
            for(int i=queue.Count-1;i>=0;i--){
                var item=queue[i];if(item.due>frame)continue;
                delay.Send(item.packet,item.packet.Length,item.to);
                queue.RemoveAt(i);deliveries++;
            }
            host.Poll(now);guest.Poll(now);
            now=(double)++frame/hz;
        }
        host.Open(null,port,Tracks.Count,3,1,Sky.Day,DayPart.Noon,"Driver",Setup.Factory(5),new Assists(),now,bots,2);
        guest.Open("127.0.0.1",((IPEndPoint)delay.Client.LocalEndPoint).Port,Tracks.Count,0,5,Sky.Rain,DayPart.Night,
            "Driver",Setup.Factory(55),new Assists(),now);
        for(int i=0;i<300&&!guest.Connected;i++)Pump();
        Require(guest.Connected&&guest.Name(1)=="Driver 2"&&host.CanStart,"host and alias");
        host.Start(now);
        for(int i=0;i<180&&!guest.Racing;i++)Pump();
        Require(guest.Racing&&guest.Total==2+bots&&guest.Course==3&&guest.Bots==bots,"mixed grid");
        string code=uphill?"RB":"FJ";
        byte[] Data(string suffix)=>File.ReadAllBytes("Assets/Resources/Courses/"+code+suffix+".bytes");
        var road=new Road(Data(""),code,Data("Drain"),Data("Space"));
        Session Enter(LanRoom room){
            var race=new Session(road,room.Tune(room.Slot),room.Aid(room.Slot),Discipline.Sprint,room.Weather,1,
                room.Difficulty,entries:room.Total,driverName:room.Name(room.Slot));
            race.PlaceDrivers(room);room.Ready(now);return race;
        }
        var live=Enter(host);var view=Enter(guest);
        bool hit=crash==true;
        var front=live.player.car;var rear=live.field[1].car;
        if(crash.HasValue){
            front.Reset(uphill?100:78,hit?0:-1.9f,hit?23:uphill?45:35);
            rear.Reset(hit?60:uphill?100:78,hit?0:1.9f,uphill?45:35);
            foreach(var e in live.field){e.started=true;e.cooldown=0;}
        }
        for(int i=0;i<160&&!guest.Running;i++){
            guest.Submit(default,false,false,now);Pump();host.Publish(live,.08f,now);
        }
        Require(guest.Running&&host.Running,"ready");
        if(crash.HasValue){
            var remote=view.field[1].car;var own=view.player.car;
            V2 previousMid=default,vel=default;
            int touch=-1,received=-1;float vmax=0,visOverlap=0,deep=0,realOverlap=0,approach=0;int back=0;
            int hold=0;
            float peakY=0,squares=0,lastY=0,previousStep=0;
            int samples=0;
            live.impactObserver=(a,b,speed)=>{approach=Math.Max(speed,approach);};
            for(int i=0;i<240;i++){
                rough=jitter&&i>=18;
                Pump();guest.Submit(default,false,false,now);
                for(int j=0;j<4;j++)live.LanStep(default);
                host.Publish(live,0,now);guest.Receive(view,now,default,dt);
                if(guest.WaitingForHost)hold++;
                if(uphill){
                    var pose=guest.prediction.Surface(0);
                    float stepY=pose.height-lastY;
                    if(i>24){
                        Require(pose.ready,"missing guest road pose");
                        // The second difference removes constant vertical
                        // velocity. A discontinuity remains as a sharp spike.
                        float kick=Math.Abs(stepY-previousStep);
                        peakY=Math.Max(peakY,kick);squares+=kick*kick;samples++;
                        var position=own.position+guest.prediction.Offset;
                        road.Project(position,own.s,out var lateral,out var point);
                        Require(Math.Abs(pose.height-point.Elevation(lateral))<.032f,"floating above apron");
                    }
                    lastY=pose.height;previousStep=stepY;
                }
                if(touch<0&&live.player.contacts>0)touch=i;
                if(received<0&&own.impact>.5f)received=i;
                if(i>=30){
                    V2 movement=remote.Mid-previousMid;
                    float jump=(movement-(vel+remote.velocity)*(.5f*dt)).Length;
                    if(movement.Dot(remote.velocity)<0)back++;
                    vmax=Math.Max(vmax,jump);
                    realOverlap=Math.Max(realOverlap,Contacts.Overlap(front,rear));
                    var physical=own.position;float yaw=own.yaw;
                    own.position+=guest.prediction.Offset;own.yaw+=guest.prediction.Heading;
                    visOverlap=Math.Max(visOverlap,Contacts.Overlap(own,remote));
                    own.position=physical;own.yaw=yaw;
                    deep=Math.Max(deep,guest.prediction.Offset.Length);
                }
                previousMid=remote.Mid;vel=remote.velocity;
            }
            if(uphill){
                float rms=MathF.Sqrt(squares/samples);
                Console.WriteLine($"RB guest uphill 60 Hz: peak={peakY*1000:F2} mm, rms={rms*1000:F2} mm");
                Require(peakY<.004f&&rms<.0008f,"vertical discontinuity under delayed acknowledgements");
            }
            Require(hold==0&&back==0,"frozen or reversing traffic");
            Require(!jitter||dropped>0,"loss injection");
            Require(vmax<(hit?.27f:.08f),"single-frame discontinuity");
            Require(realOverlap<.04f&&visOverlap<.04f,"overlapping bodies");
            if(hit)Require(approach>10&&touch>=0&&received>=touch&&received-touch<=9,"collision confirmation");
            else Require(touch<0&&received<0,"spurious collision");
            Console.WriteLine($"Traffic crash={hit} jitter={jitter} max step error={vmax:F3}m, overlap={visOverlap:F3}m, lag={received-touch} frames, peak local correction={deep:F3}m");
            return;
        }
        var predicted=view.player.car;
        var actual=live.field[guest.Slot].car;
        var throttle=new Command{keyboard=true,throttle=1};
        float largest=0,alignedError=0,delta=0;
        var earlier=new V2[7];
        V2 last=predicted.Mid;
        int applied=-1,ack=-1,brake=-1,hostBrake=-1;
        for(int i=0;i<840;i++){
            rough=i>=55;
            Command command=i<40?default:i<600?throttle:new Command{keyboard=true,brake=1};
            if(i>=100&&i<107)command.steer=.3f;
            Pump();guest.Submit(command,false,false,now);
            for(int n=0;n<2;n++)live.LanStep(throttle);
            host.Publish(live,0,now);
            guest.Receive(view,now,command,dt);
            if(applied<0&&predicted.requestedThrottle>.001f)applied=i;
            if(ack<0&&actual.requestedThrottle>.001f)ack=i;
            if(brake<0&&predicted.brake>.001f)brake=i;
            if(hostBrake<0&&actual.brake>.001f)hostBrake=i;
            if(i==100)Require(predicted.steer>.0001f&&Math.Abs(actual.steer)<.0001f,"waited for steering echo");
            var pose=predicted.Mid+guest.prediction.Offset;
            if(i>15)largest=Math.Max(largest,(pose-last).Length);
            // Compare like-for-like times: a predicted car is one
            // uplink ahead of the host. The relay polls one frame after
            // submission and then holds the input for another six frames.
            delta=(actual.Mid-earlier[i%7]).Length;
            if(i>100&&i<600)alignedError=Math.Max(alignedError,delta);
            earlier[i%7]=pose;
            last=pose;
            Require(host.Active&&guest.Running&&float.IsFinite(predicted.Kmh)&&view.field.Length==6,"connection");
            if(i%60==0)foreach(var e in view.field)Require(e.rank>=1&&e.rank<=6,"partial frame");
        }
        Console.WriteLine($"LAN 100ms RTT: local gas {applied-40}, brake {brake-600} frames, host {ack-40}/{hostBrake-600}; dropped {dropped}/{packets}, matched {guest.prediction.MatchedTicks} predicted ticks, replayed {guest.prediction.Replayed}, peak {peak} B, largest move {largest:F3} m, aligned max {alignedError:F3} m, aligned final {delta:F3} m");
        Require(applied==40&&brake==600&&ack>=46&&hostBrake>=606,"input latency");
        Require(peak<=1200&&dropped>20&&deliveries>200&&guest.prediction.MatchedTicks>500&&guest.prediction.Replayed>0,"network coverage");
        Require(largest<.65f&&alignedError<.4f&&delta<.75f,"unbounded reconciliation");
        // Drop the only packet sent with a shift and recovery held. Later
        // releases should deliver both events once, even with reordered UDP.
        rough=false;
        int shifts=0,prior=live.field[guest.Slot].resets;
        for(int i=0;i<80;i++){
            Pump();
            bool held=i==20;
            if(held)loseNextCommand=true;
            guest.Submit(new Command{up=held},i>=20,held,now);
            var input=host.Remote(guest.Slot,live);
            if(input.up)shifts++;
            host.Publish(live,0,now);
            guest.Receive(view,now,default,dt);
        }
        Require(!loseNextCommand&&shifts==1&&live.field[guest.Slot].resets==prior+1&&live.field[guest.Slot].lowBeam,
            "lost, repeated or unacknowledged button edge");
        // With no snapshots the car must not continue driving indefinitely.
        for(int i=0;i<60;i++){
            Pump();guest.Submit(throttle,true,false,now);guest.Receive(view,now,throttle,dt);
        }
        var stopped=predicted.position;
        Require(guest.WaitingForHost,"did not notice stalled host");
        for(int i=0;i<24;i++){
            Pump();guest.Submit(throttle,true,false,now);guest.Receive(view,now,throttle,dt);
        }
        Require((stopped-predicted.position).Sq==0,"predicted through a prolonged outage");
        for(int i=0;i<40;i++){
            Pump();guest.Submit(default,true,false,now);host.Publish(live,0,now);guest.Receive(view,now,default,dt);
        }
        Require(!guest.WaitingForHost&&guest.Running,"failed to resume");
        Console.WriteLine("LAN missed shift, recovery, lights and interrupted host passed");
    }
}
#endif
