#if SIMGT_ONLINE
using System;
using System.Collections.Generic;
using System.Net;
using SimGT;

static partial class Loopback
{
    // Keep the real joins, input echoes, two-part wire snapshots and replay
    // code. Deliver them on a deterministic clock, independent of OS timing.
    sealed class FormationLink : IRoomLink
    {
        const int Port=31220;
        public string Code=>"Local";
        public string Progress=>"Ready";
        public bool Ready=>true;
        public bool RetryJoin()=>false;
        public bool HasPeer(IPEndPoint peer)=>true;
        public void Dispose(){}
        readonly IPEndPoint address;
        readonly List<(double due,IPEndPoint from,byte[] bytes)> queue=new List<(double,IPEndPoint,byte[])>();
        internal FormationLink[] lines;
        internal double now;
        internal bool driving,allSeats;
        internal Action<byte[]> mutate;
        int serial;
        internal FormationLink(int slot)=>address=new IPEndPoint(IPAddress.Loopback,Port+slot);
        public string Pump(double time){now=time;return null;}
        public int Read(byte[] dst,out IPEndPoint from){
            for(int i=0;i<queue.Count;i++){
                var item=queue[i];
                if(item.due>now+1e-6)continue;
                queue.RemoveAt(i);from=item.from;item.bytes.CopyTo(dst,0);return item.bytes.Length;
            }
            from=null;return -1;
        }
        public void Send(IPEndPoint peer,byte[] src,int size){
            double delay=driving?.05:0;
            if(driving&&(allSeats||peer.Port==Port+1||address.Port==Port+1)){
                int seat=Math.Max(peer.Port,address.Port)-Port;
                if(allSeats)delay=seat==1?.05:seat==2?.093:.153;
                int k=++serial;
                if(k%29==5)return;
                if(k%17==3)delay+=.05;
                if(k%7==2)delay+=.0167;
                delay+=(allSeats&&seat>1?.039:.014)*Math.Sin(1.758*k);
            }
            var bytes=new byte[size];Array.Copy(src,bytes,size);
            mutate?.Invoke(bytes);
            lines[peer.Port-Port].queue.Add((now+delay,address,bytes));
        }
    }
    static void Formation(Road road){
        foreach(int hz in new[]{60,120,90})Formation(road,hz,"steady");
        Formation(road,60,"launch");Formation(road,60,"brake");
    }
    static void Formation(Road road,int hz,string phase){
        using var host=new LanRoom();using var guest=new LanRoom();using var peer=new LanRoom();
        var rooms=new[]{host,guest,peer};
        var links=new[]{new FormationLink(0),new FormationLink(1),new FormationLink(2)};
        double now=0;
        void Require(bool ok,string message){
            if(!ok)throw new Exception($"Formation {phase} {hz} Hz {now:F3}s {message}");
        }
        void Poll(){
            foreach(var link in links)link.now=now;
            foreach(var room in rooms)room.Poll(now);
        }
        for(int i=0;i<3;i++){
            links[i].lines=links;
            rooms[i].Open(i==0?null:"127.0.0.1",31220,Tracks.Count,3,1,Sky.Day,DayPart.Noon,
                "Seat"+i,Setup.Factory(5),new Assists(),now,2,2,links[i]);
        }
        for(int i=0;i<30&&(!host.CanStart||host.Count<3||!peer.Connected||!guest.Connected);i++){now+=.016;Poll();}
        Require(host.CanStart&&host.Count==3&&guest.Connected,"join");
        host.Start(now);
        for(int i=0;i<60&&(!guest.Racing||!peer.Racing);i++){now+=.016;Poll();}
        Require(guest.Racing&&guest.Total==5&&guest.Slot==1,"grid");
        Session Enter(LanRoom r){
            var s=new Session(road,r.Tune(r.Slot),r.Aid(r.Slot),Discipline.Sprint,Sky.Day,1,2,entries:r.Total);
            s.PlaceDrivers(r);r.Ready(now);return s;
        }
        var live=Enter(host);var view=Enter(guest);peer.Ready(now);
        var own=live.field[guest.Slot].car;
        own.Reset(100,0,phase=="launch"?0:45);
        foreach(var e in live.field){e.started=true;e.cooldown=0;}
        // Host alongside, another player ahead and AI in both near and
        // intermediate ranges. The true gaps have zero longitudinal rate.
        float[] gaps={0,0,11,27,82};
        var start=own.position;var f=own.Forward;
        void Line(){
            for(int k=0;k<5;k++){
                if(k==guest.Slot)continue;
                var v=live.field[k].car;
                v.yaw=own.yaw;v.yawRate=own.yawRate;v.velocity=own.velocity;
                v.position=own.Mid+f*gaps[k]+f.Right*(k==0?3.9f:k==3?8:0)-v.Forward*v.bodyCenter;
                v.s=road.Project(v.position,own.s+gaps[k],out v.d,out v.current);
                v.height=v.current.Elevation(v.d);
            }
        }
        Line();
        for(int j=0;j<30;j++){
            now+=1d/60;Poll();guest.Submit(default,false,false,now);peer.Submit(default,false,false,now);
            host.Publish(live,.1f,now);if(guest.Running)guest.Receive(view,now,default,1/60f);
        }
        Require(host.Running&&guest.Running,"start");
        foreach(var w in links)w.driving=true;
        var squares=new double[5];var prior=new float[5];
        int samples=0;
        double acc=0,seconds=0;
        for(int frame=0;seconds<7;frame++){
            float dt=hz==90?(frame%3==0?1f/120:frame%3==1?1f/72:1f/90):1f/hz;
            seconds+=dt;now+=dt;Poll();
            var cmd=phase=="launch"?new Command{throttle=1,directThrottle=true}:phase=="brake"&&seconds>2.7?
                new Command{brake=1,directBrake=true}:default;
            guest.Submit(cmd,false,false,now);peer.Submit(default,false,false,now);
            acc+=dt;
            while(acc>=SMath.Step){
                live.ticks++;live.time=live.ticks*SMath.Step;
                var input=host.Remote(guest.Slot,live);
                own.Wetness(Sky.Day,live.time);own.Tick(input);
                if(phase=="steady"){
                    own.position=start+f*(45*live.time);own.velocity=f*45;
                    own.yaw=f.Angle;own.yawRate=0;own.vf=45;own.vr=0;
                    own.s=road.Project(own.position,own.s,out own.d,out own.current);
                }
                acc-=SMath.Step;
            }
            Line();host.Publish(live,0,now);guest.Receive(view,now,cmd,dt);
            Require(!guest.WaitingForHost&&guest.Active&&host.Active,"connection");
            var centre=view.player.car.Mid+guest.prediction.Offset;
            // Measure from rest on launch. Let the synthetic 45 m/s rolling
            // starts acquire a clock before measuring cruising and braking.
            bool measuring=phase=="launch"||seconds>2;
            if(measuring)samples++;
            for(int i=1;i<5;i++){
                int k=guest.Index(i);
                float gap=(view.field[i].car.Mid-centre).Dot(f)-gaps[k];
                float speed=(gap-prior[k])/dt;prior[k]=gap;
                if(!measuring)continue;
                squares[k]+=speed*speed;
                if(k!=4)Require(Math.Abs(gap)<.45f,$"slot {k} longitudinal drift {gap:F3} m");
            }
        }
        for(int k=0;k<5;k++){
            if(k==guest.Slot)continue;
            double rms=Math.Sqrt(squares[k]/samples);
            double limit=k==4?(phase=="steady"?.25:1.2):phase=="brake"?.45:.12;
            Require(rms<limit,$"slot {k} relative speed RMS {rms:F3} m/s");
        }
        Console.WriteLine($"Formation {phase} {(hz==90?"variable":hz+" Hz")} relative speed RMS {Math.Sqrt(squares[0]/samples):F3} m/s");
        if(phase!="steady")return;
        var reset=live.field[3];live.Reposition(reset);
        var other=view.field[3];
        for(int frame=0;frame<30&&other.invalid!=Invalid.Reset;frame++){
            now+=1d/60;Poll();live.ticks+=4;live.time=live.ticks*SMath.Step;
            guest.Submit(default,false,false,now);peer.Submit(default,false,false,now);
            host.Publish(live,0,now);guest.Receive(view,now,default,1/60f);
        }
        Require(other.invalid==Invalid.Reset&&(other.car.Mid-reset.car.Mid).Length<.05f,"recovery slid across track");
    }
}
#endif
