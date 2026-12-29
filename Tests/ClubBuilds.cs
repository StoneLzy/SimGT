using System;
using System.IO;
using System.Linq;
using SimGT;

partial class Probe
{
    static void ClubBuilds(){
        int checks=0;
        void Expect(bool ok,string reason){
            checks++;
            if(!ok)throw new Exception("Workshop: "+reason);
        }
        var road=Course("TC");
        float minDry=float.PositiveInfinity,maxDry=0,minPP=10000,maxPP=-10000;
        for(int i=0;i<Model.All.Length;i++){
            var m=Model.All[i];string name=m.file;
            var t=Setup.Factory(i);var stock=new Spec(t);
            var pair=BuildBook.For(m.file);
            Expect(pair.one.name!=pair.two.name,name+" duplicate titles");
            var first=pair.one.Assemble(i);var second=pair.two.Assemble(i);
            Expect(Math.Abs(new Spec(first).PP-new Spec(second).PP)>.01f,name+" duplicate PP");
            var special=Coachbuilder.Make(i);
            var repeat=Coachbuilder.Make(i);
            if(name=="Altezza"){
                var attack=Coachbuilder.Attack(i);
                var motor=new Spec(attack);
                Expect(attack.Built3S&&motor.PP>=700&&motor.hp>600,"SXE10 attack performance");
                Expect(!special.Built3S&&!t.Built3S&&!DriftGarage.Make(i).Built3S,"SXE10 retains other editions");
                var track=new Vehicle(road,attack.Copy(),new Assists(),0);
                Expect(track.spec.setup.Built3S&&Math.Abs(track.spec.PP-motor.PP)<.01,"SXE10 grid PP");
            }
            if(name=="FerrariGT3"){
                var race=t.Copy();race.SelectTeamWrap(true);
                Expect(race.Team69&&!race.SameDesign(t)&&race.number==69,"296 team wrap");
                Expect(Math.Abs(new Spec(race).PP-stock.PP)<.01,"no performance change for graphics");
                race.SelectTeamWrap(false);Expect(race.SameDesign(t),"296 factory wrap");
            }
            if(name is "Evo3" or "Evo9" or "EvoX" or "Evo9Wide"){
                Expect(m.make=="MITSUBISHI"&&m.Turbo&&m.cylinders==4&&m.hasPassenger,name+" identity");
                Expect(m.TunerOnly==(name=="Evo9Wide"),name+" retail channel");
                if(m.TunerOnly)Expect(special.rims==0&&special.wing==0&&special.arches==0,name+" preserve fitted kit");
            }
            Expect(special.car==i&&special.Layers>0&&special.Layers<=Setup.MaxMarks,name+" dealer model and graphics");
            Expect(!special.SameDesign(first)&&!special.SameDesign(second),name+" separate dealer design");
            Expect(special.SameDesign(repeat)&&!ReferenceEquals(special.marks,repeat.marks),name+" independent dealer copies");
            Expect(!string.IsNullOrWhiteSpace(Coachbuilder.Collection(i))&&!string.IsNullOrWhiteSpace(Coachbuilder.Title(i))&&
                !string.IsNullOrWhiteSpace(Coachbuilder.Detail(i)),name+" dealer listing");
            if(name=="GRSupra"){
                Expect(i==55&&m.make=="TOYOTA"&&m.year==2019&&m.drive==Drive.FR&&m.cylinders==6,name+" road car identity");
                Expect(m.Gears==8&&!m.dualClutch&&m.transmission=="8AT"&&!m.Competition&&m.hasPassenger,name+" RZ gearbox and cabin");
                Expect(m.Turbo&&first.TurboFitted&&second.TurboFitted&&special.TurboFitted,name+" B58 induction");
                Expect(first.finalDrive!=second.finalDrive&&second.wing==2&&second.brakes==3,name+" circuit package");
                Expect(special.Layers>=5&&special.arches>0&&special.rims!=0,name+" dealer edition");
            }
            if(name=="SLS"||name=="AMGGT16"){
                bool sls=name=="SLS";
                Expect(m.make=="MERCEDES-AMG"&&m.Gears==7&&m.dualClutch&&!m.Competition,name+" road coupe");
                Expect(m.Turbo!=sls&&first.TurboFitted!=sls&&second.TurboFitted!=sls&&special.TurboFitted!=sls,name+" induction");
                Expect(first.finalDrive!=second.finalDrive&&new Spec(first).hp<new Spec(second).hp,name+" power and gearing");
                Expect(sls?second.wing==2&&second.frontAero>0&&second.brakes==3:
                    first.turboBand==1&&second.turboBand==2&&second.cooling>=2,name+" track package");
                Expect(special.Layers>=5&&special.arches>0&&special.rims!=0,name+" finished edition");
            }
            foreach(var plan in new[]{first,second,special}){
                var s=new Spec(plan);var b=s.fit;
                Expect(float.IsFinite(s.PP)&&s.PP>0&&s.mass>0&&s.cg>.1f,name+" invalid spec");
                Expect(b.width>=m.width&&b.trackF>=m.trackF&&b.trackR>=m.trackR,name+" chassis");
                Expect(plan.camberF<=plan.MaxCamber&&plan.ride>=plan.MinRide&&plan.ride<=plan.MaxRide,name+" travel");
                Expect(plan.RearRide>=plan.MinRide&&plan.RearRide<=plan.MaxRide,name+" rear travel");
                var car=new Vehicle(road,plan,new Assists(),0);
                Expect(Math.Abs(car.wheels[1].x-car.wheels[0].x-b.trackF)<.00001f,name+" front wheels");
                Expect(Math.Abs(car.wheels[3].x-car.wheels[2].x-b.trackR)<.00001f,name+" rear wheels");
                Expect(car.wheels[0].width==b.widthF&&car.wheels[2].width==b.widthR,name+" tread");
                Expect(s.ratios.Length==m.Gears+1&&s.ratios[m.Gears]>0,name+" ratios");
            }
            for(int stage=0;stage<=3;stage++){
                var a=t.Copy();a.SelectArches(stage);var wide=new Spec(a);var f=wide.fit;
                if(stage==0){
                    Expect(f.width==m.width&&f.mass==0&&f.Track==m.track&&f.drag==0,name+" factory compatibility");
                    Expect(stock.PP==wide.PP,name+" factory PP");
                }else{
                    float dry=wide.Friction(Tyre.Sport,0)/stock.Friction(Tyre.Sport,0);
                    minDry=Math.Min(dry,minDry);maxDry=Math.Max(dry,maxDry);
                    minPP=Math.Min(minPP,wide.PP-stock.PP);maxPP=Math.Max(maxPP,wide.PP-stock.PP);
                    Expect(dry>1&&dry<1.066f&&f.width>m.width&&wide.cdA>stock.cdA&&wide.mass>stock.mass,name+" wide effect");
                    Expect(wide.Friction(Tyre.Sport,1)<stock.Friction(Tyre.Sport,1),name+" wet grip penalty");
                    Expect(wide.PP!=stock.PP,name+" no PP response");
                }
                for(int coil=1;coil<=2;coil++){
                    a.SelectStrut(coil);a.ride=a.MinRide;a.rearHeight=-18;
                    var low=new Spec(a);
                    Expect(low.cg<wide.cg&&low.fit.bumpF<wide.fit.bumpF,name+" height effect");
                    Expect(low.fit.bumpF>=.013f&&low.fit.bumpR>=.013f,name+" bottomed");
                    Expect(low.PP!=wide.PP,name+" low PP");
                }
            }
            var style=t.Copy();
            for(int j=0;j<Setup.MaxMarks;j++){
                Expect(style.AddMark(Mark.New(j%5,(Stencil)(j%16),j,0x37c0cc)),name+" valid mark");
            }
            Expect(!style.AddMark(default),name+" rejected overflow");
            var copy=style.Copy();copy.marks[2].angle=177;Expect(style.marks[2].angle==0,name+" independent stack");
            copy.Ink(1,1);copy.Ink(2,0x1000000);copy.Ink(3,-2);copy.marks[0].text="helLO!@";
            copy.NormaliseDesign();
            Expect(copy.Ink(1)==1&&copy.Ink(2)==0x1000000&&copy.Ink(3)==0&&copy.marks[0].text=="HELLO! ",name+" safe input");
            style.ApplyDesign(copy);Expect(style.SameDesign(copy),name+" transfer");
            style.MoveMark(0,47);Expect(style.marks[47].text=="HELLO! ",name+" move");style.DeleteMark(47);
            Expect(style.Layers==47&&copy.Layers==48,name+" deletion");
            Expect(new Spec(style).PP==stock.PP,name+" pigment must not change physics");
        }
        Console.WriteLine($"WORKSHOP {checks} passed. Models {Model.All.Length}, builds {Model.All.Length*2}, dry friction x{minDry:F4}..{maxDry:F4}, wide body PP change {minPP:F2}..{maxPP:F2}");
    }
}
