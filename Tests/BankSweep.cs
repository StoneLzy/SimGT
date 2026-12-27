using System;
using static System.MathF;
using SimGT;

partial class Probe
{
    // Attitude, crossfall and grade have different definitions. Test the
    // derivative of the physical mesh in each direction, including the
    // transition where the double yellow line borders the flat apron.
    static void BankSweep(){
        passed=failed=0;
        Road road=Course("DY");
        float along=0,across=0,level=0,peakLong=0,span=0,join=0;
        int at=0;
        float maxD=0;
        for(int i=0;i<road.length;i++){
            Sample row=road.At(i),before=road.At(i-1),after=road.At(i+1);
            span=Max(span,Abs(2*row.width*Sqrt(1+row.bank*row.bank)-12.192f));
            peakLong=Max(peakLong,Abs(row.grade));
            for(int n=0;n<=68;n++){
                float d=-row.width-2+n*.20f;
                if(d>row.width)break;
                float rise=after.Elevation(d)-before.Elevation(d);
                float ds=(after.Point(d)-before.Point(d)).Length;
                float runError=Abs(row.Longitudinal(d)-rise/ds);
                if(runError>along){along=runError;at=i;maxD=d;}
                const float dx=.005f;
                float dz=(row.Elevation(d+dx)-row.Elevation(d-dx))/(2*dx);
                across=Max(across,Abs(row.Crossfall(d)+dz));
                if(d< -row.width-1.25f)
                    level=Max(level,Abs(row.Elevation(d)-1.32f)+row.SlopeAt(d).Length);
            }
            // A 0.31 m chord spans each quarter of the easing arc.
            for(int k=0;k<4;k++){
                float d=-row.width-(k+.5f)*.31f;
                float chord=(row.Elevation(d-.155f)+row.Elevation(d+.155f))*.5f;
                join=Max(join,Abs(chord-row.Elevation(d)));
            }
        }
        Console.WriteLine($"DY max grade {peakLong*100:F4}% along error {along*100:F5} pp at {at} d={maxD:F2}, crossfall error {across:F6}, flat apron error {level:F6}, width error {span:F6}, mesh toe error {join*1000:F2} mm");
        Check(along<.00025f,"DY along gradient follows offset elevation");
        Check(across<.00092f,"DY camber follows elevation");
        Check(level<.00002f&&join<.006f,"DY flat apron and rounded toe");
        Check(span<.00002f,"DY 40 ft transverse span");
        foreach((int s,float bank) in new[]{(0,18f),(1042,31f),(2011,3f),(2991,31f)}){
            var node=road.At(s);
            Check(Abs(Atan(-node.bank)/SMath.Rad-bank)<.002f,"DY reference banking "+s);
            foreach(float d in new[]{-3.16f,0,3.16f,-node.width-2.96f}){
                var v=new Vehicle(road,Setup.Factory(5),new Assists());
                v.Reset(s,d);
                var hold=new Command{brake=1,directBrake=true,autoDriver=true};
                for(int f=0;f<480;f++)v.Tick(hold);
                float roll=Atan(v.roll)/SMath.Rad,delta=Abs(roll-(d< -node.width?0:bank));
                float largest=0,smallest=20,normal=0;
                foreach(var wheel in v.wheels){
                    normal+=wheel.load;
                    largest=Max(largest,Abs(wheel.travel));
                    smallest=Min(smallest,wheel.loadRatio);
                }
                float reaction=normal/(v.Mass*SMath.G);
                float equilibrium=d< -node.width?1:Cos(bank*SMath.Rad);
                Check(Abs(reaction-equilibrium)<.016f,"DY gravity projected onto contact normal "+s+"/"+d);
                Console.WriteLine($"park {s} d {d:F2}  roll {roll:F3}°  shift {v.d-d:F3}  min load {smallest:F2} max travel {largest:F4} load/weight {reaction:F3}");
                Check(delta<1&&Abs(v.d-d)<.09f&&largest<.025f&&smallest>.35f,"DY stationary brakes and contacts "+s+"/"+d);
            }
        }
        foreach(int s in new[]{0,863,1901,2907})foreach(int sign in new[]{-1,1}){
            var car=new Vehicle(road,Setup.Factory(5),new Assists());
            Sample node=road.At(s);
            float d0=-node.width-.62f-sign*1.81f;
            float speed=21;
            car.Reset(s,d0,speed);
            // Start with a shallow crossing angle and let the driver run
            // straight. No teleport or guidance on the transition.
            car.yaw+=sign*.122f;
            car.velocity=car.Forward*speed;
            // A car already running diagonally across a bank has a
            // vertical speed, longitudinal grade and rotated wheel plane.
            V2 slope=node.SlopeAt(d0);
            car.heave=slope.Dot(car.velocity);
            car.pitch=slope.Dot(car.Forward);
            car.roll=slope.Dot(car.Right);
            foreach(var wheel in car.wheels){
                var patch=car.position+car.Forward*wheel.z+car.Right*wheel.x;
                wheel.contact=road.Ground(patch,s+wheel.z);
                wheel.y=wheel.contact.h;wheel.vy=car.heave;
                wheel.groundVelocity=car.heave;
            }
            int lost=0,consecutive=0;float deepest=0,maxRoll=0,maxStep=0,progress=0;
            for(int i=0;i<395;i++){
                float prior=car.roll;
                car.Tick(new Command{analog=true});
                maxStep=Max(maxStep,Abs(Atan(car.roll)-Atan(prior))/SMath.Rad);
                maxRoll=Max(maxRoll,Abs(Atan(car.roll))/SMath.Rad);
                foreach(var w in car.wheels)deepest=Max(deepest,Abs(w.travel));
                consecutive=(!car.wheels[0].grounded&&!car.wheels[1].grounded||
                    !car.wheels[2].grounded&&!car.wheels[3].grounded)?consecutive+1:0;
                lost=Math.Max(lost,consecutive);
                progress=Max(progress,sign*(car.d-d0));
                if(progress>3.78f)break;
            }
            Console.WriteLine($"cross {s} dir {sign} peak {maxRoll:F2}° step {maxStep:F3}° travel {deepest:F3} axle air {lost} ticks moved {progress:F3}m");
            Check(float.IsFinite(deepest)&&progress>2&&maxStep<1.6f&&deepest<.22f&&lost<24,"DY crossing "+s+"/"+sign);
        }
        Complete();
    }
}
