using System;
using SimGT;
using static SimGT.SMath;

// Match the desktop chase response, but integrate at the car's fixed tick.
// The view and the car are then sampled at the same instant, even after a
// slow swap. No camera state feeds back into the simulation or the controls.
internal sealed class FrameSampler
{
    internal const int Count = 34;
    internal const int Lag = 31, Height = 32, Pitch = 33;
    readonly float[] wheelTravel = new float[4];
    float[] a = new float[Count], b = new float[Count];
    int resets = -1;
    static readonly float heightGain = 1-MathF.Exp(-Step*17.71f);
    static readonly float pitchGain = 1-MathF.Exp(-Step*8.66f);

    internal void Capture(Entrant e, bool cut = false)
    {
        (a,b) = (b,a);
        var v = e.car;
        var center = v.Mid;
        b[0] = center.x; b[1] = v.height + v.pitch*v.bodyCenter; b[2] = center.z;
        b[3] = v.yaw; b[4] = v.pitch; b[5] = v.roll;
        b[6] = v.Kmh; b[7] = v.rpm; b[8] = v.gear;
        b[9] = v.throttle; b[10] = MathF.Max(v.brake,v.handbrake);
        b[11] = e.lapTime; b[12] = e.best; b[13] = e.completed;
        for (int i=0; i<4; i++)
        {
            var w = v.wheels[i];
            b[14+i] = w.angle; b[18+i] = w.steer; b[22+i] = w.y+w.radius;
            wheelTravel[i] = w.omega * Step;
        }
        b[26] = v.s; b[27] = v.skid;
        float incline = Lerp(MathF.Atan(v.road.At(v.s).grade), MathF.Atan(v.pitch), .316f);
        if (cut || e.resets != resets || Sq(b[0]-a[0])+Sq(b[1]-a[1])+Sq(b[2]-a[2]) > 120)
        {
            resets = e.resets;
            b[Lag] = 0; b[Height] = b[1]; b[Pitch] = incline;
            Array.Copy(b,a,Count);
            Array.Clear(wheelTravel,0,4);
            return;
        }
        float turn = WrapAngle(b[3]-a[3])/Rad;
        b[Lag] = ChaseResponse.Offset(a[Lag],turn,Step,v.Speed,.5f);
        b[Height] = Math.Clamp(Lerp(a[Height],b[1],heightGain),b[1]-.142f,b[1]+.142f);
        b[Pitch] = Lerp(a[Pitch],incline,pitchGain);
    }

    internal unsafe void Sample(float* p, float fraction)
    {
        for (int i=0;i<Count;i++) p[i] = Lerp(a[i],b[i],fraction);
        p[3] = a[3] + WrapAngle(b[3]-a[3])*fraction;
        for (int i=0;i<4;i++)
        {
            float spin = wheelTravel[i];
            p[14+i] = a[14+i] + (spin+WrapAngle(b[14+i]-a[14+i]-spin))*fraction;
        }
        // Never interpolate discrete HUD values or across the lap line.
        p[8] = b[8]; p[11] = b[11]; p[12] = b[12]; p[13] = b[13]; p[26] = b[26];
    }
}
