using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Digital controls use the car's existing pedal and rack positions.
    // Nothing accumulates while navigating menus, paused or in pit control.
    internal static class KeyboardDrive
    {
        // The remaining pedal travel is the only state. This keeps the
        // launch, remote prediction and a rapid key handoff in phase.
        internal const float GasTravel=.20f,GasLift=.145f,BrakeTravel=.15f,BrakeLift=.10f;
        internal static float Gas(float pedal,float target,float dt,bool reverse=false)
            =>Approach(pedal,target,dt/(target<pedal?GasLift:reverse?.32f:GasTravel));

        internal static void Stage(Vehicle car,Command cmd,float dt){
            if(!cmd.keyboard||cmd.directThrottle||cmd.autoDriver||cmd.throttle<=0||car.spec.setup.driftControls){
                car.Stage(cmd.throttle,dt);
                return;
            }
            // Integrate the throttle ramp with the start-grid clutch open.
            // Sampling just the frame's final pedal over-spools the turbo
            // at low render rates or when the signal lands within a frame.
            float target=Sat(cmd.throttle);
            while(dt>0){
                float h=Min(dt,Step);
                car.Stage(Gas(car.requestedThrottle,target,h),h);
                dt-=h;
            }
        }

        internal static float Stop(float pedal,float target,float dt){
            if(target<=pedal)return Approach(pedal,target,dt/BrakeLift);
            // Pressure = .4u + .6u², u = held time / 150 ms (36 physics ticks).
            // Advance the curve from the current pressure. This also handles a
            // partial lift, an arrow-key handoff or a network correction, with
            // no hidden timer to reset and no delay before the first bite.
            float du=dt/BrakeTravel;
            float next=pedal+du*(Sqrt(.16f+2.4f*pedal)+.6f*du);
            return next>=target-.000001f?target:next;
        }

        internal static float RackRate(float rack,float aim,float speed,float key){
            // A deliberate reversal must be able to unwind the rack quickly.
            if(key*rack<0)return Lerp(3.68f,1.27f,Smooth((speed-5)/34));
            // Once rolling, a 50 ms tap should make a useful adjustment
            // without spending the entire contact patch in one pulse.
            float road=Smooth((speed-5)/13),fast=Smooth((speed-18)/20);
            float depth=Smooth(Abs(rack)/Lerp(.192f,Lerp(.20f,.112f,fast),road));
            float centre=Lerp(.92f,Lerp(.32f,.15f,fast),road);
            float outer=Lerp(2.36f,Lerp(.52f,.30f,fast),road);
            // Express lock in seconds of travel at the current centre rate.
            // Ease both press and release in a sustained bend, then let a
            // longer press reach large angles quickly. No key timer or latch.
            float arc=Abs(rack)/centre;
            float outerLock=Smooth((arc-.26f)/.07f);
            float hold=road*Smooth((arc-.20f)/.06f)*(1-outerLock);
            float rate=Lerp(centre,outer,depth)*Lerp(1,1.35f,outerLock*road);
            if(aim*rack<=0&&rack!=0||Abs(aim)<Abs(rack))
                return Lerp(Lerp(1.55f,3.25f,depth),rate*1.40f,road)*(1-.60f*hold);
            return rate*(1-.70f*hold);
        }
    }

    public sealed partial class Session
    {
        // On the stationary grid the clutch is open, so a lift should stop
        // requesting torque immediately. RPM still runs down under inertia.
        internal void StageControls(Command cmd,float dt){
            if(ticks!=0||rolling||OpenLaps)return;
            foreach(var e in field){
                if(e==player&&!ComputerDriver)KeyboardDrive.Stage(e.car,cmd,dt);
                else e.car.Stage(.78f+.025f*e.id,dt);
            }
        }
    }

    // Presentation only. Sample on the simulation clock so a pause, reverse
    // replay or camera cut shows the same wheel angle at the same instant.
    internal static class SteeringDisplay
    {
        internal static float Follow(float shown,float rack,bool drift,float dt){
            bool returning=shown*rack<0||Abs(rack)<Abs(shown);
            float rate=drift?(returning?86f:61f):(returning?42f:27f);
            float lag=(shown-rack)*Exp(-dt*rate);
            float limit=drift?.029f:.058f;
            return Abs(lag)<.000012f?rack:rack+Clamp(lag,-limit,limit);
        }
    }
}
