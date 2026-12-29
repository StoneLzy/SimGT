using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Dynamic front transfer and rear differential, stepped with the tyres.
    // Control laws and time constants are estimates, not factory ECU maps.
    // The override is a rigid *torque ratio*, not a locked shaft speed.
    public struct Coupling
    {
        public float command,pressure,share,frontTorque,rearTorque;
        internal float tendency;
        public void Reset(Spec s){
            this=default;
            if(s.model.drive!=Drive.AWD||s.setup.centre==1)pressure=command=share=s.split;
        }
        public void Advance(Vehicle v,float dt){
            Spec s=v.spec;
            if(s.model.drive!=Drive.AWD||s.model.ElectricFront||s.setup.centre==1)return;
            var w=v.wheels;
            bool modern=s.setup.car==5||s.model.file=="SVJ";
            float speed=Abs(v.vf);
            float direction=v.gear==0?-1:1;
            float load=v.requestedThrottle;
            float response=(s.setup.response-50)*.02f;
            // Wheel speeds alone contain the kinematic difference between
            // inner and outer paths. Use longitudinal tread slip relative
            // to each wheel's ground velocity, including steering and toe.
            float f=(w[0].slip+w[1].slip)*.5f*direction;
            float r=(w[2].slip+w[3].slip)*.5f*direction;
            float raw=Clamp(r-f,-.37f,.37f);
            tendency+=Sat(dt*(modern?49:31))*(raw-tendency);
            float rearSlip=Smooth((tendency-.012f)/.112f);
            float frontSlip=Smooth((-tendency-.009f)/.11f);
            // The first R8 uses a passive viscous coupling. There's no
            // throttle prediction or pre-charge and it does not act as
            // the modern yaw controller when the front wheels are slipping.
            if(s.model.file=="R8"){
                float target=Lerp(s.split,.30f,Smooth((tendency-.014f)/.178f));
                float releaseVC=Smooth((Max(v.brake,v.handbrake)-.028f)/.224f);
                command=Clamp(target*(1-.82f*frontSlip),0,.30f)*(1-releaseVC);
                float rateVC=releaseVC>.001f?48f:command>pressure?8.4f:6.8f;
                pressure+=Sat(dt*rateVC)*(command-pressure);
                return;
            }
            float rain=(w[0].contact.film+w[1].contact.film+w[2].contact.film+w[3].contact.film)*.25f;
            float launch=1-Smooth((speed-4)/14);
            float corner=Smooth((Abs(v.lateralG)-.23f)/.76f);
            float acceleration=Sat(v.longitudinalG*1.12f);
            float pull=Smooth((load-.136f)/.741f);
            float nominal=s.split+response*.096f;
            float requested=pull*(nominal*(.546f+.412f*acceleration)+.067f*rain);
            // Pre-charge for a standing start. At small throttle openings
            // the input shaft follows the rear wheels almost exclusively.
            requested=Lerp(requested,.389f+.046f*rain+.053f*response,launch*pull);
            requested*=1-(modern?.16f:.34f)*corner;
            if(modern&&v.vf>3){
                float available=G*v.Grip/Max(6,speed);
                float expected=Clamp(Tan(v.steer)*v.vf/s.model.wheelbase,-available,available);
                float error=v.yawRate-expected;
                float over=Smooth((error*Sign(v.yawRate)-.031f)/.218f);
                float under=Smooth((-error*Sign(expected)-.046f)/.235f);
                requested+=pull*(.169f*over-.092f*under);
            }
            float capacity=Smooth((load-.012f)/.19f);
            requested=Lerp(requested,.5f*capacity,rearSlip);
            requested*=1-.939f*frontSlip;
            float release=Smooth((Max(v.brake,v.handbrake)-.02f)/.18f);
            command=Clamp(requested,0,.5f)*(1-release);
            float fill=(modern?20.5f:12.4f)*(1+.397f*response);
            float rate=command>pressure?fill:release>.01f?61f:modern?14.7f:10.1f;
            pressure+=Sat(rate*dt)*(command-pressure);
            if(pressure<.0001f)pressure=0;
        }
        // In common shaft units, torque before the two final drives must
        // sum to the gearbox output. Damping can only remove relative work.
        public void Deliver(Spec spec,float output,float frontOmega,float rearOmega){
            float bias=output*pressure;
            if(!spec.model.ElectricFront&&spec.model.drive==Drive.AWD&&spec.setup.centre==0){
                float bound=Min(.105f,pressure)*Abs(output);
                float drag=Clamp((rearOmega-frontOmega)*19f,-bound,bound);
                bias=Clamp(bias+drag,Min(0,output*.5f),Max(0,output*.5f));
            }
            frontTorque=bias;
            rearTorque=output-bias;
            share=Abs(output)>.01f?bias/output:pressure;
        }
        public float Differential(Vehicle v,int axle,float torque,float delta,float dt=Step){
            float setting=v.spec.setup.lsd*.01f;
            if(setting<=0)return 0;
            bool four=v.spec.model.drive==Drive.AWD;
            if(four&&axle==0)setting*=.245f;
            if(four&&axle==1&&v.spec.setup.car==2){
                // Variable rear locking on the V-spec. Allow the normal
                // difference in path length. Resist excess wheel spin, never
                // add a yaw impulse or accelerate the faster shaft.
                float turning=v.yawRate*v.spec.fit.trackR/v.spec.model.radiusR;
                float unloaded=Smooth((Abs(v.wheels[2].slip-v.wheels[3].slip)-.016f)/.167f);
                float corner=Sat(Abs(v.lateralG));
                float allowed=Min(Abs(delta),Max(0,Sign(delta)*turning));
                delta-=Sign(delta)*allowed*(1-unloaded)*.84f;
                float demand=Sat(v.throttle*.77f+corner*.236f);
                setting=Sat(setting*(.651f+.58f*demand+1.829f*unloaded));
                setting*=1-.844f*Smooth(v.brake/.256f);
            }
            var a=v.spec.setup;
            // Use both pedal and shaft load so that a downshift or
            // negative engine torque takes the coast ramp, not the drive ramp.
            float power=Smooth((v.throttle-.038f)/.28f)*Smooth(Abs(torque)/96f);
            if(torque*(v.gear==0?-1:1)<0)power=0;
            float ramp=1+.01f*Lerp(a.coastLock,a.driveLock,power);
            if(four&&axle==0)setting*=1+.01f*a.frontLock;
            float limit=setting*(70*(1+a.preload*.01f)+Abs(torque)*.56f*ramp);
            if(axle==1&&a.clutchLsd>0){
                // Clutch plates transmit equal and opposite shaft torque.
                // The 1.5-way coast ramp is shallower than its drive ramp.
                // Do not exchange angular momentum beyond synchronisation.
                float coast=a.clutchLsd==1?.46f:1;
                float clampForce=setting*(78*(1+a.preload*.01f)+
                    Abs(torque)*.46f*ramp*Lerp(coast,1,power));
                float reduced=1/(1/v.wheels[2].inertia+1/v.wheels[3].inertia);
                float response=1-Exp(-dt*(105+445*setting));
                float syncTorque=delta*reduced*response/Max(.00001f,dt);
                return Clamp(syncTorque,-clampForce,clampForce);
            }
            return Clamp(delta*(4+setting*21*ramp),-limit,limit);
        }
    }
}
