using System;
using System.IO;
using System.Linq;
using static System.MathF;
using static SimGT.SMath;
using SimGT;

partial class Probe
{
    static void Compounds(){
        passed=failed=0;
        using var outPP=new StreamWriter(".work/logs/Points.csv");
        using var outTyres=new StreamWriter(".work/logs/Compounds.csv");
        (string name,Action<Setup> tune)[] parts={
            ("ECU",a=>a.ecu=3),("Induction",a=>a.turbo=2),("Mass",a=>a.weight=3),
            ("Brakes",a=>a.brakes=2),("Wing",a=>{a.wing=2;a.downforce=90;}),("Lip",a=>a.splitter=1),
            ("LSD",a=>a.lsd=80),("Final",a=>a.finalDrive=116),("Pressure",a=>a.pressureF=265),
            ("Dampers",a=>a.damping=72),("Springs",a=>a.springR=62),("Circuit",a=>a.Preset(1))};
        var order=Compound.Order;
        Check(order.Distinct().Count()==Compound.All.Length&&order.Length==Compound.All.Length,"unique compound IDs");
        Check(Compound.All.Select(t=>t.code).Distinct().Count()==Enum.GetValues(typeof(Tyre)).Length&&Compound.All[(int)Tyre.Drift].code=="DR","compound codes");
        outPP.WriteLine("Model,Stock,"+string.Join(",",parts.Select(x=>x.name))+","+string.Join(",",order.Select(i=>Compound.All[i].code)));
        foreach(int id in Enumerable.Range(0,Model.All.Length)){
            var setup=Setup.Factory(id);var stock=new Spec(setup);var name=stock.model.code;
            float Points(Action<Setup> change){var copy=setup.Copy();change(copy);return new Spec(copy).PP;}
            float pp=stock.PP;
            Check(pp>200&&pp<1100&&stock.Test.quarter>4&&stock.Test.braking>0,"finite "+name+" "+pp);
            Check(Points(a=>{a.number=37;a.paint=2;a.rimPaint=7;a.stripes=4;a.accent=3;a.finish=2;})==pp,"cosmetics "+name);
            outPP.Write(name+","+pp.ToString("F2"));
            foreach(var p in parts){
                float value=Points(p.tune);
                Check(value!=pp&&value>0,name+" "+p.name+" PP "+pp+" -> "+value);
                if(p.name=="ECU"||p.name=="Induction"||p.name=="Mass"||p.name=="Brakes")Check(value>pp,name+" "+p.name+" upgrade");
                outPP.Write(","+value.ToString("F2"));
            }
            float prior=0;
            for(int j=0;j<order.Length;j++){
                int t=order[j];
                float value=Points(a=>a.tyre=t);
                Check(value>0&&(j>=9||value>prior),name+" PP "+Compound.All[t].code+" "+prior+" -> "+value);
                prior=value;outPP.Write(","+value.ToString("F2"));
            }
            outPP.WriteLine();
        }
        outTyres.WriteLine("Tyre,OptC,ColdGrip20,PeakDry,HotGrip135,Damp55,Wet100,DryStop100Cold,DryStop100,DryStop100Hot,DampStop100,WetStop100,WetStop180");
        int count=Compound.All.Length;
        var dry=new float[count];var damp=new float[count];var rain=new float[count];
        var spec=new Spec(Setup.Factory(5));
        for(int j=0;j<count;j++){
            int id=order[j];var c=Compound.All[id];var tyre=(Tyre)id;
            Check((int)Compound.Next(tyre,1)==order[(j+1)%count]&&Compound.Next(Compound.Next(tyre,-1),1)==tyre,"rotation "+c.code);
            float peak=spec.Friction(tyre,0),half=spec.Friction(tyre,.55f),wet=spec.Friction(tyre,1);
            Check(c.Thermal(20)<c.Thermal(c.ideal)&&c.Thermal(135)<1&&c.Thermal(c.ideal)==1,"thermal peak "+c.code);
            float Stop(float water,float temp,float speed=100){
                var car=New(5,id,water);
                foreach(var w in car.wheels)w.temperature=temp;
                return BrakeTest(car,speed);
            }
            dry[id]=Stop(0,c.ideal);damp[id]=Stop(.55f,c.ideal);rain[id]=Stop(1,c.ideal);
            var cold=Stop(0,20);var hot=Stop(0,135);var wet180=Stop(1,c.ideal,180);
            Check(float.IsFinite(wet180)&&dry[id]>15&&rain[id]>20&&damp[id]>15,"R35 stops "+c.code);
            outTyres.WriteLine($"{c.code},{c.ideal},{peak*c.Thermal(20):F3},{peak:F3},{peak*c.Thermal(135):F3},{half:F3},{wet:F3},{cold:F2},{dry[id]:F2},{hot:F2},{damp[id]:F2},{rain[id]:F2},{wet180:F2}");
            var car=New(5,id,0);
            var wheel=car.wheels[0];wheel.temperature=125;wheel.core=25;
            var start=wheel.PressureAt(wheel.core);
            for(int k=0;k<120;k++)car.Tick(default);
            Check(wheel.livePressure>start&&wheel.core<wheel.temperature&&wheel.core<40,"pressure lag "+c.code);
        }
        Check(dry[2]<dry[9]&&dry[9]<dry[3]&&dry[3]<dry[1]&&dry[1]<dry[0],"warm dry stopping order");
        Check(damp[10]==damp.Min(),"intermediate pace in light rain");
        Check(rain[4]==rain.Min(),"wet pace in rain");
        Check(Weather.GridTyre(Sky.Storm,10)==10&&Weather.GridTyre(Sky.Rain,4)==4,"retain rain tyres");
        Check(Weather.GridTyre(Sky.Rain,9)==4&&Weather.GridTyre(Sky.Cloudy,9)==9,"starting recommendation");
        outPP.Flush();outTyres.Flush();
        Console.WriteLine(File.ReadAllText(".work/logs/Compounds.csv"));
        Complete();
    }
}

