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
    [DllImport(Native)] static extern int drive_home_wanted();
    [DllImport(Native)] static extern int drive_atlas(byte* w,int wn,byte* c,int cn,byte* e,int en,byte* a,int an);
    [DllImport(Native)] static extern int drive_harbour(byte* photo,int p,byte* depth,int d,byte* icons,int i,byte* motion,int m);
    [DllImport(Native)] static extern int drive_open(byte* letters,int size,byte* dial,int length);
    [DllImport(Native)] static extern int drive_scratch(int begin);
    [DllImport(Native)] static extern int drive_school_free(int circuit,int limit,int paint);
    [DllImport(Native)] static extern void drive_probe_result(int success);
    [DllImport(Native)] static extern void drive_radio_text(byte* note);
    [DllImport(Native)] static extern void drive_master_check(int id,int sky,int gates,int passed,int lap,int ms,int rank,int paid,int g1,int g2,int ok);
    [DllImport(Native)] static extern void drive_personal_check(int run,int best,int standard,int car,int normal,int credits,int ok);
    [DllImport(Native)] static extern void drive_guide_check(int track,int level,int ms,int rank,int prior,int current,int parked,int verified);
    [DllImport(Native)] static extern void drive_school_check(int watch,int reason,int rank,int ms,int station,int paid,long balance,int medal,int car,int valid);
    [DllImport(Native)] static extern void drive_season(int round,int rank,int points,long balance,int xp,int valid);
    [DllImport(Native)] static extern int drive_words(int group,int count,byte* captions);
    [DllImport(Native)] static extern int drive_compound(int row,int id,int count,byte* code);
    [DllImport(Native)] static extern int drive_car(int id,int count,byte* text,int year,int limit,int pp,int direct,int initial,float bumperBias,int hp,int mass);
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

    internal static void Caption(byte* target,int size,string label){
        // Native columns have a fixed byte width, not a character limit.
        int n=System.Text.Encoding.UTF8.GetBytes(label.AsSpan(),new Span<byte>(target,size-1));
        target[n]=0;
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

    internal static Road Course(int index,bool guides=false){
        string code=Tracks.Code[index];
        var road=new Road(Data(code),code,Data(code+"Drain"),Data(code+"Space"));
        if(guides && (!road.LoadGhostPace(Data("School."+code)) || !road.LoadProLine(Data("School.ProLines"))))
            throw new InvalidOperationException("Cannot load driver references for "+code);
        return road;
    }
    static void RegisterWords(int group,string[] words){
        byte* lines=stackalloc byte[48*words.Length];
        new Span<byte>(lines,48*words.Length).Clear();
        for(int i=0;i<words.Length;i++)Caption(lines+i*48,48,words[i]);
        if(drive_words(group,words.Length,lines)==0)throw new InvalidOperationException("Menu index mismatch");
    }
    static void RegisterCourses(){
        RegisterWords(0,Array.ConvertAll(Weather.Options,sky=>ClubGame.Skies[(int)sky]));
        var times=new string[ClubGame.Hours.Length];
        for(int i=0;i<times.Length;i++)times[i]=ClubGame.Hours[i]+"    "+ClubGame.HourCode[i];
        RegisterWords(1,times);
        RegisterWords(2,ClubGame.Level);
        RegisterWords(3,ClubGame.Stages);
        RegisterWords(4,ClubGame.SlowingModes);
        RegisterWords(5,ClubGame.RadioLabel);
        RegisterWords(6,ClubGame.InvalidReason);
        RegisterWords(7,ClubGame.PredictionLabels);
        RegisterWords(8,Array.ConvertAll(new[]{Discipline.Free,Discipline.Sprint,Discipline.TimeTrial,Discipline.Endurance},
            mode=>ClubGame.EventNames[(int)mode]));
        RegisterWords(9,ClubGame.Shift);
        RegisterWords(10,CupMenu.Starts);
        byte* text=stackalloc byte[52];
        for(int i=0;i<Tracks.Count;i++){
            new Span<byte>(text,52).Clear();
            Label(text,4,Tracks.Code[i]);
            Caption(text+4,44,ClubGame.TrackNames[i]);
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
            Label(text,8,ClubGame.RubberCodes[t]);
            Caption(text+8,24,ClubGame.Tyres[t]);
            if(drive_compound(i,t,Compound.All.Length,text)==0)throw new InvalidOperationException("Compound index mismatch");
        }
        for(int i=0;i<Model.All.Length;i++){
            var m=Model.All[i];
            var spec=new Spec(Setup.Factory(i));
            Label(text,24,m.file,false);
            Label(text+24,24,m.make);
            Caption(text+48,40,m.name);
            Label(text+88,12,m.code);
            Caption(text+100,16,i==0?"自己":i<Session.RosterSize?Session.DriverName(i):"");
            if(drive_car(i,Model.All.Length,text,m.year,(int)spec.limit,(int)MathF.Round(spec.PP),
                         m.Direct?1:0,initial,m.BumperBias,(int)MathF.Round(spec.hp),(int)MathF.Round(spec.mass))==0) throw new InvalidOperationException("Unmatched vehicle assets");
        }
    }

    [DllImport(Native)] static extern int drive_shelf(int group,int index,int n,byte* labels,int* membership);
    [DllImport(Native)] static extern void drive_catalogue_state(int* state);
    [DllImport(Native)] static extern void drive_player_paint(int encoded);
    [DllImport(Native)] static extern void drive_appearance_result(int ok,int rgb,int layers,int style,int rims,int arches,int wing,int kit);
    [DllImport(Native)] static extern void drive_m5_result(int ok,int car,int slot,int balance,int layers,int driver);
    static void RegisterShelves(){
        byte* text=stackalloc byte[64*3];int* membership=stackalloc int[Model.All.Length];
        void Add(int group,int row,StockShelf shelf){
            Caption(text,64,shelf.title);Caption(text+64,64,shelf.subtitle);Caption(text+128,64,shelf.country);
            for(int i=0;i<Model.All.Length;i++)membership[i]=(shelf.Matches(i)?1:0)|(shelf.Includes(i)?2:0);
            if(drive_shelf(group,row,Model.All.Length,text,membership)!=1)throw new InvalidOperationException("Catalogue shelf mismatch");
        }
        for(int i=0;i<ShowroomCatalogue.classes.Length;i++)Add(0,i,ShowroomCatalogue.classes[i]);
        Add(1,0,ShowroomCatalogue.all);int row=1;
        foreach(var region in ShowroomCatalogue.brands)foreach(var shelf in region)Add(1,row++,shelf);
    }

    static int Open(){
        byte[] font=Data("MenuGlyphs");
        byte[] dial=Data("ShiftDial");
        fixed(byte* p=font,q=dial)return drive_open(p,font.Length,q,dial.Length);
    }
    static void SendRadio(string note){byte* s=stackalloc byte[160];Caption(s,160,note);drive_radio_text(s);}
    static int Main()
    {
#if SWITCH_NX
        const bool test = false;
#else
        string replay = Environment.GetEnvironmentVariable("NX_REPLAY");
        bool books=Environment.GetEnvironmentVariable("NX_BOOK_TEST")!=null;
        bool courses=Environment.GetEnvironmentVariable("NX_LAPS_TEST")!=null;
        string tunerTest=Environment.GetEnvironmentVariable("NX_TUNER_TEST");
        string schoolTest=Environment.GetEnvironmentVariable("NX_SCHOOL_TEST");
        bool test = tunerTest!=null || schoolTest!=null || courses || books || replay != null || Environment.GetEnvironmentVariable("NX_MOTION_TEST") != null;
#endif
        int error = 0;
        bool scratch=false,verifiedCup=false,paintReported=false;
        try
        {
            if(!test)RegisterCourses();
            int launch=test?0:Open();
            if (!test && launch==0) return 1;
            int course=0;
            bool guides=launch==1 || launch>=4;
            var road=Course(course,guides);
            int id = Array.FindIndex(Model.All, x=>x.file=="R34");
#if !SWITCH_NX
            if(schoolTest!=null)return schoolTest=="guides"?SchoolTest.Guides(id):SchoolTest.Run(id,schoolTest=="all"||schoolTest=="fixture",schoolTest=="fixture");
            if(tunerTest!=null)return TunerTest.Run(road,id,tunerTest);
            if(courses)return CircuitTest.Run(id);
            if(books)return DriverBookTest.CheckBook(road,id);
            Session NewSession(bool demo) => new Weekend(road,id,demo).Run;
            if (replay != null) return MotionTest.Replay(replay, NewSession);
            if (test) return MotionTest.Check(NewSession(true));
#endif
            // A remote test always uses the factory selection and never
            // opens the user's records, even after aborting to the garage.
            DriverBook book=null;
            if(launch>=4){
                if(drive_scratch(1)!=1)throw new InvalidOperationException("Could not isolate the test profile");
                scratch=true;
                if(launch==9 && !DriverBook.ImportTestRecord(Data("Test.School99")))
                    throw new InvalidOperationException("Couldn't seed isolated master acceptance record");
                book=new DriverBook(id);
                if(launch==9 && (book.School.CountAt(9,3)!=9||book.School.medals[99]!=0||book.School.lesson!=98))
                    throw new InvalidOperationException("Wrong master test prefix");
            }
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
            RegisterCars(id);RegisterShelves();
            WeatherView.Upload();
            book?.Register();if(book!=null)DriverMenu.Name(book);
            if(drive_home_wanted()!=0){var photo=Data("HarbourPhoto");var depth=Data("HarbourDepth");var icons=Data("HarbourIcons");var motion=Data("HarbourMotion");
                fixed(byte* p=photo,d=depth,i=icons,m=motion)if(drive_harbour(p,photo.Length,d,depth.Length,i,icons.Length,m,motion.Length)!=1)throw new InvalidOperationException("Original Koyo Bay homepage assets");
            }
            using var sound = new DriveAudio(id,Data);
            WorkshopMenu workshop=null;
            CupMenu cups=null;
            SchoolMenu school=null;
            DriverMenu profileEditor=null;
            TunerMenu tuner=null;PaintMenu paintEditor=null;ArchiveMenu archive=null;int lastPaint=-1;var vinylOutput=new VinylOutput();var visualOutput=new VisualOutput();var registrations=new RegistrationOutput();
            Instructor testDriver=null;
            int parkedCar=id,freeRuns=0;bool freeReported=false;
            bool cupWorkshop=false,m5Reported=false;
            string lastRadio=null;
            var game=new Weekend(road,id,false,tune:book?.Tune,stock:book?.Tyres??0);
            var run=game.Run;
            float* pose=stackalloc float[Weekend.Size];
            float* axes=stackalloc float[44];
#if !SWITCH_NX
            bool trace = Environment.GetEnvironmentVariable("NX_INPUT_TEST") != null;
            bool careerTest=Environment.GetEnvironmentVariable("NX_CAREER_TEST")!=null;
            bool cupTest=Environment.GetEnvironmentVariable("NX_CUP_TEST")!=null;
            bool pitTest=Environment.GetEnvironmentVariable("NX_PIT_TEST")!=null;
            bool weatherTest=Environment.GetEnvironmentVariable("NX_SKY_TEST")!=null;
            if(weatherTest)for(int i=0;i<Tracks.Count;i++)WeatherView.Prepare(i,Sky.Storm,DayPart.Night);
            bool weekend=Environment.GetEnvironmentVariable("NX_WEEKEND_TEST")!=null;
            bool tuning=Environment.GetEnvironmentVariable("NX_TUNE_TEST")!=null;
            bool identityTest=Environment.GetEnvironmentVariable("NX_IDENTITY_TEST")!=null;
            bool tunerUi=Environment.GetEnvironmentVariable("NX_TUNER_UI_TEST")!=null;
            bool paintTest=Environment.GetEnvironmentVariable("NX_PAINT_TEST")!=null;
            bool catalogueTest=Environment.GetEnvironmentVariable("NX_CATALOGUE_TEST")!=null;
            int* catalogueState=stackalloc int[8];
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
                // A visual fixture only. Place the original model on a known
                // road station; neither the setup nor a result is ever saved.
                if(launch==10&&scratch&&(int)axes[43] is >=1 and <=4){
                    int k=(int)axes[43]-1;var final=DrivingSchool.Lessons[99];
                    int target=k==0?0:final.course;id=k==0?parkedCar:final.car;
                    if(course!=target){course=target;road=Course(target,true);}
                    var conditions=new WeekendPlan{course=target,sky=Sky.Day,period=DayPart.Noon};
                    WeatherView.Prepare(target,Sky.Day,DayPart.Noon);
                    if(drive_school_free(target,(int)new Spec(Setup.Factory(id)).limit,0)==0)throw new InvalidOperationException("Road camera venue");
                    game=new Weekend(road,id,false,2,1,options:conditions);run=game.Run;
                    int station=k switch{0=>1100,1=>1450,2=>12910,_=>18625};
                    int kmh=k switch {0=>148,1=>130,2=>144,_=>235};
                    run.player.car.Reset(station,k==2?1:0,kmh/3.6f);game.samples[0].Capture(run.player,true);
                    game.Write(pose);pose[28]=pose[29]=pose[30]=pose[34]=pose[35]=0;
                    visualOutput.Update(run,run.player.car.spec.setup);registrations.Update(run,null);drive_frame(pose);continue;
                }
                bool schoolFrame=false;
                if(book!=null && axes[9]>0){
                    axes[0]=0; // A garage action must not integrate menu time.
                    int request=(int)axes[9],value=(int)axes[10];
                    if(request==11){var world=Data("AtlasWorld");var coast=Data("AtlasCoast");var eifel=Data("AtlasEifel");var cards=Data("AtlasCards");
                        fixed(byte* w=world,c=coast,e=eifel,a=cards)if(drive_atlas(w,world.Length,c,coast.Length,e,eifel.Length,a,cards.Length)!=1)throw new InvalidOperationException("Original world relief atlas");
                    }else if(request==10){archive??=new ArchiveMenu(book);if(!archive.Input(value))archive=null;}
                    else if(request==9){
                        paintEditor??=new PaintMenu(book);
                        if(!paintEditor.Input(value)){paintEditor=null;action=2;axes[8]=book.Selected;}
                    }else if(request==8){
                        tuner??=new TunerMenu(book);
                        var outcome=tuner.Input(value);
                        if(outcome==TunerMenu.Result.Whole||outcome==TunerMenu.Result.Kit){
                            if(outcome==TunerMenu.Result.Kit){
                                workshop=new WorkshopMenu(book,tuner.DraftSlot,tuner.Offer.build);
                                if(!workshop.Input(0))workshop=null;
                            }
                            tuner=null;axes[8]=book.Selected;action=2;
                        }else if(outcome==TunerMenu.Result.Close)tuner=null;
                    }else if(request==7){
                        if(profileEditor==null)profileEditor=new DriverMenu(book);else if(!profileEditor.Handle(value))profileEditor=null;
                    }else if(request==6){
                        school??=new SchoolMenu(book);
                        var result=school.Input(value,game);
                        if(result==SchoolMenu.Action.Start){
                            testDriver=null;
                            book.Checkpoint();
                            var job=school.Job;
                            if(school.Guides){course=job.course;road=school.GuideRoad;}
                            else if(job.course!=course){course=job.course;road=Course(course,true);}
                            WeatherView.Prepare(course,job.sky,job.period);
                            var aids=new Assists{automatic=axes[19]>0,abs=axes[20]>0,tc=(int)axes[21],
                                stability=(int)axes[22],steer=(int)axes[23],corner=(int)axes[24],slowing=(int)axes[25]};
                            game=school.Guides?new Weekend(road,job,school.Key,school.GuideLevel,school.Watching,aids):new Weekend(road,school.Id,school.Watching,aids);
                            school.AttachReference(game,road);
                            id=job.car;run=game.Run;school.MarkRoad(road);schoolFrame=true;action=2;
                        }else if(result==SchoolMenu.Action.FreeTrial){
                            book.Checkpoint();course=school.GuideCourse;road=school.GuideRoad;id=book.Selected;
                            var cfg=new WeekendPlan{course=course,sky=Weather.Options[(int)axes[32]],period=(DayPart)(int)axes[33],
                                freeFly=axes[17]>0,freeConsumption=axes[18]>0};
                            var aids=new Assists{automatic=axes[19]>0,abs=axes[20]>0,tc=(int)axes[21],stability=(int)axes[22],
                                steer=(int)axes[23],corner=(int)axes[24],slowing=(int)axes[25]};
                            int tyre=(int)axes[27];if(tyre<0&&axes[34]>0)tyre=book.StartingTyre(cfg.sky);
                            book.Begin(id,course,cfg.sky,cfg.TimeOfDay);WeatherView.Prepare(course,cfg.sky,cfg.TimeOfDay);
                            game=new Weekend(road,id,false,2,1,book.Tune,book.Tyres,cfg,aids,(int)axes[26],tyre,axes[34]>0);
                            testDriver=null;freeReported=false;++freeRuns;
                            game.FreeTiming(book,(int)axes[26]);
                            run=game.Run;action=2;schoolFrame=true;
                        }else if(result==SchoolMenu.Action.Release){game.ReleaseStudy();schoolFrame=true;}
                        else if(result==SchoolMenu.Action.FinishRun){
                            book.Checkpoint();
                            // The borrowed car is never selected in the player's profile.
                            course=school.ReturnCourse;road=Course(course,guides);id=book.Selected;
                            game=new Weekend(road,id,false,tune:book.Tune,stock:book.Tyres);run=game.Run;
                            WeatherView.Prepare(course,Sky.Day,DayPart.Noon);
                            schoolFrame=true;action=2;
                        }
                        else if(result==SchoolMenu.Action.Close){school=null;}
                    }
                    else if(request==5){
                        var menu=cups??=new CupMenu(book,(int)axes[13],(int)axes[15],(int)axes[14],axes[35]>0);
                        if(value==13){menu.Resume();axes[8]=book.Selected;}
                        else switch(menu.Input(value)){
                            case CupMenu.Result.Start:
                                axes[6]=menu.Contract!=null?5:4;axes[8]=menu.Entry?.car??book.Selected;
                                axes[5]=1;action=2;
                                break;
                            case CupMenu.Result.Back:
                                cups=null;break;
                            case CupMenu.Result.Workshop:
                                workshop=new WorkshopMenu(book,menu.Slot);
                                cupWorkshop=workshop.Input(0);
                                if(!cupWorkshop){workshop=null;menu.Resume();}
                                axes[8]=book.Selected;action=2;
                                break;
                        }
                    }
                    else if(request==4){
                        workshop??=new WorkshopMenu(book);
                        if(!workshop.Input(value)){
                            workshop=null;
                            if(cupWorkshop){cups.Resume();cupWorkshop=false;axes[8]=book.Selected;}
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
                if(!schoolFrame && (action==2 || action==3)){
                    book?.Checkpoint();
                    Series season=axes[6]==4?cups.Entry:null;
                    id=season?.car??(int)axes[8];
                    var contract=axes[6]==5?cups.Contract:null;
                    var plan=contract??season?.Plan()??new WeekendPlan{
                        course=(int)axes[11],sky=Weather.Options[(int)axes[32]],period=(DayPart)(int)axes[33],
                        grid=(int)axes[12],level=(int)axes[13],startPosition=(int)axes[14],directing=axes[35]>0,
                        startMode=(int)axes[15],noContact=axes[16]>0,freeFly=axes[17]>0,freeConsumption=axes[18]>0
                    };
                    if(plan.course!=course){course=plan.course;road=Course(course,guides);}
                    bool automaticWet=axes[34]>0;
                    WeatherView.Prepare(course,plan.sky,plan.TimeOfDay);
                    if(contract!=null)book.BeginCommand(contract);
                    else if(season!=null)book.BeginCup(season);
                    else if(action==2)book?.Begin(id,course,plan.sky,plan.TimeOfDay);
                    var active=axes[9]>=0 && (season!=null || book?.Selected==id)?book:null;
                    var assists=new Assists{automatic=axes[19]>0,abs=axes[20]>0,tc=(int)axes[21],
                        stability=(int)axes[22],steer=(int)axes[23],corner=(int)axes[24],slowing=(int)axes[25]};
                    var tune=season!=null?book.Prepared(season):active?.Tune;
                    int stock=season!=null?book.EntryStock(season):active?.Tyres??0;
                    bool scheduled=season!=null || contract!=null;
                    int tyre=scheduled?-1:(int)axes[27];
                    if(tyre<0 && automaticWet && active!=null)
                        tyre=season!=null?book.AutoTyre(season,plan.sky):active.StartingTyre(plan.sky);
                    int serial=action==2 && axes[6]!=0 && axes[6]!=2 && active!=null?active.Briefing():0;
                    game=new Weekend(road,id,action==3,(int)axes[6],scheduled?plan.Length:(int)axes[7],tune,stock,plan,
                                     assists,scheduled?-1:(int)axes[26],tyre,automaticWet,season?.cup??0,
                                     active?.Team,season?.round??0,serial);
                    run=game.Run;
                    if(active!=null && run.TimeTrial && !run.ComputerDriver && action==2)
                        game.FreeTiming(active,(int)axes[26]);
                }
                if(game.Attempt==null && (axes[28]>0 || axes[29]>0))game.Service(axes[28]>0,axes[29]>0);
                if(run.directing){
                    if(action==1)game.Order(axes[30]>0,axes[31]>0,axes[36]>0,axes[37]>0);
                    run.Intervene(action==1?new PitWallInput(axes[38]>0,axes[39]>0,axes[40],axes[41],(int)axes[42]):default);
                }
                var command=new Command{analog=true,keyboard=false,up=axes[30]>0,down=axes[31]>0,
                    steer=axes[1],throttle=axes[2],brake=axes[3],handbrake=axes[4]};
                Instructor sampled=null;
                if((launch==7||launch==8||launch==9) && scratch && axes[43]>0 && game.Attempt!=null && !game.Watching)
                    sampled=testDriver??=(game.Standard?new Instructor(game.Run.player.car,Instructor.Skill(2),level:2):DrivingSchool.Marks[game.SchoolId].Teacher(game.Run.player.car));
                if(launch==8 && scratch && axes[43]>0 && game.FreeClock){
                    int level=freeRuns==1?2:0;
                    sampled=testDriver??=new Instructor(run.player.car,Instructor.Skill(level),level:level);
                }
                game.Update(action,axes[0],command,sampled);
                if(game.Attempt!=null){
                    bool about=school.View==2 && game.Attempt.Done;
                    school.Assess(game);
                    if(launch==9 && scratch && about){
                        int i=game.SchoolId;var a=game.Attempt;var tx=school.Result;var copy=new DriverBook(parkedCar);
                        bool ok=a.Valid && copy.School.medals[i]==3 && copy.School.times[i]>0 && copy.Races==0 && copy.CleanLaps==0 &&
                            copy.Victories==0 && copy.Selected==parkedCar && copy.Balance==book.Balance && copy.State==0;
                        if(i==99)ok&=copy.School.CountAt(9,3)==10 && copy.Balance==1925000 && copy.Copies(tx.gift)>0 && copy.Copies(tx.goldGift)>0;
                        drive_master_check(i,(int)a.job.sky,a.job.gates.Length,a.passed,a.job.Lap?1:0,(int)MathF.Round(a.seconds*1000),
                            tx.rank,tx.paid,tx.gift,tx.goldGift,ok?1:0);
                    }
                    if(launch==8 && scratch && about && game.Standard && !game.Watching){
#if !SWITCH_NX
                        Console.WriteLine($"Guide test: {game.Attempt.reason}, t={game.Attempt.seconds:F3}, s={run.player.car.s:F3}, steer assist={run.player.car.aids.steer}");
#endif
                        var copy=new DriverBook(parkedCar);bool valid=copy.State==0 && copy.Selected==parkedCar && copy.Balance==175000 &&
                            copy.School.advance==4 && copy.School.follow && copy.School.medals[0]==0 && copy.Races==0 && copy.CleanLaps==0 && copy.Victories==0;
                        drive_guide_check(course,game.GuideLevel,(int)MathF.Round(game.Attempt.seconds*1000),school.Result.rank,
                            (int)MathF.Round(school.Result.previous*1000),(int)MathF.Round(copy.School.standard[course]*1000),copy.Selected,valid?1:0);
                    }
                    if(launch==7 && scratch && about && !game.Standard){
                        int i=game.SchoolId;var a=game.Attempt;var copy=new DriverBook(parkedCar);
                        bool valid=copy.Selected==parkedCar && copy.Races==0 && copy.Victories==0 && copy.CleanLaps==0 &&
                            copy.Balance==book.Balance && copy.School.times[i]==book.School.times[i] && copy.School.medals[i]==book.School.medals[i];
                        drive_school_check(game.Watching?1:0,(int)a.reason,a.Valid?DrivingSchool.Marks[i].Medal(a.seconds):0,
                            (int)MathF.Round(a.seconds*1000),(int)MathF.Round(run.player.car.s*1000),school.Result.paid,copy.Balance,copy.School.medals[i],copy.Selected,valid?1:0);
                    }
                }
                else if(action!=0)book?.Observe(run);
                if(launch==8 && scratch && game.FreeClock && !freeReported && (freeRuns>1 || run.player.completed>0)){
                    freeReported=true;book.Checkpoint();
                    var clone=new DriverBook(parkedCar);var reload=BestLap.Load(id,course,run.sky,road.length,run.period);
                    bool ok=reload!=null && Math.Abs(reload.time-game.PersonalTime)<.001 && clone.State==0 && clone.Selected==parkedCar &&
                        clone.Races==0 && clone.CleanLaps==1 && clone.Balance==175000 && clone.School.standard[course]>0 && clone.School.medals[0]==0 &&
                        clone.FreeReference==1 && game.Reference==null;
                    drive_personal_check(freeRuns,(int)MathF.Round((reload?.time??0)*1000),
                        (int)MathF.Round(clone.School.standard[course]*1000),id,clone.CleanLaps,(int)clone.Balance,ok?1:0);
                }
                if(scratch && game.CommandRound>0 && run.Classified && !verifiedCup){
                    verifiedCup=true;
                    var copy=new DriverBook(id);
                    var c=copy.Career;
                    int flags=TeamRound.Calendar[0].Marks(run);
                    bool valid=copy.State==0 && copy.Races==0 && copy.Victories==0 && copy.CleanLaps==0 &&
                        c.Open(1) && !c.Open(2) && c.selected==1 && c.Completed==1 && c.best[0]==run.player.rank &&
                        c.marks[0]==flags && (flags&4)!=0 && copy.RaceSerial==1 &&
                        book.CareerBonus==TeamCareer.Bonus(0)*TeamCareer.Count(flags) &&
                        copy.Balance==175000+book.Award && copy.Team.drivers[0].starts==1 && copy.Tour.round==0;
                    drive_season(c.Completed,c.best[0],c.Points,copy.Balance,copy.Team.drivers[0].xp,valid?1:0);
                }
                if(scratch && run.mode==Discipline.Cup && run.Classified && !verifiedCup){
                    verifiedCup=true;
                    var copy=new DriverBook(id);
                    var t=copy.Tour;
                    var driver=copy.Team.drivers[0];
                    bool valid=copy.State==0 && copy.Races==0 && copy.Victories==0 && copy.CleanLaps==0 &&
                        t.cup==0 && t.round==1 && t.directing && t.history[0]==run.player.rank &&
                        t.points[0]==Series.Table[run.player.rank-1] && copy.Balance==175000+book.Award &&
                        driver.starts==1 && driver.rounds==1 && driver.xp>0;
                    drive_season(t.round,t.history[0],t.points[0],copy.Balance,driver.xp,valid?1:0);
                }
                game.Write(pose);
                pose[Weekend.CareerInfo+6]=book?.MarksGained??0;
                pose[Weekend.CareerInfo+7]=book?.CareerBonus??0;
                pose[28]=(drive_ns()-start)*1e-6f;
                pose[29]=game.Steps;
                pose[30] = run.time;
                pose[34] = GC.CollectionCount(0);
                long audioStart = drive_ns();
                sound.Update(run.player.car,axes[5]>0 && !run.Ended,action>=2);
                pose[35] = (drive_ns()-audioStart)*1e-3f;
                if(run.directing){var e=run.player;
                    var call=(run.time-run.CallStamp<2.2f?ClubGame.RaceReply(run.LastCall):null)??ClubGame.DriverMessage(e.ai.Intent,e.ai.Order);
                    if(call!=lastRadio){lastRadio=call;SendRadio(call);}
                }else lastRadio=null;
                if(launch==11&&scratch&&!m5Reported&&axes[43]>0){
                    m5Reported=true;book.Checkpoint();var copy=new DriverBook(parkedCar);
                    int target=Array.FindIndex(Model.All,m=>m.file=="Trueno");
                    bool good=copy.State==0&&copy.Selected==target&&copy.Vin==0&&copy.Slot==1&&
                        copy.Balance==125200&&copy.Card.name=="蘇蘭测试"&&copy.Card.number==8&&copy.Card.helmet==1&&
                        copy.Licensed(Edition.For(target,true))&&copy.Tune.Layers==6&&
                        WorkshopSession.Same(copy.Tune,Edition.For(target,true).build)&&copy.Races==0&&copy.Copies(target)==1;
                    drive_m5_result(good?1:0,copy.Selected,copy.Slot,(int)copy.Balance,copy.Tune.Layers,copy.Card.number);
                }
                if(launch==13&&scratch&&!paintReported&&axes[43]>0){
                    paintReported=true;book.Checkpoint();var copy=new DriverBook(parkedCar);var t=copy.Tune;var tag=copy.Card.plate;
                    int kit=t.splitter+10*t.skirts+100*t.diffuser;
                    bool valid=copy.State==0&&copy.Balance==175000&&copy.Vin==0&&copy.Slot==0&&t.enamel==0x33669a&&t.Layers==1&&t.marks[0].text=="NX EDIT"&&
                        copy.Style(0)?.Filled==true&&copy.Style(0).design.marks[0].text=="NX EDIT"&&tag.style==1&&tag.text=="B123GT"&&t.rims==1&&t.arches==1&&t.wing==1&&kit==111;
                    drive_appearance_result(valid?1:0,t.enamel,t.Layers,tag.style,t.rims,t.arches,t.wing,kit);
                }
                var appearance=paintEditor?.Preview??workshop?.Preview??run.player.car.spec.setup;
                visualOutput.Update(run,appearance);registrations.Update(run,book?.Card,profileEditor?.PreviewPlate);
                int currentPaint=appearance.enamel;
                if(currentPaint!=lastPaint){drive_player_paint(currentPaint);lastPaint=currentPaint;}
                vinylOutput.Update(appearance);
                drive_frame(pose);
#if !SWITCH_NX
                if(careerTest)Console.WriteLine($"career {++frame} {game.CommandRound} {run.directing} {run.PaceOrder} {pose[Weekend.CareerInfo+8]} {pose[Weekend.CareerInfo+9]} {run.player.resets} {book.Balance} {book.Career.Completed} {book.RaceSerial}");
                if(cupTest)Console.WriteLine($"cup {++frame} {run.mode} {run.cup} {run.directing} {run.PaceOrder} {(run.directing?run.player.ai.Order:0)} {(run.directing?run.PassSide:0)} {run.ticks} {run.player.resets} {book.Tour.round} {book.Balance} {book.Selected} {book.Vin}");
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
                if(paintTest)Console.WriteLine($"paintui {++frame} {(paintEditor!=null?1:0)} {book.Balance} {book.Vin} {book.Slot} {book.Tune.enamel} {book.Tune.Layers} {(book.Style(0)?.Filled==true?1:0)} {appearance.enamel} {appearance.Layers}");
                if(tunerUi)Console.WriteLine($"tunerui {++frame} {(tuner!=null?1:0)} {(workshop!=null?1:0)} {book.Selected} {book.Vin} {book.Slot} {book.Balance} {book.Tune.Layers} {(book.Tune.driftControls?1:0)}");
                if(catalogueTest){
                    var v=catalogueState;drive_catalogue_state(v);
                    Console.WriteLine($"catalogue {++frame} {v[0]} {v[1]} {v[2]} {v[3]} {v[4]} {v[5]} {v[6]} {v[7]} {book.Selected} {book.Vin} {book.Balance}");
                }
                if(identityTest){
                    var c=book.Card;
                    Console.WriteLine($"identity {++frame} {(profileEditor!=null?1:0)} {book.State} {book.Balance} {book.Vin} {book.Slot} {c.name} {c.number} {c.plate.style} {c.plate.region} {c.plate.text} {c.helmet} {c.decoration} {c.ink} {c.visor} {c.overall} {c.seams} {c.gloves}");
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
            if(scratch && drive_scratch(0)!=1)error=-1;
            if (!test) drive_close(error);
        }
        return error == 0 ? 0 : 1;
    }
}
