using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    public sealed partial class Setup
    {
        // All new values are stored as offsets. Old cars retain their exact
        // starting setup on import, even when a field was absent in a save.
        public int ballast,ballastPosition,powerCut,restrictor,turboBand,antiLag;
        public int bumpF,bumpR,reboundF,reboundR,barF,barR,rearHeight;
        public int preload,driveLock,coastLock,frontLock,pads,handForce,frontAero;
        // The workshop-built 3S is a removable part of a setup, never a
        // change to the factory model or another VIN of the same chassis.
        public bool forged3S;
        public bool Built3S=>forged3S&&Model.All[car].file=="Altezza";
        public bool TurboFitted=>!Model.All[car].Electric&&(turbo>0||Model.All[car].Turbo);
        public bool FrontDevice=>splitter>0||Model.All[car].Competition;
        public int RearRide=>Limit(ride+rearHeight,MinRide,MaxRide);
        public float MeanRide=>(ride+RearRide)*.5f;
        public void NormaliseEngineering(){
            NormaliseBody();NormaliseRack();
            forged3S=Built3S;
            ballast=Limit(ballast,0,200);ballastPosition=Limit(ballastPosition,-50,50);
            powerCut=Limit(powerCut,0,50);restrictor=Limit(restrictor,0,30);
            antiLag=Limit(antiLag,0,2);turboBand=Limit(turboBand,0,2);
            bumpF=Limit(bumpF,-35,40);bumpR=Limit(bumpR,-35,40);
            reboundF=Limit(reboundF,-35,40);reboundR=Limit(reboundR,-35,40);
            barF=Limit(barF,-45,55);barR=Limit(barR,-45,55);
            rearHeight=Limit(rearHeight,-18,18);
            preload=Limit(preload,-60,100);driveLock=Limit(driveLock,-60,80);
            coastLock=Limit(coastLock,-60,80);frontLock=Limit(frontLock,-60,100);
            pads=Limit(pads,0,3);handForce=Limit(handForce,-40,40);
            frontAero=Limit(frontAero,-30,60);
        }
        public bool SameEngineering(Setup b)=>forged3S==b.forged3S&&SameRack(b)&&ballast==b.ballast&&ballastPosition==b.ballastPosition&&
            powerCut==b.powerCut&&restrictor==b.restrictor&&turboBand==b.turboBand&&antiLag==b.antiLag&&
            bumpF==b.bumpF&&bumpR==b.bumpR&&reboundF==b.reboundF&&reboundR==b.reboundR&&
            barF==b.barF&&barR==b.barR&&rearHeight==b.rearHeight&&preload==b.preload&&
            driveLock==b.driveLock&&coastLock==b.coastLock&&frontLock==b.frontLock&&
            pads==b.pads&&handForce==b.handForce&&frontAero==b.frontAero;
        public float Valve(bool front,bool compression)=>
            1+.01f*(compression?(front?bumpF:bumpR):(front?reboundF:reboundR));
        // Contact friction multiplier for pad material alone. Disc and
        // caliper fade is handled separately at the wheel's temperature.
        public float PadGrip(float celsius){
            if(pads==1)return 1.084f-.21f*Smooth((celsius-295)/239);
            if(pads==2)return 1.004f+.151f*Smooth((celsius-37)/159)-.161f*Smooth((celsius-554)/218);
            if(pads==3)return .819f+.397f*Smooth((celsius-64)/295)-.123f*Smooth((celsius-776)/207);
            return 1;
        }
        public float PadFade=>pads==3?147:pads==2?68:pads==1?-38:0;
        public float LagFactor=>turboBand==1?.714f:turboBand==2?1.289f:1;
        public float Surge(float rpm){
            if(!TurboFitted||turboBand==0)return 1;
            float spin=Smooth((rpm-1770)/3270);
            return turboBand==1?1.093f-.093f*spin:.863f+.137f*spin;
        }
    }
}

