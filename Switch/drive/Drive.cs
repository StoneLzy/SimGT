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
    [DllImport(Native)] static extern int drive_venue(int id,int count,byte* info,int metres);
    [DllImport(Native)] static extern int drive_open();
    [DllImport(Native)] static extern int drive_scratch(int begin);
    [DllImport(Native)] static extern void drive_probe_result(int success);
    [DllImport(Native)] static extern int drive_compound(int row,int id,int count,byte* code);
    [DllImport(Native)] static extern int drive_car(int id,int count,byte* text,int year,int limit,int pp,int direct,int initial);
    [DllImport(Native)] static extern int drive_input(float* axes);
    [DllImport(Native)] static extern void drive_frame(float* pose);
    [DllImport(Native)] static extern void drive_close(int error);
    [DllImport(Native)] static extern long drive_ns();

    internal static byte[] Data(string name)
    {
        using var stream = typeof(Drive).Assembly.GetManifestResourceStream(name);
        byte[] data = new byte[checked((int)stream.Length)];
        stream.ReadExactly(data);
        return data;
    }

    internal static void Label(byte* target,int size,string label,bool upper=true)
    {
        int n=0;
        foreach(char c in label){
            if(n>=size-1) throw new InvalidOperationException("Car label overflow");
            char letter=!upper?c:c switch {'é' or 'è'=>'E', 'ö'=>'O', 'ü'=>'U', '’'=>'\'', '–'=>'-', _=>char.ToUpperInvariant(c)};
            target[n++]=(byte)(letter>=' ' && letter<='~'?letter:' ');
        }
        target[n]=0;
    }

    internal static Road Course(int index){
        string code=Tracks.Code[index];
        return new Road(Data(code),code,Data(code+"Drain"),Data(code+"Space"));
    }
    static void RegisterCourses(){
        byte* text=stackalloc byte[52];
        for(int i=0;i<Tracks.Count;i++){
            new Span<byte>(text,52).Clear();
            Label(text,4,Tracks.Code[i]);
            Label(text+4,44,Tracks.Venues[i]);
            Label(text+48,4,Tracks.Nations[i]);
            if(drive_venue(i,Tracks.Count,text,Tracks.Metres[i])==0)
                throw new InvalidOperationException("Course index mismatch");
        }
    }

    // Bind the project's stable model IDs to pack keys once during loading.
    // Names, specification and ratings all come from the desktop simulation.
    static void RegisterCars(int initial)
    {
        byte* text=stackalloc byte[116];
        for(int i=0;i<Compound.Order.Length;i++){
            int t=Compound.Order[i];
            Label(text,8,Compound.All[t].code);
            if(drive_compound(i,t,Compound.All.Length,text)==0)throw new InvalidOperationException("Compound index mismatch");
        }
        for(int i=0;i<Model.All.Length;i++){
            var m=Model.All[i];
            var spec=new Spec(Setup.Factory(i));
            Label(text,24,m.file,false);
            Label(text+24,24,m.make);
            Label(text+48,40,m.name);
            Label(text+88,12,m.code);
            Label(text+100,16,i<Session.RosterSize?Session.DriverName(i):"");
            if(drive_car(i,Model.All.Length,text,m.year,(int)spec.limit,(int)MathF.Round(spec.PP),
                         m.Direct?1:0,initial)==0) throw new InvalidOperationException("Unmatched vehicle assets");
        }
    }

    static int Main()
    {
#if SWITCH_NX
        const bool test = false;
#else
        string replay = Environment.GetEnvironmentVariable("NX_REPLAY");
        bool books=Environment.GetEnvironmentVariable("NX_BOOK_TEST")!=null;
        bool courses=Environment.GetEnvironmentVariable("NX_LAPS_TEST")!=null;
        bool test = courses || books || replay != null || Environment.GetEnvironmentVariable("NX_MOTION_TEST") != null;
#endif
        int error = 0;
        try
        {
            if(!test)RegisterCourses();
            int launch=test?0:drive_open();
            if (!test && launch==0) return 1;
            int course=0;
            var road=Course(course);
            int id = Array.FindIndex(Model.All, x=>x.file=="R34");
#if !SWITCH_NX
            if(courses)return CircuitTest.Run(id);
            if(books)return DriverBookTest.CheckBook(road,id);
            Session NewSession(bool demo) => new Weekend(road,id,demo).Run;
            if (replay != null) return MotionTest.Replay(replay, NewSession);
            if (test) return MotionTest.Check(NewSession(true));
#endif
            // A remote test always uses the factory selection and never
            // opens the user's records, even after aborting to the garage.
            DriverBook book=null;
            if(launch==3){
                bool passed=false;
                if(drive_scratch(1)==1){
                    try {passed=DriverBook.Probe(id,road);}
                    catch(Exception){passed=false;}
                    finally {if(drive_scratch(0)!=1)passed=false;}
                }
                drive_probe_result(passed?1:0);
            }
#if SWITCH_NX
            if(launch==1)book=new DriverBook(id);
#else
            if(launch==1 && Environment.GetEnvironmentVariable("NX_DRIVER_DIR")!=null)book=new DriverBook(id);
#endif
            if(book!=null)id=book.Selected;
            RegisterCars(id);
            WeatherView.Upload();
            book?.Register();
            using var sound = new DriveAudio(id,Data);
            WorkshopMenu workshop=null;
            var game=new Weekend(road,id,false,tune:book?.Tune,stock:book?.Tyres??0);
            var run=game.Run;
            float* pose=stackalloc float[Weekend.Size];
            float* axes=stackalloc float[35];
#if !SWITCH_NX
            bool trace = Environment.GetEnvironmentVariable("NX_INPUT_TEST") != null;
            bool pitTest=Environment.GetEnvironmentVariable("NX_PIT_TEST")!=null;
            bool weatherTest=Environment.GetEnvironmentVariable("NX_SKY_TEST")!=null;
            if(weatherTest)for(int i=0;i<Tracks.Count;i++)WeatherView.Prepare(i,Sky.Storm,DayPart.Night);
            bool weekend=Environment.GetEnvironmentVariable("NX_WEEKEND_TEST")!=null;
            bool tuning=Environment.GetEnvironmentVariable("NX_TUNE_TEST")!=null;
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
                if (action < 0){book?.Checkpoint();break;}
                long start = drive_ns();
                if(book!=null && axes[9]>0){
                    axes[0]=0; // A garage action must not integrate menu time.
                    int request=(int)axes[9],value=(int)axes[10];
                    if(request==4){
                        workshop??=new WorkshopMenu(book);
                        if(!workshop.Input(value)){
                            workshop=null;
                            action=2;
                        }
                    }
                    else if(request==3)book.PaintCar(value);
                    else {
                        if(request==2)book.Next(value);
                        else if(!book.Buy(value))book.Show();
                        axes[8]=book.Selected;
                        action=2;
                    }
                }
                if(action==2 || action==3){
                    book?.Checkpoint();
                    id=(int)axes[8];
                    int target=(int)axes[11];
                    if(target!=course){course=target;road=Course(target);}
                    Sky sky=Weather.Options[(int)axes[32]];
                    var period=(DayPart)(int)axes[33];
                    bool automaticWet=axes[34]>0;
                    WeatherView.Prepare(course,sky,period);
                    if(action==2)book?.Begin(id,course,sky,period);
                    var active=book?.Selected==id&&axes[9]>=0?book:null;
                    var plan=new WeekendPlan{
                        course=course,sky=sky,period=period,grid=(int)axes[12],level=(int)axes[13],startPosition=(int)axes[14],
                        startMode=(int)axes[15],noContact=axes[16]>0,freeFly=axes[17]>0,freeConsumption=axes[18]>0
                    };
                    var assists=new Assists{automatic=axes[19]>0,abs=axes[20]>0,tc=(int)axes[21],
                        stability=(int)axes[22],steer=(int)axes[23],corner=(int)axes[24],slowing=(int)axes[25]};
                    int tyre=(int)axes[27];
                    if(tyre<0 && automaticWet && active!=null)tyre=active.StartingTyre(sky);
                    game=new Weekend(road,id,action==3,(int)axes[6],(int)axes[7],active?.Tune,active?.Tyres??0,plan,
                                     assists,(int)axes[26],tyre,automaticWet);
                    run=game.Run;
                }
                if(axes[28]>0 || axes[29]>0)game.Service(axes[28]>0,axes[29]>0);
                var command=new Command{analog=true,keyboard=false,up=axes[30]>0,down=axes[31]>0,
                    steer=axes[1],throttle=axes[2],brake=axes[3],handbrake=axes[4]};
                game.Update(action,axes[0],command);
                if(action!=0)book?.Observe(run);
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
                if(weatherTest)Console.WriteLine($"sky {++frame} {run.sky} {run.period} {run.player.car.tyre} {run.suggestWet} {book.Tune.tyre} {book.Paint} {book.Balance}");
                if(pitTest){
                    var e=run.player;
                    var car=e.car;
                    Console.WriteLine($"pit {++frame} {run.mode} {run.laps} {car.aids.automatic} {car.aids.abs} {MathF.Round(car.Stored)} {(int)car.tyre} {e.service} {e.manualTyres} {car.gear} {book.Tune.tyre} {book.Balance} {book.Paint} {run.ticks}");
                }
                if(weekend)Console.WriteLine($"weekend {++frame} {run.road.code} {run.mode} {run.field.Length} {run.laps} {run.difficulty} {run.player.startPosition} {run.StartMode} {run.noContact} {run.Forming} {book.Paint} {book.Races}");
                if(tuning){
                    var setup=run.player.car.spec.setup;
                    Console.WriteLine($"tune {++frame} {action} {book.Slot} {book.Balance} {setup.ecu} {setup.tyre} {run.ticks} {book.Paint} {book.State} {run.mode}");
                }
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
