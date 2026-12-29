using System;
using static System.MathF;
using static SimGT.SMath;
namespace SimGT
{
    // A per-metre corner speed envelope. A backwards pass accounts for stopping
    // distance, surface grip and grades. The driver still has to steer, shift,
    // brake and accelerate the same physical model as the player.
    public sealed class Pace
    {
        readonly float[] targets;
        // The public full-lap view remains available to telemetry. Once
        // exposed, keep that same backing array current on every rebuild.
        bool exported;
        public float[] speed {get{
            if(!exported){Complete();exported=true;}
            return targets;
        }}
        int first,last;
        float grip,skill,aero,caution,braking,wetPower,fast,wet,wetNarrow;
        float push,reference,lateral,brakes,drag,top,minBrake;
        float[] pro;
        bool narrowRoad;
        readonly Road road;
        public float estimate{get;private set;}
        public Pace(Vehicle v,float skill)
        {
            road=v.road;targets=new float[road.length];
            Build(v,skill);
        }
        public static float Estimate(Vehicle v){
            // Use the most worn axle as well as the mean. Braking into a
            // pool on worn fronts can cost substantially more than midcorner
            // grip on the drier racing line.
            float worn=Max(.5f*(v.wheels[0].wear+v.wheels[1].wear),.5f*(v.wheels[2].wear+v.wheels[3].wear));
            float wear=.228f*v.Wear+.772f*worn;
            var compound=Compound.All[(int)v.tyre];
            // Re-plan for the axle that will run out of grip first,
            // especially when the racing line dries under rain tyres.
            var tyres=v.wheels;
            float Wheel(int j){
                var w=tyres[j];
                // A wet tread on a drying straight keeps heating between
                // turn-in and the apex. Leave a small thermal reserve.
                float heat=compound.rain?Smooth((w.temperature-compound.ideal)/compound.window)
                    *(1-Smooth(v.rain/.43f))*4.25f:0;
                float pressure=(w.livePressure-(213+314.325f*(compound.ideal-25)*.00235f))*.008f;
                return compound.Thermal(w.temperature+heat)*(1-.21f*Sq(pressure));
            }
            float temperature=.5f*Min(Wheel(0)+Wheel(1),Wheel(2)+Wheel(3));
            float grip=v.Grip*Min(1,temperature+.013f)*Clamp(1-wear*.135f-.305f*Smooth((wear-.545f)/.383f),.545f,1);
            grip*=1-v.rain*(.116f-.045f*compound.channels);
            if(compound.rain){
                // In a narrow window the dry edge overheats one shoulder
                // before the average temperature warns the driver.
                float heat=Smooth((v.Temp-compound.High)/23);
                float spray=v.flood*Smooth((v.spec.clA-.68f)/1.38f);
                float tread=compound.intermediate?Smooth((v.rain-.68f)/.25f):0;
                grip*=1-.115f*heat-.087f*spray-.075f*tread;
            }
            return grip;
        }
        float raceCraft,learning;
        float[] curvature,metres;
        internal void Qualify(Vehicle v,float skill,float challenge,float reserve){
            raceCraft=challenge;
            learning=reserve;
            if(challenge>0&&road.ProLine!=null&&!road.Superspeedway)
                road.RaceArc(out curvature,out metres);
            Build(v,skill);
        }
        public void Build(Vehicle v,float skill){
            grip=estimate=Estimate(v);
            this.skill=skill;pro=road.ProLine;
            // Downforce supplies normal load. Its lateral benefit depends
            // on tyre grip and falls with load sensitivity, especially when
            // a prototype is running on hot intermediates or standing water.
            aero=.57f*v.spec.clA/v.Mass*Min(1,grip*.799f);
            float thermalRisk=Compound.All[(int)v.tyre].rain?Smooth((v.Temp-82)/25):0;
            caution=Max(thermalRisk,Max(v.flood,v.rain*(v.tyre==Tyre.Intermediate?1:.63f)));
            braking=(.51f+.19f*skill)*(1-.105f*caution-.091f*thermalRisk);
            float output=v.spec.hp/v.Mass;
            wetPower=caution*Smooth((output-.17f)/.271f);
            fast=Smooth((output-.184f)/.176f);
            wet=Sat(.69f*v.rain+.31f*v.flood);
            // On the narrow Nordschleife a wet driver cannot count on
            // using the full dry racing line to open up a fast bend.
            narrowRoad=road.code=="NN"||road.code=="NE";
            wetNarrow=Smooth((wet-.33f)/.47f);
            push=road.Superspeedway?0:raceCraft*(1-(.68f+.22f*fast)*wet)*(1-.33f*fast);
            reference=curvature==null?0:raceCraft*(1-.76f*wet)*.94f;
            float learner=road.Superspeedway?0:learning;
            lateral=grip*(.674f+.185f*skill+.053f*push-.088f*learner*(1-.42f*wet))*(1-.092f*caution);
            brakes=v.spec.braking/(v.Mass*v.spec.model.radius);
            drag=.51f*v.spec.cdA/v.Mass;
            // Inexperienced racers leave speed unused mid-corner. They
            // still accelerate to the same stopping-distance boundary.
            top=Min(v.spec.SpeedInGear(v.spec.model.Gears,v.spec.limit*.98f),104);
            // Snapshot all load, weather and tyre terms at the original
            // physics tick. A later query must not see a different car state.
            first=last=0;
            if(exported||road.length<2048||!(grip>0&&braking>0&&brakes>=0&&drag>=0&&
                raceCraft>=0&&raceCraft<=1&&push>=0&&push<=1&&reference>=0&&reference<=1)){
                Complete();return;
            }
            // A conservative lower bound on braking, used only to prove
            // that a farther bend cannot affect this one. The old combined
            // tyre budget never goes below .729 * sqrt(.067) times the
            // smaller brake limit. The basic friction term is >= sqrt(.125).
            float friction=G*grip*braking*.35f;
            float combined=.187f*Min(.89f*brakes,G*.62f*grip*(braking+.141f));
            minBrake=Lerp(friction,combined,push)-.01f;
        }
        void Limits(int from,int to){
            for(int i=from;i<=to;i++){
                ref var a=ref road.nodes[i];
                float lineK=reference>0?Lerp(a.lineK,curvature[i],reference):a.lineK;
                float bend=Max(.00072f,Abs(lineK));
                float camb=Sign(lineK)*a.bank;
                // Account for unloading on crests, without constraining a
                // straight just because it passes over a convex slope.
                float crown=Max(0,(road.nodes[road.Index(i-8)].grade-road.nodes[road.Index(i+8)].grade)/16);
                float peak=G*(lateral+camb);
                // For a banked turn the feasible lateral acceleration
                // is g*(mu+tan(theta))/(1-mu*tan(theta)). Keep a margin
                // for following another car off the ideal radius.
                if(road.Superspeedway){
                    float budget=grip*(.674f+.185f*skill)*(1-.092f*caution);
                    peak/=Max(.26f,1-budget*camb);
                }
                // Lift before high-speed standing water, especially on
                // the outside of bank transitions where the rise in lateral
                // demand precedes the steepest part of the turn.
                if(road.Superspeedway){
                    float bankZone=Smooth((Abs(a.bank)-.065f)/.295f);
                    float reserve=caution*(.171f+.083f*wetPower)*bankZone;
                    peak*=1-reserve;
                }
                float k=Max(.00075f,bend*(1-push*lateral*camb)+Min(.006f,crown)*grip*.67f-aero);
                targets[i]=Min(top,Sqrt(peak/k)*(1-.055f*(1-skill)));
                if(!road.Superspeedway){
                    // At high speed a left/right transition across a crest
                    // costs more grip than a settled constant-radius corner.
                    if(push>0){
                        int j=road.Index(i+24);
                        float roll=Abs(road.nodes[j].lineK-a.lineK);
                        float trans=Smooth((roll-.00074f)/.0031f)*Smooth((targets[i]-33)/19);
                        float sweep=Smooth((bend-.00095f)/.00157f)*Smooth((targets[i]-49)/12);
                        targets[i]*=1-push*fast*Max(.073f*trans,.123f*sweep);
                    }
                    float curve=Smooth((bend-.00123f)/.0048f);
                    targets[i]*=1-.052f*wetPower*curve;
                    // Restrict only fast approaches. Feed the limit into
                    // the stopping-distance pass below, before turn-in.
                    if(narrowRoad&&a.width<6.45f&&targets[i]>35f){
                        float confined=Smooth((6.45f-a.width)/1.12f);
                        float roadBend=Max(.001f,Abs(a.k)*1.1f-.78f*aero);
                        float entry=Sqrt(G*Max(.3f,lateral+.5f*camb)/roadBend);
                        float cap=Max(35f,entry);
                        // Save some room on dry exits too if the racing
                        // and traffic lines diverge by a vehicle width.
                        float transfer=pro==null?0:Smooth((Abs(pro[i]-a.line)-1.35f)/.7f);
                        float reserve=Max(wetNarrow,.20f*transfer*Smooth((4.75f-a.width)/.75f));
                        targets[i]-=Max(0,targets[i]-cap)*confined*reserve;
                    }
                }
            }
        }
        void Brake(int from,int to){
            for(int ix=to;ix>=from;ix--){
                ref var a=ref road.nodes[ix];
                float next=targets[ix+1==road.length?0:ix+1];
                float distance=Max(.54f,1-a.k*a.line);
                float used=Sat(Sq(next)*Abs(a.lineK)/(grip*G));
                float decel=G*(grip*braking*Sqrt(Max(.125f,1-used*used))+a.grade);
                if(push>0){
                    // Trail braking follows the actual arc. Account for
                    // speed-dependent normal load, banking, drag and the
                    // installed brakes. These are targets, not forces.
                    float k=reference>0?Lerp(a.lineK,curvature[ix],reference):a.lineK;
                    if(reference>0)distance=Lerp(distance,metres[ix],reference);
                    float vv=next*next;
                    float normal=Max(G*.62f,G+vv*(k*a.bank+aero*.91f));
                    float spent=Sat(Abs(vv*k-G*a.bank)/(normal*grip));
                    float budget=Min(.89f*brakes,normal*grip*(braking+.141f));
                    int lead=road.Index(ix+(int)(.48f*next));
                    ref var into=ref road.nodes[lead];
                    float path=reference>0?Lerp(into.line,pro[lead],reference):into.line;
                    float edgeLoad=Smooth((Abs(path)-into.width+3.64f)/2.37f);
                    float handoff=Smooth((Abs(k)-.00062f)/.00216f)*Smooth((next-25)/18);
                    budget*=1-.139f*handoff-.132f*edgeLoad*Smooth((next-16)/19);
                    float combined=budget*Sqrt(Max(.067f,1-spent*spent));
                    decel=Lerp(decel,combined+vv*drag+a.grade*G,push);
                    // Crossing pooled water under braking leaves little
                    // reserve for a quick change of side.
                    decel*=1-.085f*wet*fast*Smooth((next-20)/14)*raceCraft;
                }
                targets[ix]=Min(targets[ix],Sqrt(Max(6,next*next+2*distance*decel)));
            }
        }
        void Complete(){
            int end=road.length-1;
            Limits(0,end);
            Brake(0,end);Brake(0,end);
            first=0;last=road.length;
        }

        // Start with zero speed at the far edge. Run a guaranteed *lower*
        // bound back even through downhill sections. When this bound can
        // already reach a corner's own limit, that limit is exact on both
        // original braking passes, whatever follows it. If not, extend the
        // search. There is no distance cap on braking or on queries.
        int Anchor(int from,int to){
            float minimum=0;
            for(int j=to;j>=from;j--){
                int i=j<road.length?j:j-road.length;
                ref var p=ref road.nodes[i];
                float span=Max(.54f,1-p.k*p.line);
                if(reference>0&&push>0)span=Lerp(span,metres[i],reference);
                float floor=minBrake+p.grade*G;
                // The wet transfer factor is in [.915,1]. Applying that
                // reduction on a negative grade would overstate braking.
                if(floor>0&&push>0)floor*=.91f;
                minimum=Sqrt(Max(6,minimum*minimum+2*span*floor));
                if(minimum>=targets[i])return j;
            }
            return -1;
        }
        void Window(int index){
            int n=road.length;
            first=Math.Max(0,index-192);
            int through=index+320;
            int populated=first;
            for(int extra=256;through+extra-first<n;extra*=2){
                int end=through+extra;
                if(populated<n)Limits(populated,Math.Min(end,n-1));
                if(end>=n)Limits(Math.Max(0,populated-n),end-n);
                populated=end+1;
                last=Anchor(through,end);
                if(last<0)continue;
                // At the timing line the first pass uses the raw limit at
                // metre zero. The second uses its braking-limited value.
                // Preserve this order even when crossing in reverse.
                if(last>=n){
                    Brake(first,n-1);
                    Brake(0,last-n-1);
                    Brake(first,n-1);
                }else Brake(first,last-1);
                return;
            }
            Complete();
        }
        public float At(float s)
        {
            int i=(int)Floor(s),index=road.Index(i),n=road.length;
            int at=index<first?index+n:index;
            if(at>=last)Window(index);
            return Lerp(targets[index],targets[index+1==n?0:index+1],s-i);
        }
    }

    public sealed partial class Driver
    {
        public readonly Vehicle car;
        public readonly Pace pace;
        public float skill {get;private set;}
        public readonly int level;
        readonly float experience;
        public float lane,goal,deltaSteer,desired,lookahead;
        public bool recover;
        int passing=-1;
        float passSide,velocity,avoidance,edgeReserve;
        public bool Passing=>passing>=0;
        float errorSum,gas,brake,updateGrip;
        readonly float patience;
        float confidence;
        public Driver(Vehicle v,float skill=1,int identity=0,int learned=0)
        {
            level=Limit(Session.DriverLevel(identity)+Limit(learned,0,99),0,99);
            experience=level*.01f;
            this.skill=skill;car=v;pace=new Pace(v,skill);
            confidence=Sat((skill-.36f)/.653f);
            Profile(identity);
            patience=identity==0?0:((identity*5)%7-3)/3f;
        }
        public void Clear()
        {
            ClearChoices();
            lane=goal=velocity=0;passing=-1;deltaSteer=errorSum=gas=brake=0;recover=false;
        }
        // Select a free corridor through traffic and a separate speed
        // envelope. All cars, even those behind a door, retain a vote.
        // A pass commits to one side until clear or the gap opens again.
        public Command Race(float dt,Entrant me,Entrant[] field,bool noContact=false)
        {
            var v=car;var r=v.road;
            // The licence instructor can borrow this controller to drive
            // someone else's car. Preserve its certified reference trace.
            bool competing=this==me.ai&&!me.done;
            float spaceAhead=1;
            float speed=Max(0,v.GroundSpeed);
            float look=r.Superspeedway?Clamp(5.3f+speed*.292f,8,27):Clamp(4.8f+speed*.473f,7,32);
            var ahead=r.At(v.s+look);
            float track=Max(1,ahead.width-1.42f);
            float allowed=120,paceFactor=1-.135f*Sq(1-confidence);
            float caution=Smooth((v.spec.clA-.67f)/1.6f)*Smooth((1.09f-pace.estimate)/.38f);
            float offset=0;
            float lo=-track,hi=track;
            bool overlap=false;
            float moveLeft=0,moveRight=0;
            avoidance=0;edgeReserve=0;
            float curve=Abs(v.current.lineK);
            float length=Max(21,speed*1.29f);
            float centreK=Abs(v.current.k);
            for(int k=1;k<=6;k++){
                var bend=r.At(v.s+length*.25f*k);
                curve=Max(curve,Abs(bend.lineK));
                centreK=Max(centreK,Abs(bend.k));
            }
            float turn=Sat(curve*speed*speed/Max(1,G*v.Grip));
            float bendLoad=Max(.57f*centreK,curve)*speed*speed/Max(1,G*v.Grip);
            if(competing)
                paceFactor=Lerp(1,paceFactor,Smooth((turn-.212f)/.493f));
            bool grid=me.followGrid&&me.completed==0&&v.s<r.GridLine+86;
            float toPit=r.Signed(r.entry-v.s);
            bool entering=me.started&&me.service==Service.Booked&&toPit>=0&&toPit<(r.ClubApron?192:126);
            bool holdLine=entering;
            if(entering){
                float bias=Smooth(1-toPit/(r.ClubApron?180f:119f));
                float line=r.side*2.34f;
                offset=bias*(line-ahead.line);
                float gate=r.ClubApron?23.4f:21.8f;
                allowed=Min(allowed,Sqrt(Sq(gate)+2*4.72f*toPit));
            }
            if(grid){
                // Use the assigned side until the first pair of boxes clears.
                // Unassigned cars keep the network's original grid rule.
                float side=me.startPosition>0?((me.startPosition-1)%2)*2-1:
                    (me.id==0?v.d:me.id<=4?((me.id-1)%2)*2-1:me.id%2*2-1);
                offset=((side>=0?2.22f:-2.22f)-ahead.line)*Smooth((r.GridLine+86-v.s)/64);
            }
            float drift=v.velocity.Dot(v.current.t.Right);
            accelerating=false;
            float rightmost=0,leftmost=0;
            int rightCount=0,leftCount=0;
            foreach(var e in field){
                if(e==me||e.done&&!me.done)continue;
                var o=e.car;
                float gap=r.Signed(o.s-v.s);
                if(gap<(e.Human?-35f:-16.5f)||gap>74)continue;
                float side=o.d-v.d;
                if(e.Guided&&Abs(o.d)>o.current.width+1.6f)continue;
                // A long painted divider precedes the concrete pit wall.
                // Once established on the separate strip, a vehicle on the
                // limiter is not a slow leader on the main straight.
                if(r.code=="FJ"&&e.service==Service.Entry&&o.d>9&&side>3.53f)continue;
                // The exit queue gives way before crossing the merge line.
                // Its waiting point can lie inside the surveyed track width.
                // A car passing on the open racing line must not stop for
                // a queue which is itself waiting for that same car.
                if(e.service==Service.Exit&&
                    r.side*side>.5f*(v.spec.fit.width+o.spec.fit.width)+1.24f&&
                    r.side*(o.d-o.current.line)>3.82f&&
                    r.PitArc(r.exit)-r.PitArc(o.s-e.station)>r.MergeHold-1.2f)continue;
                // A ghost still gives a tow but cannot close a lane or force a stop.
                if(noContact)continue;
                float other=Max(0,o.GroundSpeed);
                if(competing)
                    spaceAhead=Min(spaceAhead,gap>0?Smooth((gap-8)/(11+speed*.38f)):Smooth((-gap-7)/9));
                float direction=side>=0?-1:1;
                float pitDistance=r.Signed(r.entry-o.s);
                bool peeling=e.service==Service.Entry||
                    (e.started&&e.service==Service.Booked&&pitDistance>=0&&pitDistance<(r.ClubApron?197:135));
                if(peeling&&gap> -6.5f)holdLine=true;
                // At Fuji the pit entry is just after the final bend. Open
                // the parallel lane before the car slowing for the limiter
                // forces a second driver to brake on the racing line.
                if(r.code=="FJ"&&peeling&&!entering&&gap> -6.5f&&toPit<160&&toPit> -80){
                    float move=Smooth((165-toPit)/78)*Smooth((toPit+80)/55);
                    offset=Min(offset,(-3.85f-ahead.line)*move);
                    if(gap>6.2f&&gap<68&&side<3.1f){
                        float freeOut=gap-7.7f-speed*.27f;
                        allowed=Min(allowed,Max(2,other+Min(freeOut,Sqrt(5.91f*Max(0,freeOut)))));
                    }
                }
                // Two cars which book the same pit lap need to establish
                // the single-file order before the limiter takes over,
                // even when currently more than a car width apart.
                if(entering&&peeling&&gap>=0&&gap<25){
                    float freeIn=gap-7.25f-.191f*speed;
                    allowed=Min(allowed,Max(1,other+Clamp(freeIn*.672f,-5.64f,7.6f)));
                }
                // The car peeling off needs a complete clear width to
                // cross a parallel line. Yield early if the inside is taken.
                if(entering&&gap> -6.2f&&gap<5.1f&&r.side*side>1.35f&&!peeling){
                    allowed=Min(allowed,Max(2,other-4.31f));
                }
                if(peeling&&gap>5.31f&&gap<34&&!(e.Guided&&Abs(o.d)>o.current.width+.8f)){
                    float space=Max(0,gap-7-speed*.273f);
                    allowed=Min(allowed,Max(3,other+Min((gap-7-speed*.273f)*1.24f,Sqrt(7.2f*space))));
                }
                float width=.5f*(v.spec.fit.width+o.spec.fit.width);
                float margin=width+.666f+.36f*turn;
                float lateral=o.velocity.Dot(o.current.t.Right)-drift;
                float arrival=Clamp((gap-4.35f)/Max(3.6f,speed-other),.44f,1.36f);
                float future=side+Clamp(arrival*lateral,-5.76f,5.76f);
                // During a diagonal approach d alone overstates the gap.
                // Compare both cars in the racing line frame and in the
                // leader's tangent frame, and anticipate a merging car.
                float corridor=side-o.current.line+v.current.line;
                float forward=side-gap*Clamp(o.velocity.Dot(o.current.t.Right)/Max(3.5f,other),-.36f,.36f);
                bool converging=(turn>.23f||speed-other>4.7f)&&
                    (Abs(corridor)<width+.76f||side*corridor<0||Abs(forward)<width+.51f);
                bool sliding=Abs(o.vr)>2.12f||Abs(o.d-o.current.line)>3.67f&&Abs(o.yawRate)>.059f;
                bool merging=e.Guided||e.cooldown>0||Abs(r.Signed(o.s-r.exit))<34&&speed-other>5||
                    sliding&&speed-other>6.8f&&gap>5.5f;
                bool clear=!converging&&!merging&&Abs(side)>margin&&side*future>0&&Abs(future)>width+.51f;
                // Do not fold the outside lane across the inside car at the
                // turn-in point. Both paths aim for a continuous two-car arc.
                // A car coming off the brakes can be alongside one second
                // from now even when there is more than a car length left
                // between the bumpers. Reserve the corridor before turn-in.
                float closing=(speed-other)*Sign(gap);
                float difference=(v.longitudinalG-o.longitudinalG)*Sign(gap);
                float reach=Clamp(closing*1.29f+Max(0,difference)*4.47f,0,13.25f);
                float gapAbs=Abs(gap);
                float bendRadius=Clamp(1-(v.current.k*v.d+o.current.k*o.d)*.5f,.53f,1.38f);
                float arcGap=gapAbs*Min(1,bendRadius);
                bool door=arcGap<7.22f;
                bool arriving=arcGap<7.64f+reach&&Abs(side)>width+.14f&&
                    (turn>.172f||bendLoad>.33f||closing>5.51f);
                bool fastRear=e.Human&&gap<0&&closing>5.1f&&
                    arcGap<6.4f+closing*Lerp(1.19f,1.89f,Smooth((closing-6)/4));
                // Distinguish a car following the same curving line from
                // a car trying to enter beside us. On a diagonal even an
                // exact follower may have more than a car width of d.
                bool following=e.Human&&gap< -6.8f&&!fastRear&&Abs(corridor)<width+.183f&&
                    Abs(forward)<width&&Abs(side)<width+1.064f;
                if((door||arriving||fastRear)&&Abs(side)>1.18f&&!following){
                    // Monitor lateral closing rate in addition to the
                    // chosen lines. A full brake application while already
                    // door to door consumes the very grip needed to turn.
                    float closingSide=Clamp(-Sign(side)*lateral,-.66f,5.65f);
                    // In a hairpin the outer car can be nearly tangential
                    // while the nose of the inside car is already turning.
                    // Keep space for its projected bumper, not just doors.
                    float nose=0;
                    if(CoachLevel>=0&&arcGap<8.5f&&speed<23&&!grid&&!peeling){
                        float angle=Abs(v.Forward.Cross(o.Forward));
                        float span=.482f*Max(v.spec.model.length,o.spec.model.length);
                        nose=Min(1.21f,span*Max(0,angle-.07f+4.8f*centreK))*Smooth((8.5f-arcGap)/4.5f)
                            *Smooth((23-speed)/8)*Smooth((centreK-.034f)/.031f);
                    }
                    float pinch=Smooth((width+1.094f+.58f*closingSide+nose-Abs(side))/1.149f)
                        *Smooth((10.12f-arcGap)/4.72f);
                    if(e.Human&&!grid&&!peeling){
                        float conflict=Smooth((width+1.28f+.691f*closingSide-Abs(side))/1.36f);
                        float lookSide=Smooth((9.94f+Max(0,closing)*.97f-arcGap)/5.48f);
                        pinch=Max(pinch,conflict*lookSide);
                    }
                    if(direction>0)moveRight=Max(moveRight,pinch);
                    else moveLeft=Max(moveLeft,pinch);
                    float half=Min(track,1.93f);
                    float centre=Clamp(ahead.line,-track+half,track-half);
                    float reserve=1.66f+.27f*turn+.15f*(width-1.74f)+.95f*nose;
                    if(competing&&!grid&&!peeling&&!r.Superspeedway&&arcGap<9&&speed>16&&bendLoad>.19f){
                        // Reserve a door on the outside *before* the racing
                        // line sweeps towards the edge. Waiting for measured
                        // lateral closure is too late under heavy braking.
                        var exit=r.At(v.s+look+speed*1.03f);
                        float sweep=-direction*(exit.line-ahead.line);
                        float exitRoom=exit.width+direction*exit.line;
                        float need=Smooth((sweep-.32f)/1.53f)*Smooth((4.63f-exitRoom)/2.36f);
                        float marginAhead=need*Smooth((9-arcGap)/3.91f)*Smooth((speed-16)/16);
                        reserve+=.417f*marginAhead;
                        avoidance+=direction*.85f*marginAhead;
                    }
                    if(e.Human&&!grid&&!peeling){
                        // A player has made no promise to take half of a
                        // two-car corridor. Follow the observed line error
                        // through the next arc and supply all the clearance.
                        float observed=Clamp(o.d-o.current.line,-3.8f,3.8f);
                        float lead=Clamp(ahead.line+.91f*observed,-track,track);
                        float buffer=width+.848f+.236f*turn+.091f*Max(0,closingSide);
                        float goalSide=lead+direction*buffer;
                        float separation=direction*(goalSide-centre);
                        reserve=Max(reserve,Min(track-direction*centre,separation));
                        // A pass that would run out of tarmac at the apex
                        // must clear before turn-in, or be abandoned in time.
                        float available=track-direction*lead;
                        float aheadTime=Clamp(.748f+.121f*turn,.61f,.99f);
                        var arc=r.At(v.s+look+speed*aheadTime);
                        float later=arc.width-1.33f-direction*(arc.line+.721f*observed);
                        float squeeze=Min(available,later+.39f);
                        float pressure=Smooth((buffer+.22f-squeeze)/1.23f)*Smooth((14-arcGap)/6);
                        if(fastRear&&closing>8&&arcGap>6){
                            float settle=Smooth((17.8f+closing*.6f-arcGap)/7.7f)*Smooth((closing-8)/6);
                            avoidance+=direction*.7f*settle;
                        }
                        if(gap> -1.84f&&pressure>.01f&&!fastRear){
                            float exit=Max(3.2f,other-5.66f-1.88f*turn);
                            allowed=Min(allowed,Lerp(Max(other+6,speed+3),exit,pressure));
                        }
                    }
                    if(direction>0){
                        lo=Max(lo,centre+reserve);leftCount++;
                        leftmost=Min(leftmost,side);
                    }else{
                        hi=Min(hi,centre-reserve);rightCount++;
                        rightmost=Max(rightmost,side);
                    }
                    overlap=true;
                    if(!grid&&door)paceFactor=Min(paceFactor,1-.056f*turn);
                }
                if(gap<=0)continue;
                // Once a second car has established a parallel line, the
                // normal following gap no longer constrains its acceleration.
                // A merging or drifting car still retains its safety margin.
                bool committed=e.id==passing&&passSide*side< -width-.45f;
                float projected=side+Clamp(lateral*.47f,-2.2f,2.2f);
                if(committed&&!merging&&side*projected>0&&Abs(projected)>width+.385f
                    &&(Abs(corridor)>width+.402f||turn<.234f))clear=true;
                // Independent rear-end prevention. A closing car must
                // already have a clear route by its last braking point,
                // not merely be aiming for a lane that might open later.
                float deltaV=Max(0,speed-other);
                if(arcGap>4.26f&&deltaV>1.65f){
                    float bumper=.5f*(v.spec.model.length+o.spec.model.length);
                    float distance=arcGap-bumper;
                    float accel=Max(2.25f,Min(6.1f,G*pace.estimate*(.718f-.272f*turn)));
                    float needed=deltaV*(.233f+.5f*deltaV/accel)+1.32f;
                    if(distance<needed+2.24f){
                        float meet=Clamp(distance/deltaV,.18f,1.36f);
                        float expected=side+Clamp(lateral*meet,-3.5f,3.5f);
                        float marginNow=width+.62f+.298f*turn;
                        bool collision=Abs(expected)<marginNow||Abs(side)<marginNow||
                            side*expected<0||converging&&Abs(corridor)<width+.44f;
                        if(collision)allowed=Min(allowed,Max(0,other+Clamp(distance-needed-1,-5,1.4f)));
                    }
                }
                if(arcGap<4.28f&&!merging&&Abs(side)>width+.112f&&side*projected>0)continue;
                if(clear||gap<5.45f&&Abs(side)>width+.49f&&Abs(forward)>width+.38f&&side*future>0&&Abs(future)>width+.33f)continue;
                float room=arcGap-.5f*(o.spec.model.length+v.spec.model.length)-.87f;
                float headway=.162f+.191f*turn+.126f*(1-confidence)+patience*.018f+.061f*v.rain+.134f*caution;
                if(e.id==passing&&!merging){
                    // Only shorten the normal headway once a move has
                    // started. The independent braking test above still
                    // applies to every closing or merging pair.
                    float established=Smooth((Abs(side)-.32f)/1.29f)*(1-Smooth(turn/.51f));
                    headway*=.77f+.174f*turn-.341f*established;
                }
                float free=room-speed*headway;
                float braking=Max(2.3f,(.58f-.196f*turn)*Min(v.Grip,pace.estimate+.04f)*G);
                float closingLimit=Sqrt(2*braking*Max(0,free));
                float match=other+Min(1.22f*free,closingLimit);
                // Predict a braking car's residual velocity before turn-in.
                float service=Clamp(-o.longitudinalG,0,1);
                match-=service*turn*Min(2.15f,other*.123f);
                if(gap>5.6f||converging||Abs(side)<width+.536f||Abs(future)<width+.34f)
                    allowed=Min(allowed,Max(0,match));
            }
            if(me.done){
                // Continue through the braking zone under the same tyre
                // and steering model. Lift gradually once the next car
                // has room to cross. A finished car cannot alter a result.
                float elapsed=Max(0,me.clock-me.flagTime);
                float clear=Smooth((elapsed-3.81f)/6.48f);
                float courtesy=preference*.48f;
                offset=courtesy*(1-.58f*turn);
                paceFactor*=1-.173f*clear;
                allowed=Min(allowed,Lerp(116,r.Superspeedway?48:39,clear));
                Intent=Intention.Finish;
            }else if(field.Length>1||Order!=DriverOrder.Balance||live.Active){
                float straight=Sat(1-1.13f*bendLoad);
                var rivals=noContact?Array.Empty<Entrant>():field;
                ReadRace(dt,me,rivals,speed,turn,bendLoad,holdLine,overlap,grid,straight);
                ReferencePlan(dt,look,speed,bendLoad,grid||holdLine||overlap||passing>=0||guardTime>0||
                    me.Guided||me.done||Order==DriverOrder.Save);
                if(!grid&&!holdLine){
                    offset=FreeLine(r,ahead,v.s+look,speed,turn);
                    if(passing>=0){
                        var leader=field[passing].car;
                        float gap=r.Signed(leader.s-v.s);
                        float line=Clamp(leader.d-leader.current.line,-2.34f,2.34f);
                        delayedSide=Approach(delayedSide,line,dt*.88f);
                        float separation=.5f*(v.spec.fit.width+leader.spec.fit.width)+1.27f+.14f*turn;
                        float reach=Clamp(track-.24f,3.54f,4.37f);
                        float arc=Clamp(delayedSide+passSide*separation,-reach,reach);
                        float room=track-passSide*ahead.line;
                        if(gap>9.4f){
                            var end=r.At(v.s+speed*(1.18f+.32f*v.rain));
                            room=Min(room,end.width-1.31f-passSide*end.line);
                        }
                        float open=room-passSide*delayedSide;
                        if(gap>9&&attackTime>.32f&&!overlap&&
                             (open<2.19f||bendLoad>.936f&&gap>13.27f)){
                            ReleasePass(.96f,true);
                        }else{
                            offset=arc;
                            float closing=v.GroundSpeed-leader.GroundSpeed;
                            accelerating=gap>=-6.83f&&passSide*(v.d-leader.d)>2.29f&&closing>-.65f;
                        }
                    }else if(guardTime>0){
                        float bias=Smooth(guardTime/.94f)*(1-.81f*turn);
                        offset=Lerp(offset,guardRoad,bias);
                    }
                    if(!overlap&&(live.lane!=0||live.slipstream))
                        FollowCall(me,rivals,track,ahead.line,speed,bendLoad,ref offset);
                    offset=Clamp(offset,-track-ahead.line,track-ahead.line);
                }
                paceFactor*=PlanFactor(turn,bendLoad,speed,grid)*notesFactor;
                if(CoachLevel>=0&&!grid&&!me.Guided){
                    // Earlier braking and a more gradual throttle pick-up
                    // leave a real exit-speed opportunity for the next car.
                    // Avoid imposing a straight-line top-speed handicap.
                    float cautionLevel=Min(.96f,(1-experience)*(.61f+.39f*(1-confidence))*(1-.65f*attack)+raceReserve);
                    float arc=Smooth((turn-.195f)/.443f);
                    paceFactor*=1-.101f*cautionLevel*arc;
                    // Compare cornering load with the grip still available
                    // on wet or worn tyres before feeding the power back in.
                    float load=Abs(v.lateralG);
                    if(raceReserve>0)load/=Clamp(pace.estimate,.69f,1);
                    float use=Smooth((load-.21f)/.415f);
                    exitReserve=Max(use*cautionLevel,exitReserve-dt*(.48f-.39f*raceReserve));
                }else exitReserve=0;
            }
            if(overlap){
                // A two-car corridor leaves less than one vehicle width
                // when occupied by a third car. Keep the middle lane off
                // the edge of the track and separate the outside lanes.
                bool left=leftCount>0,right=rightCount>0;
                avoidance=Clamp(avoidance+moveRight-moveLeft,-1.28f,1.28f);
                edgeReserve=Max(moveRight,moveLeft);
                if(left&&right||leftCount>=2&&leftmost< -3.3f||rightCount>=2&&rightmost>3.3f){
                    float span=Min(2.769f,track);
                    float centre=Clamp(ahead.line,-track+span,track-span);
                    if(left&&right){lo=hi=centre;}
                    else if(right)hi=Min(hi,centre-span);
                    else lo=Max(lo,centre+span);
                }
                if(hi<lo)offset=(lo+hi)*.5f-ahead.line;
                else offset=Clamp(ahead.line+offset,lo,hi)-ahead.line;
            }
            if(field.Length>1&&!holdLine)
                ExitPath(ref offset,ref paceFactor,speed,turn,bendLoad,look,overlap,grid);
            if(me.InspectionSeconds>0)paceFactor*=1-(.034f+.008f*me.InspectionSeconds)*turn;
            if(!grid){
                float takingLine=Smooth((Abs(lane)+.33f*Abs(offset-lane))*.513f);
                if(field.Length==1&&!competing)paceFactor*=1-takingLine*(.048f+turn*.075f+.017f*v.rain);
                else paceFactor*=1-takingLine*(turn*.053f+.014f*turn*v.rain);
                if(accelerating)paceFactor*=1+.008f*(1-turn);
            }
            if(competing)
                PlanArc(dt,spaceAhead,grid||holdLine||overlap||passing>=0||guardTime>0||me.cooldown>0);
            return Control(dt,offset,allowed,paceFactor,competing,entering,overlap,me.cooldown>0);
        }
        public Command Drive(float dt,float offset=0,float speedLimit=100,float speedFactor=1)
            =>Control(dt,offset,speedLimit,speedFactor,false,false,false,false);
        Command Control(float dt,float offset,float speedLimit,float speedFactor,bool competing,
            bool pit,bool overlap,bool returning)
        {
            var v=car;var r=v.road;var a=v.current;
            updateGrip-=dt;
            if(updateGrip<=0){
                updateGrip=.48f;
                if(Abs(Pace.Estimate(v)-pace.estimate)>.019f)pace.Build(v,skill);
            }
            float speed=Max(0,v.vf);
            goal=offset;
            float effort=1-.36f*Smooth((speed-24)*.048f);
            bool racingLine=passing>=0||Intent==Intention.LeaveRoom||guardTime>0||Abs(lane)>.49f;
            float rate=(1.84f+skill*.479f)*effort*(passing>=0?1.375f-.296f*v.rain:1);
            float acceleration=effort*(4.1f+1.18f*skill);
            if(competing&&passing>=0)acceleration*=1+.178f*(1-v.rain);
            float arrival=Min(rate,Sqrt(Max(0,1.76f*acceleration*Abs(offset-lane))));
            velocity=Approach(velocity,Clamp((offset-lane)*2.56f,-arrival,arrival),dt*acceleration);
            lane+=dt*velocity;
            float angleErr=WrapAngle(a.t.Angle-v.yaw);
            if(Abs(angleErr)>1.92f)recover=true;
            if(Abs(angleErr)<.42f)recover=false;
            lookahead=r.Superspeedway?Clamp(5.3f+speed*.292f,8,27):Clamp(4.8f+speed*.473f,7f,32f);
            // Heat-soaked intermediates and wets on a drying track have
            // much less lateral authority. Aim further ahead to arrest a
            // pendulum before the next change in curvature.
            float hotRain=Compound.All[(int)v.tyre].rain&&!r.Superspeedway?
                Smooth((v.Temp-78)/24)*Smooth((.51f-v.rain)/.4f):0;
            lookahead+=hotRain*Min(9.5f,speed*.195f);
            float pred=v.s+lookahead;
            var b=r.At(pred);
            float arc=competing?arcWeight:0;
            if(arc>0){
                a.line=ArcLine(r,v.s,a.line,arc);
                b.line=ArcLine(r,pred,b.line,arc);
            }
            float reserve=CoachLevel<0?0:arc*Smooth((speed-15)/20)*(.43f+.33f*v.rain);
            float target=Clamp(b.line+lane,-b.width+1.32f+reserve,b.width-1.32f-reserve);
            if(competing&&RequestPass&&passing>=0&&!overlap&&speed>15&&
                passSide*velocity>0&&passSide*(offset-lane)>0){
                // Aim at where the moving lane will be when the front axle
                // reaches the look-ahead point. Waiting for the lane centre
                // to settle first loses the speed advantage behind a rival.
                float straight=1-Smooth((TurnDemand-.125f)/.243f);
                float movement=Min(Abs(offset-lane),Min(1.03f,.58f*Abs(velocity)));
                float advance=straight*movement*(1-.55f*v.rain);
                target=Clamp(target+passSide*advance,-b.width+1.32f,b.width-1.32f);
            }
            // At the bottom of a compression the transiently loaded front
            // axle can pull the car across the inside kerb. Give the apex
            // more clearance in proportion to the grade change ahead.
            if(!r.Superspeedway&&b.grade>.053f&&Abs(b.line)>.27f*b.width){
                float rise=Smooth((b.grade-.053f)/.081f)*Smooth((speed-20)/16);
                float limit=b.width-1.32f-1.39f*rise;
                target=Clamp(target,-limit,limit);
            }
            if(!r.Superspeedway&&v.flood>.32f)target*=1-.049f*v.flood;
            if(avoidance!=0){
                target=Clamp(target+avoidance*1.36f,-b.width+1.16f,b.width-1.16f);
            }
            V2 aim=b.Point(target)-v.position;
            V2 f=v.Forward;
            float cross=f.Cross(aim);
            float turn=Atan2(cross,Max(1,aim.Dot(f)));
            float beta=Atan2(v.vr,Max(4,speed));
            float pursuit=2*Sin(turn-beta*.67f)/Max(2.1f,aim.Length);
            float steer=Atan(pursuit*v.spec.model.wheelbase);
            float preview=r.At(v.s+speed*.18f).lineK;
            if(arc>0)
                preview=Lerp(preview,ArcCurve(r,v.s+speed*.18f,arc),Smooth(arc/.38f));
            float yawTarget=preview*speed;
            float feed=Clamp(yawTarget*speed/(G*v.Grip),-1,1);
            if(r.Superspeedway){
                // At the geometric balance speed no lateral tyre force
                // is needed. A flat-road feed-forward controller pulls
                // the driver onto the apron, especially under downforce.
                float accel=yawTarget*speed;
                float aeroNormal=.6125f*speed*speed*v.spec.clA/v.Mass;
                float bank=b.Crossfall(target);
                feed=Clamp((accel-G*bank)/(Max(G*.6f,G+aeroNormal+accel*bank)*v.Grip),-1,1);
                float entering=Smooth((Abs(b.k)-Abs(a.k))/.00124f)*Smooth((speed-30)/31);
                float beyond=Clamp((b.lineK*speed*speed-G*bank)/
                   Max(3,(G+aeroNormal+b.lineK*speed*speed*bank)*v.Grip),-1,1);
                feed=Lerp(feed,beyond,entering*.86f)*(.48f+.546f*entering+.16f*v.rain);
            }
            // Anticipate lateral compliance in the front tyres. Reduce the
            // correction in power oversteer so the rear has time to settle.
            steer+=feed*(v.spec.model.drive==SimGT.Drive.FF?.033f:.023f)+.057f*(yawTarget-v.yawRate);
            float carry=r.Superspeedway?Smooth((speed-35)/34)*Smooth((Abs(b.bank)-.28f)/.24f):0;
            float driftOut=Smooth((-Sign(preview)*(v.d-a.line-lane)-.36f)/1.28f);
            float pushing=Smooth((Abs(v.wheels[0].alpha+v.wheels[1].alpha)
                -Abs(v.wheels[2].alpha+v.wheels[3].alpha)+.006f)/.028f);
            // Treat sideslip as power oversteer only while yaw is
            // actually growing. On wet, constant-radius turns the whole
            // car drifts out with nearly equal axle slip: countersteering
            // in that state pushes it farther across the verge.
            float windup=Smooth((Abs(v.yawRate)-Abs(yawTarget)-.021f)/.174f);
            float washed=Smooth((Abs(v.d-a.line-lane)-.36f)/1.54f)*Smooth((speed-14)/17);
            float skating=Max(.62f*driftOut*pushing,washed*(1-windup));
            steer+=Clamp(beta,-.3f,.3f)*(.36f-.151f*carry-.221f*skating*v.rain*(1-carry));
            // With a spent driven axle, steering back to the ideal line as
            // soon as the nose points at it starts a second slide. Watch the
            // rear contact velocity and unwind the lock as yaw comes back.
            var tyres=v.wheels;
            float rear=.5f*(tyres[2].wear+tyres[3].wear);
            float front=.5f*(tyres[0].wear+tyres[1].wear);
            float loose=Smooth((rear-.47f)/.27f)*Smooth((rear-front-.041f)/.25f);
            float slip=Atan2(v.vr-v.yawRate*v.spec.rear,Max(5,speed));
            float load=Smooth((speed-8)/18);
            float fragile=load*Max(loose,v.rain*(1-v.spec.split)*Smooth((speed-18)/14)*.58f);
            steer+=fragile*(.456f*Clamp(slip,-.25f,.25f)+.048f*(yawTarget-v.yawRate));
            if(!r.Superspeedway&&(v.rain>.28f||hotRain>0)&&speed>12){
                float before=r.At(v.s-5).line,after=r.At(v.s+5).line;
                float delta=arc>0?ArcLine(r,v.s+5,after,arc)-ArcLine(r,v.s-5,before,arc):after-before;
                float headingError=angleErr+Atan2(delta,10*Max(.6f,1-a.line*a.k))-beta;
                float settle=Smooth((Abs(v.d-a.line-lane)-.17f)/1.46f);
                float gain=Max(v.rain,hotRain)*Smooth((speed-12)/16)*(.038f+.097f*settle);
                steer+=gain*Clamp(headingError,-.116f,.116f);
            }
            float protect=0;
            if(speed>5){
                // Check the path of the velocity vector, not just the
                // yaw of the body. The tyre contact can still be moving
                // outwards after opposite steering has begun.
                float sideRate=v.velocity.Dot(a.t.Right);
                float aheadTime=Clamp(.48f+speed*.0045f+.132f*v.rain,.51f,.86f);
                float travel=v.d+sideRate*aheadTime;
                // After a rapid switchback the velocity vector may still
                // point at the outside verge even when the steering wheel
                // is almost centred. Budget space to dissipate lateral
                // velocity in addition to the initial reaction interval.
                float rapid=Smooth((Abs(sideRate)-3.27f)/2.45f);
                if(rapid>0&&!r.Superspeedway){
                    float brakeSpace=Sq(sideRate)/(2*Max(3.15f,pace.estimate*G*.55f));
                    float predicted=Sign(sideRate)*(v.d+.413f*sideRate)+brakeSpace;
                    float approaching=Smooth((predicted-b.width+2.09f)/2.35f);
                    float missed=Smooth((Sign(sideRate)*(travel-b.line-lane)-.36f)/1.58f);
                    float unwind=rapid*approaching*missed;
                    steer-=Sign(sideRate)*unwind*(.0114f+.009f*v.rain);
                    protect=.74f*unwind;
                }
                float dir=Sign(travel);
                float miss=dir*(travel-b.line-lane);
                float late=Smooth((miss-.21f)/2.6f);
                float risk=Smooth((Abs(travel)-b.width+2.45f)/1.93f);
                float outward=Smooth((dir*sideRate+.83f)/2.71f);
                if(racingLine||v.rain>.19f||rapid>.16f||attack>0&&late>.16f)
                    protect=Max(protect,risk*outward*(.26f+.74f*late)*load);
                steer-=dir*protect*(.0076f+.0031f*v.rain)*(r.Superspeedway?.61f:1);
            }
            if(avoidance!=0){
                float room=a.width-1.23f-Sign(avoidance)*v.d;
                steer+=avoidance*Sat(room/1.41f)*(.0043f+.008f*(1-load));
            }
            if(recover)steer=Clamp(angleErr,-.6f,.6f);
            deltaSteer=steer/(34*Rad);
            float precision=competing&&!pit&&!overlap&&!returning&&!recover&&!r.Superspeedway?
                attack*(1-v.rain*.76f)*(1-Smooth((Abs(lane)-.41f)/.97f)):0;
            precision*=1-.45f*Smooth((v.spec.hp/v.Mass-.196f)/.179f);
            float cramped=Smooth((Abs(b.line)-b.width+3.52f)/2.27f);
            float delay=precision*Max(1.39f,speed*.072f)*(1-.87f*cramped);
            float next=pace.At(v.s+Max(3.5f,speed*.175f)-delay);
            float future=pace.At(v.s+Max(7.5f,speed*.42f)-delay);
            // Use corner entry, precision and exit timing to separate drivers.
            // Unwind the corner reserve as the steering and yaw settle, while
            // preserving the backwards-planned stopping distance into a turn.
            float open=0;
            if(competing&&!pit&&!returning&&!recover&&Order!=DriverOrder.Save&&
                v.outside==0&&v.airborne<=0&&speed>8&&Abs(angleErr)<.31f){
                float lateralUse=Max(Abs(v.lateralG),Abs(preview*speed*speed)/G);
                open=1-Smooth((lateralUse-.292f+.041f*v.flood)/.132f);
                open*=1-Smooth((Abs(beta)-.029f)/.025f);
                open*=1-Smooth((protect-.021f)/.158f);
                open*=1-Smooth((edgeReserve-.014f)/.131f);
                open*=1-Smooth((Abs(v.d)-a.width+1.52f)/.61f);
                open*=Smooth((speedLimit-speed-.64f)/2.51f);
                open*=Smooth((future-speed-.07f)/.93f);
                if(!r.Superspeedway)open*=1-Smooth((Abs(velocity)-1.33f)/.79f)*v.rain;
                // Avoid compounding personality, skill and wet margins on
                // a straight when the speed plan already covers braking.
                float settled=1-Smooth((Abs(lane)-.54f)/1.23f);
                float straight=settled*open*Smooth((future-speed)/3.77f);
                speedFactor=Lerp(speedFactor,Max(speedFactor,1),straight);
            }
            float preferred=next*speedFactor*(v.spec.model.drive==SimGT.Drive.MR?.973f:1f);
            float pickup=Max(Max(tyres[0].grit,tyres[1].grit),Max(tyres[2].grit,tyres[3].grit));
            preferred*=1-.114f*pickup-.078f*hotRain*Smooth((speed-18)/14);
            // Leave a reserve for yaw correction on a wet exit. Compare
            // the planned lane to the measured path; a deliberate move
            // away from the centre of the racing line isn't a loss of grip.
            float actualError=Abs(v.d-a.line-lane);
            if(!r.Superspeedway){
                float shift=Smooth((Abs(lane)-.68f)/1.78f);
                float outward=Sign(lane)*v.velocity.Dot(a.t.Right);
                float room=a.width-Sign(lane)*v.d;
                float exitRisk=shift*Smooth((2.24f+Max(0,outward)*.65f-room)/1.96f);
                preferred*=1-.128f*exitRisk*load;
            }
            float powerRisk=Smooth((v.spec.hp/v.Mass-.127f)/.253f);
            float damp=Sat(.62f*v.rain+.38f*v.flood);
            float wetPower=powerRisk*damp;
            // A modified high-power car can close a much bigger speed
            // deficit on a short straight. Slow the initial torque ramp
            // if residual lateral velocity or pooling is still high.
            float sideSpeed=Max(0,Abs(v.vr)-Abs(v.yawRate)*.74f);
            float slideLoad=Smooth((sideSpeed-.646f)/1.079f)*wetPower*load;
            if(!r.Superspeedway&&slideLoad>0)
                preferred=Min(preferred,speed+Lerp(9,-.32f,slideLoad));
            float slopeAllowance=r.Superspeedway?.085f:1;
            float outside=Max(0,-Sign(preview)*(v.d-a.line-lane));
            float pressure=Smooth((outside-.185f)/1.81f)*load*slopeAllowance;
            float capacity=G+.51f*speed*speed*v.spec.clA/v.Mass;
            float lateral=Abs(preview*speed*speed-G*b.bank)/Max(G*.66f,capacity+speed*speed*preview*b.bank);
            float demand=Sat(lateral/Max(.36f,pace.estimate));
            preferred*=1-pressure*Max(wetPower,.36f*damp)*(.056f+.066f*demand);
            preferred*=1-.149f*Smooth((actualError-1.95f)/2.43f);
            float edge=Abs(v.d)/Max(1,a.width);
            if(edge>.865f)preferred*=1-.278f*Smooth((edge-.865f)/.245f);
            if(Abs(beta)>.072f)preferred*=1-.132f*Smooth((Abs(beta)-.072f)/.082f);
            if(loose>0){
                float sliding=Smooth((Abs(slip)-.059f)/.061f);
                preferred=Min(preferred,Lerp(100,Max(18,speed-1.8f),loose*sliding*load));
            }
            if(protect>.12f){
                float trim=Lerp(1,-.21f,protect);
                preferred=Min(preferred,speed+trim*3.24f+(1-protect)*10);
            }
            if(Abs(angleErr)>.52f)preferred=Min(preferred,10);
            if(recover)preferred=4;
            desired=Min(speedLimit,preferred);
            float error=desired-speed;
            float anticipate=Clamp((next-future)/.24f,0,12);
            errorSum=Clamp(errorSum+error*dt,-2f,1.15f);
            float brakeDemand=Clamp((anticipate/10f-.05f)+(-error*.31f)-errorSum*.068f,0,1);
            float corner=Sat(Abs(preview)*Sq(speed)/Max(1,G*v.Grip));
            if(r.Superspeedway)corner=demand;
            float pickupRoom=precision*Smooth((future-next+.04f)/1.97f)*(1-pressure);
            float cap=Clamp(1.25f-corner*(.99f-.245f*pickupRoom),.25f,1);
            if(wetPower>.01f&&speed>8){
                // A wet front axle running out of lateral capacity cannot
                // tighten a line under full acceleration. Use measured
                // G and curvature to cap the available longitudinal budget.
                float used=Max(demand,Sat(Abs(v.lateralG)/Max(.41f,pace.estimate)));
                float remaining=Sqrt(Max(.04f,1-used*used));
                float traction=Clamp(.156f+.646f*remaining-.092f*pressure,.16f,1);
                cap=Min(cap,Lerp(1,traction,wetPower));
                cap*=1-.47f*wetPower*pressure;
            }
            cap*=1-.946f*Smooth(protect/.89f);
            if(!r.Superspeedway)cap*=1-.66f*slideLoad;
            cap*=1-.43f*edgeReserve;
            if(edgeReserve>.1f&&Abs(beta)<.11f&&speedLimit>speed-4)
                brakeDemand=Min(brakeDemand,1-.386f*edgeReserve);
            if(racingLine){
                float motion=Smooth((Abs(velocity)-.45f)/1.21f);
                float active=Smooth((speed-15)/18)*motion;
                cap*=1-active*v.rain*(.266f+.346f*Smooth((demand-.21f)/.58f));
            }
            if(Order==DriverOrder.Save&&!live.overtake){
                float horizon=pace.At(v.s+Max(12,speed*(1.17f+.29f*stintTraining)));
                float lift=Smooth((speed-horizon+.57f)/4.5f);
                cap*=.768f*(1-.946f*lift);
                if(lift>.63f&&Intent==Intention.Conserve)Intent=Intention.Lift;
            }
            cap*=1-.267f*pickup;
            if(exitReserve>0)cap*=1-.61f*exitReserve;
            float driveDemand=Sat(.24f+error*.33f+errorSum*.12f-anticipate*.29f);
            driveDemand*=1-loose*load*Smooth((Abs(slip)-.031f)/.079f)*.935f;
            // Avoid keeping the throttle pinned in an uphill fishtail. A
            // fast RWD car needs to rebuild lateral force before the tyres
            // can put power down, especially on wet paint.
            float rearSlide=Smooth((Abs(slip)-.047f+.016f*v.rain)/.067f);
            float tractionUse=Smooth((Max(tyres[2].utilisation,tyres[3].utilisation)-.58f)/.68f);
            float torqueShare=1-v.spec.split;
            driveDemand*=1-rearSlide*load*torqueShare*(.51f+.27f*v.rain+.144f*tractionUse);
            if(competing){
                // Rain alone is not a reason to lift. Keep the same tyre,
                // transmission and TC model; release reserve only when all
                // four wheels have settled and the lane ahead is clear.
                float available=open*(1-Smooth((pickup-.017f)/.121f))*(1-rearSlide)*
                    (1-Smooth((slideLoad-.023f)/.168f))*(1-Smooth((hotRain-.26f)/.53f));
                available*=Smooth((error-.11f)/1.11f);
                cap=Lerp(cap,1,available);
                if(raceReserve>0&&exitReserve>0)
                    cap=Min(cap,1-Min(.81f,exitReserve*raceReserve*(3.45f+.62f*v.rain)));
                driveDemand=Lerp(driveDemand,1,available);
                brakeDemand*=1-available;
                if(r.Superspeedway&&Order!=DriverOrder.Save){
                    float banked=Smooth((Abs(a.bank)-.188f)/.264f)*Smooth((speed-31)/20);
                    cap*=1-.185f*Sq(1-confidence)*banked;
                }
                bool constrained=speedLimit<preferred&&speedLimit<speed+3.1f;
                bool grip=protect>.18f||rearSlide>.16f||Abs(beta)>.065f||slideLoad>.11f||
                    v.outside>0||v.airborne>0||pickup>.13f;
                Constraint=returning||recover?RaceConstraint.Recovery:
                    pit?RaceConstraint.Pit:
                    overlap||edgeReserve>.09f?RaceConstraint.Alongside:
                    constrained?RaceConstraint.Following:
                    grip?RaceConstraint.Grip:
                    Order==DriverOrder.Save?RaceConstraint.Saving:
                    brakeDemand>.047f||error<1.4f&&anticipate>.55f?RaceConstraint.Braking:
                    cap<.98f?RaceConstraint.Grip:RaceConstraint.Clear;
            }
            if(rearSlide>.15f&&v.rain>.2f&&brakeDemand<.23f)brakeDemand*=1-.73f*rearSlide;
            if(protect>.29f&&speedLimit>speed-3&&future>.82f*speed)
                brakeDemand=Min(brakeDemand,1-.54f*protect);
            if(competing&&!pit&&!returning&&!recover&&live.Active){
                // Retain collision avoidance, tyre limits and emergency braking.
                // Either pedal acts through the normal command smoothing.
                if(live.brake>.02f){
                    brakeDemand=Max(brakeDemand,live.brake);
                    driveDemand=0;
                }else if(live.throttle>.02f&&!overlap&&speedLimit>speed+.6f&&brakeDemand<.33f){
                    brakeDemand*=1-.81f*live.throttle;
                    driveDemand=Max(driveDemand,live.throttle);
                }
            }
            if(brakeDemand>.08f)driveDemand=0;
            if(Abs(beta)>.15f)driveDemand*=.22f;
            // A driver who takes time to get back on the power must still lift
            // as promptly as everyone else when grip or available space falls.
            float targetGas=Min(cap,driveDemand);
            gas=Approach(gas,targetGas,dt*(driveDemand<gas?18:targetGas<gas?6:pedalRise));
            brake=Approach(brake,brakeDemand,dt*14f);
            return new Command{throttle=gas,brake=brake,steer=Clamp(deltaSteer,-1,1),autoDriver=true,analog=true};
        }
    }
}
