using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Road specification, without manufacturer speed limiters. Coordinates are
    // in metres. Power in metric PS, torque in Nm. Intermediate dyno points,
    // inertias, aero maps, spring frequencies and boost response are estimates.
    // The source list and variant choices are in Docs/Sources.md.
    public sealed class Model
    {
        public readonly string file, make, name, engine, code, transmission;
        public readonly Drive drive;
        public bool TunerOnly=>file=="Evo9Wide";
        public readonly float mass,hp,wheelbase,track,width,length,height,radius,cg,front,cdA,clA,peak,limit,gearbox;
        public readonly float trackF,trackR,radiusF,radiusR,widthF,widthR,driverX,eye,seat;
        public readonly float frequency,lag,peakTorque,shiftTime,reverse,bumper;
        public readonly int cylinders,year;
        public readonly float[] ratios;
        public int Gears=>ratios.Length;
        // This 1200 has the original two red clusters and no auxiliary reversing lamp.
        public bool HasReversingLamp=>file!="Bug";
        public bool DrumBrakes=>file=="Bug";
        public bool Turbo=>lag>0;
        public bool Electric=>cylinders==0;
        public readonly bool eCVT,frontERS,rearERS;
        public bool PrototypeERS=>frontERS||rearERS;
        public bool ElectricFront=>hasKers||frontERS;
        public bool Hybrid=>hasKers||eCVT||PrototypeERS;
        public bool Direct=>Electric||eCVT;
        public string GearText(int gear)=>gear==0?"R":Direct?"D":gear.ToString();
        public int FuelLitres{get;}
        public int EnergyCapacity=>Electric?100:FuelLitres;
        // Nominal road tanks and competition fuel cells, rounded to the
        // grid's one-litre step. See Docs/Tests/FuelCapacities.md for variants.
        // Use stable model keys, including generated MotorPool entries.
        static int TankLitres(string file)=>file switch{
            "FD"=>76, "Civic"=>45, "R34"=>65, "Ferrari"=>86, "Turbo"=>80, "R35"=>71,
            "Trueno"=>50, "Roadster"=>45, "NSX"=>70, "E36"=>65, "Kenmeri"=>55, "Stingray"=>70,
            "Cooper"=>50, "Corolla"=>50, "Quattro"=>90, "Elise"=>40, "FordGT"=>140, "LeMans"=>58,
            "Fit"=>42, "Golf"=>55, "Uno"=>50, "Swift"=>37, "Abarth"=>35, "City"=>0,
            "Hako"=>100, "MR2"=>54, "E30"=>62, "Mustang"=>61, "R8"=>90, "SVJ"=>85,
            "LMP"=>90, "GT1"=>100, "LMS"=>120, "Hybrid"=>62, "EcoGT"=>98, "Carrera"=>67,
            "Savanna"=>70, "Bug"=>40, "Yaris"=>42, "Supra"=>70, "Altezza"=>60, "AMGGT"=>65,
            "LC500"=>82, "GRYaris"=>50, "MustangGT3"=>113, "M4GT3"=>120, "MaseratiGT3"=>120,
            "AMGGT3"=>120, "SupraGT300"=>100, "CorvetteGT3"=>88, "FerrariGT3"=>105,
            "GT3RS"=>64, "M3Comp"=>59, "SLS"=>85, "AMGGT16"=>75, "GRSupra"=>52,
            "Evo3"=>50, "Evo9" or "Evo9Wide" or "EvoX"=>55,
            "Mazda787B"=>100, "Ferrari499P" or "Porsche963"=>90,
            "Z432" or "Z240"=>60, "AZ1"=>30, "Prius"=>45,
            _=>throw new ArgumentOutOfRangeException(nameof(file),file,"Missing fuel specification")
        };
        public bool Competition=>GTClasses.Name(file)!="ROAD";
        public readonly bool hasKers,hasPassenger,lapHybrid,sequential,dualClutch;
        public float BumperBias=>bumper-length*.5f;
        readonly float[] curve;
        public Model(string file,string make,string name,string code,int year,string engine,Drive drive,int cylinders,
            float mass,float hp,float peakTorque,float length,float width,float height,float wheelbase,float trackF,
            float trackR,float radiusF,float radiusR,float widthF,float widthR,float bumper,float driverX,float eye,float seat,
            float cg,float front,float cdA,float clA,float frequency,float lag,float peak,float limit,float shiftTime,
            float gearbox,float reverse,float[] ratios,float[] curve)
        {
            this.file=file;this.make=make;this.name=name;this.year=year;this.engine=engine;this.code=code;this.drive=drive;
            this.cylinders=cylinders;FuelLitres=TankLitres(file);
            this.mass=mass;this.hp=hp;this.length=length;this.width=width;this.height=height;
            this.wheelbase=wheelbase;this.radiusF=radiusF;this.radiusR=radiusR;
            this.trackF=trackF;this.trackR=trackR;track=(trackF+trackR)*.5f;
            radius=drive==Drive.FF?radiusF:radiusR;this.widthF=widthF;this.widthR=widthR;
            this.driverX=driverX;this.eye=eye;this.seat=seat;this.bumper=bumper;
            this.cg=cg;this.front=front;this.frequency=frequency;this.lag=lag;
            this.cdA=cdA;this.clA=clA;this.peak=peak;this.limit=limit;this.gearbox=gearbox;this.reverse=reverse;
            this.shiftTime=shiftTime;this.ratios=ratios;this.peakTorque=peakTorque;this.curve=curve;
            eCVT=file=="Prius";frontERS=file=="Ferrari499P";rearERS=file=="Porsche963";
            lapHybrid=file=="Hybrid";
            hasKers=file=="LeMans"||lapHybrid;
            sequential=Competition;
            hasPassenger=!Competition;
            dualClutch=!sequential&&!Electric&&file!="SVJ"&&file!="R8"&&file!="LC500"&&file!="GRSupra"&&file!="Yaris"&&file!="Prius"&&shiftTime<.16f;
            transmission=Electric?"单速":file=="SVJ"?"7 ISR":file=="R8"?"6 R tronic":
                file=="LC500"?"10AT":file=="GRSupra"?"8AT":file=="Yaris"?"CVT · 7":eCVT?"e-CVT":ratios.Length+(sequential?"SEQ":dualClutch?"DCT":"MT");
        }

        // Piecewise torque samples, interpolated with a smooth monotone slope.
        // Use a power ceiling near rated RPM to avoid overshooting the peak
        // between two widely spaced samples.
        public float StockTorque(float rpm)
        {
            float y=curve[1];
            for(int i=2;i<curve.Length;i+=2){
                float x0=curve[i-2],y0=curve[i-1],x1=curve[i],y1=curve[i+1];
                y=y1;
                if(rpm>=x1)continue;
                float k=Inverse(x0,x1,rpm),slope=(y1-y0)/(x1-x0);
                float left=i==2?slope:(y0-curve[i-3])/(x0-curve[i-4]);
                float right=i+2==curve.Length?slope:(curve[i+3]-y1)/(curve[i+2]-x1);
                float a=left*slope<=0?0:2*left*slope/(left+slope);
                float b=right*slope<=0?0:2*right*slope/(right+slope);
                y=Lerp(y0,y1,Smooth(k))+k*(1-k)*(x1-x0)*((1-k)*a-k*b);
                break;
            }
            return Min(y,hp*735.49875f*Rpm/Max(1,rpm));
        }

        public static readonly Model[] All=MotorPool.Include(new Model[]{
            new Model("FD","MAZDA","RX-7 Type RS","FD3S",1999,"13B-REW   1.3 L   2R  TT",Drive.FR,4,
               1280,280,314,4.285f,1.760f,1.230f,2.425f,1.460f,1.460f,.313f,.316f,.235f,.255f,2.069f,.333f,.989f,-.222f,
               .461f,.505f,.582f,.096f,1.78f,.173f,6500,8000,.229f,4.300f,3.288f,
               new[]{3.483f,2.015f,1.391f,1f,.719f},
               new float[]{700,113,1500,172,2350,235,3200,289,4080,300,5000,314,5800,311,6500,302.55f,7200,261,8000,212,8500,128}),
            new Model("Civic","HONDA","Civic Type R","EK9",1997,"B16B   1.6 L   I4  NA",Drive.FF,4,
               1050,185,160,4.180f,1.695f,1.360f,2.620f,1.480f,1.480f,.298f,.298f,.195f,.195f,2.183f,-.317f,1.083f,-.206f,
               .519f,.612f,.635f,.037f,1.62f,0,8200,8700,.208f,4.400f,3.000f,
               new[]{3.230f,2.105f,1.458f,1.107f,.848f},
               new float[]{700,87,1800,117,3300,131,4600,140,5450,136,6100,149,7500,159.8f,8200,158.47f,8700,141,9200,118}),
            new Model("R34","NISSAN","Skyline GT-R V·spec II","BNR34",2000,"RB26DETT   2.6 L   I6  TT",Drive.AWD,6,
               1560,280,392,4.60f,1.780f,1.360f,2.665f,1.480f,1.490f,.326f,.326f,.245f,.245f,2.256f,.312f,1.108f,-.219f,
               .514f,.565f,.688f,.161f,1.78f,.209f,6800,8000,.230f,3.545f,3.280f,
               new[]{3.827f,2.360f,1.685f,1.312f,1f,.793f},
               new float[]{700,148,1700,200,2550,265,3350,342,4400,392,4900,381,5500,348,6200,315,6800,289.24f,7540,249,8000,216,8500,183}),
            new Model("Ferrari","FERRARI","458 Spider","F142",2011,"F136   4.5 L   V8  NA",Drive.MR,8,
               1535,570,540,4.527f,1.937f,1.211f,2.650f,1.672f,1.606f,.336f,.357f,.235f,.295f,2.440f,-.343f,1.003f,-.101f,
               .452f,.42f,.661f,.441f,1.95f,0,9000,9150,.088f,5.143f,2.791f,
               new[]{3.077f,2.185f,1.626f,1.286f,1.028f,.839f,.693f},
               new float[]{700,225,1750,350,3250,433,4750,495,6000,540,7100,523,8210,480,9000,444.83f,9420,391}),
            new Model("Turbo","PORSCHE","911 Turbo 3.0","930",1975,"930/50   3.0 L   F6  TURBO",Drive.RR,6,
               1195,260,343,4.291f,1.775f,1.320f,2.272f,1.431f,1.501f,.312f,.317f,.205f,.225f,2.053f,-.360f,1.057f,-.229f,
               .511f,.403f,.782f,.046f,1.54f,.487f,5500,6800,.299f,4.222f,2.4375f,
               new[]{2.25f,1.3043f,.8929f,.6563f},
               new float[]{700,135,1800,166,2600,205,3200,272,4000,343,4740,341,5500,332.1f,6020,293,6800,210,7150,167}),
            new Model("R35","NISSAN","GT-R","R35",2007,"VR38DETT   3.8 L   V6  TT",Drive.AWD,6,
               1740,480,588,4.655f,1.895f,1.370f,2.780f,1.590f,1.600f,.356f,.354f,.255f,.285f,2.291f,-.414f,1.129f,-.211f,
               .507f,.54f,.604f,.248f,1.87f,.156f,6400,7100,.135f,3.700f,3.383f,
               new[]{4.056f,2.301f,1.595f,1.248f,1.001f,.796f},
               new float[]{700,217,1500,375,2400,526,3200,588,5200,588,5750,565,6400,526.8f,6850,475,7300,401})
        });
    }
}
