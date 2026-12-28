using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static SimGT.SMath;

namespace SimGT
{
    [Serializable]
    public sealed class CourseRecord
    {
        public int key;
        public float best,split1,split2,split3,markedBest;
        public string markedDate="";
        public int markedTyre;
        public Invalid markedReason;
        public int laps,victories,tyre;
        public string date="";
    }
    [Serializable]
    public sealed class WeekendPlan
    {
        public int course=0, laps=3, grid=8, level=2,startMode;
        public bool directing,freeFly,freeConsumption;
        public bool OpenLaps=>mode==Discipline.TimeTrial||mode==Discipline.Free;
        public Sky sky=Sky.Day;
        public DayPart period=DayPart.Noon;
        public DayPart TimeOfDay=>Weather.ClockFor(sky,period);
        public Discipline mode=Discipline.Sprint;
        public WeekendPlan Copy()=>(WeekendPlan)MemberwiseClone();
        public int Count=>OpenLaps?1:grid;
        public int Length=>mode==Discipline.Endurance?Math.Max(laps,4):laps;
    }
    [Serializable]
    public sealed class Series
    {
        public int round,car,slot,level=2,vin,cup,startMode;
        public Championship Group=>Championship.Get(cup);
        public int registered;
        public int Count=>Group.RegisteredCount(car,round>0?registered:0);
        public bool legacy,directing;
        public int[] points=new int[8];
        public int[] history=new int[4];
        public static readonly int[] Table={20,15,12,10,8,6,4,2};
        public bool Active=>round>0&&round<4;
        public int Position(int id){
            int p=1;
            for(int i=0;i<Count;i++)if(points[i]>points[id]||points[i]==points[id]&&i<id)p++;
            return p;
        }
        public WeekendPlan Plan(){var p=Round(round);p.directing=directing;return p;}
        public WeekendPlan Round(int index){
            int k=Math.Min(3,index);
            if(legacy){
                int venue=k%2;
                return new WeekendPlan{course=venue,grid=8,mode=Discipline.Cup,laps=k==0?2:3,level=level,startMode=startMode,
                    sky=k==1||k==3?Sky.Sunset:k==2?Sky.Rain:Sky.Day};
            }
            return new WeekendPlan{course=Group.tracks[k],grid=Count,mode=Discipline.Cup,laps=Group.laps[k],level=level,startMode=startMode,
                sky=Group.weather[k],period=Group.hours[k]};
        }
        public void Score(Session race){
            if(round>=4)return;
            if(round==0&&Group.Invitation)registered=race.field.Length;
            directing=race.directing;
            startMode=race.StartMode;
            foreach(var e in race.field)points[e.id]+=e.done?Table[e.rank-1]:0;
            history[round++]=race.player.rank;
        }
    }

    [Serializable]
    public sealed partial class Pilot
    {
        public TeamBook team=new TeamBook();
        internal const int CurrentVersion=10;
        internal const int StandardRange=1;
        public int version=CurrentVersion,car=2,mapView;
        public int raceSerial;
        // Optional browser bookmarks. Missing fields in older profiles resume
        // from the current car without touching ownership or tuning slots.
        public string dealerModel,dealerFilter,salonModel,salonGroup;
        public int dealerPaint=-1;
        public AudioPreferences audio=new AudioPreferences();
        public DriverCard card=new DriverCard();
        public int[] slots=new int[Model.All.Length];
        public Setup[] garage=new Setup[Model.All.Length*3];
        public Assists aids=new Assists();
        public Assists driftAids;
        public Assists DriverSettings(Setup car)=>car!=null&&car.driftControls&&car.CanAngleKit?
            (driftAids??=Setup.Sideways(aids.automatic)):aids;
        public WeekendPlan plan=new WeekendPlan();
        // Keep the previous active slot readable for pre-2.6 saves. Each
        // championship can now be paused without resetting another trophy.
        public Series tour=new Series();
        public Series[] seasons;
        public int[] finishes;
        public void SelectCup(int index){
            if(seasons==null)RestoreSeasons();
            seasons[tour.cup]=tour;tour=seasons[index];
        }
        public void StoreCup(Series s){
            if(seasons==null)RestoreSeasons();
            tour=seasons[s.cup]=s;
            if(s.round==4){
                int rank=s.Position(0);
                if(finishes[s.cup]<=0||rank<finishes[s.cup])finishes[s.cup]=rank;
            }
        }
        void RestoreSeasons(){
            int n=Championship.All.Length;
            if(seasons==null||seasons.Length!=n)Array.Resize(ref seasons,n);
            if(finishes==null||finishes.Length!=n)Array.Resize(ref finishes,n);
            int focused=tour==null?0:Limit(tour.cup,0,n-1);
            if(tour!=null)seasons[focused]=tour;
            for(int i=0;i<n;i++){
                var entry=seasons[i]??new Series();
                entry.cup=i;
                if(entry.points==null||entry.points.Length!=8||entry.history==null||entry.history.Length!=4||
                    entry.round>0&&!entry.Group.Allows(entry.car))entry=new Series{cup=i};
                Restrict(ref entry.round,0,4);Restrict(ref entry.car,0,Model.All.Length-1);
                Restrict(ref entry.slot,0,2);Restrict(ref entry.level,0,Session.Levels-1);Restrict(ref entry.startMode);
                if(i!=0)entry.legacy=false;
                entry.registered=entry.round>0&&entry.Group.Invitation?entry.Count:0;
                entry.vin=Serial(Row(entry.car,entry.vin));
                if(entry.round==4&&finishes[i]==0)finishes[i]=entry.Position(0);
                seasons[i]=entry;
            }
            tour=seasons[focused];
        }
        public CourseRecord[] history=new CourseRecord[Tracks.RecordCount];
        public List<CourseRecord> byTime=new List<CourseRecord>();
        [NonSerialized] Dictionary<int,CourseRecord> index;
        public float kilometres;
        public PadTuning pad=new PadTuning();
        public int starts,wins,titles,cleanLaps,quality=3,resolution=2,frameCap=0,volume=70,view,padStrength=60;
        public int guideStyle;
        public bool goldGuide;
        public bool brakeArea=true;
        public bool guide=true,brakeLine,ghost=true,mirror=true,rivals=true,showInputs=true,braking=true,automaticWet=true;
        // Missing booleans on older saves mean off for solo, on for network.
        public bool soloNameplates,hideOnlineNameplates;
        public bool speedBlur=true,feedback=true,showFrames=false,fullscreen=false;
        public int exposure=100,fov=0,rainMist=2,art,displayRange=StandardRange,antialiasing;
        public int mouseLook=100,showcaseZoom=100;
        public int hdrPaper,hdrMeter,hdrAutoPeak,hdrHighPeak;
        public const int MinSdr=60,MaxSdr=140;
        public int sdrBrightness=100;
        public Setup Tune=>garage[SlotIndex];
        // Updates can contain cars, tuning and records an older player cannot
        // round-trip. Never write into the stable release's profile directory.
#if SIMGT_ONLINE
        public static string DirectoryPath=>Path.Combine(Application.persistentDataPath,Trial?"Online-Inspection":"Online-1");
#elif SIMGT_PREVIEW
        public static string DirectoryPath=>Path.Combine(Application.persistentDataPath,Trial?"Preview-Inspection":"Club-4-preview");
#else
        public static string DirectoryPath=>Path.Combine(Application.persistentDataPath,Trial?"Inspection":"Club-4-2");
#endif
        public static bool Trial;
        static string PathName=>Path.Combine(DirectoryPath,"Driver.json");
        public static int RecordID(int car,int venue,Sky sky,DayPart time=DayPart.Noon)=>Tracks.RecordIndex(car,venue,sky,time);
        public static string GhostName(int car,int venue,Sky sky,DayPart time=DayPart.Noon){
            sky=Weather.Canonical(sky,time);
            string suffix=time==DayPart.Noon||sky==Sky.Sunset?"":"-"+time;
            return Path.Combine(DirectoryPath,$"Ghost-{Model.All[car].file}-{venue}-{sky}{suffix}.lap");
        }
        public CourseRecord Record(int car,int venue,Sky sky,DayPart time=DayPart.Noon){
            int key=RecordID(car,venue,sky,time);
            if(key<Tracks.RecordCount)return history[key];
            if(index==null){
                index=new Dictionary<int,CourseRecord>();
                byTime??=new List<CourseRecord>();
                foreach(var item in byTime)if(item!=null)index[item.key]=item;
            }
            if(!index.TryGetValue(key,out var record)){
                record=new CourseRecord{key=key};
                index[key]=record;byTime.Add(record);
            }
            return record;
        }
        public Pilot(){ResetTables();}
        void ResetTables(){
            registered[car]=true;
            for(int i=0;i<garage.Length;i++)garage[i]=Setup.Factory(i/3);
            RestoreTyres();
            for(int i=0;i<history.Length;i++)history[i]=new CourseRecord();
        }
        static ProfileStore store;
        internal static string ProfileNotice=>Trial?null:store?.Message;
        public static Pilot Load(){
            if(Trial){
                var p=new Pilot();p.Validate();return p;
            }
            store=new ProfileStore(PathName,SeedDirectory(Application.persistentDataPath));
            return store.Read();
        }
        internal static string SeedDirectory(string root){
#if SIMGT_ONLINE
            return null;
#else
            // Only used on first launch. Continue the latest offline progress
            // without writing back to either the previous release or preview.
            string prior=Path.Combine(root,"Club-4-beta");
            DateTime LastSave(string directory){
                string file=Path.Combine(directory,"Driver.json");
                foreach(var candidate in new[]{file,file+".previous",file+".pending"})
                    if(File.Exists(candidate))return File.GetLastWriteTimeUtc(candidate);
                return DateTime.MinValue;
            }
            DateTime stamp=LastSave(prior);
#if !SIMGT_PREVIEW
            string preview=Path.Combine(root,"Club-4-preview");
            if(LastSave(preview)>stamp)return preview;
#endif
            return stamp!=DateTime.MinValue?prior:Path.Combine(root,"Club");
#endif
        }
        static void Restrict(ref int n,int lo=0,int hi=3)=>n=Limit(n,lo,hi);
        public void Validate(){
            (card??=new DriverCard()).Validate();
            RestoreDesigns();
            (school??=new SchoolBook()).Validate();
            (team??=new TeamBook()).Validate();
            Restrict(ref car,0,Model.All.Length-1);
            RestoreCollection();
            if(history==null||history.Length!=Tracks.RecordCount)Array.Resize(ref history,Tracks.RecordCount);
            if(version<3){resolution=2;frameCap=0;version=3;}
            for(int i=0;i<slots.Length;i++)Restrict(ref slots[i],0,2);
            for(int i=0;i<history.Length;i++)history[i]??=new CourseRecord();
            for(int i=0;i<garage.Length;i++){
                int chassis=ChassisOf(i/3);
                var a=garage[i]??=Setup.Factory(chassis);
                a.car=chassis;
                Restrict(ref a.ecu);Restrict(ref a.turbo);Restrict(ref a.intake);Restrict(ref a.exhaust);Restrict(ref a.cooling);
                Restrict(ref a.flywheel);Restrict(ref a.weight);Restrict(ref a.brakes);Restrict(ref a.finish,0,4);Restrict(ref a.tyre,0,Compound.All.Length-1);
                Restrict(ref a.splitter,0,2);Restrict(ref a.skirts,0,2);Restrict(ref a.diffuser,0,2);
                Restrict(ref a.wing,0,2);Restrict(ref a.rims,0,WheelDesign.All.Length-1);
                Restrict(ref a.roof,0,2);
                Restrict(ref a.paint,0,23);Restrict(ref a.accent,0,23);Restrict(ref a.stripes,0,6);Restrict(ref a.number,0,99);
                Restrict(ref a.rimPaint,0,7);Restrict(ref a.pressureF,160,285);Restrict(ref a.pressureR,160,285);
                Restrict(ref a.springF,60,165);Restrict(ref a.springR,60,165);Restrict(ref a.damping,60,165);
                Restrict(ref a.arb,10,90);a.NormaliseBody();
                Restrict(ref a.toeF,-30,30);Restrict(ref a.toeR,-30,30);Restrict(ref a.bias,48,78);Restrict(ref a.lsd,0,100);
                Restrict(ref a.finalDrive,74,132);Restrict(ref a.driveSplit,5,75);Restrict(ref a.downforce,0,100);
                if(version<4){
                    // Previous releases offered an adjustable fixed bias.
                    // Retain custom splits. Only stock slots default to automatic.
                    a.centre=Model.All[a.car].drive==Drive.AWD&&a.driveSplit!=Setup.Factory(a.car).driveSplit?1:0;
                    a.response=50;
                }
                Restrict(ref a.centre,0,1);Restrict(ref a.response,0,100);
                Restrict(ref a.gear1,80,120);Restrict(ref a.gear2,80,120);Restrict(ref a.gear3,80,120);Restrict(ref a.gear4,80,120);
                Restrict(ref a.gear5,80,120);Restrict(ref a.gear6,80,120);Restrict(ref a.gear7,80,120);
                if(a.gear8==0)a.gear8=100;
                if(a.gear9==0)a.gear9=100;
                if(a.gear10==0)a.gear10=100;
                Restrict(ref a.gear9,80,120);Restrict(ref a.gear10,80,120);
                Restrict(ref a.gear8,80,120);a.NormaliseGears();a.NormaliseEngineering();a.NormaliseDesign();
            }
            RestoreTyres();
            if(version<5){if(tour!=null&&tour.round>0)tour.legacy=true;version=5;}
            if(version<6)version=6;
            plan??=new WeekendPlan();aids??=new Assists();
            if(version<7){plan.period=Weather.ClockFor(plan.sky,DayPart.Noon);version=7;}
            if(version<8){rainMist=2;version=8;}
            Restrict(ref rainMist);Restrict(ref art,0,2);Restrict(ref antialiasing,0,4);
            // Older profiles inherited automatic HDR (0). Migrate only once,
            // preserving explicit HDR, calibration and subsequent Auto choices.
            if((uint)displayRange>2||version<10&&displayRange==0)displayRange=StandardRange;
            // A v10 profile also predates this optional display control.
            if(sdrBrightness==0)sdrBrightness=100;
            Restrict(ref sdrBrightness,MinSdr,MaxSdr);
            if(hdrPaper!=0)Restrict(ref hdrPaper,HdrLevels.MinWhite,HdrLevels.MaxWhite);
            if(hdrMeter!=0)Restrict(ref hdrMeter,HdrLevels.MinWhite,HdrLevels.MaxWhite);
            if(hdrAutoPeak!=0)Restrict(ref hdrAutoPeak,200,1200);
            if(hdrHighPeak!=0)Restrict(ref hdrHighPeak,200,1200);
            plan.period=Weather.ClockFor(plan.sky,(DayPart)Limit((int)plan.period,0,Weather.Times-1));
            index=null;
            if(version<9){
                plan.level=Limit(plan.level,0,2)*2;
                if(tour!=null)tour.level=Limit(tour.level,0,2)*2;
                version=9;
            }
            if(version<10)version=10;
            RestoreSeasons();
            Restrict(ref aids.steer);Restrict(ref aids.tc);Restrict(ref aids.stability);
            Restrict(ref aids.corner);Restrict(ref aids.slowing);
            if(driftAids!=null){
                Restrict(ref driftAids.tc);Restrict(ref driftAids.stability);Restrict(ref driftAids.steer);
                Restrict(ref driftAids.corner);Restrict(ref driftAids.slowing);
            }
            if(mouseLook==0)mouseLook=100;
            if(showcaseZoom==0)showcaseZoom=100;
            Restrict(ref mouseLook,25,200);Restrict(ref showcaseZoom,25,200);
            Restrict(ref plan.course,0,Tracks.Count-1);Restrict(ref plan.laps,1,12);Restrict(ref plan.grid,2,8);Restrict(ref plan.level,0,Session.Levels-1);
            guideStyle=Limit(guideStyle,0,2);
            plan.mode=(Discipline)Limit((int)plan.mode,0,(int)Discipline.Free);plan.sky=(Sky)Limit((int)plan.sky,0,Weather.Count-1);
            Restrict(ref plan.startMode);
            Restrict(ref mapView,0,3);Restrict(ref resolution,0,4);Restrict(ref frameCap);
            (pad??=new PadTuning()).Validate();
            (audio??=new AudioPreferences()).Validate();
            Restrict(ref padStrength,0,100);Restrict(ref quality);Restrict(ref volume,0,100);Restrict(ref view,0,6);Restrict(ref exposure,65,140);Restrict(ref fov,-12,15);
        }
        public bool Save()=>Trial||store!=null&&store.Write(this);
        public static void Commit(string tmp,string path){
            if(File.Exists(path))File.Replace(tmp,path,path+".previous");
            else File.Move(tmp,path);
        }
    }
}
