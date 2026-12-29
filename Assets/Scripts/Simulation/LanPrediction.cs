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
        const int Capacity=128, MaxReplay=84;
        readonly Command[] history=new Command[Capacity];
        internal int Ticks{get;private set;}
        internal int Replayed{get;private set;}
        internal int Corrections{get;private set;}
        V2 residual,correctionVelocity,fractionalTravel,clockTravel;
        int replayStart;
        float phase,observed;
        internal V2 Offset=>residual+fractionalTravel+clockTravel;
        internal float Heading{get;private set;}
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
        void RoadPose(Session race,float dt){
            for(int i=0;i<race.field.Length;i++)
                rides[i].Fit(race.field[i].car,i==0?Offset:default,i==0?Heading:0,dt);
        }
        readonly LanTraffic traffic=new LanTraffic();
        float fraction;
        int applied,wetTick;
        internal void Reset(){
            Array.Clear(rides,0,rides.Length);
            Ticks=Replayed=applied=Corrections=wetTick=replayStart=0;
            fraction=Heading=phase=observed=0;traffic.Reset();
            residual=correctionVelocity=fractionalTravel=clockTravel=default;
        }
        // The echo ties a host physics tick to a local input tick. Their
        // difference varies with packet delivery. Track one smooth difference
        // for the camera car AND traffic, without delaying any wheel inputs.
        float AlignClock(float speed,float dt){
            float drift=observed-phase;
            bool starting=Ticks<MaxReplay;
            // Acquire the clock on the grid. At speed, ignore short spikes
            // and approach sustained latency changes at most 2 m/s faster.
            float seek=starting?1:Smooth((MathF.Abs(drift)-.024f)/.04f);
            float rate=starting?.45f:MathF.Min(.45f,2/MathF.Max(1,speed));
            float budget=dt*Lerp(.006f,rate,seek);
            phase+=Clamp(drift*(1-MathF.Exp(-dt*Lerp(.63f,14,seek))),-budget,budget);
            return phase-observed;
        }
        void WetLine(Session race){
            if(race.paths==null||race.Classified||race.player.done)return;
            int tick=race.ticks;
            // Feed the local wet-road shader at its simulation cadence.
            // Replaying steering history must never dry the road twice.
            wetTick=Math.Max(wetTick,(tick-80)&~7);
            while(wetTick+8<=tick){
                race.ticks=wetTick+=8;
                race.paths.Update(race);
            }
            race.ticks=tick;
        }
        internal void Drive(Session race,LanRoom room,LanSnapshot a,LanSnapshot b,float blend,Command cmd,float dt){
            var car=race.player.car;
            bool repeat=applied==b.serial;
            V2 before=car.Mid+residual+clockTravel;
            float oldYaw=car.yaw+Heading;
            bool rolling=applied!=0&&Ticks>0;
            b.Apply(race,room,a,blend,true,repeat);
            if(b.countdown<=0)WetLine(race);
            applied=b.serial;
            if(race.player.done){
                residual=correctionVelocity=fractionalTravel=clockTravel=default;Heading=0;
                traffic.Draw(race,room,b,dt,0,default,0);RoadPose(race,dt);return;
            }
            if(b.countdown>0){
                // Do not wait for the pedal round trip on the grid.
                if(!repeat)b.Restore(car);
                KeyboardDrive.Stage(car,cmd,dt);return;
            }

            // The acknowledgment names the first local tick that is still
            // missing from this particular authoritative state. A lost frame
            // never causes a replay of inputs against an unrelated baseline.
            if(!repeat){
                b.Restore(car);
                replayStart=Limit(b.ack,Math.Max(0,Ticks-MaxReplay),Ticks);
                observed=((int)Math.Round(b.time/Step)-replayStart)*Step;
                if(!rolling||MathF.Abs(observed-phase)>.15f)phase=observed;
                for(int j=replayStart;j<Ticks;j++){
                    car.Wetness(race.sky,b.time+(j-replayStart+1)*Step);
                    car.Tick(history[j%Capacity]);
                }
                Replayed+=Ticks-replayStart;
                Corrections++;
                // Compare at the previous display time. Smoothing a clock
                // change again as a spatial error makes parallel cars surge.
                V2 error=before-car.Mid-car.velocity*(phase-observed);
                float turn=WrapAngle(oldYaw-car.yaw);
                if(rolling&&error.Sq<9&&Math.Abs(turn)<.4f){
                    residual=error;Heading=turn;
                }else{residual=correctionVelocity=default;Heading=0;}
            }
            float shift=AlignClock(car.Speed,dt);
            float decay=MathF.Exp(-dt*(car.impact>.6f?34f:14f));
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
            residual=next;Heading*=decay;
            cmd.autoDriver=false;cmd.cornerTrim=0;
            fraction+=Clamp(dt,0,.1f);
            while(fraction>=Step){
                history[Ticks%Capacity]=cmd;
                car.Wetness(race.sky,b.time+Clamp(Ticks-b.ack+1,0,MaxReplay)*Step);
                car.Tick(cmd);
                Ticks++;fraction-=Step;
            }
            fractionalTravel=car.velocity*fraction;
            clockTravel=car.velocity*shift;
            float lead=(Ticks-replayStart)*Step+fraction+shift;
            traffic.Draw(race,room,b,dt,lead,Offset,Heading);
            RoadPose(race,dt);
        }
    }
}
#endif
