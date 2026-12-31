using System;
using System.Runtime.InteropServices;
using SimGT;

// The original simulation owns all driving state. The graphics thread passes
// fixed-size spans through the native boundary once per image, not per tick.
internal static unsafe class Drive
{
#if SWITCH_NX
    const string Native = "__Internal";
#else
    const string Native = "simdrive";
#endif
    [DllImport(Native)] static extern int drive_open();
    [DllImport(Native)] static extern int drive_frame(float* pose, float* axes);
    [DllImport(Native)] static extern void drive_close(int error);
    [DllImport(Native)] static extern long drive_ns();

    static byte[] Data(string name)
    {
        using var stream = typeof(Drive).Assembly.GetManifestResourceStream(name);
        byte[] data = new byte[checked((int)stream.Length)];
        stream.ReadExactly(data);
        return data;
    }

    static void Pose(Entrant e, float* p)
    {
        var v = e.car;
        var center = v.Mid;
        p[0] = center.x; p[1] = v.height + v.pitch*v.bodyCenter; p[2] = center.z;
        p[3] = v.yaw; p[4] = v.pitch; p[5] = v.roll;
        p[6] = v.Kmh; p[7] = v.rpm; p[8] = v.gear;
        p[9] = v.throttle; p[10] = MathF.Max(v.brake,v.handbrake);
        p[11] = e.lapTime; p[12] = e.best; p[13] = e.completed;
        for (int i=0; i<4; i++)
        {
            var w = v.wheels[i];
            p[14+i] = w.angle; p[18+i] = w.steer; p[22+i] = w.y+w.radius;
        }
        p[26] = v.s; p[27] = v.skid;
    }

    static int Main()
    {
        int error = 0;
        try
        {
            if (drive_open() == 0) return 1;
            var road = new Road(Data("TC"),"TC",Data("TCDrain"),Data("TCSpace"));
            int id = Array.FindIndex(Model.All, x=>x.file=="R34");
            Session NewSession(bool demo) => new Session(road,Setup.Factory(id),new Assists(),
                Discipline.Free,Sky.Day,1,3,demo:demo,entries:1);
            var run = NewSession(false);
            var pose = stackalloc float[32];
            var axes = stackalloc float[8];
            for (int i=0;i<32;i++) pose[i]=0;
            double carry = 0;
            bool demo = false;
#if !SWITCH_NX
            bool trace = Environment.GetEnvironmentVariable("NX_INPUT_TEST") != null;
            int frame = 0;
#endif
            for (;;)
            {
                Pose(run.player,pose);
                int action = drive_frame(pose,axes);
#if !SWITCH_NX
                if (trace) Console.WriteLine(FormattableString.Invariant(
                    $"frame {++frame} {action} {run.ticks} {pose[6]:F3} {pose[26]:F2} {run.player.resets} {run.player.car.steer:F5}"));
#endif
                if (action < 0) break;
                if (action == 0) continue;
                long start = drive_ns();
                if (action == 2 || action == 3)
                {
                    demo = action == 3;
                    run = NewSession(demo);
                    carry = 0;
                }
                if (action == 4 && !demo) run.Reposition(run.player);
                var command = new Command {analog=true,keyboard=false,
                    steer=axes[1], throttle=axes[2], brake=axes[3], handbrake=axes[4]};
                carry += Math.Clamp(axes[0],0,SMath.MaxFrame)*240.0;
                int steps = (int)carry;
                carry -= steps;
                for (int j=0; j<steps; j++) run.StepOnce(command);
                pose[28] = (drive_ns()-start)*1e-6f;
                pose[29] = steps;
                pose[30] = run.time;
#if !SWITCH_NX
                if (action >= 2 || run.ticks % 2400 == 0)
                    Console.WriteLine($"action={action} ticks={run.ticks} kmh={run.player.car.Kmh:F1} s={run.player.car.s:F1} laps={run.player.completed} best={run.player.best:F2}");
#endif
            }
        }
        catch (Exception ex)
        {
            error = ex.HResult;
#if !SWITCH_NX
            Console.Error.WriteLine(ex);
#endif
        }
        finally { drive_close(error); }
        return error == 0 ? 0 : 1;
    }
}
