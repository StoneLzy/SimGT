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
    [DllImport(Native)] static extern int drive_input(float* axes);
    [DllImport(Native)] static extern void drive_frame(float* pose);
    [DllImport(Native)] static extern void drive_close(int error);
    [DllImport(Native)] static extern long drive_ns();

    static byte[] Data(string name)
    {
        using var stream = typeof(Drive).Assembly.GetManifestResourceStream(name);
        byte[] data = new byte[checked((int)stream.Length)];
        stream.ReadExactly(data);
        return data;
    }

    static int Main()
    {
#if SWITCH_NX
        const bool test = false;
#else
        string replay = Environment.GetEnvironmentVariable("NX_REPLAY");
        bool test = replay != null || Environment.GetEnvironmentVariable("NX_MOTION_TEST") != null;
#endif
        int error = 0;
        try
        {
            if (!test && drive_open() == 0) return 1;
            var road = new Road(Data("TC"),"TC",Data("TCDrain"),Data("TCSpace"));
            int id = Array.FindIndex(Model.All, x=>x.file=="R34");
            string[][] roster=Weekend.ReadGrid(Data("Grid"));
#if !SWITCH_NX
            Session NewSession(bool demo) => new Weekend(road,id,roster,demo).Run;
            if (replay != null) return MotionTest.Replay(replay, NewSession);
            if (test) return MotionTest.Check(NewSession(true));
#endif
            using var sound = new DriveAudio(id,Data);
            var game=new Weekend(road,id,roster,false);
            var run=game.Run;
            float* pose=stackalloc float[Weekend.Size];
            float* axes=stackalloc float[8];
#if !SWITCH_NX
            bool trace = Environment.GetEnvironmentVariable("NX_INPUT_TEST") != null;
            bool events=Environment.GetEnvironmentVariable("NX_EVENT_TEST")!=null;
            int frame = 0;
#endif
            for (;;)
            {
                int action = drive_input(axes);
#if !SWITCH_NX
                if (trace) Console.WriteLine(FormattableString.Invariant(
                    $"frame {++frame} {action} {run.ticks} {run.player.car.Kmh:F3} {run.player.car.s:F2} {run.player.resets} {run.player.car.steer:F5}"));
#endif
                if (action < 0) break;
                long start = drive_ns();
                if(action==2 || action==3){
                    game=new Weekend(road,id,roster,action==3,(int)axes[6],(int)axes[7]);
                    run=game.Run;
                }
                var command=new Command{analog=true,keyboard=false,
                    steer=axes[1],throttle=axes[2],brake=axes[3],handbrake=axes[4]};
                game.Update(action,axes[0],command);
                game.Write(pose);
                pose[28]=(drive_ns()-start)*1e-6f;
                pose[29]=game.Steps;
                pose[30] = run.time;
                pose[34] = GC.CollectionCount(0);
                long audioStart = drive_ns();
                sound.Update(run.player.car,axes[5]>0 && !run.Ended,action>=2);
                pose[35] = (drive_ns()-audioStart)*1e-3f;
                drive_frame(pose);
#if !SWITCH_NX
                if(events) Console.WriteLine($"event {++frame} {run.mode} {run.field.Length} {run.laps} {run.ticks} {run.player.startPosition}");
                if (action >= 2 || game.Steps > 0 && run.ticks % 2400 == 0)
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
        finally
        {
            if (!test) drive_close(error);
        }
        return error == 0 ? 0 : 1;
    }
}
