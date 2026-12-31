using System;
using System.IO;
using System.Runtime.InteropServices;
using SimGT;

internal static class Physics
{
    const int Rate = 240, Steps = 8, Warmup = Rate / Steps, Samples = 30 * Rate / Steps;
    const double BudgetMs = Steps * 1000.0 / Rate;

#if SWITCH_NX
    [DllImport("__Internal")] static extern long nx_ticks();
    [DllImport("__Internal")] static extern long nx_frequency();
    [DllImport("__Internal")] static extern int nx_poll(int scenario, int percent);
    [DllImport("__Internal")] static extern void nx_result(int scenario, double mean,
        double median, double p99, double max, int over, int gc, double distance, double kph, double managed);
    [DllImport("__Internal")] static extern void nx_error(int stage, int code);
#else
    static long nx_ticks() => System.Diagnostics.Stopwatch.GetTimestamp();
    static long nx_frequency() => System.Diagnostics.Stopwatch.Frequency;
    static int nx_poll(int scenario, int percent) => scenario == 3 ? 0 : 1;
    static void nx_result(int scenario, double mean, double median, double p99, double max,
        int over, int gc, double distance, double kph, double managed) =>
        Console.WriteLine(FormattableString.Invariant(
            $"case={scenario} mean={mean:F3} p50={median:F3} p99={p99:F3} max={max:F3} over={over} gc0={gc} distance={distance:F2} kph={kph:F2} managedMiB={managed:F2}"));
#endif
    static byte[] Data(string name)
    {
        using var stream = typeof(Physics).Assembly.GetManifestResourceStream(name);
        if (stream == null) throw new InvalidDataException(name);
        var data = new byte[checked((int)stream.Length)];
        stream.ReadExactly(data);
        return data;
    }

    static bool Run(Road road, int model, int scenario)
    {
        int cars = scenario == 0 ? 1 : 8;
        Sky weather = scenario == 2 ? Sky.Rain : Sky.Day;
        if (nx_poll(scenario, 0) == 0) return false;
        var session = new Session(road, Setup.Factory(model), new Assists(),
            Discipline.Sprint, weather, 2, 3, demo:true, entries:cars);
        if (session.field.Length != cars || SMath.Step != 1f / Rate) throw new InvalidOperationException();
        for (int i = 0; i < 180; ++i) session.Stage(1, 1f/60);
        double scale = 1000.0 / nx_frequency();
        var samples = new double[Samples];
        double sum = 0;
        int over = 0, gc = 0;
        for (int i = -Warmup; i < Samples; ++i)
        {
            if (i == 0) gc = GC.CollectionCount(0);
            if (i >= 0 && i % 15 == 0 && nx_poll(scenario, i * 100 / Samples) == 0) return false;
            long begin = nx_ticks();
            for (int j = 0; j < Steps; ++j) session.StepOnce(default);
            double ms = (nx_ticks() - begin) * scale;
            if (i < 0) continue;
            samples[i] = ms;
            sum += ms;
            if (ms > BudgetMs) ++over;
        }
        gc = GC.CollectionCount(0) - gc;
        if (session.ticks != (Warmup + Samples) * Steps || !(sum > 0)) throw new InvalidOperationException();
        foreach (var entry in session.field)
        {
            var v = entry.car;
            if (!float.IsFinite(v.s) || !float.IsFinite(v.d) || !float.IsFinite(v.Kmh)
                || !float.IsFinite(v.distance) || v.distance <= 0) throw new ArithmeticException();
        }
        Array.Sort(samples);
        var car = session.player.car;
        nx_result(scenario, sum / Samples, samples[Samples/2-1], samples[(99*Samples+99)/100-1],
            samples[Samples-1], over, gc, car.distance, car.Kmh, GC.GetTotalMemory(false)/(1024.0*1024));
        return true;
    }

    static int Main()
    {
        int stage = 0;
        try
        {
            var road = new Road(Data("TC"), "TC", Data("TCDrain"), Data("TCSpace"));
            int model = Array.FindIndex(Model.All, x => x.file == "R34");
            if (model < 0) throw new InvalidDataException();
            do
            {
                for (stage = 1; stage <= 3; ++stage)
                    if (!Run(road, model, stage-1)) return 0;
            } while (nx_poll(3, 100) != 0);
            return 0;
        }
        catch (Exception ex)
        {
#if SWITCH_NX
            nx_error(stage, ex.HResult);
#else
            Console.Error.WriteLine($"stage={stage}: {ex}");
#endif
            return 1;
        }
    }
}
