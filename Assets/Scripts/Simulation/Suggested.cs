using System;
using static SimGT.SMath;

namespace SimGT
{
    // These are club builds, not homologated kits. Data is indexed by
    // stable mesh name so adding a dealer entry never shifts a setup.
    public enum Purpose { Street, Bend, Sprint, Low, Vintage, Rally, Speed, Circuit, Long }
    public readonly struct Suggestion
    {
        public readonly string name,description;
        public readonly Purpose use;
        public readonly int stage,turbo,wing,rim,arch,ride,gearing,paint,alloy,pattern,contrast;
        public Suggestion(string name,string detail,Purpose use,int stage,int turbo,int wing,int rim,
            int arch,int height,int gearing,int colour,int wheel,int pattern=0,int stripe=2){
            this.name=name;description=detail;this.use=use;this.stage=stage;this.turbo=turbo;this.wing=wing;
            this.rim=rim;this.arch=arch;ride=height;this.gearing=gearing;
            paint=colour;alloy=wheel;this.pattern=pattern;contrast=stripe;
        }
        public Setup Assemble(int car){
            var t=Setup.Factory(car);
            var m=Model.All[car];
            bool race=m.Competition;
            bool shortRun=use==Purpose.Sprint||use==Purpose.Circuit;
            bool endurance=use==Purpose.Long;
            bool vintage=use==Purpose.Vintage;
            bool loose=use==Purpose.Rally;
            bool stance=use==Purpose.Low;
            bool turns=use==Purpose.Bend;
            bool top=use==Purpose.Speed;
            bool traction=m.drive==Drive.FF;
            bool rear=m.drive==Drive.MR||m.drive==Drive.RR;
            t.SelectArches(arch);
            t.strut=ride< -50?2:ride< -24||shortRun?1:0;
            t.ride=ride;
            t.rearHeight=stance?-3:shortRun?5:turns?4:loose?1:0;
            t.wing=wing;t.rims=rim;t.finalDrive=gearing;
            bool kit=!race&&!vintage&&!loose;
            t.splitter=kit?(shortRun?2:top||stance||turns&&stage>1||arch>0?1:0):0;
            t.skirts=kit?(shortRun&&arch>1?2:t.splitter!=0||stance?1:0):0;
            t.diffuser=kit?(shortRun||top?2:stance||turns&&stage>1||arch>0?1:0):0;
            t.downforce=top?11:endurance?28:shortRun?85:loose?59:turns?63:34;
            if(t.FrontDevice)t.frontAero=shortRun?31:top?-12:endurance?-5:6;
            t.ecu=stage;t.intake=stage;t.turbo=turbo;
            t.exhaust=Math.Min(3,stage+(vintage||stance?1:0));
            t.flywheel=stance||m.Electric?0:Math.Min(3,stage+(turns?1:0));
            t.weight=stance?0:race?0:shortRun?3:turns||loose?2:vintage?1:stage/2;
            t.cooling=shortRun||endurance?3:top||turbo>1?2:stage>0?1:0;
            if(m.Turbo||turbo>0)t.turboBand=top?2:turns||loose?1:0;
            if(loose&&m.Turbo)t.antiLag=1;
            t.brakes=shortRun||endurance||top?3:turns||loose?2:1;
            t.pads=shortRun||endurance?2:stage>0?1:0;
            t.tyre=(int)(race?(endurance?Tyre.Hard:Tyre.Soft):
                shortRun?Tyre.SportSoft:turns||top?Tyre.Sport:loose?Tyre.SportHard:
                vintage&&m.hp<200?Tyre.ComfortSoft:stance?Tyre.SportHard:Tyre.Sport);
            int spring=shortRun?(race?117:131):endurance?104:stance?138:loose?83:turns?118:vintage?106:110;
            t.springF=spring+(rear?2:0);t.springR=spring+(traction?7:rear?-3:3);
            t.damping=shortRun?121:endurance?109:loose?92:stance?129:turns?115:106;
            t.bumpF=t.bumpR=loose?-12:shortRun?6:stance?8:0;
            t.reboundF=t.reboundR=turns||shortRun?12:loose?-6:4;
            t.arb=traction?43:rear?55:loose?51:48;
            if(stance)t.StanceAlignment();
            else{
                t.camberF=shortRun?27:loose?11:turns?22:16;
                t.camberR=shortRun?20:loose?10:rear?19:14;
            }
            t.toeF=turns||shortRun?-6:top?0:-3;
            t.toeR=rear?12:traction?5:8;
            t.lsd=Limit(t.lsd+(shortRun?12:turns||loose?8:stance?0:4),0,78);
            if(m.drive==Drive.AWD&&!m.ElectricFront&&(turns||loose)){
                t.centre=1;t.driveSplit=loose?48:35;
            }
            if(arch>0&&traction)t.sectionF=Math.Min(t.MaxSection(true),t.sectionF+5);
            if(arch>0&&rear)t.sectionR=Math.Min(t.MaxSection(false),t.sectionR+5);
            if(stance){t.seatF=2;t.seatR=3;}
            if(shortRun||turns){t.pressureF=traction?208:204;t.pressureR=rear?209:202;}
            if(endurance){t.pressureF=211;t.pressureR=210;}
            t.paint=paint;t.accent=contrast;t.rimPaint=alloy;t.stripes=pattern;
            t.finish=paint==7||paint==11||paint==18||paint==17?1:0;
            if(!race&&!vintage&&stage>=2)t.caliper=(traction?0xe2ae37:0xb82019)+1;
            if(shortRun&&!race&&arch>=2&&paint!=6&&!vintage)t.bonnet=0x25282c+1;
            if(m.file=="Cooper"||m.file=="Abarth"||m.file=="Swift")t.canopy=(contrast==2?0xe9e7dd:0x18191d)+1;
            switch(m.file){
                case "R34":if(top){t.driveSplit=24;t.centre=1;}break;
                case "Altezza":if(stance){t.seatR=4;t.enamel=0x454550+1;t.flake=76;}break;
                case "LC500":if(stance){t.enamel=0x213c67+1;t.flake=79;t.canopy=0x151619+1;}break;
                case "AMGGT":if(shortRun){t.finish=2;t.enamel=0x8baf2e+1;}break;
                case "GRYaris":if(loose){t.ride=14;t.driveSplit=49;t.response=58;}break;
                case "MR2":t.toeR=15;t.lsd=36;break;
                case "Turbo":t.toeR=16;t.camberR=21;break;
                case "Roadster":if(shortRun)t.lsd=46;break;
                case "City":t.response=stance?41:55;break;
                case "FordGT":t.number=6;break;
                case "Stingray":if(top)t.cooling=3;break;
                case "Kenmeri":t.number=73;break;
            }
            t.NormaliseGears();t.NormaliseEngineering();t.NormaliseDesign();
            return t;
        }
    }
}
