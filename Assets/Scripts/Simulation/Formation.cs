using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    public sealed partial class Road
    {
        // Negative stations approach the first control line without making
        // a lap. These are metres along the actual tape, not the start grid.
        public static int FlyingEntry(string venue)=>venue switch{
            "TC"=>-350,   // last long right
            "LS"=>-482,   // Turn 11
            "SZ"=>-613,   // Casio Triangle and final right
            "FJ"=>-1011,  // uphill final hairpin, before the long straight
            "BH"=>-691,   // Clearways
            "MN"=>-913,   // Parabolica
            "SP"=>-466,   // final right / left
            "RB"=>-653,   // last paired downhill turns
            "IM"=>-971,   // Rivazza
            "YM"=>-461,   // hotel exit and T16
            "TK"=>-568,   // uphill approach before the last bends
            "PI"=>-828,   // last left onto Gardner Straight
            "NN"=>-948,  // Tiergarten to T13
            "NG"=>-833,  // GP chicane and final right
            "NE"=>-1175, // straight to the GP connecting road
            "DY"=>-1146,  // exit from the banking through the tri-oval
            _=>-63
        };
        public int TrialEntry=>FlyingEntry(code);
        public static int EntrySpeed(string venue,Sky sky)
        {
            int speed=venue switch{
                "TC"=>105,"LS"=>94,"SZ"=>121,"FJ"=>84,"BH"=>108,"MN"=>142,"SP"=>126,
                "RB"=>108,"IM"=>114,"YM"=>84,"TK"=>93,"PI"=>115,"DY"=>151,"NN"=>175,"NG"=>135,"NE"=>175,_=>94
            };
            return (int)Round(speed*(sky==Sky.Storm?.77f:sky==Sky.Rain||sky==Sky.Clearing?.85f:1));
        }
        public float TrialSpeed(Vehicle car,Sky sky)
        {
            float top=car.spec.SpeedInGear(car.spec.model.Gears,car.spec.limit*.86f);
            return Min(EntrySpeed(code,sky)/3.6f,top);
        }
        public float ApproachLimit=>Max(24,15-TrialEntry/9f);
        public float FormationSpeed(int size,int spacing,Sky sky)
        {
            // Use the tightest arc spanned by the WHOLE train, including
            // the tail as the leader is released. This is important at Spa.
            float top=Superspeedway?30f:24.6f;
            int from=-(int)(30+top*Session.RollIn)-spacing*(size-1);
            float curve=.0001f;
            for(int station=from;station<=5;station+=2)
                curve=Max(curve,Abs(nodes[Index(station)].k));
            return Min(top,Sqrt(G*.455f/curve))*(sky==Sky.Storm?.8f:sky==Sky.Rain||sky==Sky.Clearing?.88f:1);
        }
    }

    public sealed partial class Session
    {
        public const int RollIn=4;
        public static int Interval(int choice)=>choice==1?12:choice==2?22:16;
        public static int SpacingChoice(int mode)=>mode==1?1:mode==3?2:0;
        public readonly bool rolling;
        public readonly int spacing;
        public readonly float convoySpeed;
        public int StartMode=>!rolling?0:spacing==12?1:spacing==22?3:2;
        public bool Forming=>rolling&&ticks<RollIn*240;
        public float StartDelay=>rolling?RollIn:0;
        public float GreenClock=>time-StartDelay;
        public float FlagStamp=>player.flagTime;
        public bool ShortGrid=>!rolling&&!OpenLaps&&road.GridLine>0;
        float FormationStart(int slot)=>-28-convoySpeed*RollIn-slot*spacing;

        // Approach a moving target with the physical tyres and gearbox. The
        // virtual slot only controls throttle and braking; it never pins a
        // chassis to the tape. Limit acceleration and follow the road centre
        // so the full row can safely negotiate a bend before the flag.
        Command FormationInput(Entrant e)
        {
            var v=e.car;
            float preview=Clamp(4.64f+v.Speed*.535f,6.8f,18.3f);
            var q=road.At(v.s+preview).p-v.position;
            float curvature=2*q.Dot(v.Right)/Max(1,q.Sq);
            float angle=Atan(v.spec.model.wheelbase*curvature);
            float beta=Atan2(v.velocity.Dot(v.Right),Max(5,v.GroundSpeed));
            float turn=Clamp((angle-beta*.315f)/(34*Rad),-1,1);
            float target=FormationStart((e.startPosition>0?e.startPosition:e.rank)-1)+convoySpeed*(time-Step);
            float aim=convoySpeed+Clamp((target-v.s)*.76f,-2.7f,2.7f);
            float error=aim-v.GroundSpeed;
            float grade=v.current.Longitudinal(v.d);
            float drive=error*.462f+.072f+grade*1.26f;
            return new Command{steer=turn,throttle=Clamp(drive,0,.79f),brake=Clamp(-drive*.51f,0,.52f),
                analog=true,autoDriver=true,directThrottle=true,directBrake=true};
        }
        Command finalApproach;
        Command Handover(Command input)
        {
            if(!rolling||GreenClock>=.23f||input.brake>.08f||input.handbrake>.06f)return input;
            float w=1-Smooth(GreenClock/.23f);
            if(input.throttle<finalApproach.throttle)
                input.throttle=Lerp(input.throttle,finalApproach.throttle,w);
            input.steer*=1-w;
            input.cornerTrim+=finalApproach.steer*34*Rad*w;
            return input;
        }
    }
}
