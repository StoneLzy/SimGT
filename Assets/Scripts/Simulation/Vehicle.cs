using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    public sealed class Wheel
    {
        public float x,z,radius,width,inertia,staticLoad,unsprung,spring,damper;
        public float y,vy,travel,load,steer,omega,angle,water,liftFraction;
        public float slip,alpha,fx,fy,utilisation,skid,temperature,wear,brakeHeat;
        public float abs=1,drive,braking,pressure,camber,toe;
        public Contact contact;
        public float grit,shear,loadRatio,livePressure,core,footprint,groundVelocity;
        public float dampingForce,bumpForce,contactSpeed,lateralSpeed,gripFactor;
        internal float verticalShear;
        float surfaceExcess;
        internal float facingResponse=1,inverseHeatCapacity=.00033f;
        public float RotorTemperature=>brakeHeat+surfaceExcess;
        public void BrakeEnergy(float watts,float speed,float ambient,float airDuct,float water,float dt){
            // The bulk disc controls fade. The shallow swept face responds
            // faster. Its excess above the mean dissipates into the core.
            float cooling=(.008f+speed*.0008f)*(1+.3f*airDuct+.25f*water);
            float rise=Max(0,watts)*inverseHeatCapacity;
            brakeHeat=Max(ambient,brakeHeat+dt*(rise-(brakeHeat-ambient)*cooling));
            surfaceExcess=Clamp(surfaceExcess+dt*(2.13f*facingResponse*rise-
                surfaceExcess*(.705f+cooling*3.5f)),0,315);
        }
        public bool grounded=>load>40;
        // Gauge kPa at 25 C. The air charge follows the slower carcass
        // temperature, with partial heat transfer to the rim.
        public float PressureAt(float celsius)=>(pressure+101.325f)*(1+(celsius-25)*.00235f)-101.325f;
        public Tread tread;
#if SIMGT_ONLINE
        internal void CopyDrive(Wheel w){
            y=w.y;vy=w.vy;travel=w.travel;load=w.load;steer=w.steer;omega=w.omega;angle=w.angle;
            water=w.water;liftFraction=w.liftFraction;slip=w.slip;alpha=w.alpha;fx=w.fx;fy=w.fy;
            utilisation=w.utilisation;skid=w.skid;temperature=w.temperature;wear=w.wear;brakeHeat=w.brakeHeat;
            abs=w.abs;drive=w.drive;braking=w.braking;contact=w.contact;grit=w.grit;shear=w.shear;
            loadRatio=w.loadRatio;livePressure=w.livePressure;core=w.core;footprint=w.footprint;
            groundVelocity=w.groundVelocity;dampingForce=w.dampingForce;bumpForce=w.bumpForce;
            contactSpeed=w.contactSpeed;lateralSpeed=w.lateralSpeed;gripFactor=w.gripFactor;
            verticalShear=w.verticalShear;surfaceExcess=w.surfaceExcess;tread=w.tread;
        }
#endif
    }

    // Four contact patches, unsprung wheel masses and a three-axis sprung
    // platform. Longitudinal and lateral tyre forces share a friction ellipse.
    // A wheel is attached to the car by its spring, damper and anti-roll bar.
    public sealed partial class Vehicle
    {
        public readonly Road road;
        public readonly Spec spec;
        public WaterPaths paths;
        public readonly Assists aids;
        public readonly Wheel[] wheels={new Wheel(),new Wheel(),new Wheel(),new Wheel()};
        public V2 position,velocity;
        public float yaw,yawRate,height,heave,roll,rollRate,pitch,pitchRate;
        public float s,d,vf,vr,lateralG,longitudinalG,steer,throttle,brake,handbrake;
        internal float displayedRack;
        public float stopLight;
        public float impact,rpm,shift,clutch,boost,rain,flood,draft,wearRate=1;
        public const float FuelKgPerLitre=.741f;
        // At 240 Hz a single idle tick burns less than one float ULP in a full tank.
        double litres;
        public float fuel{get=>(float)litres;set=>litres=Clamp(value,0,spec.model.FuelLitres);}
        public int Capacity=>spec.model.EnergyCapacity;
        public float Stored=>spec.model.Electric?battery.Charge*100:fuel;
        public float distance,topSpeed,skid,rumble,roadNoise,offTime;
        float distanceAtFit;
        public float DistanceOnTyres=>Max(0,distance-distanceAtFit);
        public int gear=1,outside,shifts,wallHits;
        public bool limiting,tcActive,absActive,espActive;
        public Sample current;
        public Tyre tyre;
        public V2 Forward=>V2.Heading(yaw);
        public V2 Right=>Forward.Right;
        public float Speed=>velocity.Length;
        public float Kmh=>Speed*3.6f;
        public float Mass=>spec.mass+fuel*FuelKgPerLitre;
        public ElectricAxle battery;
        public float Remaining=>spec.model.Electric?battery.Charge:Sat(fuel/Capacity);
        public void ServiceEnergy(float amount=-1){
            float target=amount<0?Capacity:Clamp(amount,0,Capacity);
            if(spec.model.Electric){battery.joules=ElectricAxle.Capacity*target/100;battery.Reset();}
            else fuel=target;
        }
        public float GroundSpeed=>velocity.Dot(current.t);
        public float Wear=>.25f*(wheels[0].wear+wheels[1].wear+wheels[2].wear+wheels[3].wear);
        public float Temp=>.25f*(wheels[0].temperature+wheels[1].temperature+wheels[2].temperature+wheels[3].temperature);
        // Nominal grip for driver assistance. The actual contact model below
        // resolves hydrodynamic lift individually at the four wheels.
        public float Grip=>spec.Friction(tyre,rain)*(1-flood*Compound.All[(int)tyre].HydroLoss);
        public void Wetness(Sky sky,float time){
            var at=Mid;
            rain=Weather.Film(sky,time,at.x,at.z);
            flood=Weather.Flood(sky,time,at.x,at.z);
        }
        public float bodyCenter => .5f*(spec.front-spec.rear);
        public V2 Mid=>position+Forward*bodyCenter;
        public float shaftTorque,requestedThrottle;
        public Coupling coupling;
        public Kers kers;
        public float DriveTorque=>(gear==0?-1:1)*(coupling.frontTorque+coupling.rearTorque);
        public float airborne;
        float lastWall,tcs=1,throttleSmooth,brakeSmooth,reverseDelay,changeLock,angular,spinLimiter;
        readonly bool modulatedABS;
        float unsprungMass,unsprungMoment,antiRoll,gravityLoad,roadReaction;
        bool lastUp,lastDown,overlap;

        public Vehicle(Road road,Setup setup,Assists assists,float wetness=0,int initialEnergy=-1)
        {
            this.road=road;spec=new Spec(setup);aids=assists.Copy();rain=wetness;
            var m=spec.model;
            // First two chassis with calibrated proportional race ABS.
            modulatedABS=m.file=="LMS"||m.file=="MaseratiGT3";
            ServiceEnergy(initialEnergy);
            float mass=Mass;
            // Tune from ride frequencies to preserve suspension balance after
            // changing weight. Damper coefficients are in N s/m.
            antiRoll=10000+mass*4;
            for(int i=0;i<4;i++){
                bool f=i<2;
                int dir=i%2==0?-1:1;
                var w=wheels[i];
                w.x=dir*(f?spec.fit.trackF:spec.fit.trackR)*.5f;w.z=f?spec.front:-spec.rear;
                w.radius=f?m.radiusF:m.radiusR;w.width=f?spec.fit.widthF:spec.fit.widthR;
                w.inertia=spec.inertia*Sq(w.radius/m.radius)*(.62f+.38f*w.width/.245f);
                w.unsprung=27+w.radius*22+16*w.width+setup.Wheel.kg;
                unsprungMass+=w.unsprung;
                unsprungMoment+=w.unsprung*w.z;
                float cornerMass=mass*.5f*(f?spec.frontFraction:1-spec.frontFraction);
                float frequency=m.frequency+(f?0:.085f);
                w.staticLoad=cornerMass*G;
                if(m.DrumBrakes&&setup.brakes==0){
                    // Lower participating iron mass on narrow drums. Brake
                    // upgrades replace them with the standard vented kit.
                    w.inverseHeatCapacity=f?.000445f:.000479f;
                }
                w.facingResponse=Clamp(Sqrt(400/Max(200,cornerMass)),.91f,1.39f)*(m.Competition?1.36f:1f);
                w.spring=Sq(2*PI*frequency)*(cornerMass-w.unsprung)*(f?setup.springF:setup.springR)*.01f;
                w.damper=2*.525f*Sqrt(w.spring*(cornerMass-w.unsprung))*setup.damping*.01f;
                w.pressure=f?setup.pressureF:setup.pressureR;
                w.camber=(f?setup.camberF:setup.camberR)*.1f;
                w.toe=-dir*(f?setup.toeF:setup.toeR)*.01f*Rad;
            }
            gravityLoad=mass*G;
            Fit((Tyre)setup.tyre);
            if(m.hasKers)kers.Start(m.lapHybrid,road.length);
            else if(m.Hybrid)kers.StartIntegrated(m);
            Reset(0,0);
        }
        public void Fit(Tyre compound)
        {
            distanceAtFit=distance;
            tyre=compound;
            foreach(var w in wheels){w.wear=w.grit=w.shear=0;w.tread=default;
                w.core=w.temperature=Compound.All[(int)tyre].ideal*.79f;
                w.livePressure=w.PressureAt(w.core);
            }
        }
        // Reset the pose without replenishing fuel or freshening the tyres.
        public void Reset(float station,float offset,float speed=0)
        {
#if SIMGT_ONLINE
            contactSerial++;
#endif
            s=station;d=offset;current=road.At(s);
            position=current.Point(offset);yaw=current.t.Angle;
            velocity=current.t*speed;vf=speed;vr=0;
            height=current.Elevation(d);heave=0;
            roll=-current.Crossfall(offset);pitch=current.Longitudinal(offset);
            rollRate=pitchRate=yawRate=steer=displayedRack=0;
            lateralG=longitudinalG=stopLight=throttle=brake=handbrake=throttleSmooth=brakeSmooth=0;
            reverseDelay=shift=changeLock=boost=impact=airborne=0;
            lastWall=shaftTorque=requestedThrottle=draft=rumble=skid=roadNoise=0;
            limiting=tcActive=absActive=espActive=false;
            overlap=lastUp=lastDown=false;
            gear=1;tcs=1;outside=0;offTime=roadReaction=0;
            coupling.Reset(spec);kers.Disengage();
            while(gear<spec.model.Gears&&spec.SpeedInGear(gear,spec.peak*.95f)<speed)gear++;
            float omega=speed/spec.model.radius;
            battery.Reset();
            angular=Max(spec.model.Electric?0:980/Rpm,omega*spec.ratios[gear]);rpm=angular*Rpm;
            if(spec.model.eCVT)HybridSpeed(speed,0,2);
            clutch=speed>3?1:0;spinLimiter=0;
            foreach(var w in wheels){
                V2 p=position+Forward*w.z+Right*w.x;
                w.contact=road.Ground(p,s+w.z,false,rain,paths,flood);w.water=w.contact.pool;w.liftFraction=0;w.y=w.contact.h;w.vy=speed*pitch;
                w.omega=speed/w.radius;w.load=w.staticLoad;w.slip=w.alpha=w.steer=w.travel=w.skid=0;w.abs=1;
                w.fx=w.fy=w.drive=w.braking=w.utilisation=w.shear=0;w.tread=default;
                w.contactSpeed=speed;w.lateralSpeed=0;
                w.groundVelocity=w.vy;w.verticalShear=w.dampingForce=w.bumpForce=0;w.loadRatio=1;
                w.footprint=w.staticLoad/(2000*w.width*w.livePressure);
            }
            heave=speed*pitch;
        }

        void Select(int target)
        {
            target=Limit(target,0,spec.model.Gears);
            if(target==gear||shift>0)return;
            if(target==0&&vf>1.4f||target!=0&&vf< -2.7f)return;
            float next=Abs(vf)*Abs(spec.ratios[target])/spec.model.radius*Rpm;
            if(next>spec.limit*1.045f&&target<gear)return;
            overlap=spec.model.dualClutch&&gear>0&&target==gear+1&&throttle>.12f;
            gear=target;
            shift=target<=1&&Abs(vf)<1?.09f:spec.shiftTime;
            changeLock=shift+.23f;
            if(!overlap)clutch=0;
            shifts++;
        }
        // Hold the start-grid clutch open. The throttle and turbo can spool
        // before the signal, but the driven wheels remain at rest.
        public void Stage(float pedal,float dt)
        {
            if(Speed>.05f)return;
            requestedThrottle=throttle=Sat(pedal);
            throttleSmooth=throttle;
            if(spec.model.Direct){rpm=angular=boost=0;return;}
            float target=Lerp(980,LaunchRPM,throttle);
            rpm=Approach(rpm,target,dt*(target>rpm?11200:8200));
            angular=rpm/Rpm;
            clutch=0;
            coupling.Advance(this,dt);
            if(spec.model.Turbo||spec.setup.turbo>0)
                boost+=Sat(dt*3.5f)*(throttle*.61f-boost);
        }
        float LaunchRPM=>Min(spec.limit*.6f,spec.peak*(spec.model.drive==Drive.AWD?.631f:.553f));
        // The brake switch acts on the pedal circuit, not ABS duty or
        // parking-brake travel. These are artistic rise/decay estimates,
        // using a short response for the newer solid-state lamp clusters.
        internal void UpdateStopLight(float dt){
            bool lift=spec.model.Electric&&battery.regen>300&&battery.requestedRegen>0
                &&-longitudinalG*G>(stopLight>.5f?1.02f:1.3f);
            float target=brake>.031f||lift?1:0;
            float rate=spec.model.year>=2007?209:target>0?25.9f:21.2f;
            stopLight+=(target-stopLight)*Min(1,dt*rate);
            if(Abs(stopLight-target)<.0006f)stopLight=target;
        }
        // Keep the player's steering curve identical with or without guidance.
        internal float Handwheel(float x,bool analog,float speed){
            if(spec.setup.driftControls)return DriftSteering.Aim(this,x,analog,spec.setup.LockDegrees*Rad);
            if(analog)x=x*(.63f+.37f*x*x);
            float usable=Atan2(spec.model.wheelbase*G*Grip,Max(1,speed*speed))+.138f;
            float range=Min(spec.setup.LockDegrees*Rad,usable*Lerp(1.54f,.9f,aids.steer/3f));
            if(aids.steer==0&&analog)range=spec.setup.LockDegrees*Rad;
            return x*range;
        }
        void Controls(Command cmd,float dt)
        {
            var m=spec.model;
            float speed=Abs(vf), direction=gear==0?-1:1;
            shift=Max(shift-dt,0);changeLock=Max(changeLock-dt,0);
            float go=Sat(cmd.throttle),stop=Sat(cmd.brake);
            if(aids.automatic){
                if(!cmd.autoDriver){
                    if(gear>0&&speed<.69f&&stop>.64f&&go<.05f){
                        reverseDelay+=dt;
                        if(reverseDelay>.37f)Select(0);
                    }else reverseDelay=0;
                    if(gear==0){
                        if(vf> -1&&go>.1f)Select(1);
                        if(gear==0)(go,stop)=(stop,go);
                    }
                }else if(gear==0)Select(1);
                // Hold the selected ratio while the rear axle is sliding.
                // Wheelspin and a falling body-axis speed are both poor
                // shift cues in a drift. Release the hold on straightening.
                bool sideways=spec.setup.driftControls&&!cmd.autoDriver&&gear>=2&&vf>5&&
                    (handbrake>.2f||Abs(vr-yawRate*spec.rear)>.139f*speed);
                if(changeLock<=0&&gear>0&&!sideways){
                    float upAt=Lerp(.67f*spec.peak,Min(spec.limit*.987f,spec.peak*1.14f),Sat(go*1.22f));
                    float downAt=spec.peak*(stop>.1f?.895f:Lerp(.55f,.83f,go));
                    float transRpm=speed/spec.model.radius*spec.ratios[gear]*Rpm;
                    float next=gear>1?transRpm*spec.ratios[gear-1]/spec.ratios[gear]:0;
                    if(Max(transRpm,Min(transRpm*1.082f,rpm))>upAt&&go>.2f&&gear<spec.model.Gears&&stop<.05f)Select(gear+1);
                    else if(gear>1&&next<downAt)Select(gear-1);
                }
            }else{
                if(cmd.up&&!lastUp)Select(gear+1);
                if(cmd.down&&!lastDown)Select(gear-1);
            }
            lastUp=cmd.up;lastDown=cmd.down;
            bool swapped=aids.automatic&&!cmd.autoDriver&&gear==0;
            bool keys=cmd.keyboard&&!cmd.autoDriver&&!spec.setup.driftControls;
            if(swapped?cmd.directBrake:cmd.directThrottle)throttleSmooth=go;
            else if(keys)throttleSmooth=go==0&&stop>0?0:KeyboardDrive.Gas(throttleSmooth,go,dt,swapped);
            else throttleSmooth=Approach(throttleSmooth,go,dt*(go<throttleSmooth?14f:cmd.analog?10:5.3f));
            if(swapped?cmd.directThrottle:cmd.directBrake)brakeSmooth=stop;
            else if(keys)brakeSmooth=stop==0&&go>0?0:KeyboardDrive.Stop(brakeSmooth,stop,dt);
            else brakeSmooth=Approach(brakeSmooth,stop,dt*(cmd.analog?14:8));
            requestedThrottle=throttleSmooth;
            brake=brakeSmooth;
            UpdateStopLight(dt);
            handbrake=Approach(handbrake,cmd.handbrake,dt*9);
            float maxSlip=0;
            for(int i=0;i<4;i++){
                var w=wheels[i];
                if((i<2?coupling.pressure:1-coupling.pressure)>.045f)maxSlip=Max(maxSlip,w.slip*direction);
            }
            float allowed=Compound.All[(int)tyre].ratio*(1.96f-.33f*aids.tc);
            if(aids.tc>0&&maxSlip>allowed)tcs=Max(.1f,tcs-dt*(1.55f+9*Sat((maxSlip-allowed)*5)));
            else tcs=Min(1,tcs+dt*(maxSlip>allowed*.75f?.41f:3.15f));
            throttle=throttleSmooth*tcs*(Remaining>0?1:0);
            tcActive=tcs<.97f&&go>.1f;

            // The rack follows a rate-limited command, not the track tangent.
            // Analog steering preserves fine adjustments near centre.
            float x=Clamp(cmd.steer,-1,1);
            float lockAngle=spec.setup.LockDegrees*Rad;
            float angle;
            if(cmd.autoDriver)angle=x*(34*Rad);
            else if(spec.setup.driftControls)angle=Handwheel(x,cmd.analog,speed)+cmd.cornerTrim;
            else{
                float aid=aids.steer/3f;
                float sideslip=Atan2(vr-yawRate*spec.rear,Max(5,speed))*direction;
                angle=Handwheel(x,cmd.analog,speed)+cmd.cornerTrim
                    +Clamp(sideslip,-.37f,.37f)*aid*.83f*Smooth((vf-6)*.1f);
            }
            float rate=cmd.autoDriver?3.2f:cmd.analog?2.49f:1.83f;
            if(!cmd.autoDriver&&spec.setup.driftControls)rate=DriftSteering.Rate(angle,steer,cmd.analog);
            else if(keys&&!cmd.analog)rate=KeyboardDrive.RackRate(steer,angle,speed,x);
            else if(!cmd.autoDriver){
                rate*=Lerp(1,.335f,Smooth((speed-7)/31));
                if(steer*x<0||Abs(angle)<Abs(steer))rate*=1.65f;
            }
            steer=Approach(steer,Clamp(angle,-lockAngle,lockAngle),dt*rate);
            float tan=Tan(steer);
            for(int i=0;i<4;i++){
                var w=wheels[i];
                w.steer=w.toe+(i<2?Atan(tan/(1-spec.setup.Ackermann*w.x*tan/m.wheelbase)):0);
            }
        }
        void Engine(float dt)
        {
            var a=spec.setup;
            float ratio=spec.ratios[gear];
            float front=.5f*(wheels[0].omega+wheels[1].omega),rear=.5f*(wheels[2].omega+wheels[3].omega);
            var model=spec.model;
            coupling.Advance(this,dt);
            if(model.Electric){battery.Run(this,dt,rear);return;}
            if(model.eCVT){RunCVT(dt,front);return;}
            float split=coupling.pressure;
            float ff=model.radiusF/model.radius,rf=model.radiusR/model.radius;
            float shaft=(front*ff*split+rear*rf*(1-split))*ratio;
            float idle=950/Rpm, full=spec.limit/Rpm;
            float pedal=throttle;
            bool turbo=model.Turbo||a.turbo>0;
            float lag=(model.Turbo?model.lag:.152f)+a.turbo*.042f;
            float boostGoal=turbo?pedal*Sat((rpm-1330)/1880):0;
            float afterburn=0;
            if(turbo){
                lag*=a.LagFactor;
                // Off-throttle combustion maintains turbine speed. It
                // costs fuel but adds no tractive torque on a closed pedal.
                if(a.antiLag>0&&fuel>0&&gear>0&&vf>3){
                    afterburn=a.antiLag*.34f*Smooth((rpm-2110)/1780)*(1-Smooth(pedal/.58f));
                    boostGoal=Max(boostGoal,afterburn);
                }
            }
            boost+=(boostGoal-boost)*dt*(boostGoal>boost?1/Max(.012f,lag):7.3f);
            float target=Sat((Abs(vf)-.35f)/4+pedal*.69f);
            if(shaft<idle*.52f&&pedal<.12f)target=0;
            if(shift>0){
                if(overlap){
                    // Overlap of the off-going and on-coming clutches keeps a
                    // positive, torque-limited path to the wheels during upshifts.
                    float progress=1-shift/spec.shiftTime;
                    pedal*=.55f+.45f*progress;
                    target=.58f+.42f*progress;
                }else{
                    pedal=0;target=0;
                }
                // Finish the speed match inside the shift even with a wide
                // ratio gap or a short shift kit. Keep genuine downshift blips.
                float match=Clamp(shaft,idle,full*.995f);
                if(model.rearERS&&gear>1&&requestedThrottle>.1f&&vf>3){
                    // The rear motor and crank match one input shaft. During
                    // a spinning upshift the free rear tyres can shed several
                    // hundred input rpm in one tick. Aim at engagement, not
                    // the last sampled speed. Never predict past road speed.
                    float release=0;
                    for(int j=2;j<4;j++){
                        var w=wheels[j];
                        release+=.5f*w.fx*w.radius/w.inertia;
                    }
                    float rolling=vf/model.radiusR*ratio;
                    float drop=Max(0,release)*ratio*(dt+Min(shift,dt));
                    match=Clamp(shaft-Min(drop,Max(0,shaft-rolling)),idle,full*.995f);
                }
                float rate=Max(full*(overlap?2.19f:4.45f),Abs(match-angular)/Max(shift,dt));
                angular=Approach(angular,match,dt*rate);
            }
            // Pulling the independent rear lever opens the auto-clutch
            // on drift builds. The driven wheels can then decelerate
            // without dragging the engine down to their locked speed.
            if(a.driftControls&&handbrake>.1f)target*=1-Smooth((handbrake-.1f)/.4f);
            // An in-motion shift takes up slack much faster than a launch.
            // Restore torque with actual plate pressure so the unloaded crank
            // cannot flare while the driver keeps the accelerator down.
            bool engaging=shift<=0&&changeLock>0&&gear>0&&Abs(vf)>4&&
                !(a.driftControls&&handbrake>.1f);
            float bite=engaging?Clamp(1.8f/spec.shiftTime,7f,18f):4.7f;
            clutch=Approach(clutch,target,dt*(target>clutch?bite:18));
            if(engaging&&!overlap)pedal*=Min(1,clutch*1.18f);
            if(shift>0||engaging)throttle=pedal;
            float idleTorque=Clamp((idle-angular)*6,0,155);
            if(angular>=full)spinLimiter=.056f;
            spinLimiter=Max(0,spinLimiter-dt);
            limiting=spinLimiter>0;
            if(limiting)pedal=0;
            // With traction control active, meter the clutch as well as the
            // engine. An engine cut alone cannot stop the flywheel spinning
            // up a lightly loaded driven wheel when the clutch bites.
            float traction=1e5f;
            if(aids.tc>0&&gear>0&&pedal>.04f){
                float frontLimit=0,rearLimit=0,mu=Grip*(1-.20f*Wear);
                float slipTarget=Compound.All[(int)tyre].ratio*(1.42f-.2f*aids.tc);
                for(int i=0;i<4;i++){
                    var w=wheels[i];
                    float grip=w.load*mu;
                    float budget=Sqrt(Max(0,grip*grip-Sq(w.fy)))*w.radius;
                    budget*=1-.81f*Sat((w.slip-slipTarget)*4.5f);
                    if(i<2)frontLimit+=budget;
                    else rearLimit+=budget;
                }
                float weighted=Min(frontLimit/Max(.001f,split),rearLimit/Max(.001f,1-split));
                if(split==0)weighted=rearLimit;
                if(split==1)weighted=frontLimit;
                traction=weighted*(1.091f-.064f*aids.tc)/(ratio*spec.transmissionEfficiency);
                float headroom=Max(0,Max(LaunchRPM/Rpm,shaft*1.076f)-angular);
                float permitted=(traction+spec.flywheel*headroom*5+15+rpm*.0063f)/
                    Max(1,spec.Torque(rpm)+15+rpm*.0063f);
                if(pedal>permitted){pedal=permitted;tcActive=true;}
            }
            float gross=spec.Torque(rpm)*pedal;
            if(turbo)gross*=1-(1-boost)*(.18f+a.turbo*.055f);
            float drag=(15+rpm*.0063f)*(1-pedal)*Sat((rpm-800)/1100);
            float net=gross+idleTorque-drag;
            float capacity=(model.peakTorque*(spec.hp/model.hp)*1.34f+47)*clutch;
            if(shaft<idle*.7f&&angular<idle*1.22f)capacity*=Sat((angular-idle*.66f)/(idle*.56f));
            // Modulate the pressure plate at launch. The crank can gain
            // angular momentum before lock-up and transfer it through slip.
            if(gear==1&&shaft<LaunchRPM/Rpm&&pedal>.08f&&shift<=0){
                float desired=Lerp(1050,LaunchRPM,requestedThrottle)/Rpm;
                float reserve=(desired-angular)*spec.flywheel*3.25f;
                capacity=Min(capacity,Max(0,net-reserve));
            }
            // A slipping clutch limits launch torque and synchronises the
            // crank and input shaft during shifts without locking the wheels.
            float reflected=.5f*(Sq(split*ff)/wheels[0].inertia+Sq((1-split)*rf)/wheels[2].inertia)*Sq(ratio);
            // A driven tyre is not a free rotor. Include the reaction at
            // the contact patches when synchronising the input shaft.
            float roadAccel=0;
            for(int j=0;j<4;j++){
                Wheel w=wheels[j];
                float part=(j<2?split*ff:(1-split)*rf)*.5f;
                float retard=w.fx*w.radius+Sign(w.omega)*w.braking;
                roadAccel+=retard*part/w.inertia;
            }
            roadReaction+=Sat(72f*dt)*(roadAccel-roadReaction);
            float reaction=roadReaction*ratio*Smooth((Abs(vf)-.7f)/3);
            float sync=(angular-shaft+(net/spec.flywheel+reaction)*dt)/(dt*(1/spec.flywheel+spec.transmissionEfficiency*reflected));
            shaftTorque=Clamp(sync,-capacity,Min(traction,capacity));
            if(model.PrototypeERS&&shaft>1)
                shaftTorque=Min(shaftTorque,spec.hp*735.49875f/shaft);
            angular=Clamp(angular+(net-shaftTorque)/spec.flywheel*dt,idle*.71f,full*1.04f);
            rpm=angular*Rpm;
            float output=shaftTorque*ratio*spec.transmissionEfficiency;
            coupling.Deliver(spec,output,front*ff,rear*rf);
            if(model.hasKers){
                float electric=kers.Apply(this,front,dt);
                if(model.lapHybrid)kers.Turbine(gross*angular,boost,clutch,dt);
                coupling.frontTorque=electric;
                coupling.share=electric/Max(1,electric+Abs(output));
            }else if(model.PrototypeERS){
                kers.Prototype(this,front*ff,rear*rf,dt,gross*angular);
                // Equivalent combustion torque and electric shaft torque
                // already delivered the requested net output once.
                gross=Max(0,gross-kers.assist/(spec.transmissionEfficiency*angular));
            }
            for(int ax=0;ax<2;ax++){
                int j=ax*2;
                float part=ax==0?split:1-split;
                float torque=ax==0?coupling.frontTorque*ff:coupling.rearTorque*rf;
                float lockT=part>0||model.frontERS&&ax==0&&torque>0?coupling.Differential(this,ax,torque,wheels[j].omega-wheels[j+1].omega,dt):0;
                wheels[j].drive=torque*.5f-lockT;wheels[j+1].drive=torque*.5f+lockT;
            }
            litres=Math.Max(0,litres-dt*(.00029f+gross*angular*1.06e-7f+afterburn*.0047f));
        }

        void Suspension(float dt,float pressure)
        {
            float total=0,pitchMoment=0,rollMoment=0;
            // Axle weights describe the complete car. Removing the wheels
            // shifts the CG of the sprung body, particularly on an RR or FF
            // layout. Take moments about that CG, then transport the vertical
            // acceleration back to the chassis reference point.
            gravityLoad=Mass*G;
            float sprungMass=Mass-unsprungMass;
            float sprungCentre=-unsprungMoment/sprungMass;
            V2 f=Forward,r=f.Right;
            int flying=0;outside=0;
            for(int i=0;i<4;i++){
                var w=wheels[i];
                V2 at=position+r*w.x+f*w.z;
                w.livePressure=Clamp(w.PressureAt(w.core),135,368);
                // Estimated half-length from the supported area Fz/P. The
                // carcass still has a finite footprint when unloaded.
                w.footprint=Clamp((.36f*w.staticLoad+.64f*w.load)/(2000*w.livePressure*w.width),.028f,.114f);
                float oldHeight=w.contact.h;
                w.contact=road.Ground(at,s+(at-position).Dot(current.t),false,rain,paths,flood,.49f*w.width,w.footprint);
                // A steep grade alone can move the contact vertically faster
                // than a kerb impact. Limit the disturbance around the local
                // climb rate, leaving steady high-speed climbs undamped.
                float climb=velocity.Dot(road.Superspeedway?w.contact.slope:current.Slope);
                w.groundVelocity=climb+Clamp((w.contact.h-oldHeight)/dt-climb,-5.5f,5.5f);
                if(w.contact.beyondLine>0){
                    V2 orientation=w.steer==0?f:V2.Heading(yaw+w.steer);
                    if(w.contact.OutsideLine(orientation,.49f*w.width,w.footprint))outside++;
                }
                w.travel=w.y-(height+pitch*w.z+roll*w.x);
            }
            for(int i=0;i<4;i++){
                var w=wheels[i];var a=spec.setup;
                float compression=w.contact.h-w.y;
                float tyreK=219000*(.42f+.58f*w.livePressure/249f)
                    *Clamp(.93f+.07f*w.width/.235f,.91f,1.061f);
                float normal=w.staticLoad+tyreK*compression;
                float impact=w.groundVelocity-w.vy;
                // Radial hysteresis falls to zero at separation. Limit
                // the damping force on very short, steep surface steps.
                float response=impact*(465+425/(1+Abs(impact)*.47f));
                w.load=normal>0?Max(0,normal+response*Sat(normal/(.46f*w.staticLoad))):0;
                // The radial solver is in world vertical. At 31 degrees
                // the resultant tyre-normal force is substantially larger
                // than its vertical projection. Use that resultant for
                // friction and carcass heating, retaining only the vertical
                // component for unsprung mass integration.
                float vertical=w.load;
                if(road.Superspeedway)w.load*=Sqrt(1+w.contact.slope.Sq);
                w.loadRatio=w.load/w.staticLoad;
                if(!w.grounded)flying++;
                float difference=w.vy-(heave+pitchRate*w.z+rollRate*w.x);
                // Digressive damper. The body sees the full low-speed
                // valving, a kerb opens a separate high-speed path.
                float compressionSide=(difference>=0?.83f:1.185f)*a.Valve(i<2,difference>=0);
                float knee=difference>=0?.27f:.38f;
                float shaft=Abs(difference);
                float bleed=Max(0,shaft-knee);
                float damper=w.dampingForce=w.damper*compressionSide*difference*
                    (1-.57f*bleed/(bleed+.36f));
                float arb=antiRoll*(i<2?a.arb:100-a.arb)*.02f*(w.travel-wheels[i^1].travel);
                arb*=1+(i<2?a.barF:a.barR)*.01f;
                int axleHeight=i<2?a.ride:a.RearRide;
                float bumpDepth=Max(0,w.travel-(i<2?spec.fit.bumpF:spec.fit.bumpR));
                float droop=Max(0,-w.travel-(.086f-axleHeight*.00023f));
                float bump=w.bumpForce=bumpDepth*(52000+Min(164000,2580000*bumpDepth));
                float limit=-droop*(52000+Min(140000,2010000*droop));
                float spring=w.staticLoad-w.unsprung*G+w.spring*w.travel+damper+arb+bump+limit;
                w.vy+=dt*((vertical+w.verticalShear-spring)/w.unsprung-G);
                w.y+=dt*w.vy;
                total+=spring;pitchMoment+=spring*(w.z-sprungCentre);rollMoment+=spring*w.x;
            }
            airborne=flying==4?airborne+dt:0;
            float aero=pressure*spec.clA;
            if(road.Superspeedway)aero/=Sqrt(1+roll*roll+pitch*pitch);
            float pitchAccel=(pitchMoment+longitudinalG*gravityLoad*spec.cg-aero*(Wake.Centre(spec,draft)-sprungCentre))/spec.ip;
            heave+=dt*((total-aero)/sprungMass-G-pitchAccel*sprungCentre);
            height+=dt*heave;
            pitchRate+=dt*pitchAccel;
            rollRate+=dt*(rollMoment+lateralG*gravityLoad*(spec.cg-.085f))/spec.ir;
            pitch+=dt*pitchRate;roll+=dt*rollRate;
            if(outside==4&&flying<4)offTime+=dt;
        }
        // The shape factor and its paired stiffness keep the peak at unit
        // normalised slip. DR retains more force beyond the peak. Both
        // wheels and chassis see the same combined slip and contact work.
        static float Brush(float norm,float c,float b)=>norm>.00001f?Sin(c*Atan(b*norm))/norm:c*b;
        float TyreForces(Wheel w,int idx,float dt,Compound rubber,float speed)
        {
            float cs=Cos(w.steer),sn=Sin(w.steer);
            float z=vf-yawRate*w.x,x=vr+yawRate*w.z;
            float u=z*cs+x*sn,v=x*cs-z*sn;
            var a=spec.setup;
            float dir=(idx&1)==0?-1:1;
            float n=w.load;
            ref Contact patch=ref w.contact;
            float water=patch.film, loose=patch.Loose, hard=1-loose;
            float rolling=Abs(u), bearing=Smooth(w.loadRatio*1.6f);
            float treadSpeed=Abs(w.omega*w.radius);
            // Pick-up on individual wheels, cleaned over actual rolling
            // distance. A stationary car cannot shed dirt by waiting.
            float rotate=(Min(rolling+8,treadSpeed)*.72f+rolling*.28f)*dt*bearing;
            float collect=(patch.grass*.128f+patch.gravel*.18f+patch.sand*.263f)*(1+.51f*water);
            float release=hard*(.068f+.042f*water+.027f*Min(1,Abs(w.slip)*4));
            w.grit=Sat(w.grit+rotate*((1-w.grit)*collect-w.grit*release));
            float clean=spec.Friction(tyre,water,idx>>1);
            float hardMu=clean*(hard-patch.kerb*(.068f+.199f*water)-patch.escape*(.077f+.137f*water)
                -patch.paint*(.034f+.166f*water)+patch.rubber*(.008f-.063f*water));
            // Damp sand firms up in a shower. Saturated turf loses more
            // shear strength. Rolling losses model ploughing into the bed.
            float mu=hardMu*(1-w.grit*(.184f+.074f*water))
                +patch.grass*(.549f-.293f*water)
                +patch.gravel*(.611f-.114f*water)
                +patch.sand*(.496f+.069f*water-.111f*water*water);
            float rr=(.0121f+.00000291f*u*u)*hard+.014f*patch.kerb+.008f*patch.escape;
            if(loose>0){
                float depth=Smooth((rolling+Abs(v))/19);
                float dig=Sat((rolling-treadSpeed)/Max(rolling,2));
                rr+=patch.grass*(.057f+.038f*depth+.032f*water)
                   +patch.gravel*(.102f+.067f*depth+.059f*dig)
                   +patch.sand*(.129f+.109f*depth+.074f*dig);
            }
            // A saturated contact patch sheds water over a short distance.
            // This is a bounded simcade loss model, not a safety predictor.
            w.water=Lerp(w.water,w.contact.pool,1-Exp(-dt*(w.contact.pool>w.water?47:16)));
            w.liftFraction=0;
            if(w.water>.001f&&patch.Sealed>.002f){
                float drainage=rubber.waterLoss;
                float pressureFactor=Sqrt(Clamp(w.livePressure/248f,.62f,1.42f));
                float fast=Smooth((Abs(u)/pressureFactor-10f)/36f);
                w.liftFraction=w.water*drainage*(.096f+.904f*fast)*(1+w.wear*.46f);
                mu*=1-w.liftFraction;
                rr+=w.water*(.0021f+.00000427f*Min(2600,u*u));
            }
            if(w.contact.flood>.0001f&&hard>.001f){
                // A water wedge builds ahead of the tyre even between basins.
                // Tread channels, inflation pressure and wear change the speed
                // of onset. No random impulses or scripted steering correction.
                float f=w.contact.flood*hard;
                float relief=rubber.channels;
                float raised=Abs(u)/Sqrt(Clamp(w.livePressure/251,.62f,1.42f));
                float planing=Smooth((raised-8.2f-4.8f*relief)/(28.3f+5.67f*relief));
                float standing=.071f-.023f*relief+w.water*.026f;
                float extra=f*(standing+planing*(.105f+.23f*w.water)*(1-.551f*relief)*(1+.397f*w.wear));
                extra=Min(extra,Max(0,(.718f-w.liftFraction)/Max(.01f,1-w.liftFraction)));
                w.liftFraction+=extra*(1-w.liftFraction);
                mu*=1-extra;
                rr+=f*(.0025f+.0000028f*Min(2300,u*u))*(.53f+.47f*w.water);
            }
            // Heat, cold pressure, load sensitivity, wear and dynamic camber.
            float pf=(w.livePressure-(213+314.325f*(rubber.ideal-25)*.00235f))*.008f;
            float camber=w.camber+dir*((roll+current.Crossfall(d))/Rad*.55f)+w.travel*13;
            float latCamber=Clamp(1-.011f*Sq(camber-1.7f),.60f,1);
            // Sub-linear tyre load response. A pair of equally loaded
            // tyres can generate more cornering force than a loaded outer
            // and a nearly airborne inner.
            float loadExcess=w.loadRatio-1;
            mu*=Clamp(1-loadExcess*(.104f+.017f*water)/Max(.77f,1+.244f*loadExcess),.74f,1.116f);
            mu*=rubber.Thermal(w.temperature);
            mu*=1-.21f*Sq(pf);
            mu*=1-.097f*w.wear-.285f*Smooth((w.wear-.65f)/.35f);
            float maxFx=mu*n*Max(.69f,1-.0045f*Sq(camber)),maxFy=mu*n*latCamber;
            w.gripFactor=mu;
            float mach=Max(2.85f,rolling);
            float alpha=Atan2(-v,mach)-dir*camber*.00093f*Sat(speed/5);
            float elastic=Clamp((.71f+4.25f*w.footprint)*(.96f-.12f*pf+.087f*loose),.68f,1.38f);
            float sport=rubber.relax;
            float relaxY=.338f*elastic*sport;
            float relaxX=.168f*elastic*sport;
            float motion=Smooth((mach-2.85f)/6);
            float engaged=Smooth((w.loadRatio-.01f)/.17f);
            float follow=1-Exp(-dt*(mach+3)/relaxY);
            w.alpha+=Lerp(Max(.117f,follow),follow,motion)*(alpha*engaged-w.alpha);
            // Near the peak use the calibrated angle law. With a sliding
            // contact, compare lateral scrub velocity to longitudinal slip
            // velocity. Limit the tangent at low forward speed and spin.
            float absAlpha=Abs(w.alpha);
            float sliding=Smooth((absAlpha-.295f)/.49f);
            float shearAngle=sliding>0?Lerp(w.alpha,Tan(Clamp(w.alpha,-1.395f,1.395f)),sliding):w.alpha;
            float sy=shearAngle/(rubber.angle*(1-.12f*pf+.22f*loose));
            // Integrate longitudinal carcass shear in the same implicit
            // step as wheel speed. At parking speeds use the static branch
            // to avoid reversing force after stopping on the brakes.
            float lambda=1-motion*engaged*Exp(-dt*(mach+4)/relaxX);
            float memory=(1-lambda)*w.shear;
            float bias=(idx<2?a.bias:100-a.bias)*.01f;
            float brakeTorque=brake*spec.braking*.5f*bias;
            float fade=Sat((w.brakeHeat-(565+a.brakes*65+a.PadFade))/300);
            brakeTorque*=a.PadGrip(w.brakeHeat);
            brakeTorque*=1-.38f*fade;
            if(spec.model.Electric&&idx>=2||spec.model.eCVT&&idx<2)brakeTorque=Max(brakeTorque,battery.requestedRegen*.5f);
            float slip=w.slip*(u<0?-1:1);
            if(aids.abs&&Abs(u)>2.3f&&brakeTorque>0){
                if(modulatedABS){
                    // Wheel slip leads the elastic tread response. At 240 Hz
                    // use that lag to start bleeding pressure before the tyre
                    // locks, then taper the valve as slip recovers. Reapply
                    // from delivered pressure even if the pedal is rising.
                    float slipRatio=-slip/rubber.ratio;
                    float lag=slipRatio+Sign(u)*w.shear;
                    float forecast=slipRatio+Clamp(5*lag,-1.5f,1.5f);
                    // Combined slip uses a small part of the braking budget
                    // for lateral authority while turning under braking.
                    float aim=Sqrt(Max(.90f,1-sy*sy));
                    float valve=Clamp((aim-forecast)*6,-1,1);
                    float duty=w.abs;
                    if(valve<0||duty<1)duty=Min(duty,w.braking/brakeTorque);
                    w.abs=Clamp(duty+dt*valve*(valve<0?13.4f:3.6f),.12f,1);
                }else w.abs=Clamp(w.abs+dt*(slip< -rubber.ratio*1.04f?-13.4f:3.6f),.12f,1);
                if(w.abs<.95f)absActive=true;
            }else w.abs=1;
            w.braking=brakeTorque*w.abs+(idx>=2?handbrake*2020*(1+a.handForce*.01f):0);
            // Backward Euler in the wheel's rotational degree of freedom.
            // Use terminal, rather than free-rolling, slip in the brush law.
            // A bounded scalar solve removes a former discontinuity in force
            // around 9 and 26 m/s as well as false slip under light braking.
            float R=w.radius;
            float scale=Max(2.71f,Abs(u))*rubber.ratio;
            float step=dt/w.inertia;
            float free=w.omega+w.drive*step;
            float brakeAngle=w.braking*step;
            float sy2=sy*sy;
            float shape=rubber.drift?1.34f:1.53f;
            float stiffness=rubber.drift?2.374749f:1.655f;
            float tangent=rubber.drift?shape*stiffness:2.53215f;
            float sx=memory-lambda*u/scale;
            float amp=0;
            float after=free;
            if(brakeAngle>0){
                // Check the sticking branch before selecting the sign of
                // the kinetic brake torque. A locked wheel stays at zero
                // until the reaction at the ground overcomes that torque.
                amp=Brush(Sqrt(sx*sx+sy2),shape,stiffness);
                after=Approach(free-maxFx*sx*amp*R*step,0,brakeAngle);
            }
            if(brakeAngle==0||after!=0){
                float baseSlip=memory+lambda*((free-Sign(after)*brakeAngle)*R-u)/scale;
                float k=lambda*R*R*step*maxFx/scale;
                float start=Abs(baseSlip);
                float lo=Max(0,start-k),hi=start;
                float x0=Max(lo,start/(1+k*tangent));
                for(int iter=0;iter<7;iter++){
                    float norm2=x0*x0+sy2;
                    float norm=Sqrt(norm2);
                    float response=Sin(shape*Atan(stiffness*norm));
                    amp=norm>.00001f?response/norm:tangent;
                    float r=x0*(1+k*amp)-start;
                    if(Abs(r)<.000024f||iter==6)break;
                    if(r>0)hi=x0;else lo=x0;
                    float c=Sqrt(Max(0,1-response*response))*(norm>1.0006f?-1:1);
                    float deriv=tangent*c/(1+(rubber.drift?stiffness*stiffness:2.739025f)*norm2);
                    float slope=1+k*Lerp(amp,deriv,x0*x0/Max(1e-9f,norm2));
                    float candidate=x0-r/Max(.15f,slope);
                    x0=candidate<lo||candidate>hi?(hi+lo)*.5f:candidate;
                }
                sx=Sign(baseSlip)*x0;
                w.omega=(u+(sx-memory)*scale/lambda)/R;
            }else w.omega=0;
            w.shear=Clamp(sx,-4,4)*engaged;
            w.slip=(sx-memory)*rubber.ratio/lambda;
            w.contactSpeed=u;w.lateralSpeed=v;
            w.utilisation=Sqrt(sx*sx+sy2);
            w.fx=maxFx*sx*amp-rr*n*Clamp(u*1.28f,-1,1);
            w.fy=maxFy*sy*amp-rr*n*loose*.55f*Clamp(v*.68f,-1,1);
            w.angle=Wrap(w.angle+dt*w.omega,2*PI);
            // A stationary tyre can support a lateral force with zero
            // slip velocity. Resolve the surface-normal reaction against
            // the slope, within the available grip and brake torque. The
            // resulting uphill shear also supports the unsprung mass.
            if(road.Superspeedway&&speed<.6f&&throttle<.045f&&engaged>.1f&&n>0){
                V2 slope=patch.slope;
                float hold=Smooth(1-speed/.6f)*Sat((brake+handbrake)*7)*engaged;
                if(hold>0){
                    float right=slope.Dot(Right),along=slope.Dot(Forward);
                    float dx=n*(along*cs+right*sn);
                    float dy=n*(right*cs-along*sn);
                    dx=Clamp(dx,-w.braking/R,w.braking/R);
                    float need=Sqrt(Sq(dx/Max(1,maxFx))+Sq(dy/Max(1,maxFy)));
                    float holdLimit=1/Max(1,need);
                    w.fx=Lerp(w.fx,dx*holdLimit,hold);
                    w.fy=Lerp(w.fy,dy*holdLimit,hold);
                }
            }
            float dissipation=Abs(w.fx*(w.omega*R-u))+Abs(w.fy*v);
            w.tread.Advance(dt,w,u,v,dissipation);
            w.skid=Sat((w.utilisation-.68f)*.86f)*Sat(speed*.13f)*Sat(n*.00055f);
            float ambient=29-11*Smooth(rain/.59f)-3.75f*flood;
            float brakePower=w.braking*Abs(w.omega);
            if(spec.model.hasKers&&idx<2)brakePower-=kers.Recover(this,w,brakePower,dt);
            if(spec.model.Electric&&idx>=2)brakePower-=battery.Recover(w,brakePower,dt);
            if(idx<2?spec.model.eCVT||spec.model.frontERS:spec.model.rearERS)
                brakePower-=kers.RecoverIntegrated(this,w,brakePower,dt);
            w.BrakeEnergy(brakePower,speed,ambient,a.cooling,rain,dt);
            float heatGain=.013f*speed*n/Max(1,w.staticLoad)+Min(11500,dissipation)*.00017f+Max(0,w.brakeHeat-100)*.00047f;
            // Sustained sideways sliding can put tens of extra kilowatts
            // into the tread. Model a fraction reaching the surface layer.
            heatGain+=sliding*Min(53500,Max(0,dissipation-11500))*.000084f;
            float cooling=.011f+.00024f*speed+.008f*water+.0048f*patch.flood;
            float scrubHeat=rubber.heatRate*rubber.FilmHeat(water);
            // Above its working point a hot slick sheds more heat into
            // the belt and road. Fast, short slides still spike surface
            // temperature. A long lock-up can still cook the tread.
            float bleed=rubber.slick?Max(0,w.temperature-rubber.ideal)*.032f:0;
            w.temperature=Clamp(w.temperature+dt*(heatGain*scrubHeat-(w.temperature-ambient)*cooling-bleed),ambient,172);
            w.core=Lerp(w.core,w.temperature,dt*(.066f+.012f*Min(2,w.loadRatio)));
            // Soft rain tread overheats on a dry line. Base the extra
            // abrasion on each wheel's film, including the preceding traffic.
            float tread=rubber.rain?1+1.55f*(rubber.FilmHeat(water)-1):1;
            // Persistent static tilt concentrates the rolling load on
            // the inner shoulder. Transient roll is already in tyre forces.
            tread*=1+.038f*Sq(Max(0,w.camber-2.65f));
            if(n>40 && wearRate>0){
                // Rolling distance plus work at the contact patch. Scrub
                // saturates gradually at high slip power. Only sustained
                // overheating of the carcass accelerates rubber loss.
                float mileage=speed*.0000033f;
                float scrub=.000000065f*dissipation/(1+dissipation/22000f);
                float hot=1+.0095f*Max(0,w.core-rubber.High);
                w.wear=Sat(w.wear+dt*wearRate*rubber.wear*(mileage+scrub)*hot*tread);
            }
            return w.fx*cs-w.fy*sn;
        }

        public void Tick(Command cmd,float dt=Step)
        {
            V2 f=Forward,r=f.Right;
            vf=velocity.Dot(f);vr=velocity.Dot(r);
            float speed=Speed;
            Controls(cmd,dt);
            displayedRack=SteeringDisplay.Follow(displayedRack,steer,spec.setup.driftControls,dt);
            Engine(dt);
            float pressure=.6125f*Sq(vf);
            float aero=pressure*Wake.Load(draft);
            Suspension(dt,aero);
            float sumX=0,sumZ=0,yawMoment=0;
            V2 slope=default;
            Compound compound=Compound.All[(int)tyre];
            absActive=espActive=false;skid=rumble=roadNoise=0;
            for(int i=0;i<4;i++){
                var w=wheels[i];
                float longitudinal=TyreForces(w,i,dt,compound,speed);
                float lateral=w.fy*Cos(w.steer)+w.fx*Sin(w.steer);
                // The tyre force acts along the road. Its vertical component
                // accelerates the wheel up/down a grade. Leaving that out
                // made uphill braking unload the tyres as speed fell.
                V2 g=w.contact.slope;
                float rise=g.Dot(f)*longitudinal+g.Dot(r)*lateral;
                float scale=1f/Sqrt(1+Sq(rise)/Max(1,Sq(lateral)+Sq(longitudinal)));
                w.verticalShear=rise*scale;
                lateral*=scale;longitudinal*=scale;
                sumX+=lateral;sumZ+=longitudinal;
                yawMoment+=w.z*lateral-w.x*longitudinal;
                float projected=road.Superspeedway?w.load/Sqrt(1+g.Sq):w.load;
                slope+=g*projected;
                if(road.Superspeedway&&speed<.6f){
                    float rest=Smooth(1-speed/.6f)*Sat((brake+handbrake)*7);
                    yawMoment-=rest*projected*(w.z*g.Dot(r)-w.x*g.Dot(f));
                }
                skid=Max(skid,w.skid);
                float rolling=Sat(Abs(w.contactSpeed)*.135f)*Sat(w.loadRatio*1.47f);
                rumble+=rolling*w.contact.kerb*(.15f+.21f*w.contact.rough+.083f*Sat(Abs(w.vy)));
                roadNoise+=rolling*(.166f*w.contact.grass+.297f*w.contact.gravel+.25f*w.contact.sand)
                    *(.574f+.762f*w.contact.rough);
            }
            if(aids.stability>0&&vf>4&&handbrake<.1f&&airborne==0){
                float available=G*Grip/Max(5,vf);
                float target=Clamp(Tan(steer)*vf/spec.model.wheelbase,-available,available);
                float over=Sign(yawRate)*Max(0,Abs(yawRate)-Max(.12f,target*Sign(yawRate))-.085f);
                float beta=Atan2(vr-yawRate*spec.rear,vf);
                float catchSlide=Sign(beta)*Max(0,Abs(beta)-(.126f-.024f*aids.stability));
                float correction=Clamp(-over*2.9f+catchSlide*9.4f,-1.08f,1.08f)*aids.stability;
                yawMoment+=spec.iz*correction;espActive=Abs(correction)>.16f;
            }
            // Small viscous drag suppresses residual parking-speed oscillation.
            float slow=1-Sat(speed/3);
            yawMoment-=spec.iz*yawRate*(.075f+slow*4.7f);
            lateralG+=Sat(dt*30)*(sumX/gravityLoad-lateralG);
            longitudinalG+=Sat(dt*30)*(sumZ/gravityLoad-longitudinalG);
            V2 total=f*(sumZ-pressure*Wake.Drag(draft)*spec.cdA*Sign(vf))+r*(sumX-vr*Abs(vr)*1.48f)-slope;
            if(road.Superspeedway){
                // Aero acts down the chassis normal. Its horizontal part
                // cancels the extra normal reaction on a banked surface.
                total+=(f*pitch+r*roll)*(aero*spec.clA/Sqrt(1+roll*roll+pitch*pitch));
            }
            velocity+=total*(dt/Mass);
            yawRate+=yawMoment*dt/spec.iz;
            if(speed<.24f&&throttle<.045f&&brake+handbrake>.11f){
                velocity*=Max(0,1-45*dt);yawRate*=Max(0,1-31*dt);
                if(velocity.Sq<.002f){velocity=default;yawRate=0;foreach(var w in wheels)w.omega=0;}
            }
            position+=velocity*dt;yaw=WrapAngle(yaw+dt*yawRate);
            s=road.Project(position,s,out d,out current);
            distance+=dt*speed;topSpeed=Max(topSpeed,speed);
            impact=Max(0,impact-dt*16);lastWall-=dt;
            ResolveWalls();
        }
        void ResolveWalls()
        {
            if(d>-current.left+3&&d<current.right-3)return;
            var m=spec.model;
            float side=d>0?1:-1;
            V2 f=Forward,r=f.Right;
            V2 normal=current.t.Right*-side;
            // Support point of the oriented chassis, ignoring bumper overhang
            // parallel to the barrier to avoid imparting spurious spin.
            float dot=normal.Dot(f),extent=normal.Dot(r);
            float reach=.48f*m.length,centre=bodyCenter+m.BumperBias;
            float depth=Abs(d)-road.CollisionLimit(s,side,current)+Abs(extent)*spec.fit.width*.498f+Abs(dot)*reach-dot*centre+.082f;
            if(depth<=0)return;
            V2 arm=f*(centre-reach*Clamp(dot*9,-1,1))-r*(.5f*spec.fit.width*Sign(extent));
            position+=normal*depth;
            d-=side*depth;
            V2 contactV=velocity+arm.Right*yawRate;
            float into=-contactV.Dot(normal);
            if(into<0)return;
            float torque=arm.Cross(normal);
            float impulse=1.145f*into/(1/Mass+Sq(torque)/spec.iz);
            velocity+=normal*(impulse/Mass);
            velocity-=current.t*Clamp(velocity.Dot(current.t),-impulse*.36f/Mass,impulse*.36f/Mass);
            yawRate=Clamp(yawRate+torque*impulse/spec.iz,-3.2f,3.2f);
            impact=Max(impact,into);
            if(lastWall<=0&&into>1.6f){wallHits++;lastWall=.35f;}
        }
    }
}
