#if SIMGT_ONLINE
using System;
using System.IO;
using static SimGT.SMath;

namespace SimGT
{
    // Only the pedal can move the powertrain while the grid clutch is
    // open. Repeat recent pedal samples so the host can reproduce the
    // driver's exact boost, RPM and AWD pre-charge when the lights go out.
    internal sealed class LanGrid
    {
        const int Window=48,Limit=4096;
        readonly float[] pedal=new float[Window],duration=new float[Window];
        int frames;
        internal void Reset()=>frames=0;
        internal void Stage(Vehicle car,Command c,float dt){
            KeyboardDrive.Stage(car,c,dt);
            if(frames==Limit)return;
            int k=frames++%Window;
            pedal[k]=Sat(c.throttle);
            duration[k]=c.keyboard&&!c.directThrottle?-dt:dt;
        }
        internal void Write(BinaryWriter w,bool include){
            int n=include?frames:0;
            w.Write((ushort)n);
            for(int j=Math.Max(0,n-Window);j<n;j++){
                w.Write(pedal[j%Window]);w.Write(duration[j%Window]);
            }
        }
        internal bool Read(BinaryReader r){
            frames=r.ReadUInt16();
            if(frames>Limit)return false;
            for(int j=Math.Max(0,frames-Window);j<frames;j++){
                float gas=r.ReadSingle(),dt=r.ReadSingle();
                if(!(gas>=0&&gas<=1&&Math.Abs(dt)<=.25f))return false;
                pedal[j%Window]=gas;duration[j%Window]=dt;
            }
            return true;
        }
        internal int Apply(Vehicle car,int start,ref float elapsed){
            if(start<0||start<frames-Window||start>frames)return -1;
            for(int j=start;j<frames;j++){
                float dt=duration[j%Window];
                elapsed+=Math.Abs(dt);
                if(elapsed>10)return -1;
                var c=new Command{throttle=pedal[j%Window],keyboard=dt<0};
                KeyboardDrive.Stage(car,c,Math.Abs(dt));
            }
            return frames;
        }
    }

    // Controls are addressed by the driver's 240 Hz tick, never by the
    // arrival time of a UDP packet. Include recent runs, newest first, so
    // even a key press shorter than one network frame reaches the host.
    internal sealed class LanInputs
    {
        internal const int Window=120;
        const int MaxRuns=64, Slots=256;
        static int Flags(Command c)=>(c.up?1:0)|(c.down?2:0)|(c.keyboard?4:0)|
            (c.analog?8:0)|(c.directThrottle?16:0)|(c.directBrake?32:0);
        static bool Same(Command a,Command b)=>a.steer==b.steer&&a.throttle==b.throttle&&
            a.brake==b.brake&&a.handbrake==b.handbrake&&Flags(a)==Flags(b);
        static void Write(BinaryWriter w,Command c){
            w.Write(Clamp(c.steer,-1,1));w.Write(Sat(c.throttle));w.Write(Sat(c.brake));w.Write(Sat(c.handbrake));
            w.Write((byte)Flags(c));
        }
        static bool Read(BinaryReader r,out Command c){
            c=new Command{steer=r.ReadSingle(),throttle=r.ReadSingle(),brake=r.ReadSingle(),handbrake=r.ReadSingle()};
            int f=r.ReadByte();
            c.up=(f&1)!=0;c.down=(f&2)!=0;c.keyboard=(f&4)!=0;c.analog=(f&8)!=0;
            c.directThrottle=(f&16)!=0;c.directBrake=(f&32)!=0;
            return f<64&&c.steer>=-1&&c.steer<=1&&c.throttle>=0&&c.throttle<=1&&
                c.brake>=0&&c.brake<=1&&c.handbrake>=0&&c.handbrake<=1;
        }
        internal static void Send(BinaryWriter w,Command current,LanPrediction local){
            int end=local.Ticks;
            w.Write(end);Write(w,current);
            local.grid.Write(w,end<Window);
            int limit=Math.Max(0,end-Window);
            for(int n=0;n<MaxRuns&&end>limit;n++){
                if(w.BaseStream.Position+18>LanRoom.MaxPacket)break;
                int start=end-1;
                var cmd=local.Input(start);
                while(start>limit&&Same(cmd,local.Input(start-1)))start--;
                w.Write((byte)(end-start));Write(w,cmd);
                end=start;
            }
        }

        readonly Command[] received=new Command[Slots],staged=new Command[Window];
        readonly float[] wake=new float[Slots];
        int first,latest,cursor,checkpoint=-1,gridTicks,lap,stagedFrames;
        float stagedSeconds;
        LanGrid grid=new LanGrid(),nextGrid=new LanGrid();
        bool started,changed;
        Vehicle saved;
        Command held;
        internal int Replayed{get;private set;}
        internal bool Receive(BinaryReader r,out Command c,out bool shifted){
            shifted=false;
            int tick=r.ReadInt32();
            var stream=r.BaseStream;
            if(!Read(r,out c)||tick<latest||tick>240*86400||!nextGrid.Read(r)||
                (stream.Length-stream.Position)%18!=0||(stream.Length-stream.Position)>18*MaxRuns)return false;
            int n=0;
            while(stream.Position<stream.Length){
                int len=r.ReadByte();
                if(len==0||n+len>Math.Min(tick,Window)||!Read(r,out var past))return false;
                for(int j=0;j<len;j++)staged[n++]=past;
            }
            if(n!=Math.Min(tick,Window)&&n<MaxRuns&&stream.Length+18<=LanRoom.MaxPacket)return false;
            if(tick<Window)(grid,nextGrid)=(nextGrid,grid);
            // Validate the entire datagram before publishing any samples.
            // Later packets can fill gaps, never edit committed input.
            first=tick-n>latest?tick-n:Math.Max(first,tick-Slots+1);
            // The live sample is provisional until the sender actually
            // steps it. At high display rates there may be no tick at all.
            shifted=c.up||c.down;
            for(int j=Math.Max(latest,tick-n);j<tick;j++){
                var cmd=staged[tick-1-j];
                received[j%Slots]=cmd;shifted|=cmd.up||cmd.down;
            }
            received[tick%Slots]=c;
            latest=tick;changed=true;
            return true;
        }
        internal void Clear(){
            first=latest=cursor=Replayed=gridTicks=lap=0;
            checkpoint=-1;started=changed=false;held=default;saved=null;
            stagedFrames=0;stagedSeconds=0;grid.Reset();
        }
        internal void Stage(Vehicle car){
            if(car.Speed>=.05f||stagedFrames<0)return;
            if(saved==null){
                saved=new Vehicle(car.road,car.spec.setup,car.aids);
                saved.CopyDrive(car);
            }
            stagedFrames=grid.Apply(saved,stagedFrames,ref stagedSeconds);
        }
        void Barrier()=>checkpoint=-1;
        bool Unchanged(Vehicle car)=>car.contactSerial==saved.contactSerial&&car.wallHits==saved.wallHits;
        bool Valid(Vehicle car)=>checkpoint>=0&&Unchanged(car);
        internal int Acknowledged(Entrant e,out Vehicle state,out int pending){
            var car=e.car;
            if(gridTicks>0&&Unchanged(car)){state=saved;pending=gridTicks;return 0;}
            bool use=Valid(car)&&!e.done&&e.completed==lap;
            state=use?saved:car;
            pending=use?cursor-checkpoint:0;
            return cursor-pending;
        }

        // Only the host speculates across a gap. Keep ONE pre-gap vehicle,
        // and, if the user changed controls during that gap, redo the short
        // span locally. Never run session timing, AI or car contacts twice.
        void Confirm(Session race,Vehicle car){
            if(!Valid(car)||checkpoint<first||cursor-checkpoint>=Window){Barrier();return;}
            if(latest<checkpoint)return;
            int end=Math.Min(cursor,latest);
            bool same=car.paths==null&&(end==cursor||Same(held,received[latest%Slots]));
            for(int j=checkpoint;j<end;j++)if(!Same(received[j%Slots],held)){same=false;break;}
            if(same&&end==cursor){Barrier();return;}
            float air=car.draft;
            if(!same)car.CopyDrive(saved);
            var v=same?saved:car;
            for(int j=checkpoint;j<(same?end:cursor);j++){
                if(j==end)saved.CopyDrive(car);
                v.draft=wake[j%Slots];
                if(j<end)v.paths?.Update(race,j+1);
                v.Wetness(race.sky,(j+1)*Step);
                race.DriveVehicle(v,received[Math.Min(j,latest)%Slots]);
                Replayed++;
            }
            checkpoint=end<cursor?end:-1;
            held=received[latest%Slots];
            if(!same){car.draft=air;car.Wetness(race.sky,race.time);}
        }
        internal Command Next(Session race,Entrant entry,Command current){
            var car=entry.car;
            if(entry.completed!=lap){Barrier();lap=entry.completed;}
            if(race.ticks==1&&car.Speed<.05f){
                Stage(car);
                if(stagedFrames<0)saved.CopyDrive(car);
                gridTicks=1;
            }
            if(gridTicks>0){
                if(stagedFrames>=0&&latest<Window)
                    stagedFrames=grid.Apply(saved,stagedFrames,ref stagedSeconds);
                // The first active packet completes the driver's standing
                // start. Both machines integrate from the same clutch-open
                // state, with exactly one launch for tick zero.
                if(stagedFrames<0||!Unchanged(car)||race.ticks>Window||first>0||latest>Window)gridTicks=0;
                else if(latest==0)gridTicks=race.ticks;
                else{
                    car.CopyDrive(saved);
                    for(int j=0;j<latest;j++){
                        car.paths?.Update(race,j+1);
                        car.Wetness(race.sky,(j+1)*Step);
                        race.DriveVehicle(car,received[j%Slots]);
                    }
                    gridTicks=0;
                }
            }
            if(latest==0)return current;
            if(changed){
                if(!started||cursor<first||Math.Abs(cursor-latest)>Window){
                    // Acquire an origin once after the grid, or after a long
                    // interruption. A client tick never advances race.time.
                    Barrier();cursor=latest;started=true;
                }
                if(checkpoint>=0)Confirm(race,car);
                changed=false;
            }
            if(car.paths!=null){
                // Advance the driver's water film exactly once per confirmed
                // pass. Speculative ticks only read it until confirmed.
                if(cursor<latest)car.paths.Update(race,cursor+1);
                car.Wetness(race.sky,(cursor+1)*Step);
            }
            if(cursor<latest)return received[cursor++%Slots];
            if(!Valid(car)||cursor-checkpoint>=Window){
                saved??=new Vehicle(car.road,car.spec.setup,car.aids);
                saved.CopyDrive(car);checkpoint=cursor;held=current;
            }
            wake[cursor++%Slots]=car.draft;
            return held;
        }
    }

    public sealed partial class Vehicle
    {
        internal int contactSerial;

        // Same car, same setup. Preserve the integrator's full precision,
        // including fuel, rotor heat and driver aids that are absent from
        // the compressed telemetry. No heap allocations in a rollback.
        internal void CopyDrive(Vehicle v){
            position=v.position;velocity=v.velocity;yaw=v.yaw;yawRate=v.yawRate;
            height=v.height;heave=v.heave;roll=v.roll;rollRate=v.rollRate;pitch=v.pitch;pitchRate=v.pitchRate;
            s=v.s;d=v.d;vf=v.vf;vr=v.vr;lateralG=v.lateralG;longitudinalG=v.longitudinalG;
            steer=v.steer;throttle=v.throttle;brake=v.brake;handbrake=v.handbrake;displayedRack=v.displayedRack;
            stopLight=v.stopLight;impact=v.impact;rpm=v.rpm;shift=v.shift;clutch=v.clutch;boost=v.boost;
            rain=v.rain;flood=v.flood;draft=v.draft;wearRate=v.wearRate;litres=v.litres;
            distance=v.distance;topSpeed=v.topSpeed;skid=v.skid;rumble=v.rumble;roadNoise=v.roadNoise;
            offTime=v.offTime;distanceAtFit=v.distanceAtFit;gear=v.gear;outside=v.outside;
            shifts=v.shifts;wallHits=v.wallHits;limiting=v.limiting;tcActive=v.tcActive;
            absActive=v.absActive;espActive=v.espActive;current=v.current;tyre=v.tyre;battery=v.battery;
            shaftTorque=v.shaftTorque;requestedThrottle=v.requestedThrottle;coupling=v.coupling;kers=v.kers;
            airborne=v.airborne;lastWall=v.lastWall;tcs=v.tcs;throttleSmooth=v.throttleSmooth;
            brakeSmooth=v.brakeSmooth;reverseDelay=v.reverseDelay;changeLock=v.changeLock;
            angular=v.angular;spinLimiter=v.spinLimiter;roadReaction=v.roadReaction;
            lastUp=v.lastUp;lastDown=v.lastDown;overlap=v.overlap;
            paths=v.paths;contactSerial=v.contactSerial;
            for(int i=0;i<4;i++)wheels[i].CopyDrive(v.wheels[i]);
        }
    }
}
#endif
