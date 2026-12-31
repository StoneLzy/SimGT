using System;
using System.IO;
using static System.MathF;
using SimGT;
partial class Probe
{
    public static Road Course(string code)=>new Road(File.ReadAllBytes($"Assets/Resources/Courses/{code}.bytes"),code,File.ReadAllBytes($"Assets/Resources/Courses/{code}Drain.bytes"),File.ReadAllBytes($"Assets/Resources/Courses/{code}Space.bytes"));
    public static void Main(string[] args)
    {
        if(args.Length>0&&args[0]=="wake"){CheckWake();return;}
        if(args.Length>0&&args[0]=="outlook"){CheckOutlook();return;}
        if(args.Length>0&&args[0]=="corners"){CheckCorners();return;}
        if(args.Length>0&&args[0]=="pacewindow"){PaceWindow(args);return;}
        if(args.Length>0&&args[0]=="chase"){CheckFollow();return;}
        if(args.Length>0&&args[0]=="strategy"){StrategyChecks();return;}
        if(args.Length>0&&args[0]=="drift"){DriftLab(args);return;}
        if(args.Length>0&&args[0]=="positions"){PositionChecks();return;}
        if(args.Length>0&&args[0]=="equalgrid"){EqualGrid(args);return;}
        if(args.Length>0&&args[0]=="levels"){LevelTest(args);return;}
        if(args.Length>0&&args[0]=="weekends"){WeekendTest(args);return;}
        if(args.Length>0&&args[0]=="workshop"){ClubBuilds();return;}
        if(args.Length>0&&args[0]=="guidance"){Guidance();return;}
        if(args.Length>0&&args[0]=="keyboard"){KeyboardDriveChecks();return;}
        if(args.Length>0&&args[0]=="shifts"){GearChangeChecks();return;}
        if(args.Length>0&&args[0]=="exhaust"){ExhaustLab();return;}
        if(args.Length>0&&args[0]=="enginestint"){EngineStint(args);return;}
        if(args.Length>0&&args[0]=="kerbrun"){KerbDrive();return;}
        if(args.Length>0&&args[0]=="spaces"){SoundFieldTests(args);return;}
        if(args.Length>0&&args[0]=="audio"){AudioTests(args);return;}
        if(args.Length>0&&args[0]=="engineering"){EngineeringTests();return;}
        if(args.Length>0&&args[0]=="haptics"){TestPad();return;}
        if(args.Length>0&&args[0]=="linkage"){LampGeometry();return;}
        if(args.Length>0&&args[0]=="rotors"){Rotors();return;}
        if(args.Length>0&&args[0]=="pitaccess"){PitAccess();return;}
        if(args.Length>0&&args[0]=="pitspeed"){PitApproach();return;}
        if(args.Length>0&&args[0]=="service"){FuelService();return;}
        if(args.Length>0&&args[0]=="cups"){Cups(args);return;}
        if(args.Length>0&&args[0]=="trace"){Trace(args);return;}
        if(args.Length>0&&args[0]=="splits"){SectorLab();return;}
        if(args.Length>0&&args[0]=="relief"){Relief(args.Length>1?args[1]:"TK");return;}
        if(args.Length>0&&args[0]=="solo"){PaceCheck(args);return;}
        if(args.Length>0&&args[0]=="limits"){LineLab();return;}
        if(args.Length>0&&args[0]=="verge"){VergeLab(args);return;}
        if(args.Length>0&&args[0]=="clubcues"){ClubSounds();return;}
        if(args.Length>0&&args[0]=="free"){FreePractice(args);return;}
        if(args.Length>0&&args[0]=="careers"){CareerLab();return;}
        if(args.Length>0&&args[0]=="team"){RadioLab();return;}
        if(args.Length>0&&args[0]=="pitwall"){PitWallLab();return;}
        if(args.Length>0&&args[0]=="battle"){Battles(args);return;}
        if(args.Length>0&&(args[0]=="duels"||args[0]=="traffic")){
            if(args[0]=="traffic"&&args.Length>4)Traffic(args);
            else HumanTraffic(args);
            return;
        }
        if(args.Length>0&&args[0]=="bank"){BankSweep();return;}
        if(args.Length>0&&args[0]=="grades"){Grades();return;}
        if(args.Length>0&&args[0]=="compounds"){Compounds();return;}
        if(args.Length>0&&args[0]=="stints"){StintChecks(args);return;}
        if(args.Length>0&&args[0]=="surface"){SurfaceLab();return;}
        if(args.Length>0&&args[0]=="europe"){Europe();return;}
        if(args.Length>0&&args[0]=="endurance"){EnduranceDrive();return;}
        if(args.Length>0&&args[0]=="ev"){ElectricLab();return;}
        if(args.Length>0&&args[0]=="hybrid"){HybridLab();return;}
        if(args.Length>0&&args[0]=="grid"){Grid(args);return;}
        if(args.Length>0&&args[0]=="gridpedal"){PedalRoad();return;}
        if(args.Length>0&&args[0]=="gridlights"){GridLampStates();return;}
        if(args.Length>0&&args[0]=="smoke"){ResidueCheck();return;}
        if(args.Length>0&&args[0]=="glass"){WiperLab();return;}
        if(args.Length>0&&args[0]=="rain"){RainTest(args.Length>1);return;}
        if(args.Length>0&&args[0]=="water"){WaterTest();return;}
        if(args.Length>0&&args[0]=="drive"){TransferTest();return;}
        if(args.Length>0&&args[0]=="east"){East();return;}
        if(args.Length>0&&args[0]=="lab"){Lab(args);return;}
        if(args.Length>0&&args[0]=="bench"){Bench(args);return;}
        if(args.Length>0&&args[0]=="pack"){Pack(args);return;}
        if(args.Length>0&&args[0]=="laps"){Laps(args);return;}
        var road=Course("TC");
        for(int j=0;j<Model.All.Length;j++){
            var v=new Vehicle(road,Setup.Factory(j),new Assists());
            v.Reset(1320,0);
            if(args.Length>0&&args[0]=="stage")for(int k=0;k<480;k++)v.Stage(1,SMath.Step);
            float accel=0,brake=0,dist=0;
            for(int i=0;i<240*20;i++){
                float t=i*SMath.Step;
                if(accel==0&&v.Kmh>=100){accel=t;dist=v.distance;}
                var cmd=new Command{ throttle=accel==0?1:0,brake=accel>0?1:0,analog=true,autoDriver=true};
                v.Tick(cmd);
                if(i%60==0&&j==(args.Length>1?int.Parse(args[1]):0))Console.WriteLine($"{t,5:F2}s {v.Kmh,6:F1} kph {v.throttle:F2} {v.rpm,4:F0}rpm G{v.gear} {v.longitudinalG,5:F2}g spin {v.wheels[2].slip,5:F2} load {v.wheels[0].load:F0}/{v.wheels[2].load:F0} height {v.height:F2} d {v.d:F2} pitch {v.pitch/SMath.Rad:F1}");
                if(accel>0&&v.Kmh<.65f){brake=t-accel;break;}
            }
            Console.WriteLine($"{v.spec.model.code} 0-100 {accel:0.00}s, 100-0 {brake:0.00}s {v.distance-dist:0.0}m {v.wallHits} impacts");
        }
    }
}
