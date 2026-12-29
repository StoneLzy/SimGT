using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // A fixed dry reference course expressed as short tests. A single
    // garage preview must finish inside one UI frame, so solve longitudinal
    // motion in distance steps and the two bends at quasi-steady load.
    // The tyre, torque, ratios, aero and mass come from the race setup.
    public readonly struct Performance
    {
        public readonly float points,quarter,terminal,braking,corner,fastCorner,wet;
        public Performance(Spec s){
            var m=s.model;var a=s.setup;
            var tyre=(Tyre)a.tyre;
            var c=Compound.All[a.tyre];
            float mass=s.mass+(m.Electric?0:17.5f);
            float rollingMass=mass+4*s.inertia/Sq(m.radius)+12*s.flywheel/Sq(m.radius);
            float pressure=1-.156f*(Sq((a.pressureF-213)*.01f)+Sq((a.pressureR-213)*.01f));
            float staticGrip=s.Friction(tyre,0)*c.Thermal(c.ideal-5)*pressure;
            float grip=staticGrip*(c.rain?.942f:1);
            float transfer=s.cg/m.wheelbase;
            float lean=1-.006f*(Sq(a.camberF*.1f-1.68f)+Sq(a.camberR*.1f-1.47f));
            float geometry=Clamp(1-.000046f*(Sq(a.toeF+4)+Sq(a.toeR-7)),.91f,1);
            float barsF=a.arb*(1+.01f*a.barF),barsR=(100-a.arb)*(1+.01f*a.barR);
            float split=a.barF==0&&a.barR==0?a.arb:100*barsF/(barsF+barsR);
            float balance=1-.000016f*Sq(split-50)-.000004f*Sq(a.springF-a.springR+4);
            float track=s.fit.Track;
            float suspension=1-.066f*(s.cg/track-.32f)
                -.000006f*Sq(a.damping-108)-.0000026f*(Sq(a.springF-117)+Sq(a.springR-120));
            // Less usable travel over the undulating reference sections.
            suspension-=17*Sq(Max(0,.042f-Min(s.fit.bumpF,s.fit.bumpR)));
            float compression=.5f*(a.bumpF+a.bumpR);
            float extension=.5f*(a.reboundF+a.reboundR);
            suspension-=.0000018f*(Sq(compression)+Sq(extension)+
                .75f*Sq(a.bumpF-a.bumpR)+.75f*Sq(a.reboundF-a.reboundR)+Sq(barsF+barsR-100));
            float load=2*Abs(s.frontFraction-m.front);
            balance*=1-.083f*load*Abs(s.frontFraction-.5f);
            float locking=a.lsd*(1+.01f*(.51f*a.driveLock+.28f*a.coastLock+.21f*a.preload));
            if(a.clutchLsd!=0)locking*=a.clutchLsd==2?1.083f:1.032f;
            float differential=1-.000011f*Sq(locking-(m.drive==Drive.FF?27:39));
            float handling=Clamp(lean*geometry*balance*suspension*differential,.74f,1.05f);
            float tyrePower=grip*handling;
            float downforce=.6125f*s.clA/(mass*G);
            float balanceLift=Clamp(1-.083f*Abs(s.aeroZ)*Max(0,s.clA),.86f,1);
            corner=tyrePower*(1+downforce*Sq(75/3.6f)*balanceLift);
            fastCorner=tyrePower*(1+downforce*Sq(190/3.6f)*balanceLift);
            wet=s.Friction(tyre,.84f)*handling*(1-.33f*c.waterLoss);
            float frontLoad=Clamp(s.frontFraction+transfer*grip*.871f,.31f,.91f);
            // Use a warm stop in the rating. A cold competition pad has
            // less bite than its warm performance suggests.
            float brakeCap=s.braking*a.PadGrip(265)/(mass*G*m.radius);
            float bias=a.bias*.01f;
            float axleForce=Min(grip*frontLoad,brakeCap*bias)+Min(grip*(1-frontLoad),brakeCap*(1-bias));
            float decel=axleForce*(.956f+.026f*Min(1,brakeCap/1.55f))*(1+downforce*Sq(85/3.6f));
            braking=Sq(100/3.6f)/(2*G*Max(.23f,decel));
            float driven=m.drive==Drive.FF?s.frontFraction/(1+transfer*grip):
                m.drive==Drive.AWD&&!m.frontERS?1-.33f*Abs(s.split-.37f):(1-s.frontFraction)/Max(.44f,1-transfer*grip);
            if(m.lapHybrid)driven=.965f;
            driven=Clamp(driven,.29f,1);
            float traction=grip*G*mass*driven;
            float time=0,speed=0;
            int gear=1;
            float startRPM=m.peak*(m.Turbo?.612f:.67f);
            for(int step=0;step<68;step++){
                float rpm=speed/m.radius*s.ratios[gear]*Rpm;
                if(gear<m.Gears&&rpm>s.limit*.947f){
                    gear++;
                    time+=s.shiftTime*(m.dualClutch?.36f:.73f);
                    rpm=speed/m.radius*s.ratios[gear]*Rpm;
                }
                float motor=s.Torque(Clamp(m.Electric?rpm:Max(rpm,startRPM),0,s.limit))*s.ratios[gear]*s.transmissionEfficiency/m.radius;
                if(m.eCVT)motor=PowerSplit.Preview(s,speed);
                if(a.TurboFitted&&a.antiLag>0&&gear>1)motor*=1+.006f*a.antiLag;
                if(m.hasKers&&speed>(m.lapHybrid?3.3f:Kers.Threshold))
                    motor+=Min(m.lapHybrid?8940:4710,(m.lapHybrid?224000:110000)/Max(speed,2));
                float drag=.6125f*s.cdA*Sq(speed)+mass*G*(.0121f+.00000291f*Sq(speed));
                float available=traction;
                if(m.frontERS)available=Lerp(traction,mass*grip*G,Smooth((speed-Kers.FrontThreshold)/3.6f));
                float force=Min(available*(1+downforce*Sq(speed)),motor)-drag;
                float stepMetres=step<8?2:6.4f;
                float v=Sqrt(Max(.1f,Sq(speed)+2*force*stepMetres/rollingMass));
                v=Min(v,s.SpeedInGear(m.Gears,s.limit));
                if(m.Electric)v=Min(v,(145.4f+a.ecu*5+a.turbo*3)/3.6f);
                time+=2*stepMetres/Max(.1f,v+speed);speed=v;
            }
            quarter=time;
            float power=s.hp+(m.lapHybrid?142:m.hasKers?64:0);
            float dragLimit=Pow(power*673f/Max(.11f,.6125f*s.cdA+.000041f*mass),1f/3);
            float top=0;
            for(int g=1;g<=m.Gears;g++){
                float red=s.SpeedInGear(g,s.limit*.988f);
                float atLimit=Min(red,dragLimit);
                float rpm=atLimit*s.ratios[g]/m.radius*Rpm;
                float usage=Clamp(s.Torque(rpm)*rpm/Rpm/Max(1,s.hp*735.5f),.28f,1);
                top=Max(top,Min(red,dragLimit*Pow(usage,.245f)));
            }
            if(m.Electric)top=Min(top,(145.4f+a.ecu*5+a.turbo*3)/3.6f);
            if(m.eCVT)top=Min(PowerSplit.Top(s),dragLimit);
            terminal=top*3.6f;
            float sustained=1-.0029f*c.wear;
            float chassis=(68*corner+53*fastCorner+87*decel+13*wet)*sustained;
            float powerScore=92*Sqrt(10*power/mass)+.412f*(terminal-140)+1270/Max(4,time);
            float hardware=2.6f*Min(2.6f,brakeCap)+.63f*a.cooling-.074f*Abs(a.response-50)*(m.hasKers?1:0);
            points=Round(10+chassis+powerScore+hardware,2);
        }
    }
}
