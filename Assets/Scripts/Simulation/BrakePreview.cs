using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // Read-only player advisory. The speed envelope and the coloured part
    // of the line are deliberately separate. Neither ever sends an input.
    internal sealed class BrakePreview
    {
        const float Spacing=3,Ceiling=137*137;
        const int Behind=16,Capacity=Behind+340;
        readonly Session race;
        readonly Road road;
        readonly Vehicle car;
        readonly Spec spec;
        readonly Row[] rows=new Row[Capacity];
        readonly WheelState[] tyre=new WheelState[4];

        struct WheelState
        {
            public float condition,pressure,wear,grit,braking;
        }
        struct Strip
        {
            public float front,rear,film,pool,flood;
        }
        struct Row
        {
            public Strip left,right;
            public float run,grade,bend,bank,crown,front,rear,corner,limit,free;
        }

        Compound compound;
        float origin,aero,drag,weight,station,fadeIn,fadeOut,strength,dwell;
        bool releasing;
        int count,last=-1,planned=-1;
        Tyre mounted;
        public float Visibility{get;private set;}
        internal float Start{get;private set;}=float.PositiveInfinity;
        internal float End{get;private set;}=float.PositiveInfinity;
        internal float Target{get;private set;}

        public BrakePreview(Session race){
            this.race=race;
            road=race.road;car=race.player.car;spec=car.spec;
        }

        public void Update(){
            int tick=race.ticks;
            if(tick==last)return;
            float dt=last<0||last>tick?1/60f:Min(.2f,(tick-last)*Step);
            if(tick<last||tick<=0||race.Forming||race.Ended||race.player.Guided||
                race.player.cooldown>0||race.player.wrongWay||car.GroundSpeed<1.2f){
                last=tick;planned=-1;Visibility=dwell=0;count=0;releasing=false;
                Start=End=float.PositiveInfinity;Target=strength=0;
                return;
            }
            last=tick;
            float speed=car.Speed;
            if(planned<0||Abs(car.s-station)>Max(32,speed*.38f)||car.tyre!=mounted){
                Start=End=float.PositiveInfinity;Visibility=strength=dwell=0;releasing=false;
                planned=-1;
            }
            if(planned<0||tick-planned>=24){
                float elapsed=planned<0?.1f:Min(.5f,(tick-planned)*Step);
                planned=tick;station=car.s;mounted=car.tyre;
                Survey(speed);
                Envelope(false);
                Envelope(true);
                Locate(speed,elapsed);
            }
            float approaching=Smooth((5.15f-(Start-car.s)/Max(9,speed))/2.43f);
            float exiting=Smooth((End-car.s)/Max(7,speed*.57f));
            float target=approaching*exiting*Smooth((speed-4.6f)/7.6f);
            // Don't blink on short fluctuations at the threshold. A new
            // world anchor fades in only after the previous cue faded out.
            if(releasing)target=0;
            if(Visibility<=.35f&&target>.35f&&dwell<=0)dwell=.325f;
            if(dwell>0&&car.s<End){
                target=Max(target,.56f);
                dwell=Max(0,dwell-dt);
            }else dwell=0;
            Visibility=Approach(Visibility,target,dt*(target>Visibility?3.8f:releasing?8.3f:5.8f));
        }

        // Stations may span a timing line or a later lap. The intensity
        // here is spatial only; the view applies Visibility exactly once.
        public float Zone(float at){
            if(!(End>Start))return 0;
            if(Abs(at-station)>road.length*.5f)at=station+road.Signed(at-station);
            return strength*Smooth((at-Start+fadeIn)/fadeIn)*Smooth((End-at)/fadeOut);
        }
        public float SpeedAt(float at){
            if(Abs(at-station)>road.length*.5f)at=station+road.Signed(at-station);
            float index=(at-origin)/Spacing;
            if(index<0||index>=count-1)return race.player.ai.pace.At(at);
            int i=(int)index;
            return Sqrt(Lerp(rows[i].limit,rows[i+1].limit,index-i));
        }

        void CarState(float speed){
            compound=Compound.All[(int)car.tyre];
            weight=car.Mass;
            float pressure=213+314.325f*(compound.ideal-25)*.00235f;
            float air=.6125f/weight;
            aero=air*Wake.Load(car.draft)*spec.clA;
            drag=air*Wake.Drag(car.draft)*spec.cdA;
            var setup=spec.setup;
            for(int i=0;i<4;i++){
                var w=car.wheels[i];
                ref var t=ref tyre[i];
                t.wear=w.wear;t.grit=w.grit;
                t.pressure=Max(140,w.livePressure);
                t.condition=compound.Thermal(w.temperature)*(1-.21f*Sq((t.pressure-pressure)*.008f))
                    *(1-.097f*w.wear-.285f*Smooth((w.wear-.65f)/.35f))*Max(.69f,1-.0045f*Sq(w.camber));
                float balance=.01f*(i<2?setup.bias:100-setup.bias);
                float heat=w.brakeHeat+.083f*weight*Sq(speed)*balance*w.inverseHeatCapacity;
                float fade=Sat((heat-(565+setup.brakes*65+setup.PadFade))/300);
                t.braking=spec.braking*.5f*balance*setup.PadGrip(heat)*(1-.38f*fade)/(weight*w.radius);
            }
        }

        // Both axles cross this patch in sequence. Sample the two wheel
        // tracks separately, including shaded/dry tunnels, displaced film,
        // standing water, paint and the finite tread width on a kerb.
        Strip Foot(in Sample node,float s,float d,int side,float film,float excess){
            var a=car.wheels[side];var b=car.wheels[side+2];
            float x=d+.5f*(a.x+b.x);
            Contact p=road.Ground(node.Point(x),s,false,film,race.paths,excess,
                .245f*(a.width+b.width),.5f*(a.footprint+b.footprint));
            float water=p.film;
            float hard=1-p.Loose-p.kerb*(.068f+.199f*water)-p.paint*(.034f+.166f*water)
                -p.escape*(.077f+.137f*water)+p.rubber*(.008f-.063f*water);
            float loose=p.grass*(.549f-.293f*water)+p.gravel*(.611f-.114f*water)
                +p.sand*(.496f+.069f*water-.111f*water*water);
            return new Strip{
                film=water,pool=p.pool,flood=p.flood*(1-p.Loose),
                front=hard*spec.Friction(mounted,water,0)+loose,
                rear=hard*spec.Friction(mounted,water,1)+loose
            };
        }

        float Patch(in Strip p,int index,float speed){
            ref var t=ref tyre[index];
            float grip=(index<2?p.front:p.rear)*t.condition*(1-t.grit*(.184f+.074f*p.film));
            if(p.pool+p.flood<.0001f)return grip;
            float u=speed/Sqrt(Clamp(t.pressure/250,.62f,1.42f));
            float loss=p.pool*compound.waterLoss*(.096f+.904f*Smooth((u-10)/36))*(1+t.wear*.46f);
            float relief=compound.channels;
            float wedge=Smooth((u-8.2f-4.8f*relief)/(28.3f+5.67f*relief));
            float extra=p.flood*(.071f-.023f*relief+p.pool*.026f+
                wedge*(.105f+.23f*p.pool)*(1-.551f*relief)*(1+.397f*t.wear));
            return grip*(1-Min(.718f,loss+extra*(1-loss)));
        }

        void Survey(float speed){
            CarState(speed);
            origin=(Floor(station/Spacing)-Behind)*Spacing;
            count=Limit(Behind+2+(int)((110+speed*13.2f)/Spacing),Behind+98,Capacity);
            float shift=Clamp(car.d-car.current.line,-3,3);
            float massPower=spec.hp*735.5f*spec.transmissionEfficiency/weight;
            float top=spec.SpeedInGear(spec.model.Gears,spec.limit*.98f);
            float throttle=.13f+.87f*Sat(car.requestedThrottle);
            float forecast=Sq(speed);
            float height=0;
            V2 previous=default;
            for(int i=0;i<count;i++){
                float s=origin+i*Spacing;
                var p=road.At(s);
                float distance=Max(0,s-station);
                float d=p.line+shift*(1-Smooth(distance/Max(41,speed*1.62f)));
                V2 point=p.Point(d);
                float elevation=p.Elevation(d);
                ref var q=ref rows[i];
                q.bend=p.lineK;
                q.bank=p.Crossfall(d);
                if(i>0){
                    ref var a=ref rows[i-1];
                    a.run=Clamp((point-previous).Length,.43f*Spacing,1.74f*Spacing);
                    a.grade=Clamp((elevation-height)/a.run,-.32f,.32f);
                    // Integrate in the horizontal road coordinate used by
                    // Vehicle. Crossfall is not an uphill braking bonus.
                    if(s>station){
                        float force=throttle*Min(9.3f,.87f*massPower/Max(9,Sqrt(forecast)));
                        float gain=force-drag*forecast-G*(a.grade+.014f);
                        float run=a.run*Sat(distance/Spacing);
                        forecast=Clamp(forecast+2*run*gain,1,Max(Sq(top),Sq(speed)));
                    }
                }
                q.free=forecast;
                previous=point;height=elevation;
                float eta=Min(12,2*distance/Max(16,speed+Sqrt(forecast)));
                float time=race.time+eta;
                float film=Weather.Film(race.sky,time,point.x,point.z);
                float excess=Weather.Flood(race.sky,time,point.x,point.z);
                q.left=Foot(p,s,d,0,film,excess);
                q.right=Foot(p,s,d,1,film,excess);
            }
            rows[count-1].grade=rows[count-2].grade;
            rows[count-1].run=Spacing;
            for(int i=0;i<count;i++){
                int a=System.Math.Max(0,i-2),b=System.Math.Min(count-1,i+2);
                rows[i].crown=Clamp((rows[b].grade-rows[a].grade)/((b-a)*Spacing),-.003f,.0009f);
            }
        }

        // Available longitudinal force shares the tyre budget with the
        // corner. Account for longitudinal load transfer and cap each axle
        // by its actual brake torque rather than assuming four locked tyres.
        float Deceleration(in Row q,float squared){
            float bank=q.bank,acc=q.bend*squared;
            float cos=1/Sqrt(1+bank*bank);
            float vertical=Max(.56f*G,G+squared*q.crown);
            float normal=Max(.46f*G,(vertical+acc*bank)*cos+squared*aero);
            float lateral=Abs(acc-G*bank)*cos;
            float front=spec.frontFraction;
            float mu=q.front*front+q.rear*(1-front);
            float left=Sqrt(Max(.018f,1-Sq(lateral/Max(1,normal*mu))));
            float load=Clamp(front+spec.cg/spec.model.wheelbase*Min(1.38f,mu*left),.37f,.88f);
            float pressure=normal*left;
            float f=Min(tyre[0].braking+tyre[1].braking,q.front*pressure*load*.947f);
            float r=Min(tyre[2].braking+tyre[3].braking,q.rear*pressure*(1-load)*1.032f);
            float brake=(f+r)*(car.aids.abs?.906f:.825f);
            return Max(.21f,brake+drag*squared+G*(q.grade+.014f));
        }

        // Two passes let the speed under braking feed the water wedge.
        // The backward pass propagates through linked bends, so the first
        // of two corners cannot hide a tighter second entry.
        void Envelope(bool refine){
            for(int i=count-1;i>=0;i--){
                ref var q=ref rows[i];
                float speed=Sqrt(refine?Min(q.limit,q.free):q.free);
                q.front=.5f*(Patch(q.left,0,speed)+Patch(q.right,1,speed));
                q.rear=.5f*(Patch(q.left,2,speed)+Patch(q.right,3,speed));
                float grip=(.68f*Min(q.front,q.rear)+.32f*Max(q.front,q.rear))*.846f;
                float bank=Sign(q.bend)*q.bank;
                float support=Sqrt(1+bank*bank);
                float k=Abs(q.bend)*(1-grip*bank)-(aero*support+q.crown)*grip;
                q.corner=k<=.0001f||Abs(q.bend)<.00045f?Ceiling:Clamp(G*(grip+bank)/k,25,Ceiling);
                if(i==count-1){q.limit=q.corner;continue;}
                float next=rows[i+1].limit;
                if(next>=q.corner){q.limit=q.corner;continue;}
                float first=Deceleration(q,next);
                float half=Min(q.corner,next+q.run*first);
                q.limit=Min(q.corner,next+2*q.run*Deceleration(q,half));
            }
        }

        void Locate(float speed,float elapsed){
            int current=Behind+1;
            float from=float.PositiveInfinity,to=from,minimum=0,amount=0;
            for(int i=current;i<count-6;i++){
                ref var q=ref rows[i];
                if(q.free<q.limit||q.limit<rows[i+1].limit+.09f)continue;
                int end=i;
                for(int j=i+1;j<count;j++){
                    float candidate=rows[j].limit;
                    if(candidate<rows[end].limit)end=j;
                    else if(candidate>rows[end].limit+Max(7,.072f*rows[end].limit)||j-end>8)break;
                }
                float expected=Sqrt(q.free),target=Sqrt(rows[end].limit);
                float reduction=expected-target;
                if(end-i<2||reduction<Max(1.15f,.035f*expected)){i=end;continue;}
                float change=q.free-q.limit;
                float previous=rows[i-1].free-rows[i-1].limit;
                float distance=(i-Sat(change/Max(.001f,change-previous)))*Spacing;
                // Signal slightly before the physical brake point for
                // pedal travel, without moving it a full reaction time.
                from=origin+distance-expected*.141f;
                to=origin+end*Spacing+Clamp(target*.43f,6,19);
                minimum=target;
                amount=Lerp(.55f,1,Smooth((reduction-1.13f)/6));
                break;
            }
            bool found=to>from;
            bool active=End>Start&&station<End&&station>Start-Max(8,speed*.93f);
            releasing=false;
            if(active&&(!found||Abs(to-End)>Max(32,speed*1.29f))){
                // As the driver brakes the intersection with the envelope
                // disappears. Keep its world anchor until the apex passes.
                if(car.brake>.036f||station>=Start||speed>Target+1.34f)return;
            }
            if(Visibility>.03f&&End>Start&&(!found||Abs(End-to)>=Max(32,speed*1.29f))){
                releasing=true;
                return;
            }
            if(!found){Start=End=float.PositiveInfinity;Target=strength=0;return;}
            if(End>Start&&Abs(End-to)<Max(32,speed*1.29f)){
                bool inZone=station>=Start-2;
                if(inZone)from=Start;
                else from=Approach(Start,from,elapsed*(from<Start?78:24));
                to=Lerp(End,to,Sat(elapsed*6.5f));
                minimum=Lerp(Target,minimum,Sat(elapsed*6));
                amount=Lerp(strength,amount,Sat(elapsed*4.5f));
            }
            Start=from;End=Max(from+6,to);Target=minimum;strength=amount;
            fadeIn=Clamp(speed*.29f,6,19);
            fadeOut=Min((End-Start)*.82f,Clamp(minimum*.81f,9,32));
        }
    }
}
