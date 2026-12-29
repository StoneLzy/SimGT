using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    public sealed partial class Road
    {
        internal float[] ProLine {get;private set;}
        // Metres across the centreline, signed millimetres every two
        // metres. Last point connects to the origin even on odd lengths.
        public bool LoadProLine(byte[] data)
        {
            if(data==null||data.Length<8||BitConverter.ToInt32(data,0)!=0x4c524753||code.Length!=2)return false;
            int count=BitConverter.ToInt32(data,4),at=8;
            if(count!=Tracks.Count)return false;
            for(int j=0;j<count;j++){
                if(at+10>data.Length)return false;
                int n=BitConverter.ToInt32(data,at+2);
                int size=BitConverter.ToInt32(data,at+6);
                if(n<256||n>120000||size!=(n+1)/2||size*2>data.Length-at-10)return false;
                bool selected=data[at]==code[0]&&data[at+1]==code[1];
                at+=10;
                if(selected){
                    if(n!=length)return false;
                    var line=new float[length];
                    for(int i=0;i<size;i++){
                        float d=BitConverter.ToInt16(data,at+2*i)*.001f;
                        if(Abs(d)>=nodes[2*i].width)return false;
                        line[2*i]=d;
                    }
                    for(int i=1;i<n;i+=2)line[i]=.5f*(line[i-1]+line[Index(i+1)]);
                    ProLine=line;
                    return true;
                }
                at+=size*2;
            }
            return false;
        }
    }

    // One instance belongs to an isolated instructor. It never touches
    // the traffic line or the pace planner used by the rest of the field.
    internal sealed class ProDriver
    {
        readonly Vehicle v;
        readonly Road road;
        readonly float[] line,curve,step,cap;
        readonly int n;
        readonly Coaching coaching;
        readonly float wet,output,launch,fast,touring;
        float friction,check,throttle,brake;
        float cautionAt,cautionSpeed,previousAt,previousSpeed;

        public ProDriver(Vehicle car,Coaching coaching=default)
        {
            this.coaching=coaching;
            v=car;road=v.road;n=road.length;
            launch=v.s;wet=Sat(.66f*v.rain+.34f*v.flood);
            output=v.spec.hp/v.Mass;
            fast=Smooth((output-.207f)/.169f);
            touring=Smooth((.193f-output)/.097f);
            line=new float[n];curve=new float[n];step=new float[n];cap=new float[n];
            var q=new V2[n];
            float margin=Max(0,(v.spec.fit.width-1.74f)*.36f)+wet*.28f+.109f*fast;
            for(int i=0;i<n;i++){
                var p=road.nodes[i];
                float edge=p.width-1.035f-margin;
                float dry=road.ProLine[i];
                var lesson=coaching.task;
                if(lesson!=null){
                    // Blend the long racing arc with the lesson's marked
                    // path. Meet a car staged on the road's usual line
                    // without making an abrupt lateral step at GO.
                    float w=coaching.route;
                    if(!lesson.Lap)w*=Smooth((i-launch)/Clamp(v.Speed*1.41f,24,66));
                    dry=Lerp(p.line,dry,w);
                    foreach(int gate in lesson.gates){
                        float span=1-Smooth((Abs(i-gate)-4)/48f);
                        dry=Lerp(dry,p.line,span*.84f);
                    }
                    edge+=.18f;
                }
                line[i]=Clamp(dry,-edge,edge);
                q[i]=p.Point(line[i]);
            }
            // Central angle on the actual offset route. Its local length per
            // centreline metre may differ markedly near a hairpin.
            var raw=new float[n];
            for(int i=0;i<n;i++){
                var a=q[i]-q[road.Index(i-5)];
                var b=q[road.Index(i+5)]-q[i];
                float length=(a+b).Length;
                step[i]=Clamp(length*.1f,.47f,1.57f);
                raw[i]=2*a.Cross(b)/Max(.01f,length*a.Length*b.Length);
            }
            for(int i=0;i<n;i++){
                float k=0;
                for(int j=-9;j<=9;j++)k+=raw[road.Index(i+j)]*(10-Abs(j));
                curve[i]=k*.01f;
            }
            Build(Pace.Estimate(v));
        }
        float Interpolate(float[] arr,float s){
            int j=(int)Floor(s);
            return Lerp(arr[road.Index(j)],arr[road.Index(j+1)],s-j);
        }
        float Speed(float s)=>Interpolate(cap,s);
        float Line(float s)=>Interpolate(line,s);
        float Bend(float s)=>Interpolate(curve,s);
        // For an extreme tune, a previously missed exit can be rehearsed
        // with a local speed constraint. Replan both approach and departure
        // so a retry still uses the same pedal and steering controller.
        public void EarlierLift(float station,float speed,float priorStation,float priorSpeed)
        {
            previousAt=road.Wrap(priorStation);previousSpeed=priorSpeed;
            cautionAt=road.Wrap(station);cautionSpeed=speed;
            // Overlapping windows, including across the line, are one
            // hazard. Keep the newest correction without multiplying a cap.
            float gap=Abs(previousAt-cautionAt);
            if(Min(gap,n-gap)<=112+46)previousSpeed=0;
            Build(Pace.Estimate(v));
        }
        void Constrain(float station,float speed)
        {
            if(speed<=0)return;
            for(int j=-112;j<=46;j++){
                int i=road.Index((int)station+j);
                float w=Smooth((j+112)/59f)*Smooth((46-j)/40f);
                cap[i]=Lerp(cap[i],Min(speed,.884f*cap[i]),w);
            }
        }
        void Build(float mu)
        {
            friction=mu;
            float cautious=Sat(v.rain*.58f+v.flood*.42f);
            // A high-output GT on full wets has predictable balance under
            // aero load. Avoid budgeting the street-car aquaplaning margin
            // twice, both here and in Pace.Estimate's tyre/water model.
            float supported=v.spec.setup.tyre==(int)Tyre.Rain&&v.spec.model.Competition
                ?cautious*fast*Smooth((v.spec.clA*1000/v.Mass-.71f)/.59f):0;
            float lateral=mu*(.808f-.094f*cautious-.043f*fast+.048f*touring*cautious+.034f*supported);
            if(coaching.task!=null)lateral*=coaching.lateral;
            float downforce=.535f*v.spec.clA/v.Mass*(1-.069f*fast);
            float top=Min(105,v.spec.SpeedInGear(v.spec.model.Gears,v.spec.limit*.98f));
            float brakes=v.spec.braking/(v.Mass*v.spec.model.radius);
            for(int i=0;i<n;i++){
                var p=road.nodes[i];
                float camber=Sign(curve[i])*p.bank;
                float crown=Max(0,(road.nodes[road.Index(i-11)].grade-road.nodes[road.Index(i+11)].grade)/22);
                float k=Abs(curve[i])*Max(.21f,1-lateral*camber)+lateral*(Min(.006f,crown)*.71f-downforce);
                cap[i]=Min(top,Sqrt(Max(1,G*(lateral+camber))/Max(.00055f,k)));
            }
            Constrain(previousAt,previousSpeed);
            Constrain(cautionAt,cautionSpeed);
            // Backwards max deceleration pass using the remaining friction
            // ellipse, distance along the desired path and actual downhill.
            for(int j=n*2-1;j>=0;j--){
                int i=j>=n?j-n:j;
                int next=i+1==n?0:i+1;
                float v2=Sq(cap[next]);
                var p=road.nodes[i];
                float lateralDemand=Abs(v2*curve[i]-G*p.bank);
                float load=Max(G*.6f,G+v2*(curve[i]*p.bank+.905f*downforce));
                float reserve=Sat(Abs(curve[road.Index(i+(int)(cap[next]*.318f))])*v2/(load*lateral));
                float used=Sat(Max(lateralDemand/(load*lateral),reserve*.829f));
                float ability=Min(brakes*.91f,mu*load*(.735f-.098f*cautious-.041f*fast+.045f*touring*cautious+.025f*supported));
                if(coaching.task!=null)ability=Min(brakes*.975f,ability*coaching.braking);
                float decel=Max(.733f,ability*Sqrt(Max(.022f,1-used*used))*(1-.123f*used)+p.grade*G+v2*.52f*v.spec.cdA/v.Mass);
                cap[i]=Min(cap[i],Sqrt(v2+2*step[i]*decel));
            }
            // In a linked sequence of bends don't chase a short-lived speed
            // peak if this engine cannot reach it before braking again.
            for(int j=0;j<n*2;j++){
                int i=j>=n?j-n:j;
                int next=i+1==n?0:i+1;
                float acc=Min(mu*G*.81f,output*(631+113*fast)/Max(8,cap[i]))-Sq(cap[i])*.45f*v.spec.cdA/v.Mass;
                cap[next]=Min(cap[next],Sqrt(Sq(cap[i])+2*step[i]*Max(.66f,acc)));
            }
        }
        float Steer(float speed,float error)
        {
            float ahead=road.Superspeedway?Clamp(5.1f+.285f*speed,8,27):Clamp(4.12f+.439f*speed,7.1f,31f);
            float s=v.s+ahead;
            var n1=road.At(s);
            float aim=Line(s);
            if(v.s<0){
                float span=Clamp(.5f*(-launch),47,152);
                aim=Lerp(n1.line,aim,Smooth((s-launch)/span));
            }
            var q=n1.Point(aim)-v.position;
            var f=v.Forward;
            // Pure pursuit with yaw-rate feed-forward, measured sideslip
            // and extra rear-axle damping when its slip angle breaks away.
            float angle=Atan2(f.Cross(q),Max(1,f.Dot(q)));
            float slip=Atan2(v.vr,Max(4,speed));
            float wheel=Atan(2*v.spec.model.wheelbase*Sin(angle-.684f*slip)/Max(1,q.Length));
            float k=Bend(v.s+speed*.179f);
            float yaw=speed*k;
            float feed=Clamp((yaw*speed-G*n1.bank)/(Max(6,G+yaw*speed*n1.bank+.57f*Sq(speed)*v.spec.clA/v.Mass)*v.Grip),-1,1);
            float carry=road.Superspeedway?Smooth((speed-32)/34)*Smooth((Abs(n1.bank)-.28f)/.24f):0;
            wheel+=feed*(v.spec.model.drive==Drive.FF?.032f:.023f)*(1-.49f*carry)+.077f*(yaw-v.yawRate);
            wheel+=Clamp(slip,-.3f,.3f)*(.375f-.162f*carry);
            float rear=Atan2(v.vr-v.yawRate*v.spec.rear,Max(6,speed));
            float instability=Smooth((Abs(rear)-.04f)/.069f);
            // On a wet-to-dry retry, worn wets can hunt on a fast
            // straight before the normal rear-slip threshold trips.
            // Blend in the same damping as the tread approaches its wear knee.
            if(cautionSpeed>0&&speed>23f&&v.Wear>.5f){
                var tyre=Compound.All[(int)v.tyre];
                if(tyre.rain){
                    float heat=Smooth((v.Temp-tyre.High)/tyre.window);
                    instability=Max(instability,heat*Smooth((v.Wear-.5f)/.15f)*Smooth((speed-23f)/15f));
                }
            }
            wheel+=instability*(rear*.46f+.032f*(yaw-v.yawRate));
            wheel-=Clamp(error,-2.5f,2.5f)*(.0041f+.0038f*fast)*(1-.79f*carry);
            return Clamp(wheel/(34*Rad),-1,1);
        }
        public Command Next()
        {
            const float dt=4*Step;
            check-=dt;
            if(check<0){
                float mu=Pace.Estimate(v);
                if(Abs(mu-friction)>.021f)Build(mu);
                check=.42f;
            }
            float speed=Max(0,v.vf);
            float travel=Max(.49f,Interpolate(step,v.s));
            float roll=Clamp(speed/travel,7,95);
            float near=v.s+roll*.098f;
            float target=Speed(near),future=Speed(near+roll*.302f);
            float aim=(future-target)/.302f;
            float deficit=target-speed;
            float response=aim+Clamp(2.121f*deficit,-4.4f,8);
            float drag=G*v.current.grade+.593f*speed*speed*v.spec.cdA/v.Mass+.46f;
            float torque=v.spec.braking/(v.Mass*v.spec.model.radius);
            float deceleration=Clamp((-response-drag)/torque,0,1);
            float bend=Abs(Bend(v.s+roll*.155f));
            // The brake demand must share the same speed-dependent axle
            // loading as the offline envelope, particularly on prototypes.
            float pressure=1+Sq(speed)*.455f*Max(0,v.spec.clA-.2f)/v.Mass/G;
            float load=Sat(Abs(v.lateralG)/Max(.41f,friction*pressure));
            float use=road.Superspeedway?load:Max(load,Sat(bend*Sq(speed)/(G*Max(.41f,friction*pressure))));
            float room=Sqrt(Max(.038f,1-use*use));
            float power=Min(friction*G,output*597/Max(9,speed));
            float pedal=Sat((response+drag)/Max(1,power));
            if(deficit>2.7f&&aim>-.22f)pedal=1;
            float slip=Abs(Atan2(v.vr-v.yawRate*v.spec.rear,Max(5,speed)));
            float unwind=Smooth((slip-.027f)/.065f);
            float transfer=Sqrt(Max(.023f,1-1.15f*load*load));
            float maxBrake=Min(Min(.955f,.74f*pressure),(.751f-.068f*wet+.055f*touring*wet)*friction*pressure*G/torque)*transfer*(1-.31f*unwind);
            if(coaching.task!=null)maxBrake=Min(1,maxBrake*coaching.braking);
            deceleration=Min(deceleration,maxBrake);
            float limit=Min(1,.117f+room*(1.22f-.37f*wet));
            // Predict outside drift against the route tangent. Hold off
            // power until the car can clear the edge as steering unwinds.
            int i=road.Index((int)Round(v.s)),ia=road.Index(i-2),ib=road.Index(i+2);
            var path=(road.nodes[ib].Point(line[ib])-road.nodes[ia].Point(line[ia])).Unit;
            float miss=v.d-Line(v.s);
            float error=miss+.348f*path.Cross(v.velocity);
            if(v.s<0)error*=Smooth((v.s-launch)/Clamp(.5f*(-launch),47,152));
            float outside=-error*Sign(Bend(v.s+roll*.24f));
            float escape=Smooth((outside-.52f)/1.16f);
            limit*=1-.66f*escape*Smooth((load-.13f)/.22f);
            limit*=1-.76f*Smooth((slip-.077f)/.058f);
            float reserve=Max(.37f,G*room*friction)/Max(.3f,power);
            limit*=Lerp(1,Clamp(reserve*.88f,.54f,1),fast);
            limit=Lerp(limit,1,touring*.85f*Sat(reserve));
            pedal=Min(pedal,limit);
            // A second apex just beyond the first may already demand a
            // lift. Suppress throttle blips and keep the pedals exclusive.
            float follow=Speed(near+roll*.62f);
            float next=Speed(near+roll*1.012f);
            if(throttle<.065f&&load>.27f&&Min(next,follow)<speed-.16f&&aim<1.82f)pedal=0;
            if(deceleration<(brake>.022f?.011f:.046f))deceleration=0;
            if(deceleration>0||follow<Min(target-1.12f,speed-.52f)&&aim<.79f)pedal=0;
            if(pedal>0&&throttle>0&&deceleration<=0)pedal=Lerp(throttle,pedal,.124f);
            if(deceleration>0&&brake>0)deceleration=Lerp(brake,deceleration,.187f);
            throttle=Approach(throttle,brake>.012f?0:pedal,dt*(pedal<throttle?12.6f:2.4f+touring*1.1f-fast*.4f));
            brake=Approach(brake,throttle>.012f?0:deceleration,dt*(deceleration>brake?9:3.85f));
            return new Command{throttle=throttle,brake=brake,steer=Steer(speed,error)};
        }
    }
}
