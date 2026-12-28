using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Digital controls use the car's existing pedal and rack positions.
    // Nothing accumulates while navigating menus, paused or in pit control.
    internal static class KeyboardDrive
    {
        internal static float Gas(float pedal,float target,float dt)
            =>Approach(pedal,target,dt*(target<pedal?22f:3.125f));

        internal static float Stop(float pedal,float target,float dt){
            if(target<=pedal)return Approach(pedal,target,dt*20f);
            // Pressure = .4u + .6u², u = held time / 175 ms (42 physics ticks).
            // Advance the curve from the current pressure. This also handles a
            // partial lift, an arrow-key handoff or a network correction, with
            // no hidden timer to reset and no delay before the first bite.
            float du=dt/.175f;
            float next=pedal+du*(Sqrt(.16f+2.4f*pedal)+.6f*du);
            return next>=target-.000001f?target:next;
        }

        internal static float RackRate(float rack,float aim,float speed){
            float fast=Smooth((speed-7f)/31f);
            float release=Lerp(3.55f,1.36f,fast);
            if(aim*rack<0)return release*1.22f;
            if(Abs(aim)<Abs(rack))return release;
            // Light initial turn-in gives short taps useful resolution.
            // A held key can still reach the existing full steering lock.
            float depth=Smooth(Abs(rack)/Lerp(.193f,.055f,fast));
            return Lerp(Lerp(1.11f,.28f,fast),Lerp(2.21f,.795f,fast),depth);
        }
    }

    public sealed partial class Session
    {
        // On the stationary grid the clutch is open, so a lift should stop
        // requesting torque immediately. RPM still runs down under inertia.
        internal void StageControls(Command cmd,float dt){
            float gas=cmd.throttle;
            if(cmd.keyboard&&!cmd.directThrottle&&!cmd.autoDriver&&!guidanceLocked&&
               !player.car.spec.setup.driftControls&&gas>0)
                gas=KeyboardDrive.Gas(player.car.requestedThrottle,Sat(gas),dt);
            Stage(gas,dt);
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
