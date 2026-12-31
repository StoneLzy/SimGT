using System.IO;

namespace SimGT
{
    // Compact, ordered settings shared by the desktop roster and the NX
    // workshop save. The caller stores chassis, paint and special flags.
    internal static class SetupBinary
    {
        internal static void WriteBuild(BinaryWriter w,Setup t){
            for(int i=2;i<6;i++)w.Write(t.Ink(i));
            w.Write(t.driftControls);
            w.Write((short)t.ecu);w.Write((short)t.intake);w.Write((short)t.exhaust);w.Write((short)t.turbo);
            w.Write((short)t.weight);w.Write((short)t.brakes);w.Write((short)t.flywheel);w.Write((short)t.cooling);
            w.Write((short)t.tyre);w.Write((short)t.wing);w.Write((short)t.rims);w.Write((short)t.stripes);
            w.Write((short)t.accent);w.Write((short)t.rimPaint);w.Write((short)t.number);w.Write((short)t.splitter);
            w.Write((short)t.roof);w.Write((short)t.pressureF);w.Write((short)t.pressureR);w.Write((short)t.springF);
            w.Write((short)t.springR);w.Write((short)t.damping);w.Write((short)t.arb);w.Write((short)t.ride);
            w.Write((short)t.camberF);w.Write((short)t.camberR);w.Write((short)t.toeF);w.Write((short)t.toeR);
            w.Write((short)t.bias);w.Write((short)t.lsd);w.Write((short)t.finalDrive);w.Write((short)t.downforce);
            w.Write((short)t.driveSplit);w.Write((short)t.centre);w.Write((short)t.response);w.Write((short)t.gear1);
            w.Write((short)t.gear2);w.Write((short)t.gear3);w.Write((short)t.gear4);w.Write((short)t.gear5);
            w.Write((short)t.gear6);w.Write((short)t.gear7);w.Write((short)t.gear8);w.Write((short)t.gear9);
            w.Write((short)t.gear10);w.Write((short)t.arches);w.Write((short)t.strut);w.Write((short)t.seatF);
            w.Write((short)t.seatR);w.Write((short)t.sectionF);w.Write((short)t.sectionR);w.Write((short)t.skirts);
            w.Write((short)t.diffuser);w.Write((short)t.rack);w.Write((short)t.clutchLsd);w.Write((short)t.ballast);
            w.Write((short)t.ballastPosition);w.Write((short)t.powerCut);w.Write((short)t.restrictor);w.Write((short)t.turboBand);
            w.Write((short)t.antiLag);w.Write((short)t.bumpF);w.Write((short)t.bumpR);w.Write((short)t.reboundF);
            w.Write((short)t.reboundR);w.Write((short)t.barF);w.Write((short)t.barR);w.Write((short)t.rearHeight);
            w.Write((short)t.preload);w.Write((short)t.driveLock);w.Write((short)t.coastLock);w.Write((short)t.frontLock);
            w.Write((short)t.pads);w.Write((short)t.handForce);w.Write((short)t.frontAero);w.Write((short)t.flake);
            w.Write((short)t.clear);w.Write((short)t.rimFinish);
        }
        internal static void ReadBuild(BinaryReader r,Setup t){
            for(int i=2;i<6;i++)t.Ink(i,r.ReadInt32());
            t.driftControls=r.ReadBoolean();
            t.ecu=r.ReadInt16();t.intake=r.ReadInt16();t.exhaust=r.ReadInt16();t.turbo=r.ReadInt16();
            t.weight=r.ReadInt16();t.brakes=r.ReadInt16();t.flywheel=r.ReadInt16();t.cooling=r.ReadInt16();
            t.tyre=r.ReadInt16();t.wing=r.ReadInt16();t.rims=r.ReadInt16();t.stripes=r.ReadInt16();
            t.accent=r.ReadInt16();t.rimPaint=r.ReadInt16();t.number=r.ReadInt16();t.splitter=r.ReadInt16();
            t.roof=r.ReadInt16();t.pressureF=r.ReadInt16();t.pressureR=r.ReadInt16();t.springF=r.ReadInt16();
            t.springR=r.ReadInt16();t.damping=r.ReadInt16();t.arb=r.ReadInt16();t.ride=r.ReadInt16();
            t.camberF=r.ReadInt16();t.camberR=r.ReadInt16();t.toeF=r.ReadInt16();t.toeR=r.ReadInt16();
            t.bias=r.ReadInt16();t.lsd=r.ReadInt16();t.finalDrive=r.ReadInt16();t.downforce=r.ReadInt16();
            t.driveSplit=r.ReadInt16();t.centre=r.ReadInt16();t.response=r.ReadInt16();t.gear1=r.ReadInt16();
            t.gear2=r.ReadInt16();t.gear3=r.ReadInt16();t.gear4=r.ReadInt16();t.gear5=r.ReadInt16();
            t.gear6=r.ReadInt16();t.gear7=r.ReadInt16();t.gear8=r.ReadInt16();t.gear9=r.ReadInt16();
            t.gear10=r.ReadInt16();t.arches=r.ReadInt16();t.strut=r.ReadInt16();t.seatF=r.ReadInt16();
            t.seatR=r.ReadInt16();t.sectionF=r.ReadInt16();t.sectionR=r.ReadInt16();t.skirts=r.ReadInt16();
            t.diffuser=r.ReadInt16();t.rack=r.ReadInt16();t.clutchLsd=r.ReadInt16();t.ballast=r.ReadInt16();
            t.ballastPosition=r.ReadInt16();t.powerCut=r.ReadInt16();t.restrictor=r.ReadInt16();t.turboBand=r.ReadInt16();
            t.antiLag=r.ReadInt16();t.bumpF=r.ReadInt16();t.bumpR=r.ReadInt16();t.reboundF=r.ReadInt16();
            t.reboundR=r.ReadInt16();t.barF=r.ReadInt16();t.barR=r.ReadInt16();t.rearHeight=r.ReadInt16();
            t.preload=r.ReadInt16();t.driveLock=r.ReadInt16();t.coastLock=r.ReadInt16();t.frontLock=r.ReadInt16();
            t.pads=r.ReadInt16();t.handForce=r.ReadInt16();t.frontAero=r.ReadInt16();t.flake=r.ReadInt16();
            t.clear=r.ReadInt16();t.rimFinish=r.ReadInt16();
            t.NormaliseSpec();
        }
    }
}
