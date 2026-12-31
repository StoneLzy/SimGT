using System;
using System.Runtime.InteropServices;
using System.Threading;
using SimGT;

// Keep the same playback clock and pressure/recording mixer as desktop.
// The worker owns the device and the DSP. Rendering publishes scalar targets.
internal sealed unsafe class DriveAudio : IDisposable
{
#if SWITCH_NX
    const string Native = "__Internal";
#else
    const string Native = "simdrive";
#endif
    [DllImport(Native)] static extern int drive_audio_open(int samples);
    [DllImport(Native)] static extern int drive_audio_wait();
    [DllImport(Native)] static extern int drive_audio_submit(float* data);
    [DllImport(Native)] static extern void drive_audio_close(int error);

    internal const int Rate = 48000, Block = 480;
    readonly MotorDSP motor;
    readonly Thread worker;
    readonly float[] output = new float[2*Block];
    volatile bool stop;
    int gear;
    bool active;

    internal static MotorDSP CreateMixer(int id, Func<string,byte[]> asset)
    {
        var setup = Setup.Factory(id);
        return new MotorDSP {
            Orders = new EngineOrders(asset("Orders"),asset("Trackside")),
            car=id, redline=Model.All[id].limit, turbo=setup.TurboFitted,
            turboStage=setup.turbo, exhaust=setup.exhaust, intake=setup.intake,
            built3S=setup.Built3S, micAxis=-.95f,
            tyreMix=.9f, roadMix=.8f, cueLevel=0, musicMix=0
        };
    }

    internal DriveAudio(int id, Func<string,byte[]> asset)
    {
        motor=CreateMixer(id,asset);
        worker=new Thread(Run);
        worker.Start();
    }

    internal void Update(Vehicle car, bool driving, bool reset)
    {
        if (driving) {
            var setup=car.spec.setup;
            if (!active || reset || motor.car!=setup.car) {
                motor.car=setup.car;
                motor.redline=car.spec.limit;
                motor.turbo=setup.TurboFitted;
                motor.turboStage=setup.turbo;
                motor.exhaust=setup.exhaust;
                motor.intake=setup.intake;
                motor.built3S=setup.Built3S;
            }
            var model=car.spec.model;
            bool electricMotor=model.eCVT || model.PrototypeERS;
            motor.electrical=electricMotor?car.kers.Display*1000/car.kers.Power:0;
            motor.rotorSpeed=!electricMotor?0:model.rearERS?car.rpm:
                .5f*(car.wheels[0].omega+car.wheels[1].omega)*SMath.Rpm*(model.eCVT?car.spec.ratios[1]:6);
            motor.rpm=car.rpm;
            motor.throttle=car.throttle;
            motor.speed=car.Speed;
            motor.boost=model.Electric?car.battery.NetKW/(car.battery.regen>0?46+5.8f*setup.intake:car.spec.hp*.7355f):car.boost;
            motor.Tyres(ContactSound.Capture(car));
            if (!active || reset) motor.room.cut++;
            else if (gear!=car.gear) motor.shiftId++;
            gear=car.gear;
        }
        motor.level=driving?1:0;
        active=driving;
    }

    void Run()
    {
        int error=0;
        try {
            if (drive_audio_open(Block)!=1) { error=1; return; }
            while (!stop) {
                int ready=drive_audio_wait();
                if (ready<0) { error=2; break; }
                if (ready==0) continue;
                motor.Process(output,2,Rate);
                fixed (float* pcm=output)
                    if (drive_audio_submit(pcm)!=1) { error=3; break; }
            }
        } catch (Exception ex) {
            error=4;
#if !SWITCH_NX
            Console.Error.WriteLine(ex);
#else
            _=ex;
#endif
        } finally {
            drive_audio_close(error);
        }
    }

    public void Dispose()
    {
        stop=true;
        worker.Join();
    }
}
