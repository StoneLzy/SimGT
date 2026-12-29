#if SIMGT_ONLINE
using System;
using System.IO;
using static SimGT.SMath;

namespace SimGT
{
    public sealed partial class Vehicle
    {
        // These scalars supplement the presentation snapshot for its owner
        // only. Without them each correction resets the clutch, wheel loads
        // and pedal ramps even if both machines applied identical inputs.
        internal const int ResumeSize=34+11*4;
        internal void WriteDrive(BinaryWriter w){
            w.Write(heave);w.Write(rollRate);w.Write(pitchRate);w.Write(handbrake);
            w.Write(shift);w.Write(clutch);w.Write(tcs);w.Write(impact);
            w.Write(brakeSmooth);w.Write(reverseDelay);w.Write(changeLock);w.Write(angular);
            w.Write(spinLimiter);w.Write(roadReaction);w.Write(draft);w.Write(lastWall);
            w.Write(coupling.command);w.Write(coupling.pressure);w.Write(coupling.share);w.Write(coupling.tendency);
            w.Write(kers.energy);w.Write(kers.delivered);w.Write(kers.brakingTime);w.Write(kers.demand);
            w.Write(battery.torque);w.Write(battery.regen);w.Write(battery.requestedRegen);w.Write(battery.power);
            w.Write((float)((lastUp?1:0)|(lastDown?2:0)|(overlap?4:0)));
            w.Write(shaftTorque);w.Write(airborne);w.Write(coupling.frontTorque);w.Write(coupling.rearTorque);w.Write(distance);
            foreach(var t in wheels){
                w.Write(t.vy);w.Write(t.load);w.Write(t.slip);w.Write(t.fx);w.Write(t.fy);
                w.Write(t.braking);w.Write(t.abs);w.Write(t.core);w.Write(t.grit);w.Write(t.verticalShear);w.Write(t.contact.h);
            }
        }
        internal void ResumeDrive(float[] values){
            int j=0;
            float Take()=>values[j++];
            heave=Take();rollRate=Take();pitchRate=Take();handbrake=Take();
            shift=Take();clutch=Take();tcs=Take();impact=Take();
            throttleSmooth=requestedThrottle;brake=brakeSmooth=Take();reverseDelay=Take();changeLock=Take();angular=Take();
            spinLimiter=Take();roadReaction=Take();draft=Take();lastWall=Take();
            coupling.command=Take();coupling.pressure=Take();coupling.share=Take();coupling.tendency=Take();
            kers.energy=Take();kers.delivered=Take();kers.brakingTime=Take();kers.demand=Take();
            battery.torque=Take();battery.regen=Take();battery.requestedRegen=Take();battery.power=Take();
            int state=(int)Take();lastUp=(state&1)!=0;lastDown=(state&2)!=0;overlap=(state&4)!=0;
            shaftTorque=Take();airborne=Take();coupling.frontTorque=Take();coupling.rearTorque=Take();distance=Take();
            foreach(var t in wheels){
                t.vy=Take();t.load=Take();t.slip=Take();t.fx=Take();t.fy=Take();
                t.braking=Take();t.abs=Take();t.core=Take();t.grit=Take();t.verticalShear=Take();t.contact.h=Take();
            }
        }
    }

    // Every guest runs its own real wheel, steering, transmission and brake
    // simulation immediately. Only the host can commit contact between cars,
    // lap crossings and results. No client sends a position, speed or time.
    internal sealed class LanPrediction
    {
        const int Capacity=256, MaxReplay=192;
        readonly Command[] history=new Command[Capacity];
        readonly LanTraffic.Pose[] trail=new LanTraffic.Pose[Capacity];
        void Remember(Vehicle car){
            trail[Ticks%Capacity]=new LanTraffic.Pose{position=car.position,velocity=car.velocity,yaw=car.yaw,omega=car.yawRate};
        }
        internal int Ticks{get;private set;}
        internal int Replayed{get;private set;}
        internal int Confirmations{get;private set;}
        internal int MatchedTicks{get;private set;}
        internal int Rebases{get;private set;}
        internal Command Input(int tick)=>history[tick%Capacity];
        internal readonly LanGrid grid=new LanGrid();
        Vehicle reference;
        V2 residual,correctionVelocity,fractionalTravel;
        int contact,origin;
        bool synced;
        internal Action CapturePrevious{get;set;}
        internal Action SampleControls{get;set;}
        internal float Blend=>(float)(fraction/Step);
        internal V2 Correction=>residual;
        internal float HeadingCorrection{get;private set;}
        internal V2 Offset=>residual+fractionalTravel;
        internal float Heading=>HeadingCorrection+fractionalTurn;
        V2 previousMid;
        float previousYaw,fractionalTurn;
        // Road-relative presentation keeps the actual spring and damper
        // simulation intact. Correcting XZ alone leaves the chase camera at
        // the old elevation every time a late input acknowledgement arrives.
        internal struct Ride
        {
            internal float height,pitch,roll,station,rise;
            internal bool ready;
            V2 last;
            float displacement;
            internal void Fit(Vehicle car,V2 offset,float heading,float dt){
                V2 forward=V2.Heading(car.yaw+heading);
                V2 at=car.position+offset+(car.Forward-forward)*car.bodyCenter;
                station=car.road.Project(at,car.s,out float d,out var surface);
                float ground=surface.Elevation(d);
                float source=car.current.Elevation(car.d);
                // Filter the suspension residual, never the climb itself.
                // Reset on recovery and preserve the onset of sharp kerbs.
                float relative=car.height-source;
                float step=(at-last).Length;
                bool cut=!ready||dt>.16f||step>2+dt*car.Speed||Math.Abs(relative-displacement)>.18f;
                float gain=cut?1:1-MathF.Exp(-dt*(car.rumble>.08f||car.impact>.3f?68:34));
                float bank=-surface.Crossfall(d),grade=surface.Longitudinal(d);
                float across=forward.Dot(surface.t.Right),along=forward.Dot(surface.t);
                float risePitch=grade*along+bank*across;
                float riseRoll=bank*along-grade*across;
                float rawAlong=car.Forward.Dot(car.current.t),rawAcross=car.Forward.Dot(car.current.t.Right);
                float rawGrade=car.current.Longitudinal(car.d),rawBank=-car.current.Crossfall(car.d);
                float p=car.pitch+risePitch-(rawGrade*rawAlong+rawBank*rawAcross);
                float r=car.roll+riseRoll-(rawBank*rawAlong-rawGrade*rawAcross);
                pitch=Lerp(pitch,p,gain);roll=Lerp(roll,r,gain);
                displacement=Lerp(displacement,relative,gain);
                height=ground+displacement;rise=ground-source;ready=true;last=at;
            }
        }
        readonly Ride[] rides=new Ride[LanRoom.Seats+LanRoom.MaxBots];
        internal Ride Surface(int i)=>rides[i];
        internal float CorrectionRise(Vehicle car){
            // The offline pose already includes elevation at its fractional
            // tick. Only lift it by the additional height of the correction.
            V2 at=car.Mid+fractionalTravel-V2.Heading(car.yaw+fractionalTurn)*car.bodyCenter;
            car.road.Project(at,car.s,out float d,out var ground);
            return rides[0].rise+car.current.Elevation(car.d)-ground.Elevation(d);
        }
        void RoadPose(Session race,float dt){
            for(int i=0;i<race.field.Length;i++)
                rides[i].Fit(race.field[i].car,i==0?Offset:default,i==0?Heading:0,dt);
        }
        readonly LanTraffic traffic=new LanTraffic();
        double fraction;
        int applied;
        internal void Reset(){
            Array.Clear(rides,0,rides.Length);
            Ticks=Replayed=applied=Confirmations=MatchedTicks=Rebases=contact=origin=0;
            fraction=HeadingCorrection=fractionalTurn=0;previousMid=default;previousYaw=0;traffic.Reset();grid.Reset();synced=false;reference=null;
            residual=correctionVelocity=fractionalTravel=default;
        }
        internal void Drive(Session race,LanRoom room,LanSnapshot a,LanSnapshot b,float blend,Command cmd,float dt){
            var car=race.player.car;
            bool repeat=applied==b.serial;
            bool rolling=applied!=0&&Ticks>0;
            // Decode the authoritative wheels into a separate car. The one
            // connected to controls, audio, camera and feedback keeps running
            // continuously, even when several acknowledgements arrive at once.
            reference??=new Vehicle(car.road,car.spec.setup,car.aids);
            if(!repeat)reference.CopyDrive(car);
            b.Apply(race,room,a,blend,true,repeat,reference);
            applied=b.serial;
            if(race.player.done){
                residual=correctionVelocity=fractionalTravel=default;HeadingCorrection=fractionalTurn=0;
                traffic.Draw(race,room,b,dt,0,default,0);RoadPose(race,dt);return;
            }
            cmd.autoDriver=false;cmd.cornerTrim=0;
            if(b.countdown>0){
                if(!repeat&&contact==0){
                    if((reference.position-car.position).Sq>.01f||reference.Speed>.05f){
                        b.Restore(reference);car.CopyDrive(reference);
                    }
                    contact=b.contact;
                }
                grid.Stage(car,cmd,dt);return;
            }

            if(!repeat){
                int start=Limit(b.ack,Math.Max(0,Ticks-MaxReplay),Ticks);
                int hostTick=(int)Math.Round(b.time/Step)-b.pending;
                bool impact=b.contact!=contact;
                contact=b.contact;
                if(!rolling||b.ack>0||impact){
                    b.Restore(reference);
                    Confirmations++;
                    // Compare the sender's actual, committed tick with our
                    // stored state at that tick. A fresh replay can disagree
                    // on rotor temperature or on a wet patch that later
                    // wheels have dried. Never let it replace a matching run.
                    var previous=trail[start%Capacity];
                    bool match=rolling&&!impact&&b.ack==start&&
                        (previous.position-reference.position).Sq<Sq(.006f)&&
                        (previous.velocity-reference.velocity).Sq<Sq(.015f)&&
                        Math.Abs(WrapAngle(previous.yaw-reference.yaw))<.001f;
                    bool onGrid=!rolling&&b.ack==0&&reference.Speed<.05f&&car.Speed<.05f&&
                        (car.position-reference.position).Sq<.01f;
                    if(match||onGrid){
                        MatchedTicks+=Ticks-start;
                        car.draft=reference.draft;
                    }else{
                        for(int j=start;j<Ticks;j++){
                            reference.Wetness(race.sky,(j+1)*Step);
                            race.DriveVehicle(reference,Input(j));
                        }
                        Replayed+=Ticks-start;
                        V2 delta=car.Mid-reference.Mid;
                        float turn=WrapAngle(car.yaw-reference.yaw);
                        bool changed=delta.Sq>Sq(.055f)||Math.Abs(turn)>.009f||
                            Math.Abs((car.velocity-reference.velocity).Dot(car.Forward))>.024f||
                            (car.velocity-reference.velocity).Sq>Sq(.24f)||car.gear!=reference.gear;
                        if(!rolling||impact||changed){
                            car.CopyDrive(reference);
                            Rebases++;
                            if(fraction+dt<Step){previousMid=car.Mid;previousYaw=car.yaw;CapturePrevious?.Invoke();}
                            if(rolling&&(delta+residual).Sq<9&&Math.Abs(turn)<.4f){
                                residual+=delta;HeadingCorrection=WrapAngle(HeadingCorrection+turn);
                            }else{residual=correctionVelocity=default;HeadingCorrection=fractionalTurn=0;}
                        }else car.draft=reference.draft;
                    }
                }
                if(b.ack>0||!rolling){
                    // Acquire the shared time origin once as the grid opens.
                    // Traffic must start on the same time line as its driver.
                    if(!synced&&b.ack>0)traffic.Reset();
                    origin=hostTick-start;synced=b.ack>0;
                }
            }
            // Small wake differences must not tug the camera sideways on
            // a straight. Keep rapid convergence for actual impacts.
            bool gentle=car.impact<.1f&&residual.Sq<Sq(.12f)&&Math.Abs(HeadingCorrection)<.025f;
            float decay=MathF.Exp(-dt*(car.impact>.6f?34f:gentle?6:14));
            // A rear impact can change a car's velocity on the host several
            // frames before the guest knows. Apply that velocity now, but
            // amortise the short positional correction over the next frames.
            // A delayed acknowledgement can move the baseline by an entire
            // display frame. A first-order blend converts that directly into
            // a kick, most visible when the two bumpers meet. Preserve the
            // convergence velocity between packets, never physics velocity.
            float omega=car.impact>.6f?36:19;
            float follow=MathF.Exp(-omega*dt);
            V2 slope=correctionVelocity+residual*omega;
            V2 next=(residual+slope*dt)*follow;
            correctionVelocity=(correctionVelocity-slope*(omega*dt))*follow;
            float rate=car.impact>.6f?16:3.3f;
            if((next-residual).Sq>Sq(rate*dt)){
                correctionVelocity=(next-residual).Unit*rate;
                next=residual+correctionVelocity*dt;
            }
            if(gentle){
                // Bound only the lateral component. Slowing forward catch-up
                // makes other cars pulse when drafting at a constant gap.
                V2 right=car.Right;
                float side=(next-residual).Dot(right),limit=.11f*dt;
                if(Math.Abs(side)>limit){
                    float move=Clamp(side,-limit,limit);
                    next+=right*(move-side);
                    correctionVelocity+=right*(move/dt-correctionVelocity.Dot(right));
                }
            }
            residual=next;HeadingCorrection*=decay;
            fraction+=Clamp(dt,0,MaxFrame);
            while(fraction>=Step){
                if(fraction<2*Step){
                    previousMid=car.Mid;previousYaw=car.yaw;
                    CapturePrevious?.Invoke();
                }
                history[Ticks%Capacity]=cmd;
                // Wheel tracks and wet grip advance at the same local
                // physics ticks as solo driving, never at packet arrival.
                if(race.paths!=null)race.paths.Update(race,Ticks+1);
                car.Wetness(race.sky,(Ticks+1)*Step);
                race.DriveVehicle(car,cmd);
                SampleControls?.Invoke();
                Ticks++;fraction-=Step;Remember(car);
            }
            // Match the solo renderer's last two physics samples. Traffic
            // separation and the camera see the very same interpolated body.
            fractionalTravel=Ticks>0?(previousMid-car.Mid)*(1-Blend):default;
            fractionalTurn=Ticks>0?WrapAngle(previousYaw-car.yaw)*(1-Blend):0;
            float lead=(origin+Ticks-1-(int)Math.Round(b.time/Step))*Step+(float)fraction;
            traffic.Draw(race,room,b,dt,lead,Offset,Heading);
            RoadPose(race,dt);
        }
    }
}
#endif
