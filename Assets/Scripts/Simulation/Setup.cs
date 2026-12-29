using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Original save IDs 0..4 are stable. Sorting for the garage and pit
    // selector is defined separately by Compound.Order.
    public enum Tyre { Touring, Sport, Soft, Hard, Rain, ComfortHard, ComfortSoft, SportHard, SportSoft, RaceMedium, Intermediate, Drift }
    public enum Sky { Day, Sunset, Rain, Showers, Clearing, Storm, Dynamic, Cloudy }
    public enum DayPart { Dawn, Morning, Noon, Dusk, Night, Cycle }
    public enum Discipline { Sprint, TimeTrial, Endurance, Cup, Free }
    public enum Drive { FF, FR, AWD, MR, RR }
    [Serializable]
    public sealed partial class Setup
    {
        public int car, ecu, intake, exhaust, turbo, weight, brakes, flywheel, cooling;
        public int tyre=1, wing, rims, paint, finish, stripes, accent=2, rimPaint=1, number=27, splitter;
        public int roof;
        public bool Hardtop=>car==3&&roof==1;
        // Bit 0 is the original splitter flag. Bit 1 remains the roof.
        public int BodyOptions=>(splitter!=0?1:0)|(Hardtop?2:0)|(splitter<<2)|(skirts<<4)|(diffuser<<6);
        public Setup ForWeather(Sky sky){
            var result=Copy();
            if(car==3&&roof==0)result.roof=Weather.WetWeekend(sky)?1:2;
            return result;
        }
        public int pressureF=218,pressureR=214, springF=100,springR=100, damping=100,arb=50;
        public int ride=0,camberF=15,camberR=12,toeF=-3,toeR=8, bias=62,lsd=30;
        public int finalDrive=100, downforce=35, driveSplit=42;
        public int centre,response=50;
        public int gear1=100,gear2=100,gear3=100,gear4=100,gear5=100,gear6=100,gear7=100,gear8=100;
        public int gear9=100,gear10=100;
        public int Gear(int i) => i switch {
            1=>gear1,2=>gear2,3=>gear3,4=>gear4,5=>gear5,
            6=>gear6,7=>gear7,8=>gear8,9=>gear9,10=>gear10,_=>100
        };
        public void SetGear(int i,int value){
            switch(i){
                case 1:gear1=value;break;case 2:gear2=value;break;case 3:gear3=value;break;
                case 4:gear4=value;break;case 5:gear5=value;break;case 6:gear6=value;break;
                case 7:gear7=value;break;case 8:gear8=value;break;
                case 9:gear9=value;break;case 10:gear10=value;break;
            }
        }
        // Force a useful drop in RPM at each upshift. Enforce this invariant
        // for imported profiles as well as live slider edits.
        public void NormaliseGears(){
            var m=Model.All[car];
            for(int i=2;i<=m.Gears;i++){
                int hi=(int)Floor(.942f*m.ratios[i-2]*Gear(i-1)/m.ratios[i-1]);
                SetGear(i,Limit(Gear(i),80,Math.Min(120,hi)));
            }
        }
        // Shared trust boundary for garage saves and remote racing setups.
        public void NormaliseSpec(){
            static void Restrict(ref int n,int lo=0,int hi=3)=>n=SMath.Limit(n,lo,hi);
            Restrict(ref ecu);Restrict(ref turbo);Restrict(ref intake);Restrict(ref exhaust);Restrict(ref cooling);
            Restrict(ref flywheel);Restrict(ref weight);Restrict(ref brakes);Restrict(ref finish,0,4);Restrict(ref tyre,0,Compound.All.Length-1);
            Restrict(ref splitter,0,2);Restrict(ref skirts,0,2);Restrict(ref diffuser,0,2);
            Restrict(ref wing,0,2);Restrict(ref rims,0,WheelDesign.All.Length-1);
            Restrict(ref roof,0,2);
            Restrict(ref paint,0,23);Restrict(ref accent,0,23);Restrict(ref stripes,0,6);Restrict(ref number,0,99);
            Restrict(ref rimPaint,0,7);Restrict(ref pressureF,160,285);Restrict(ref pressureR,160,285);
            Restrict(ref springF,60,165);Restrict(ref springR,60,165);Restrict(ref damping,60,165);
            Restrict(ref arb,10,90);NormaliseBody();
            Restrict(ref toeF,-30,30);Restrict(ref toeR,-30,30);Restrict(ref bias,48,78);Restrict(ref lsd,0,100);
            Restrict(ref finalDrive,74,132);Restrict(ref driveSplit,5,75);Restrict(ref downforce,0,100);
            Restrict(ref centre,0,1);Restrict(ref response,0,100);
            Restrict(ref gear1,80,120);Restrict(ref gear2,80,120);Restrict(ref gear3,80,120);Restrict(ref gear4,80,120);
            Restrict(ref gear5,80,120);Restrict(ref gear6,80,120);Restrict(ref gear7,80,120);
            if(gear8==0)gear8=100;
            if(gear9==0)gear9=100;
            if(gear10==0)gear10=100;
            Restrict(ref gear9,80,120);Restrict(ref gear10,80,120);
            Restrict(ref gear8,80,120);NormaliseGears();NormaliseEngineering();NormaliseDesign();
        }
        public Setup Copy(){
            var copy=(Setup)MemberwiseClone();
            copy.marks=Layers>0?(Mark[])marks.Clone():Array.Empty<Mark>();
            return copy;
        }
        public static Setup Factory(int index)
        {
            var t=new Setup{car=index};
            if(index>=MotorPool.First){
                int row=index-MotorPool.First;
                t.paint=MotorPool.Paint[row];t.bias=MotorPool.Bias[row];t.lsd=MotorPool.LSD[row];t.number=MotorPool.Number[row];
                if(Model.All[index].drive==Drive.AWD)t.driveSplit=39;
                if(Model.All[index].Competition)t.tyre=(int)Tyre.RaceMedium;
                if(Model.All[index].Electric){t.rimPaint=0;t.response=43;}
                if(Model.All[index].file is "Evo3" or "Evo9" or "EvoX" or "Evo9Wide"){
                    t.centre=1;t.driveSplit=Model.All[index].file=="Evo3"?50:45;
                }
                if(Model.All[index].file=="Ferrari499P")t.driveSplit=27;
                if(Model.All[index].file=="R8")t.driveSplit=15;
                if(Model.All[index].file=="SVJ")t.driveSplit=31;
                if(Model.All[index].file=="Quattro"){t.centre=1;t.driveSplit=50;}
            }
            if(index==0)t.rimPaint=2;
            if(index==1){t.paint=5;t.bias=66;t.number=16;t.lsd=24;}
            if(index==2){t.paint=3;t.rimPaint=2;t.bias=64;t.number=48;t.driveSplit=28;}
            if(index==3){t.paint=1;t.bias=59;t.number=8;t.lsd=39;}
            if(index==4){t.paint=9;t.bias=57;t.number=73;t.lsd=34;}
            if(index==5){t.paint=7;t.bias=62;t.number=35;t.lsd=34;t.driveSplit=36;}
            return t;
        }
        public void Preset(int k)
        {
            var a=Factory(car);
            bumpF=bumpR=reboundF=reboundR=barF=barR=rearHeight=0;
            rack=clutchLsd=0;driftControls=false;
            preload=driveLock=coastLock=frontLock=frontAero=0;
            bias=a.bias;lsd=a.lsd;centre=0;response=50;
            springF=springR=damping=finalDrive=100;
            gear1=gear2=gear3=gear4=gear5=gear6=gear7=gear8=gear9=gear10=100;
            ride=0;camberF=15;camberR=12;toeF=-3;toeR=8;arb=50;downforce=35;driveSplit=a.driveSplit;
            pressureF=218;pressureR=214;
            if(k==1){springF=123;springR=127;damping=118;ride=-22;camberF=24;camberR=18;arb=47;
                finalDrive=108;downforce=77;lsd+=12;pressureF=204;pressureR=201;}
            if(k==2){springF=108;springR=105;damping=110;ride=-14;camberF=12;camberR=9;arb=53;
                finalDrive=92;downforce=18;lsd+=6;toeR=6;response=38;}
            if(k==3){springF=86;springR=81;damping=88;ride=8;arb=54;lsd-=8;downforce=88;
                toeR=13;pressureF=226;pressureR=224;response=78;}
        }
    }
    [Serializable]
    public sealed class Assists
    {
        public int tc=2, stability=2, steer=2;
        // Guidance is opt-in. Old saves start with their original response.
        public int corner,slowing;
        public bool abs=true, automatic=true;
        public Assists Copy()=>(Assists)MemberwiseClone();
    }

    public sealed class Spec
    {
        // Estimated dry coefficients for the contemporary performance road
        // rubber and brake torque capacities expressed in units of m*g*r.
        // They are tuning parameters, separate from published engine data.
        static readonly float[] roadPeak={1.166f,1.104f,1.176f,1.316f,1.119f,1.222f};
        static readonly float[] brakeCapacity={1.36f,1.31f,1.34f,1.67f,1.31f,1.48f};
        public readonly BodyFit fit;
        public float Friction(Tyre tyre,float wetness,int axle=-1){
            var compound=Compound.All[(int)tyre];
            float calibrated=setup.car<roadPeak.Length?roadPeak[setup.car]:MotorPool.Grip[setup.car-MotorPool.First];
            float dry=compound.grip*(calibrated/(model.Competition?1.383f:1.176f));
            if(compound.rain)dry=compound.grip;
            return compound.SurfaceGrip(dry,wetness)*fit.TreadScale(wetness,axle);
        }
        public readonly Model model;
        public readonly Setup setup;
        public readonly float mass,hp,front,rear,cg,iz,ip,ir,cdA,clA,aeroZ,split,inertia,flywheel;
        public readonly float peak,limit,shiftTime,braking,frontFraction,unrestricted;
        public readonly float transmissionEfficiency;
        public readonly float[] ratios;
        public Spec(Setup source)
        {
            setup=source.Copy();var a=setup;
            a.car=Limit(a.car,0,Model.All.Length-1);a.tyre=Limit(a.tyre,0,Compound.All.Length-1);a.NormaliseGears();a.NormaliseEngineering();a.NormaliseDesign();
            model=Model.All[a.car];var m=model;fit=new BodyFit(a);
            mass=m.mass*(1-.046f*a.weight)-a.exhaust*2.8f-a.flywheel*.95f+a.turbo*5.8f+a.cooling*2.4f+a.wing*3;
            if(m.Electric)mass=m.mass*(1-.039f*a.weight)-a.flywheel*1.4f+a.exhaust*1.8f+a.turbo*5.5f+a.intake*2.1f+a.cooling*2.4f+a.wing*3;
            hp=m.hp*(1+.038f*a.ecu+.021f*a.intake+.023f*a.exhaust+.113f*a.turbo);
            if(m.Electric)hp=m.hp*(1+.036f*a.ecu+.016f*a.intake+.022f*a.exhaust+.103f*a.turbo);
            // Positive position moves ballast towards the rear axle. Its
            // mounting point is fixed in the body, not relative to the new CG.
            var trim=new GroundKit(a,m);
            mass+=fit.mass+trim.mass+4*a.Wheel.kg;
            if(a.Built3S){
                // Forged bottom end, fuel system, intercooler, reinforced
                // driveline and bracing. Extra airflow needs a fitted turbo.
                mass+=18.5f;
                hp*=1f+.30f*a.turbo;
            }
            if(a.rack>0||a.clutchLsd>0)mass+=a.rack*.71f+(a.clutchLsd>0?1.85f:0);
            float bare=mass;
            mass+=a.ballast;
            float location=.5f-a.ballastPosition*.01f;
            frontFraction=a.ballast==0?m.front:(bare*m.front+a.ballast*location)/mass;
            front=m.wheelbase*(1-frontFraction);rear=m.wheelbase*frontFraction;
            float chassisCG=m.cg+a.MeanRide*.0008f-.004f*a.weight;
            cg=chassisCG+(.197f-chassisCG)*(a.ballast/mass);
            unrestricted=hp*(1-a.powerCut*.01f);
            hp=unrestricted*(m.Electric?1:1-a.restrictor*.01f);
            if(a.TurboFitted){
                if(a.turboBand==1)hp*=.964f;
                if(a.turboBand==2)hp*=1.052f;
            }
            iz=mass*Sq(m.wheelbase*(a.car==3?.421f:.456f));
            ip=mass*Sq(m.wheelbase*.442f);ir=mass*Sq(fit.Track*.388f);
            if(a.ballast>0){
                // Parallel axis theorem for the chassis and the fixed ballast.
                float delta=bare*a.ballast/mass;
                float lever=m.wheelbase*(location-m.front);
                iz=iz*bare/mass+delta*Sq(lever);
                ip=ip*bare/mass+delta*(Sq(lever)+Sq(chassisCG-.197f));
                ir=ir*bare/mass+delta*Sq(chassisCG-.197f);
            }
            float wing=a.wing*(.103f+a.downforce*.00315f), lip=trim.front;
            if(a.FrontDevice)lip+=.00161f*a.frontAero;
            cdA=m.cdA+fit.drag+wing*.169f+trim.drag+(lip-trim.front)*.056f+.007f*a.cooling+.0005f*a.MeanRide+(a.car==3&&!a.Hardtop?.021f:0);
            clA=m.clA+wing+lip+trim.rear+trim.floor-.001f*Clamp(a.MeanRide,-42,0)-.00098f*Max(0,-a.MeanRide-48);
            aeroZ=Clamp((lip*front-(wing+.79f*trim.rear)*rear-m.clA*.1f)/Max(.03f,clA),-rear,front);
            split=m.ElectricFront?0:m.drive==Drive.FF?1:m.drive==Drive.AWD?(a.centre==0?(a.car==5?.36f:m.file=="R8"?.15f:m.file=="SVJ"?.31f:.28f):a.driveSplit*.01f):0;
            inertia=(m.radius/.33f)*(1.27f+a.Wheel.moment*(m.radius/.33f));
            flywheel=(.235f+m.cylinders*.008f)*(1-.118f*a.flywheel);
            peak=m.peak+65*a.ecu;limit=m.limit+110*a.ecu;
            ratios=new float[m.Gears+1];
            ratios[0]=-m.reverse*m.gearbox*a.finalDrive*.01f*(m.Direct?a.gear1*.01f:1);
            for(int i=1;i<=m.Gears;i++)ratios[i]=m.ratios[i-1]*m.gearbox*a.finalDrive*.01f*a.Gear(i)*.01f;
            // Estimate aggregate driveline and accessory losses against
            // the 34 PS air-cooled Type 1 acceleration and terminal speed.
            transmissionEfficiency=m.file=="Bug"?.827f:m.eCVT?.855f:.921f;
            shiftTime=m.shiftTime*(1-.099f*a.flywheel);
            braking=(m.mass*G*m.radius)*((a.car<brakeCapacity.Length?brakeCapacity[a.car]:MotorPool.Brake[a.car-MotorPool.First])+a.brakes*.13f);
        }
        public float Torque(float rpm)
        {
            float crpm=rpm*model.peak/peak;
            if(model.Electric)return model.StockTorque(crpm)*(hp/model.hp)*model.peak/peak;
            float extra=setup.turbo*.057f*(1-Smooth((crpm-1600)/2050));
            if(setup.Built3S&&setup.turbo>0){
                // Preserve controllable off-boost torque. The larger turbine
                // comes up progressively, then holds boost to peak power.
                float pressure=Smooth((crpm-2130)/3050);
                extra=(1-pressure)*(1-.922f/(1+.30f*setup.turbo));
            }
            float value=model.StockTorque(crpm)*(hp/model.hp)*(model.peak/peak);
            // A restrictor penalises high airflow most. An ECU cut scales
            // the whole curve, even at low crank speed.
            if(setup.restrictor>0){
                float flow=Smooth((crpm/model.peak-.22f)/.78f);
                value*=(1-.01f*setup.restrictor*flow)/(1-.01f*setup.restrictor);
            }
            return value*(1-extra)*setup.Surge(crpm);
        }
        // Pace and braking previews pass a fraction of redline to request
        // a safe road speed. On the e-CVT it is independent of engine RPM.
        public float SpeedInGear(int gear,float rpm) => model.eCVT&&gear>0?
            PowerSplit.Top(this)*rpm/limit:rpm/Rpm*model.radius/ratios[gear];
        Performance estimate;
        public Performance Test{
            get{
                if(estimate.points==0)estimate=new Performance(this);
                return estimate;
            }
        }
        public float PP=>Test.points;
    }
    public struct Command
    {
        public float throttle,brake,steer,handbrake;
        public bool up,down,analog,autoDriver,directThrottle,directBrake;
        internal bool keyboard; // Physical device source. Stick and trigger flags override per axis.
        internal float cornerTrim; // Physical rack radians, applied before rate limiting.
    }
}
