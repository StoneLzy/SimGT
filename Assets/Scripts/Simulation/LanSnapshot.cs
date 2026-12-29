#if SIMGT_ONLINE
using System;
using System.IO;
using static SimGT.SMath;

namespace SimGT
{
    // Four cars per datagram. The driver gets full wheel telemetry and a
    // resumable powertrain and suspension state. Other cars only need
    // render precision for wheel motion. Both packets stay below 1200 B.
    // Never forward transforms or timing claims from an input client.
    internal sealed class LanSnapshot
    {
        internal const int Segment=4;
        const int Values=65,Capacity=LanRoom.Seats+LanRoom.MaxBots;
        readonly int[] laps=new int[Capacity];
        readonly float[] dynamics=new float[Vehicle.ResumeSize];
        int groups;
        internal int serial,ack,pending,contact;
        internal void Clear(){serial=groups=0;arrived=time=countdown=0;}
        internal void Restore(Vehicle v)=>v.ResumeDrive(dynamics);
        readonly float[,] frames=new float[Capacity,Values];
        readonly int[] bits=new int[Capacity];
        internal LanTraffic.Pose Pose(int k)=>new LanTraffic.Pose{
            position=new V2(frames[k,2],frames[k,3]),velocity=new V2(frames[k,4],frames[k,5]),
            yaw=frames[k,7],omega=frames[k,32]
        };
        internal double arrived;
        internal float countdown,time;
        internal int gone;
        static short Pack(float value,float factor)=>(short)Math.Round(Clamp(value*factor,-32767,32767));
        static byte PackUnit(float value)=>(byte)Math.Round(Sat(value)*255);
        internal static void Write(BinaryWriter w,Session session,float lead,int gone,int owner,int ack,int first,
            Vehicle confirmed=null,int pending=0){
            // A day fits in 25 tick bits. The high seven record how far
            // the confirmed owner state trails the rest of the field.
            w.Write((byte)first);w.Write((uint)ack|((uint)pending<<25));
            w.Write(unchecked((byte)session.field[owner].car.contactSerial));
            w.Write(lead);w.Write(session.time);w.Write((byte)gone);
            for(int i=first;i<Math.Min(first+Segment,session.field.Length);i++){
                var e=session.field[i];
                var v=i==owner&&confirmed!=null?confirmed:e.car;
                int flags=(e.rank-1)|((e.completed&15)<<3)|(v.gear<<7)|(e.started?1<<11:0)|(e.done?1<<12:0)|
                    (e.lowBeam?1<<13:0)|(v.absActive?1<<14:0)|(v.tcActive?1<<15:0)|(v.espActive?1<<16:0)|
                    (e.lastSector<<17)|(e.splitValid?1<<19:0)|((int)e.invalid<<20)|((int)v.tyre<<23);
                // Five spare bits. 1..5 warn before rescue, 6..31 show
                // the host's collision grace period in tenths of a second.
                int recovery=e.ReturnSeconds>0?e.ReturnSeconds:e.cooldown>0?
                    5+Math.Min(26,(int)Math.Ceiling(e.cooldown*10)):0;
                w.Write(flags|(recovery<<27));
                // A free session can exceed the four-bit sprint lap count.
                w.Write((byte)(Math.Min(4095,e.completed)>>4));
                w.Write(v.s);w.Write(v.d);w.Write(v.position.x);w.Write(v.position.z);
                w.Write(v.velocity.x);w.Write(v.velocity.z);w.Write(v.height);w.Write(v.yaw);
                w.Write(v.roll);w.Write(v.pitch);w.Write(v.steer);w.Write(v.displayedRack);
                w.Write(v.rpm);w.Write(v.throttle);w.Write(v.requestedThrottle);w.Write(Math.Max(v.brake,v.handbrake));
                w.Write(v.stopLight);w.Write(v.skid);w.Write(v.rumble);w.Write(v.roadNoise);
                w.Write(v.lateralG);w.Write(v.longitudinalG);w.Write(v.boost);w.Write(v.Remaining);
                w.Write(e.lampTravel);w.Write(e.lapStart);w.Write(e.last);w.Write(e.finish);
                w.Write(e.penalty);w.Write(e.best);w.Write(e.lastSplit);w.Write(e.lastSplitAt);
                w.Write(v.yawRate);
                foreach(var tyre in v.wheels){
                    w.Write(tyre.y);
                    if(i==owner){
                        w.Write(tyre.angle);w.Write(tyre.omega);w.Write(tyre.steer);
                        w.Write(tyre.travel);w.Write(tyre.water);w.Write(tyre.temperature);w.Write(tyre.wear);
                    }else{
                        w.Write(Pack(WrapAngle(tyre.angle),10000));w.Write(Pack(tyre.omega,32));
                        w.Write(Pack(tyre.steer,8192));w.Write(Pack(tyre.travel,16384));
                        w.Write(PackUnit(tyre.water));w.Write(PackUnit((tyre.temperature+20)/255));w.Write(PackUnit(tyre.wear));
                    }
                }
                if(i==owner)v.WriteDrive(w);
            }
        }
        internal bool Read(BinaryReader r,int n,int owner,int number,double now){
            int first=r.ReadByte();
            uint stamp=r.ReadUInt32();
            int received=(int)(stamp&0x1ffffff),behind=(int)(stamp>>25),eventID=r.ReadByte();
            float lead=r.ReadSingle(),clock=r.ReadSingle();int retired=r.ReadByte();
            if(first%Segment!=0||first>=n||behind>LanInputs.Window||received>240*86400||
               !(lead>=0&&lead<=10&&clock>=0&&clock<=86400))return false;
            if(number<serial)return false;
            if(number!=serial){
                serial=number;groups=0;ack=received;pending=behind;contact=eventID;countdown=lead;time=clock;gone=retired;
            }else if(ack!=received||pending!=behind||contact!=eventID||time!=clock||lead!=countdown||gone!=retired)return false;
            int part=1<<(first/Segment);
            if((groups&part)!=0)return false;
            for(int i=first;i<Math.Min(first+Segment,n);i++){
                int b=bits[i]=r.ReadInt32();
                laps[i]=(r.ReadByte()<<4)|((b>>3)&15);
                if((b&7)>=n||((b>>23)&15)>=Compound.All.Length||
                   ((b>>20)&7)>5||((b>>7)&15)>12)return false;
                for(int j=0;j<(i==owner?Values:33);j++){
                    float x=r.ReadSingle();
                    if(!(Math.Abs(x)<1000000))return false;
                    frames[i,j]=x;
                }
                if(i==owner){
                    for(int j=0;j<dynamics.Length;j++){
                        float x=r.ReadSingle();
                        if(!(Math.Abs(x)<200000000))return false;
                        dynamics[j]=x;
                    }
                }else for(int j=33;j<Values;j+=8){
                    float y=r.ReadSingle();if(!(Math.Abs(y)<1000000))return false;
                    frames[i,j]=y;frames[i,j+1]=r.ReadInt16()*.0001f;
                    frames[i,j+2]=r.ReadInt16()/32f;frames[i,j+3]=r.ReadInt16()/8192f;
                    frames[i,j+4]=r.ReadInt16()/16384f;frames[i,j+5]=r.ReadByte()/255f;
                    frames[i,j+6]=r.ReadByte()-20;frames[i,j+7]=r.ReadByte()/255f;
                }
            }
            if(r.BaseStream.Position!=r.BaseStream.Length)return false;
            groups|=part;
            if(groups!=(n<=Segment?1:3))return false;
            arrived=now;
            return true;
        }
        internal void Apply(Session race,LanRoom room,LanSnapshot a,float mix,bool predict=false,bool repeat=false,Vehicle reference=null){
            float clock=Lerp(a.time,time,mix);
            float dt=Clamp(clock-race.time,0,.15f);
            race.ticks=(int)Math.Round(clock/Step);
            race.time=clock;
            for(int i=0;i<race.field.Length;i++){
                var e=race.field[i];var v=e.car;
                int k=room.Index(i),flags=bits[k];
                bool own=predict&&i==0&&(flags&4096)==0;
                if(own&&repeat){
                    e.clock=clock;
                    if(race.paths!=null)e.wipers.Move(dt,e.incomingWater,v.GroundSpeed);
                    continue;
                }
                if(own&&reference!=null)v=reference;
                float f=own||Math.Abs(a.frames[k,0]-frames[k,0])>18?1:mix;
                float At(int j)=>f>=1?frames[k,j]:Lerp(a.frames[k,j],frames[k,j],f);
                float Turn(int j)=>f>=1?frames[k,j]:a.frames[k,j]+f*WrapAngle(frames[k,j]-a.frames[k,j]);
                e.penalties.Receive(frames[k,28],laps[k]-e.completed);
                e.rank=(flags&7)+1;e.completed=laps[k];v.gear=Math.Min(v.spec.model.Gears,(flags>>7)&15);
                e.started=(flags&2048)!=0;e.done=(flags&4096)!=0;
                if(!own){e.lowBeam=(flags&8192)!=0;e.lampTravel=At(24);}
                v.absActive=(flags&16384)!=0;v.tcActive=(flags&32768)!=0;v.espActive=(flags&65536)!=0;
                e.lastSector=(flags>>17)&3;e.splitValid=(flags&524288)!=0;
                e.invalid=(Invalid)((flags>>20)&7);v.tyre=(Tyre)((flags>>23)&15);
                int recovery=(int)((uint)flags>>27);
                e.ReturnSeconds=recovery<=5?recovery:0;
                e.cooldown=recovery>5?(recovery-5)*.1f:0;
                v.s=At(0);v.d=At(1);v.current=race.road.At(v.s);
                v.position=new V2(At(2),At(3));v.velocity=new V2(At(4),At(5));v.height=At(6);v.yaw=Turn(7);
                v.vf=v.velocity.Dot(v.Forward);v.vr=v.velocity.Dot(v.Right);
                v.roll=At(8);v.pitch=At(9);v.steer=At(10);v.displayedRack=At(11);
                v.rpm=At(12);v.throttle=At(13);v.requestedThrottle=At(14);v.brake=At(15);
                v.stopLight=At(16);v.skid=At(17);v.rumble=At(18);v.roadNoise=At(19);
                v.lateralG=At(20);v.longitudinalG=At(21);v.boost=At(22);
                if(v.spec.model.Electric)v.battery.joules=Sat(At(23))*ElectricAxle.Capacity;
                else v.fuel=Sat(At(23))*v.Capacity;
                e.clock=clock;e.lapStart=frames[k,25];e.last=frames[k,26];e.finish=frames[k,27];
                e.best=frames[k,29];e.lastSplit=frames[k,30];e.lastSplitAt=frames[k,31];v.yawRate=At(32);
                v.Wetness(race.sky,clock);
                e.incomingWater=Weather.Rate(race.sky,clock,v.position.x,v.position.z)*(1-race.road.Roof(v.s));
                if(race.paths!=null)e.wipers.Move(dt,e.incomingWater,v.GroundSpeed);
                for(int j=0;j<4;j++){
                    var w=v.wheels[j];int t=33+8*j;
                    w.y=At(t);w.omega=At(t+2);w.steer=At(t+3);
                    float spin=w.omega*(time-a.time),start=a.frames[k,t+1];
                    w.angle=f>=1?frames[k,t+1]:WrapAngle(start+f*(spin+WrapAngle(frames[k,t+1]-start-spin)));
                    w.travel=At(t+4);w.water=At(t+5);w.contact.film=v.rain;
                    w.temperature=At(t+6);w.wear=At(t+7);
                }
            }
            race.AcceptClassification();
        }
    }
}
#endif
