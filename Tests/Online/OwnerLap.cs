#if SIMGT_ONLINE
using System;
using System.IO;
using SimGT;

static partial class Loopback
{
    static void OwnerLaps(){
        byte[] Read(string suffix)=>File.ReadAllBytes("Assets/Resources/Courses/TC"+suffix+".bytes");
        var road=new Road(Read(""),"TC",Read("Drain"),Read("Space"));
        foreach(bool variable in new[]{false,true}){
            OwnerLap(road,1,60,Sky.Day,false,variable);
            OwnerLap(road,2,120,Sky.Day,true,variable);
            OwnerLap(road,3,144,Sky.Rain,true,variable);
        }
    }

    // Run an independent local Session from the same starting box, including
    // the grid pedals. Never seed it with a moving or corrected network car.
    // The other drivers stay on the grid to isolate network effects from
    // slipstream and contact. Both runs receive the same raw controller data.
    static void OwnerLap(Road road,int seat,int hz,Sky sky,bool hot,bool variable){
        var rooms=new LanRoom[4];var links=new FormationLink[4];
        double now=0;float dt=1f/hz;
        int id=seat==1?5:Array.FindIndex(Model.All,v=>v.file==(seat==2?"Porsche963":"Ferrari499P"));
        void Pump(){
            now+=dt;
            foreach(var l in links)l.now=now;
            foreach(var room in rooms)room.Poll(now);
        }
        for(int i=0;i<4;i++){
            var link=links[i]=new FormationLink(i){lines=links};
            var r=rooms[i]=new LanRoom();
            r.Open(i==0?null:"127.0.0.1",31220,Tracks.Count,0,2,sky,DayPart.Noon,"Seat"+i,
                Setup.Factory(i==seat?id:5),Instructor.Controls,now,route:link,noContact:true);
        }
        var host=rooms[0];var guest=rooms[seat];
        for(int j=0;j<hz;j++)Pump();
        host.Start(now);for(int j=0;j<hz;j++)Pump();
        Session Enter(LanRoom r){
            var s=new Session(road,r.Tune(r.Slot),r.Aid(r.Slot),Discipline.Sprint,sky,2,2,entries:4,multiplayer:true);
            s.PlaceDrivers(r);return s;
        }
        var live=Enter(host);var view=Enter(guest);
        var solo=new Session(road,guest.Tune(seat),guest.Aid(seat),Discipline.Sprint,sky,2,2,entries:1);
        var own=view.player.car;var offline=solo.player.car;
        offline.Reset(own.s,own.d);solo.player.started=view.player.started;offline.aids.slowing=offline.aids.corner=0;
        var idle=new Command{handbrake=1};
        foreach(var r in rooms)r.Ready(now);
        foreach(var l in links)l.driving=l.allSeats=true;
        var cmd=hot?new Command{throttle=1,directThrottle=true}:default;
        void Submit(){
            for(int i=1;i<4;i++)rooms[i].Submit(i==seat?cmd:idle,false,false,now);
        }
        for(int j=0;j<2*hz;j++){
            Pump();Submit();
            if(host.Running){live.LanStage(idle,dt);host.Publish(live,.1f,now);}
            if(guest.Running){guest.Receive(view,now,cmd,dt);KeyboardDrive.Stage(offline,cmd,dt);}
        }
        float lateral=0,longitudinal=0,heading=0,speed=0,render=0;
        double acc=0,local=0;int frames=0,sensed=0;
        var prediction=guest.prediction;
        prediction.SampleControls=()=>sensed++;
        V2 previous=offline.Mid;
        double hostAt=now;
        void HostFrame(double elapsed,double at){
            acc+=elapsed;
            while(acc>=SMath.Step){live.LanStep(idle);acc-=SMath.Step;}
            host.Publish(live,0,at);
        }
        for(int j=0;j<160*hz;j++){
            if(variable){
                // Keep the host on its own 60 Hz clock while the guest
                // frame time varies, including a single 115 ms hitch.
                dt=j==4*hz?.115f:(1f+.34f*(float)Math.Sin(2.17*j))/hz;
                now+=dt;
                while(hostAt+1d/60<=now){
                    hostAt+=1d/60;
                    foreach(var l in links)l.now=hostAt;
                    host.Poll(hostAt);
                    HostFrame(1d/60,hostAt);
                }
                foreach(var l in links)l.now=now;
                for(int i=1;i<4;i++)rooms[i].Poll(now);
            }else Pump();
            if(frames>0){
                // Invert the wheel response so the route driver can supply
                // controller inputs without enabling the AI physics path.
                cmd=solo.player.ai.Race(dt,solo.player,solo.field,true);
                float rack=cmd.steer,r=rack;
                for(int n=0;n<4;n++)r-=(r*(.63f+.37f*r*r)-rack)/(.63f+1.11f*r*r);
                cmd.steer=r;cmd.autoDriver=false;cmd.directBrake=cmd.directThrottle=true;
            }
            Submit();
            if(!variable)HostFrame(dt,now);
            if(guest.Receive(view,now,cmd,dt)>0){KeyboardDrive.Stage(offline,cmd,dt);continue;}
            if(guest.WaitingForHost||!guest.Running)throw new Exception("Owner lap disconnected");
            local+=dt;
            while(local>=SMath.Step){
                previous=offline.Mid;solo.StepOnce(cmd);local-=SMath.Step;
            }
            var gap=own.Mid-offline.Mid;
            lateral=Math.Max(lateral,Math.Abs(gap.Dot(offline.Right)));
            longitudinal=Math.Max(longitudinal,Math.Abs(gap.Dot(offline.Forward)));
            heading=Math.Max(heading,Math.Abs(SMath.WrapAngle(own.yaw-offline.yaw)));
            speed=Math.Max(speed,Math.Abs(offline.Speed-own.Speed));
            var expected=previous+(offline.Mid-previous)*(float)(local/SMath.Step);
            render=Math.Max(render,(own.Mid+prediction.Offset-expected).Length);
            frames++;
            if(solo.player.completed==1)break;
        }
        Console.WriteLine($"Owner lap {seat} {own.spec.model.file} {sky} {hz} Hz variable={variable}, {frames} frames, "+
            $"lateral {lateral:F6} m, longitudinal {longitudinal:F6} m, yaw {heading:F6}, speed {speed:F6} m/s, "+
            $"display {render:F6} m, rebases {prediction.Rebases}");
        // The official crossing arrives later. Let the host receive the
        // final inputs without moving the solo finish or the comparison.
        for(int j=0;j<hz/2&&live.field[seat].completed==0;j++){
            Pump();Submit();HostFrame(dt,now);
        }
        if(solo.player.completed!=1||live.field[seat].completed!=1||sensed!=solo.ticks||prediction.MatchedTicks<1000||
            prediction.Rebases!=0||!(lateral<.001f&&longitudinal<.001f&&heading<.0001f&&speed<.001f&&render<.001f))
            throw new Exception($"Owner {seat}, host laps {live.field[seat].completed}, solo {solo.player.completed}, samples {sensed}/{solo.ticks}");
        foreach(var r in rooms)r.Dispose();
    }
}
#endif
