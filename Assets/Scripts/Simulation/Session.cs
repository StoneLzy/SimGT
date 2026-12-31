using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    public enum Service { None, Booked, Entry, Stop, Exit }
    public enum PitReason { Manual, Mandatory, Energy, Tyres, Surface, Impact }
    public enum Invalid { None, Limits, Barrier, Reset, Service, Contact, ShortStart }
    public sealed class Entrant
    {
#if SIMGT_ONLINE
        // The host resolves duplicate names after the local driver card has
        // been loaded. Keep this per-entry label out of the saved profile.
        public string name{get;internal set;}
#else
        public readonly string name;
#endif
        public readonly Vehicle car;
        public readonly Driver ai;
        public int level=>ai.level;
        public int drySet;
        public readonly int id;
        public float clock,lapStart,best,last,lastSplit,lastSplitAt,finish;
        public TimePenalties penalties;
        public float penalty{get=>penalties.Seconds;set=>penalties=new TimePenalties{other=value};}
        public float flagTime,flagSpeed;
        public int flagPlace;
        internal float energyAtStart,energyPerMetre,energyAtReading,rangeAtReading,rescueWait;
        public float Range=>energyPerMetre>1e-7f?car.Stored/energyPerMetre:float.PositiveInfinity;
        public float split1,split2,best1,best2,best3,gate;
        public int completed,rank,sector,stops,lastSector;
        // A grid box belongs to a driver, not to the live standings.
        public int startPosition {get;internal set;}
        public float priorSplit,record1,record2,record3;
        public bool splitValid,shortFirst;
        public bool started,done,wrongWay,wide,manualTyres;
        internal bool crossingPit,manualDriver,followGrid;
        internal int excursionTicks;
        public int ReturnSeconds{get;internal set;}
        internal bool Human=>manualDriver&&!done&&!Guided;
        // A retracting lamp is part of the race pose. Keep it in the
        // simulation timeline rather than letting replays inherit the last
        // position the user selected in live play.
        public bool lowBeam,manualLights;
        public float lampTravel=-1;
        public WiperMotor wipers;
        internal float incomingWater;
        public void MoveLights(float dt){
            float target=lowBeam?1:0;
            if(lampTravel<0)lampTravel=target;
            else if(lampTravel!=target)lampTravel=Approach(lampTravel,target,dt*HeadlampLinkage.Speed(car.spec.setup.car));
        }
        public Service service;
        public PitReason booking{get;internal set;}
        public float InspectionSeconds{get;internal set;}
        public bool Inspecting=>InBox&&boxTime>=FittingTime&&boxTime<WheelService;
        public Tyre order;
        public bool keepSet,skipSupply,supplyStopped;
        internal bool fitted;
        internal float acquiredAt,blendLength,drop;
        internal V2 captureError,captureSlope;
        internal bool blendLink;
        public bool CanChooseTyres=>service==Service.Entry;
        public bool CanChooseSupply=>CanChooseTyres||InBox&&!supplyStopped&&boxTime<WheelService;
        public int PlannedEnergy=>skipSupply?0:energyOrder;
        public int energyOrder;
        public float serviceTime,energyBefore,requested,delivered;
        public float Flow=>car.spec.model.Electric?16f:3.4f;
        public float FittingTime=>keepSet?.86f:Session.ServiceSeconds;
        public float WheelService=>FittingTime+InspectionSeconds;
        public float EstimateService(){
            float amount=Min(PlannedEnergy,Max(0,car.Capacity-car.Stored));
            return WheelService+(amount>.001f?.74f+amount/Flow:0);
        }
        public bool Fuelling=>InBox&&!supplyStopped&&requested>0&&boxTime>=WheelService;
        public bool TyreWork=>InBox&&!keepSet&&boxTime<=Session.ServiceSeconds;
        public float boxTime,station,stall,pitV,initial,heading,stuck,cooldown;
        internal float pitRemainder,approachSpeed;
        internal bool released;
        public int pitLap,contacts,resets;
        public float serviceQueue;
        public Invalid invalid,previous;
        // Keep the first reason, even when a later service or reset also
        // marks the lap. Both record columns use the same crossing clock.
        public float incidentAt=-100,markedBest;
        public bool lastEligible{get;internal set;}
        // Safety objectives are distinct from lap records: a clean in/out
        // lap is still safe, a wall hit after pit service is not.
        internal bool lapIncident;
        public int safeLaps{get;internal set;}
        public static bool Incident(Invalid kind)=>kind==Invalid.Contact||kind==Invalid.Limits||kind==Invalid.Barrier;
        public float lapTime=>done?last:started?Max(0,clock-lapStart):0;
        public bool Guided=>service>=Service.Entry;
        public bool InBox=>service==Service.Stop;
        // Never subtract the clock from a synthetic distance. Over a
        // 700 km offset a float would lose the last 62 milliseconds.
        internal bool AheadOf(Entrant other){
            if(done!=other.done)return done;
            if(!done)return car.s>other.car.s||car.s==other.car.s&&id<other.id;
            return finish<other.finish||finish==other.finish&&flagPlace<other.flagPlace;
        }
        public Entrant(int id,string name,Vehicle car,float skill,int learned=0)
        {
            this.id=id;this.name=name;this.car=car;
            ai=new Driver(car,skill,id,learned);order=car.tyre;energyOrder=car.Capacity;
        }
        public void Mark(Invalid reason){
            if(reason==Invalid.Reset||Incident(reason))lapIncident=true;
            if(invalid!=Invalid.None||reason==Invalid.None)return;
            invalid=reason;incidentAt=clock;
        }
        internal void BeginLap(){
            invalid=Invalid.None;lapIncident=false;incidentAt=-100;
        }
    }
    public sealed partial class Session
    {
        public readonly Road road;
        public readonly Discipline mode;
        public readonly Sky sky;
        public readonly DayPart period;
        public readonly WaterPaths paths;
        public readonly int laps;
        public bool noContact{get;private set;}
        public readonly Entrant[] field;
        public readonly Entrant player;
        public readonly bool demo,directing;
        public bool ComputerDriver=>demo||directing;
        public int Finishers{get;private set;}
        public int Pending=>field.Length-Finishers;
        public float LastFlag{get;private set;}
        public float time,focusTime;
        public const float ServiceSeconds=5.8f;
        public int ticks,lapSerial;
        internal Action<Entrant,Entrant,float> impactObserver {get;set;}
        public bool suggestWet;
        public int[] TyreOptions{get;private set;}=Compound.Order;
        public void SetPitStock(int mask){
            int installed=(int)player.car.tyre;
            mask|=1<<installed;
            TyreOptions=Array.FindAll(Compound.Order,t=>(mask&(1<<t))!=0);
            if(Array.IndexOf(TyreOptions,(int)player.order)<0)player.order=player.car.tyre;
        }
        public readonly float PitSpeed;
        public readonly string PitLabel;
        public bool NeedsPit=>mode==Discipline.Endurance;
        public bool TimeTrial=>mode==Discipline.TimeTrial;
        public bool FreeRun=>mode==Discipline.Free;
        public bool OpenLaps=>FreeRun||TimeTrial;
        public readonly bool constantSupplies;
        public bool LightsAt(Entrant e)=>road.ApproachTunnel(e.car.s,e.Guided)||Weather.AutomaticLights(sky,period,time);
        public bool Ended=>player.done;
        public bool Classified{get;private set;}
        public float PlayerTime{get; private set;}
        static readonly string[] Names={"YOU","K. NODA","M. REYES","L. CHEN","N. HAYES","J. MORENO","R. SATO","E. COSTA"};
        public static int RosterSize=>Names.Length;
        public readonly RaceLessons learning;
        public static string DriverName(int id)=>Names[id];
        public const int Levels=5;
        public readonly int difficulty,cup;
        // Stable identities in Names order. Grid position, weekend mood
        // and global difficulty never promote or demote a driver.
        public static int DriverLevel(int id)=>id switch{
            0=>83,1=>68,2=>39,3=>87,4=>24,5=>75,6=>96,7=>53,_=>60
        };
        public static float Ability(int level,int driver)=>Ability(level,driver,0);
        public static float Ability(int level,int driver,int learned){
            learned=Limit(learned,0,99-DriverLevel(driver));
            if(driver==0)return 1+learned*.00175f;
            float challenge=Limit(level,0,Levels-1)/(float)(Levels-1);
            float rating=(DriverLevel(driver)+learned)*.01f;
            // Keep room for different skills even at the two extremes.
            float span=.124f+.084f*(1-Sq(2*challenge-1));
            return .436f+.516f*challenge+(rating-.52f)*span;
        }
        readonly Command[] commands;
        // One-based. A missing choice in old saves keeps the historic P5
        // (last for a smaller field). Temporary smaller grids clip locally.
        public static int GridPosition(int requested,int entries)
            =>Limit(requested>0?requested:5,1,Math.Max(1,entries));
        public Session(Road road,Setup setup,Assists aids,Discipline mode,Sky sky,int laps,int difficulty,bool demo=false,int entries=8,DayPart period=DayPart.Noon,int championship=0,int preferredDry=-1,int initialEnergy=-1,string driverName=null,bool directing=false,bool rolling=false,int interval=0,TeamBook academy=null,bool freeFly=false,bool freeConsumption=false,bool multiplayer=false,int startPosition=0,bool noContact=false,bool openGrid=false)
        {
            this.road=road;this.mode=mode;this.noContact=noContact;this.sky=sky;this.demo=demo;this.period=Weather.ClockFor(sky,period);
            this.directing=directing&&!demo&&!OpenLaps;
            constantSupplies=FreeRun&&!freeConsumption;
            bool flying=TimeTrial||FreeRun&&freeFly;
            if(Weather.WetWeekend(sky))paths=new WaterPaths(road);
            this.laps=OpenLaps?int.MaxValue:NeedsPit?Math.Max(4,laps):Math.Max(1,laps);
            this.difficulty=Limit(difficulty,0,Levels-1);
            networkGrid=multiplayer;
            cup=mode==Discipline.Cup?championship:0;
            PitSpeed=PitRegulations.Speed(road.code,mode,cup);
            PitLabel=PitRegulations.Label(road.code,mode,cup);
            var roster=EntryList.Roster(setup.car,cup,OpenLaps&&!multiplayer?1:entries);
            int count=roster.Length;
            if(academy!=null&&!OpenLaps&&!demo&&count>1){
                academy.Validate();learning=new RaceLessons(academy,count);
            }
            this.rolling=rolling&&!OpenLaps;
            spacing=Interval(interval);
            convoySpeed=this.rolling?road.FormationSpeed(count,spacing,sky):0;
            Spec reference=null;
            float aim=count==1?0:EntryList.Target(setup,cup,preferredDry,out reference);
            bool club=openGrid&&!demo&&!multiplayer&&(mode==Discipline.Sprint||mode==Discipline.Endurance);
            field=new Entrant[count];commands=new Command[count];
            int grid=GridPosition(multiplayer||demo||OpenLaps?0:startPosition,count)-1;
            for(int i=0;i<count;i++){
                int slot=i==0?grid:i<=grid?i-1:i;
                int learned=learning!=null?academy.Gained(i):0;
                float skill=Ability(this.difficulty,i,learned);
                var tune=(i==0?setup:EntryList.Opponent(roster[i],i,aim,Sky.Day,cup)).ForWeather(sky);
                if(club&&i>0)EntryList.MatchCompact(tune,reference,aim);
                int dry=i==0&&preferredDry>=0&&preferredDry<Compound.All.Length?preferredDry:tune.tyre;
                if(i>0)tune.tyre=Weather.GridTyre(sky,dry);
                // A stationary free run starts just before the timing line on
                // every course, even where the real grid is beyond the line.
                float start=flying?road.TrialEntry:FreeRun?-32f:this.rolling?FormationStart(slot):road.GridLine-7-road.GridPitch*slot;
                var here=road.At(start).p;
                float wet=Weather.Film(sky,0,here.x,here.z);
                var v=new Vehicle(road,tune,i==0&&!ComputerDriver?aids:new Assists{stability=3,tc=3},wet,i==0?initialEnergy:-1);
                v.paths=paths;v.flood=Weather.Flood(sky,0,here.x,here.z);
                v.wearRate=constantSupplies?0:NeedsPit?road.EnduranceWear:1;
                v.Reset(start,flying?road.At(start).line*.77f:FreeRun||this.rolling?0:slot%2==0?-2.25f:2.25f,
                    flying?road.TrialSpeed(v,sky):convoySpeed);
                var who=new Entrant(i,i==0&&!string.IsNullOrWhiteSpace(driverName)?driverName:Names[i],v,skill,learned){startPosition=multiplayer?0:slot+1,rank=slot+1,started=start>=0,drySet=dry,manualDriver=i==0&&!ComputerDriver};
                who.energyAtReading=who.energyAtStart=v.Stored;
                who.followGrid=!OpenLaps&&!this.rolling;
                if(paths!=null){
                    who.incomingWater=Weather.Rate(sky,0,here.x,here.z)*(1-road.Roof(start));
                    who.wipers.Prime(tune.car,i,who.incomingWater);
                }
                // Resolve each grid slot with the same clock and tunnel
                // rule as the race. Set the mechanical stop before the
                // first car pose, including on a restart.
                who.lowBeam=LightsAt(who);
                who.MoveLights(0);
                who.pitLap=Math.Max(1,this.laps/2+(this.laps>=6?i%3-1:i%4==1?-1:i%4==2?1:0));
                who.stall=road.Stall(i);
                field[i]=who;
            }
            player=field[0];
            if(this.directing&&learning!=null)player.ai.PrepareDriver(academy);
            if(this.directing)player.ai.Radio(DriverOrder.Balance);
        }
        public float PitOutTime(Entrant e)
        {
            var v=e.car;
            float limit=PitSpeed;
            float laneDist=road.PitArc(road.exit);
            if(e.Guided)
                return time+(laneDist-road.PitArc(v.s-e.station))/limit+
                    (e.service==Service.Exit?0:Max(0,(e.InBox?e.serviceTime:e.EstimateService())-e.boxTime)+2.7f);
            float toGate=road.Wrap(road.entry-v.s);
            float average=e.completed>0&&e.last>0?Clamp(road.length/e.last,19,51):road.ClubApron?26:34;
            float approach=toGate/Lerp(average,Clamp(v.GroundSpeed,10,57),.64f*Sat(1-toGate/255));
            return time+approach+laneDist/limit+e.EstimateService()+3;
        }
        public Tyre Forecast(Entrant e,float exit,float x,float z){
            Tyre choice=Weather.Recommend(sky,exit,x,z);
            if(choice!=Tyre.Sport)return choice;
            int dry=e.drySet;
            if(!Compound.All[dry].rain)return (Tyre)dry;
            return e.car.spec.model.Competition?Tyre.RaceMedium:Tyre.Sport;
        }
        public Tyre Suggested(Entrant e){
            var p=road.At(road.exit).p;
            Tyre best=Forecast(e,PitOutTime(e),p.x,p.z);
            if(e!=player||Array.IndexOf(TyreOptions,(int)best)>=0)return best;
            foreach(int id in TyreOptions)
                if(Compound.All[id].rain==Compound.All[(int)best].rain)return (Tyre)id;
            return e.car.tyre;
        }
        public void Supply(bool enable,bool full=false){
            var e=player;
            if(!e.CanChooseSupply)return;
            e.skipSupply=!enable;
            if(enable&&(full||e.energyOrder<=0))e.energyOrder=e.car.Capacity;
            if(!e.InBox)return;
            e.requested=Min(e.PlannedEnergy,Max(0,e.car.Capacity-e.energyBefore));
            e.serviceTime=e.WheelService+(e.requested>.001f?.74f+e.requested/e.Flow:0);
        }
        public void EndFill(){
            if(!player.Fuelling)return;
            player.supplyStopped=true;
            player.requested=player.delivered;
            player.serviceTime=Min(player.serviceTime,player.boxTime+.37f);
        }
        public void Request(bool suggest=false)
        {
            if(player.Guided||Ended||!OpenLaps&&player.completed+1>=laps)return;
            player.service=player.service==Service.Booked?Service.None:Service.Booked;
            player.booking=player.InspectionSeconds>0?PitReason.Impact:PitReason.Manual;
            if(directing){
                manualStrategy=player.service==Service.None;
                cancelledStop=manualStrategy?player.completed:-1;
            }
            if(suggest&&player.service==Service.Booked&&!player.keepSet&&!player.manualTyres&&Weather.WetWeekend(sky))
                player.order=Suggested(player);
        }
        // Both garage frontends cycle through the same entitled compounds.
        // Slot zero leaves the current set on the car.
        public bool CyclePitTyre(int step){
            var e=player;
            if(e.InBox||e.service==Service.Exit||demo)return false;
            int current=e.keepSet?0:Array.IndexOf(TyreOptions,(int)e.order)+1;
            int next=(current+step+TyreOptions.Length+1)%(TyreOptions.Length+1);
            if(next==0){
                e.keepSet=true;e.manualTyres=true;
                if(!e.Guided&&e.energyOrder==0)e.energyOrder=e.car.Capacity;
            }else SelectTyre((Tyre)TyreOptions[next-1]);
            return true;
        }
        public void SelectTyre(Tyre compound)
        {
            if(player.InBox||player.service==Service.Exit||Ended||Array.IndexOf(TyreOptions,(int)compound)<0)return;
            player.order=compound;player.manualTyres=true;player.keepSet=false;
        }
        public void Reposition(Entrant e)
        {
            if(e.Guided||e.done)return;
            e.excursionTicks=e.ReturnSeconds=0;
            float s=e.car.s;
            if(!e.started)s=Min(-.5f,s);
            float d=road.At(s).line*.5f;
            if(!noContact)
                foreach(var q in field)if(q!=e&&!q.Guided&&Abs(road.Signed(q.car.s-s))<7)d=q.car.d>0?-2.5f:2.5f;
            e.car.Reset(s,d,0);
            e.Mark(Invalid.Reset);e.resets++;e.stuck=0;e.ai.Clear();e.cooldown=2.6f;
            if(!OpenLaps)e.penalties.recoveries++;
        }
        // Count consecutive off-track simulation ticks. Total offTime is
        // cumulative telemetry and would incorrectly add unrelated excursions.
        // Pausing, watching replays and dropped render frames do not run a clock.
        internal void TrackReturn(Entrant e){
            const int grace=(int)(3f/Step+.5f),second=(int)(1f/Step+.5f);
            var v=e.car;
            if(!e.Human||guidanceLocked||e.crossingPit||e.cooldown>0||v.outside!=4||
                road.InPitMouth(v.s,v.d,v.current)){
                e.excursionTicks=e.ReturnSeconds=0;return;
            }
            if(v.airborne>0)return;
            int elapsed=++e.excursionTicks-grace;
            if(elapsed<0)return;
            if(elapsed>=5*second)Reposition(e);
            else e.ReturnSeconds=5-elapsed/second;
        }
        // Freeze the sector and its pre-crossing reference. The rolling lap
        // clock, a reset and the subsequent record commit cannot alter this card.
        void Split(Entrant e,int sector,float interval,float stamp){
            e.lastSector=sector;e.lastSplit=interval;e.lastSplitAt=stamp;
            float personal=sector==1?e.record1:sector==2?e.record2:e.record3;
            float session=sector==1?e.best1:sector==2?e.best2:e.best3;
            e.priorSplit=session>0&&(personal<=0||session<personal)?session:personal;
            e.shortFirst=ShortGrid&&e.completed==0;
            e.splitValid=e.invalid==Invalid.None;
        }
        void Timing(Entrant e,float oldS)
        {
            var v=e.car;
            // Station is continuous across the finish. Interpolate the instant
            // the front reference crosses each line inside the 240 Hz tick.
            float Crossing(float line)=>v.s>oldS?time-Step*Math.Clamp((v.s-line)/(v.s-oldS),0,1):time;
            if(e.done)return;
            e.clock=time;
            if(!e.started&&v.s>=0&&oldS<0){
                e.started=true;e.wide=false;e.lapStart=Crossing(0);e.BeginLap();e.sector=0;
            }
            if(!e.started)return;
            e.wrongWay=!e.Guided&&v.GroundSpeed< -3.5f;
            if(!e.Guided){
                if(v.outside==4&&v.airborne==0||e.crossingPit){
                    // The entry fan can be wider than the car before it
                    // reaches the auto-capture line. Defer the decision
                    // until it actually enters or abandons the pit branch.
                    float at=road.Signed(v.s);
                    e.crossingPit=at>=road.entryOpen&&at<road.entryDivider&&
                        v.d*road.side>v.current.width+.1f&&v.GroundSpeed>0;
                    if(!e.crossingPit){e.wide=true;e.Mark(Invalid.Limits);}
                }
                if(v.impact>2.3f){
                    e.Mark(Invalid.Barrier);
                    // Peak normal closing speed, never the vehicle's road
                    // speed. A glancing rub does not require a pit stop.
                    if(directing&&v.impact>9){
                        e.InspectionSeconds=Max(e.InspectionSeconds,Clamp(2.4f+.32f*(v.impact-9),2.4f,7));
                        e.booking=PitReason.Impact;
                    }
                }
            }else{e.crossingPit=false;e.Mark(Invalid.Service);}
            float origin=e.completed*road.length,stride=v.s-origin;
            if(e.sector==0&&stride>=road.sector1){
                float stamp=Crossing(origin+road.sector1);
                e.split1=stamp-e.lapStart;Split(e,1,e.split1,stamp);e.sector=1;
            }
            if(e.sector==1&&stride>=road.sector2){
                float stamp=Crossing(origin+road.sector2);
                e.split2=stamp-e.lapStart-e.split1;Split(e,2,e.split2,stamp);e.sector=2;
            }
            if(e.sector!=2||stride<road.length)return;
            float finishAt=Crossing(origin+road.length);
            e.last=finishAt-e.lapStart;e.previous=e.invalid;
            if(!e.lapIncident)e.safeLaps++;
            if(learning!=null&&e.invalid==Invalid.None)learning.results[e.id].clean++;
            Split(e,3,e.last-e.split1-e.split2,finishAt);
            // This point requires all three gates. An untimed run-up never
            // arrives here. A standing start beyond the line is timed, but
            // its shorter distance cannot set a clean record or ghost.
            if(e.shortFirst&&e.previous==Invalid.None)e.previous=Invalid.ShortStart;
            e.lastEligible=e.last>0&&float.IsFinite(e.last);
            if(e.lastEligible&&e.previous!=Invalid.None&&(e.markedBest==0||e.last<e.markedBest))
                e.markedBest=e.last;
            if(e.lastEligible&&e.previous==Invalid.None){
                if(e.best==0||e.last<e.best)e.best=e.last;
                if(e.best1==0||e.split1<e.best1)e.best1=e.split1;
                if(e.best2==0||e.split2<e.best2)e.best2=e.split2;
                if(e.best3==0||e.lastSplit<e.best3)e.best3=e.lastSplit;
            }
            if(!OpenLaps&&e.wide)e.penalties.excursions++;
            e.wide=false;
            e.completed++;e.sector=0;e.lapStart=finishAt;e.BeginLap();
            // The finish line also splits an in-lap from an out-lap.
            if(e.Guided)e.Mark(Invalid.Service);
            if(v.spec.model.lapHybrid)v.kers.CrossLine();
            if(e==player)lapSerial++;
            e.ai.pace.Build(v,e.ai.skill);
            if(!OpenLaps&&e.completed>=laps){
                if(NeedsPit&&e.stops==0)e.penalties.missedStops++;
                e.flagTime=finishAt;e.flagPlace=++Finishers;e.flagSpeed=v.Speed;
                // A second car can cross in this same 1/240 s step
                // but a fraction of a millisecond earlier.
                foreach(var prior in field)if(prior.done&&prior.flagTime>finishAt){
                    prior.flagPlace++;e.flagPlace--;
                }
                LastFlag=Max(LastFlag,finishAt);
                e.finish=finishAt-StartDelay+e.penalty;e.done=true;e.clock=finishAt;
                e.ai.FinishRun();
                if(e==player)PlayerTime=finishAt-StartDelay;
            }
        }
        void BeginPit(Entrant e,bool natural=false)
        {
            var v=e.car;
            // The guided limiter takes over both shafts until pit exit.
            v.coupling.Reset(v.spec);v.kers.Disengage();
            e.released=e.fitted=e.supplyStopped=e.skipSupply=false;
            e.boxTime=e.requested=e.delivered=e.pitRemainder=0;
            e.service=Service.Entry;e.station=Round(v.s/road.length)*road.length;
            e.acquiredAt=v.s-e.station;e.blendLength=road.AlignDistance(e.acquiredAt);
            if(natural&&suggestWet&&!e.keepSet&&!e.manualTyres&&Weather.WetWeekend(sky))
                e.order=Suggested(e);
            e.blendLink=natural&&(road.OnLink(e.acquiredAt)||road.OnLink(e.acquiredAt+22));
            if(e.blendLink){
                // A late turn-in at a cut-through (Spielberg) already has
                // independent pit stationing. Join in world space so the
                // nose, velocity and ride height are continuous at capture.
                float x=e.acquiredAt;
                V2 Path(float t)=>road.ServicePoint(t,road.At(t).lane);
                V2 tangent=(Path(x+1.2f)-Path(x-1.2f))/2.4f;
                e.blendLength=Clamp(17/Max(.45f,tangent.Length),13,35);
                e.captureError=v.position-Path(x);
                e.captureSlope=V2.Heading(v.yaw)*tangent.Length-tangent;
                road.ServiceProfile(x,v.current.lane,v.current,out float level,out _,out _);
                e.drop=v.height-level;
            }
            e.initial=v.d-v.current.lane;
            float entrySlope=(road.At(e.acquiredAt+1).lane-road.At(e.acquiredAt-1).lane)*.5f;
            e.heading=Clamp(Tan(WrapAngle(v.yaw-v.current.t.Angle))-entrySlope,-.31f,.31f);
            e.pitV=Max(3,v.Speed);
            e.approachSpeed=Max(PitSpeed,e.pitV);
            e.Mark(Invalid.Service);
        }
        static bool UsesFastLane(Entrant e,Entrant parked)
        {
            // Leave the whole entrance and exit curve unoccupied. A
            // neighbouring team can have a jack sticking out at either end.
            return e.service==Service.Entry?e.stall>parked.stall+20.6f:
                   e.service==Service.Exit&&e.stall<parked.stall-20.6f;
        }
        bool CanRelease(Entrant e)
        {
            foreach(var q in field){
                if(q==e||!q.Guided||q.done)continue;
                float gap=q.car.s-q.station-e.stall;
                if(gap>=0){
                    if(gap<6.75f)return false;
                    continue;
                }
                if(!UsesFastLane(q,e)||q.service==Service.Exit&&!q.released)continue;
                // Through traffic has priority. Check the distance it can
                // cover while the nose of this car swings out of the bay.
                if(-gap<7+2.12f*q.pitV)return false;
            }
            return true;
        }
        void PitStep(Entrant e,float dt)
        {
            e.ai.PitConstraint();
            var v=e.car;
            float rel=(v.s-e.station)+e.pitRemainder;
            float goal=road.PitTarget(rel,PitSpeed);
            if(e.service==Service.Entry)goal=Min(goal,e.approachSpeed);
            float remain=e.stall-rel,arc=road.PitArc(rel),room=float.PositiveInfinity;
            float dist=road.PitArc(road.exit)-arc;
            bool waiting=e.service==Service.Exit&&!e.released;
            if(waiting&&(e.released=noContact||CanRelease(e)))waiting=false;
            if(waiting)goal=0;
            // A car rejoining in a bend can brake while the next car is
            // still on the limiter. Open the gap progressively and keep
            // tracking the lead car's real motion across the hand-off.
            float margin=5.71f+3.65f*Smooth((74-dist)/52);
            void Follow(float gap,float speed){
                float free=gap-margin;
                float target=Min(speed+free*1.14f,Sqrt(speed*speed+11.4f*Max(0,free)));
                room=Min(room,Max(0,gap-5.55f));
                goal=Min(goal,Max(0,target));
            }
            if(!noContact)foreach(var q in field){
                if(q==e||q.done)continue;
                if(q.Guided){
                    float ahead=q.car.s-q.station;
                    if(ahead<rel||ahead==rel&&q.id>e.id)continue;
                    if((q.InBox||q.service==Service.Exit&&!q.released)&&UsesFastLane(e,q))continue;
                    Follow(road.PitArc(ahead)-arc,q.pitV);
                }else if(e.service==Service.Exit){
                    // Leave priority to an approaching car on the race track.
                    if(dist<38){
                        float beyond=road.Signed(q.car.s-road.exit);
                        if(beyond>=0&&beyond<28&&Abs(q.car.d-v.d)<3.14f)
                            Follow(dist+beyond,Max(0,q.car.GroundSpeed));
                    }
                    float waitAt=road.MergeHold;
                    float until=dist-waitAt;
                    if(until<0||until>49)continue;
                    float raceDist=road.Signed(road.exit+16-q.car.s);
                    float closing=q.car.GroundSpeed;
                    if(closing<8||raceDist<0)continue;
                    float arrival=raceDist/closing;
                    float merge=(dist+16)/Max(waitAt>50?PitSpeed:goal,.1f);
                    // A queue leaving the stop line on a long acceleration
                    // lane spends extra time accelerating to the limiter.
                    if(waitAt>50)merge+=Sq(Max(0,PitSpeed-e.pitV))/(2*3.65f*PitSpeed);
                    bool conflict=arrival<merge+1.32f&&arrival>merge-1.22f;
                    if(waitAt>50){
                        // The first conflict is at the beginning of the taper,
                        // not its end. Account for a passing car braking as it
                        // approaches T1, even if it has not yet lifted.
                        float early=(dist-43)/PitSpeed;
                        float swept=Max(closing*early*.54f,closing*early-5*Sq(early));
                        conflict=arrival<merge+2.15f&&raceDist+1.5f>swept;
                    }
                    if(conflict){
                        goal=Min(goal,Sqrt(2*5.55f*Max(0,until)));
                    }
                }
            }
            if(goal<1&&!e.InBox&&(remain>1||e.service==Service.Exit))e.serviceQueue+=dt;
            if(e.service==Service.Entry){
                float stop=Max(0,remain)*2*4.2f;
                // Trail off before the diagonal turn into a bay, then
                // straighten the steering as the car comes onto its marks.
                goal=Min(goal,Sqrt(Min(stop,67+8.96f*Max(0,remain-16))));
                // Do not start wheel work while the car is still rolling.
                // pitRemainder preserves sub-millimetre motion on late laps.
                if(remain<=.0005f&&e.pitV<=.04f){
                    e.service=Service.Stop;e.boxTime=0;e.pitV=0;
                    e.energyBefore=v.Stored;e.delivered=0;
                    e.requested=Min(e.PlannedEnergy,Max(0,v.Capacity-e.energyBefore));
                    e.serviceTime=e.EstimateService();
                }
            }
            if(e.service==Service.Exit&&-remain<18)
                goal=Min(goal,8.7f+Max(0,-remain-15)*.47f);
            if(e.service==Service.Stop){
                e.boxTime+=dt;
                goal=0;
                // Wheel service precedes the fuel connection. Only add the
                // measured quantity, carrying its mass into the next stint.
                if(!e.fitted&&e.boxTime>=e.FittingTime){
                    if(!e.keepSet)v.Fit(e.order);
                    e.fitted=true;
                }
                if(e.Fuelling){
                    e.delivered=Clamp((e.boxTime-e.WheelService-.37f)*e.Flow,0,e.requested);
                    v.ServiceEnergy(e.energyBefore+e.delivered);
                }
                if(e.boxTime>=e.serviceTime){
                    if(!e.keepSet||e.delivered>.01f||e.InspectionSeconds>0)e.stops++;
                    e.service=Service.Exit;e.manualTyres=false;e.skipSupply=false;
                    e.InspectionSeconds=0;e.booking=PitReason.Manual;
                    if(directing)e.keepSet=false;
                    e.energyAtReading=v.Stored;e.rangeAtReading=v.distance;
                    if(e==player)manualStrategy=false;
                    e.ai.pace.Build(v,e.ai.skill);
                }
            }
            // The player may capture the lane extremely late at full
            // speed. Give the cinematic assist exactly the braking distance
            // left to the timing beam instead of snapping to the pit limit
            // at the fork. Normal approaches stay within about one g.
            float oldSpeed=e.pitV;
            float brakeRate=Road.PitBraking;
            if(rel<road.limitIn&&oldSpeed>PitSpeed){
                float toLine=road.PitArc(road.limitIn)-arc-2.6f;
                if(toLine>0)brakeRate=Max(brakeRate,(Sq(oldSpeed)-Sq(PitSpeed))/(2*toLine));
                else goal=Min(goal,PitSpeed);
            }
            float accel=Clamp(1.52f+12.4f*v.spec.hp/v.Mass,2.48f,5.25f);
            e.pitV=Approach(oldSpeed,goal,dt*(goal<oldSpeed?brakeRate:accel));
            e.pitV=Min(e.pitV,room/dt);
            if(rel<road.limitOut&&road.PitArc(road.limitIn)-arc<=2.45f+e.pitV*dt)
                e.pitV=Min(e.pitV,PitSpeed);
            float scale=v.current.laneScale;
            if(Abs(remain)<18){
                float u=Sat((17.4f-Abs(remain))/16.5f);
                float slope=(road.ClubApron?3.286f:3.7f)*(30f/16.5f)*Sq(u*(1-u));
                scale=Sqrt(scale*scale+slope*slope);
            }
            float ds=e.pitV*dt/Max(.29f,scale);
            if(e.service==Service.Entry)ds=Min(ds,Max(0,remain));
            // Near a box the 240 Hz step can be smaller than half a float
            // increment of the cumulative race distance (e.g. Tokyo lap 10).
            // Keep the discarded fraction in local lane coordinates.
            rel+=ds;
            v.s=e.station+rel;
            e.pitRemainder=rel-(v.s-e.station);
            v.current=road.At(v.s);
            float OffsetAt(float x){
                if(e.blendLink)return road.At(x).lane;
                float from=x-e.acquiredAt;
                float u=from/e.blendLength;
                float entry=e.initial*(1-Smooth(u))+e.heading*from*Sq(1-Sat(u));
                float line=road.At(x).lane;
                return road.Bay(x,e.stall,line)+entry;
            }
            V2 At(float x){
                var p=road.ServicePoint(x,OffsetAt(x));
                if(!e.blendLink)return p;
                float h=x-e.acquiredAt,u=Sat(h/e.blendLength);
                return p+e.captureError*(1-Smooth(u))+e.captureSlope*(h*Sq(1-u));
            }
            v.d=OffsetAt(rel);v.position=At(rel);
            var tangent=(At(rel+1.2f)-At(rel-1.2f)).Unit;
            v.yawRate=WrapAngle(tangent.Angle-v.yaw)/dt;v.yaw=tangent.Angle;
            v.velocity=tangent*e.pitV;v.vf=e.pitV;v.vr=0;
            road.ServiceProfile(rel,v.d,v.current,out v.height,out v.pitch,out float crossfall);
            if(road.Superspeedway){
                V2 slope=v.current.SlopeAt(v.d);
                v.pitch=slope.Dot(tangent);crossfall=-slope.Dot(tangent.Right);
            }
            if(e.blendLink)v.height+=e.drop*(1-Smooth((rel-e.acquiredAt)/e.blendLength));
            v.roll=-crossfall;v.lateralG=Clamp(v.yawRate*e.pitV/G,-1,1);
            float change=(e.pitV-oldSpeed)/dt;
            v.longitudinalG=Clamp(change/G,-1.45f,.68f);
            v.steer=Clamp(Atan2(v.yawRate*v.spec.model.wheelbase,Max(.7f,e.pitV)),-.53f,.53f);
            v.displayedRack=SteeringDisplay.Follow(v.displayedRack,v.steer,v.spec.setup.driftControls,dt);
            // No second-gear over-rev on a fast approach. Match the
            // road-going drivetrain's gear range at the hand-off.
            if(v.gear<1)v.gear=1;
            while(v.gear<v.spec.model.Gears&&e.pitV>v.spec.SpeedInGear(v.gear,v.spec.peak*.95f))v.gear++;
            while(v.gear>1&&e.pitV<v.spec.SpeedInGear(v.gear-1,v.spec.peak*.8f))v.gear--;
            float rpm=e.pitV/v.spec.model.radius*v.spec.ratios[v.gear]*Rpm;
            if(!v.spec.model.eCVT)v.rpm=Clamp(rpm,v.spec.model.Electric?0:981,v.spec.limit);
            v.brake=e.InBox||e.pitV<.05f?1:Sat(-change/Road.PitBraking);
            v.throttle=v.brake>.01f?0:Sat(.09f+.64f*change/accel);
            if(v.spec.model.eCVT)v.HybridSpeed(e.pitV,v.throttle,dt);
            v.UpdateStopLight(dt);
            v.skid=v.rumble=v.roadNoise=v.impact=0;
            v.distance+=e.pitV*dt;v.outside=0;
            for(int i=0;i<4;i++){
                var w=v.wheels[i];w.steer=i<2?v.steer:0;
                w.BrakeEnergy(0,e.pitV,29-11*v.rain,v.spec.setup.cooling,v.rain,dt);
                w.omega=e.pitV/w.radius;w.angle=Wrap(w.angle+w.omega*dt,2*PI);
                w.y=v.height+v.pitch*w.z+v.roll*w.x;w.skid=0;w.travel=0;w.tread=default;
            }
            if(rel>=road.exit){
                e.service=Service.None;e.ai.Clear();v.Reset(v.s,v.d,e.pitV);e.cooldown=.55f;
            }
        }
        internal bool MoveStopForward(Entrant e)
        {
            var v=e.car;
            float toGate=road.Wrap(road.entry-v.s);
            if(toGate>615||toGate<207||e.completed+1>=laps)return false;
            // Account for the distance to the next opportunity. The cliff
            // is reached by an axle before the all-wheel average.
            var w=v.wheels;
            float axle=.5f*Max(w[0].wear+w[1].wear,w[2].wear+w[3].wear);
            float peak=Max(Max(w[0].wear,w[1].wear),Max(w[2].wear,w[3].wear));
            float stint=Max(.5f,v.DistanceOnTyres/road.length);
            float forecast=Lerp(axle,peak,.65f)*(1+(1+toGate/road.length)/stint);
            if(forecast>.795f)return true;
            if(!Weather.Evolving(sky)||!Compound.All[(int)v.tyre].rain)return false;
            // Check the water reservoir after the stop. A switch may be
            // justified by the next lap even with useful tread remaining.
            float exit=PitOutTime(e);
            return Weather.Recommend(sky,exit)==Tyre.Sport&&
                (Weather.Film(sky,exit+28)<.352f||forecast>.592f);
        }
        Command Auto(Entrant e)
        {
            var v=e.car;
            if((ticks+e.id*52)%(Weather.Evolving(sky)||NeedsPit?384:960)==1)e.ai.pace.Build(v,e.ai.skill);
            // Briefed local rivals release the stationary brake independently.
            if(!rolling&&time<e.ai.Reaction)
                return new Command{autoDriver=true,brake=.26f,directBrake=true};
            if(e.done)return e.ai.Race(4*Step,e,field,noContact);
            if(e.started&&!OpenLaps&&(ticks-1)%60==0)PlanStint(e);
            // Fuel-only stops do not renew the tyres. Re-evaluate each
            // set on its own mileage, even after the mandatory stop.
            bool crew=directing&&e==player;
            if(crew&&manualStrategy&&e.completed>cancelledStop)manualStrategy=false;
            if(NeedsPit&&e.started&&e.service==Service.None&&e.completed+1<laps&&
               (e.stops==0&&(!crew||!manualStrategy&&e.completed+2>=laps)&&e.completed+1>=e.pitLap||
                (!crew||!manualStrategy&&!e.keepSet)&&ticks%120==1&&MoveStopForward(e))){
                e.service=Service.Booked;
                e.booking=e.InspectionSeconds>0?PitReason.Impact:e.stops==0?PitReason.Mandatory:PitReason.Tyres;
                if(!e.manualTyres&&Weather.WetWeekend(sky))e.order=Suggested(e);
            }
            if(NeedsPit&&!e.manualTyres&&!e.keepSet&&Weather.Evolving(sky)&&e.service==Service.Booked&&ticks%120==1)
                e.order=Suggested(e);
            return e.ai.Race(4*Step,e,field,noContact);
        }
        public void Stage(float throttle,float dt)
            =>StageControls(new Command{throttle=throttle,directThrottle=true},dt);
        public void GridRain(float dt){
            if(paths==null||ticks!=0)return;
            foreach(var e in field)e.wipers.Move(dt,e.incomingWater,0);
        }
        public void StepOnce(Command input)
        {
            if(Classified)return;
            Advance(input);
        }
        // After the chequered flag continue scoring the rest of the field.
        // This allows an opponent who crosses later to win on corrected time.
        // Run in bounded batches, independently of the final camera pose.
        public void Classify(int steps)
        {
            if(!Ended||Classified)return;
            for(int i=0;i<steps&&!Classified;i++)Advance(default);
        }
        internal void DriveVehicle(Vehicle v,Command cmd){
            if(!constantSupplies){v.Tick(cmd);return;}
            // Free practice preserves the starting weight/charge, not
            // cooling, regen torque or tyre heat. This also applies on replay.
            float fuel=v.fuel;double joules=v.battery.joules;
            v.Tick(cmd);
            v.fuel=fuel;v.battery.joules=joules;
        }
        void Advance(Command input)
        {
            bool formation=Forming;
            ticks++;time=ticks*Step;
            paths?.Update(this);
            if(!formation&&(ticks-1)%4==0)UpdateWake();
            if(!player.Human)guide=default;
            for(int i=0;i<field.Length;i++){
                var e=field[i];var v=e.car;
#if SIMGT_ONLINE
                if(room!=null&&room.Gone(i))continue;
#endif
                if(e.done)e.clock=time;
                v.Wetness(sky,time);
                if(paths!=null){
                    // Sample both the advancing front and the spray directly
                    // ahead. Keep the actual motor at physics frequency.
                    if((ticks-1)%8==0){
                        float rain=Weather.Rate(sky,time,v.position.x,v.position.z);
                        float spray=v.rain*Smooth((v.GroundSpeed-6)/29)*v.draft*.58f;
                        e.incomingWater=(rain+spray)*(1-road.Roof(v.s,e.Guided));
                    }
                    e.wipers.Move(Step,e.incomingWater,v.GroundSpeed);
                }
                if(ticks%24==0&&!e.manualLights&&(period==DayPart.Cycle||road.parkBore||road.code=="YM"))
                    e.lowBeam=LightsAt(e);
                e.MoveLights(Step);
                if(formation){
                    var control=FormationInput(e);
                    if(i==0)finalApproach=control;
                    v.Tick(control);
                    continue;
                }
                float oldS=v.s;
                e.cooldown=Max(0,e.cooldown-Step);
                if(e.Guided)PitStep(e,Step);
                else{
                    bool computer=i>0||ComputerDriver||e.done;
#if SIMGT_ONLINE
                    if(room!=null)computer=i>=room.Count||e.done;
#endif
                    if(computer&&e.rescueWait>0){
                        e.rescueWait=Max(0,e.rescueWait-Step);
                        if(e.rescueWait==0){
                            v.ServiceEnergy();
                            e.energyAtReading=v.Stored;e.rangeAtReading=v.distance;
                            Reposition(e);
                        }
                        Timing(e,oldS);continue;
                    }
                    if(computer&&((ticks-1)%4==0||e.done&&time-e.flagTime<2*Step))commands[i]=Auto(e);
                    if(!computer){
                        // A licence locks out driving aids in ApplyGuidance.
                        // Device shaping stays identical on both sides of the exam.
#if SIMGT_ONLINE
                        if(room!=null)commands[i]=i==0?input:room.Remote(i,this);
                        else
#endif
                        commands[i]=ApplyGuidance(Handover(input));
                    }
                    DriveVehicle(v,commands[i]);
                    if(!e.done&&e.service==Service.Booked&&v.s>0&&v.s>oldS&&
                       Floor((oldS-road.entry)/road.length)<Floor((v.s-road.entry)/road.length)&&
                       (OpenLaps||e.completed+1<laps))BeginPit(e);
                    else if(!computer&&e.started&&v.s>oldS&&v.GroundSpeed>.1f&&
#if SIMGT_ONLINE
                            room==null&&
#endif
                            road.InPitMouth(v.s,v.d,v.current))BeginPit(e,true);
                    if(computer&&!e.done){
                        e.stuck=v.GroundSpeed<1.25f||Abs(v.d)>v.current.width+2?e.stuck+Step:0;
                        if(e.stuck>3.9f){
                            if(v.Stored<=.001f&&v.Speed<1.5f){
                                e.rescueWait=24;e.Mark(Invalid.Reset);e.cooldown=25;
                            }else Reposition(e);
                        }
                    }
                }
                Timing(e,oldS);
                if(e.manualDriver)TrackReturn(e);
            }
            if(!noContact)for(int i=0;i<field.Length;i++){
                var a=field[i];
                if(a.Guided||a.done||a.cooldown>0)continue;
                for(int j=0;j<i;j++){
                    var b=field[j];
                    if(b.Guided||b.done||b.cooldown>0)continue;
                    float approach=Contacts.Resolve(a.car,b.car);
                    if(approach>0)impactObserver?.Invoke(a,b,approach);
                    if(approach>1.8f){
                        a.contacts++;b.contacts++;
                        if(a.started)a.Mark(Invalid.Contact);
                        if(b.started)b.Mark(Invalid.Contact);
                    }
                }
            }
            // Classification is triggered by the last actual crossing,
            // including cars that were already a lap or more down.
            if(Finishers==field.Length)Classified=true;
            foreach(var e in field){
                e.rank=1;
                foreach(var q in field)if(q!=e&&q.AheadOf(e))e.rank++;
            }
            if(!formation&&ticks%20==0){
                learning?.Sample(this);
                if(directing)ReadBattle();
            }
        }
    }
}
