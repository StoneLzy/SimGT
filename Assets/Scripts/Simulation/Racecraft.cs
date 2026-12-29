using System;
using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // A radio call changes the driver's risk budget. Grip, engine output,
    // pit speed, brake torque and the collision solver never depend on it.
    public enum DriverOrder { Balance, Push, Attack, Defend, Save, Hard }
    public enum RaceConstraint { Clear, Braking, Following, Alongside, Grip, Pit, Recovery, Saving }
    public enum Intention
    {
        Launch, Pace, Tow, Prepare, PassLeft, PassRight, SideBySide,
        CoverLeft, CoverRight, LeaveRoom, BackOut, Conserve, Lift, Pit,
        NoGap, Wet, BrakeZone, Return, Finish
    }
    public sealed partial class Driver
    {
        public RaceConstraint Constraint{get;private set;}
        internal void PitConstraint()=>Constraint=RaceConstraint.Pit;
        internal int RequestedSide;
        public DriverOrder Order {get;private set;}
        public Intention Intent {get;private set;}
        public int Target {get;private set;}=-1;
        public float Gap {get;private set;}
        public float OrderTime {get;private set;}
        public float OffsetGoal=>goal;
        public float TurnDemand{get;private set;}
        public int Attempts{get;private set;}
        public int Covers{get;private set;}
        public int Yields{get;private set;}
        float attackTime,lookClock,retry,guardTime,guardLock,clearTime;
        float guardSide,guardRoad,delayedSide,sideInvestment,closeTime;
        int tail=-1,focus=-1;
        float boldness,apexPhase,widthBias,preference,exitReserve;
        bool paired,accelerating;
        void Profile(int identity)
        {
            // Reproducible driving styles follow the driver across events.
            // Early turn-in, wide exits, passing appetite and tyre care need
            // not rank in the same order as qualifying pace.
            int key=identity%12;
            boldness=key switch{1=>.32f,2=>.72f,3=>.47f,4=>.81f,5=>.64f,6=>.94f,7=>.57f,8=>.39f,9=>.84f,10=>.58f,11=>.27f,_=>.76f};
            apexPhase=key switch{1=>-.79f,2=>.73f,3=>-.32f,4=>.18f,5=>-.64f,6=>.95f,7=>-.02f,8=>-.52f,9=>.62f,10=>.27f,11=>-.71f,_=>0f};
            widthBias=key switch{1=>-.36f,2=>.24f,3=>-.83f,4=>-.07f,5=>-.62f,6=>.47f,7=>-.19f,8=>.55f,9=>-.31f,10=>.49f,11=>-.75f,_=>0f};
            preference=key switch{1=>.56f,2=>-.23f,3=>.81f,4=>-.52f,5=>.11f,6=>.72f,7=>-.74f,8=>.13f,9=>-.43f,10=>.48f,11=>-.26f,_=>0f};
            lookClock=.013f*key;
        }
        void ClearChoices()
        {
            retry=guardTime=clearTime=attackTime=closeTime=sideInvestment=0;
            exitReserve=0;paired=accelerating=false;Target=tail=focus=-1;guardLock=0;lookClock=0;
            Constraint=RaceConstraint.Clear;arcWeight=0;
        }
        public void FinishRun(){
            Order=DriverOrder.Balance;live=default;
            Intent=Intention.Finish;
            ClearChoices();passing=-1;avoidance=edgeReserve=0;
        }
        public void Radio(DriverOrder order)
        {
            Order=order;OrderTime=0;lookClock=0;
            if(order==DriverOrder.Attack)retry=0;
            if(order!=DriverOrder.Defend&&guardTime>0)guardTime=Min(guardTime,.9f);
        }
        float FreeLine(Road road,in Sample aim,float station,float speed,float turn)
        {
            // Follow a family of lines on open track. A phase shift along
            // the route produces earlier and later apexes. Spend the
            // clearance on the wet side only when there is asphalt left.
            if(road.Superspeedway){
                float baseLine=preference*1.85f-.53f*aim.line+notesOffset;
                return baseLine*Lerp(1,.48f,car.rain*Smooth((speed-36)/25));
            }
            float attitude=Abs(aim.line)/Max(1,aim.width);
            float width=widthBias*aim.line*.183f;
            float phase=road.At(station+apexPhase*Clamp(3.7f+speed*.081f,4,7.7f)).line-aim.line;
            float side=preference*(.61f+car.rain*.62f)*(1-.72f*turn);
            float shift=(phase*.69f+width+side+notesOffset)*(1-.69f*attack);
            float clearance=Max(.1f,aim.width-1.54f-Abs(aim.line));
            shift*=1-.41f*Smooth((turn-.34f)/.54f)-.21f*car.flood;
            if(shift*aim.line>0)shift*=Sat(clearance/.9f);
            if(car.rain>.26f&&attitude>.36f)
                shift-=Sign(aim.line)*car.rain*(.14f+.43f*Abs(preference))*(1-.71f*turn);
            return Clamp(shift,-1.49f,1.49f)*(1-.42f*arcWeight);
        }
        float PlanFactor(float turn,float demand,float speed,bool launch)
        {
            float risk=Smooth((demand-.53f)/.36f);
            bool save=Order==DriverOrder.Save;
            // Hard deliberately consumes braking and lateral margin, especially
            // on a less experienced driver. Grip and engine output stay physical.
            bool hard=Order==DriverOrder.Hard;
            float aggression=hard?.052f:Order==DriverOrder.Push?.029f:RequestPass?.016f:
                Order==DriverOrder.Defend?.009f:0;
            if(save&&!live.overtake)return .898f+.043f*turn;
            if(launch)return 1;
            float reserve=car.flood*Smooth((car.spec.hp/car.Mass-.259f)/.212f)*Smooth((speed-18)/19);
            float wetMargin=reserve*Smooth((demand-.134f)/.262f);
            return 1+aggression*(1-(hard?.48f+.10f*experience:.79f)*risk)*(1-.66f*car.rain)-.008f*(1-boldness)*turn-.076f*wetMargin;
        }

        // Reserve a way off the chosen line. A driver moving three metres
        // outside an apex must begin unwinding that offset *before* the
        // natural exit line heads for the edge. A late correction needs
        // steering during maximum lateral load, and on wet asphalt fails.
        void ExitPath(ref float goal,ref float factor,float speed,float turn,float load,
            float look,bool together,bool grid)
        {
            var v=car;var r=v.road;
            if(grid||r.Superspeedway||speed<5)return;
            float effort=Smooth((Max(Abs(goal),Abs(lane))-.5f)/2.19f);
            if(effort<=0)return;
            float maxLeft=8,maxRight=8;
            float delivery=1.41f-.25f*v.rain;
            for(int j=0;j<6;j++){
                float time=.416f*j;
                int idx=r.Index((int)Floor(v.s+look+speed*time+.5f));
                ref var q=ref r.nodes[idx];
                float allowance=q.width-1.49f-.284f*v.rain-.184f*turn+Max(0,time-.476f)*delivery;
                maxLeft=Min(maxLeft,allowance+q.line);
                maxRight=Min(maxRight,allowance-q.line);
            }
            float cap=Clamp(goal,-Max(.15f,maxLeft),Max(.15f,maxRight));
            if(!together)goal=cap;
            float closing=Max(0,Max(lane-maxRight,-lane-maxLeft));
            float corner=Smooth((Max(turn,load*.82f)-.19f)/.55f);
            float cost=corner*(.052f+.072f*v.rain)+Smooth(closing/1.25f)*(.064f+.031f*v.rain);
            // Standing water changes the brake allowance as well as the
            // corner speed. Carry two cars into a braking zone only when
            // the wider line still has grip left for direction changes.
            if(v.flood>.22f&&speed>24){
                float target=pace.At(v.s+speed*2.36f);
                float deceleration=Smooth((speed-target-2)/11);
                cost+=.117f*deceleration*Smooth((v.flood-.22f)/.77f)*Smooth((speed-24)/11);
            }
            factor*=1-effort*cost;
        }

        // Estimate the most useful side at the braking point. Inner lines
        // have priority only if they stay open. In a switchback a clean
        // outside exit can serve the next entry better.
        float LaneScore(Entrant me,Entrant foe,Entrant[] field,float sign,
            float gap,float turn,float horizon,float desiredSide)
        {
            var v=car;var r=v.road;var rival=foe.car;
            float width=.5f*(v.spec.fit.width+rival.spec.fit.width);
            float clearance=width+.83f+.193f*turn;
            float lead=Clamp(rival.d-rival.current.line,-2.75f,2.75f);
            float cost=0;
            float lateral=sign*(v.d-rival.d);
            if(lateral< -1.5f&&gap<12.3f)return -99;
            float preference=sign==desiredSide?.75f:0;
            for(int k=0;k<=4;k++){
                float t=k*.25f;
                float ds=gap+t*horizon;
                var node=r.At(v.s+ds);
                float room=Max(1,node.width-1.345f);
                float predicted=Clamp(node.line+lead*(1-.42f*t),-room,room);
                float space=room-sign*predicted;
                float shortage=clearance-space;
                if(k<2&&shortage>.43f)return -99;
                if(k>0&&shortage>.97f&&gap>11)return -99;
                cost+=Max(0,shortage)*.863f;
                if(k==3&&sign*node.lineK>0)preference+=.24f;
            }
            foreach(var q in field){
                if(q==me||q==foe||q.done||q.Guided||q.cooldown>0)continue;
                var o=q.car;
                float delta=r.Signed(o.s-v.s);
                if(delta< -29||delta>gap+18)continue;
                float closing=o.GroundSpeed-v.GroundSpeed;
                if(delta< -9&&delta+Max(0,closing)*1.3f< -9)continue;
                float d=sign*(o.d-o.current.line-lead);
                float local=sign*(o.d-rival.d);
                if(delta>gap+7&&closing> -1)continue;
                if(Max(d,local)>.45f&&Min(d,local)<clearance+width+.84f)return -99;
                if(Abs(o.d-v.d)<2.06f&&delta>0&&delta+2<gap)return -99;
            }
            return 3.05f+preference+.52f*Clamp(lateral,-2,2)-cost;
        }
        void ReleasePass(float delay,bool yield)
        {
            if(yield){Yields++;Intent=Intention.BackOut;}
            passing=-1;paired=false;retry=delay;attackTime=clearTime=sideInvestment=0;
        }
        void ReadRace(float dt,Entrant me,Entrant[] field,float speed,float turn,float demand,
            bool blocked,bool overlap,bool grid,float straight)
        {
            OrderTime+=dt;lookClock-=dt;retry=Max(0,retry-dt);
            guardTime=Max(0,guardTime-dt);guardLock=Max(0,guardLock-dt);
            TurnDemand=demand;
            var v=car;var r=v.road;
            if(blocked||grid||me.cooldown>0||recover){
                if(passing>=0)ReleasePass(.66f,false);
                guardTime=0;Target=-1;focus=-1;
                Intent=grid?Intention.Launch:me.cooldown>0?Intention.Return:Intention.Pit;
                return;
            }
            if(passing>=0){
                attackTime+=dt;
                var q=field[passing];
                var leader=q.car;
                float gap=r.Signed(leader.s-v.s);
                Gap=gap;Target=passing;
                float separation=passSide*(v.d-leader.d);
                if(gap<5.8f&&separation>1.33f)paired=true;
                if(separation>2.24f)sideInvestment+=dt;
                if(gap< -6.85f)clearTime+=dt;else clearTime=0;
                if(q.done||q.Guided||clearTime>.29f||gap< -11){
                    ReleasePass(.47f,false);Intent=Intention.Pace;return;
                }
                float closure=v.GroundSpeed-leader.GroundSpeed;
                bool boxed=gap>7.1f&&(attackTime>6.42f&&closure<.64f||sideInvestment>4.24f&&closure<.12f);
                bool missed=gap>50||gap>17&&closure< -3.63f&&attackTime>1.85f;
                // Give up a distant pass before a wet bend uses up the
                // lateral reserve needed to return to the braking line.
                bool noExit=(v.rain>.53f||v.flood>.36f)&&gap>14.7f&&!paired&&speed>29&&
                    demand>.207f&&passSide*Sign(v.current.k)<0&&passSide*lane>1.14f&&
                    closure<Max(1.22f,(gap-8)*.246f);
                if(!overlap&&gap>7&&(Order==DriverOrder.Save||boxed||missed||noExit||
                    demand>1.05f&&gap>14&&attackTime<1.29f)){
                    ReleasePass(.98f+(1-experience)*1.32f+(1-boldness)*1.19f,true);return;
                }
                Intent=paired?Intention.SideBySide:passSide<0?Intention.PassLeft:Intention.PassRight;
                return;
            }
            if(lookClock>0)return;
            float sample=.093f+.083f*(1-experience)+(1-confidence)*.091f;
            sample*=1-.21f*attack;
            lookClock=sample;
            int front=-1,behind=-1;
            float dist=58,back=46;
            foreach(var q in field){
                if(q==me||q.done||q.Guided||q.cooldown>0||q.service!=Service.None)continue;
                float gap=r.Signed(q.car.s-v.s);
                if(gap>0&&gap<dist){dist=gap;front=q.id;}
                if(gap<0&&-gap<back){back=-gap;behind=q.id;}
            }
            Target=front;Gap=dist;
            bool overtake=RequestPass;
            bool defend=Order==DriverOrder.Defend&&!live.slipstream&&!live.overtake;
            bool saving=Order==DriverOrder.Save&&!live.overtake||live.slipstream;
            if(overlap){Intent=Intention.LeaveRoom;guardTime=0;return;}
            float horizon=Clamp(speed*(1.67f+.313f*v.rain),26,122);
            float side=0,bend=0;
            for(int k=2;k<=8;k++){
                var future=r.At(v.s+horizon*.25f*k);
                float curve=Abs(future.k)*(1-.06f*k);
                if(curve>bend){side=Sign(future.k);bend=curve;}
            }
            // Ignore survey noise when the two lanes are effectively
            // straight. A tiny centreline kink is not an inside corner.
            if(bend<.00172f)side=0;
            // At the Nordschleife, choosing a second lane from a distant
            // tow can consume the entire run-up to a blind, narrow bend.
            bool narrowApproach=(r.code=="NN"||r.code=="NE")&&v.current.width<5.75f&&
                speed>20f&&bend*speed*speed>G*v.Grip*.21f;
            if(guardTime<=0)tail=-1;
            if(guardTime>0&&(behind!=tail||back>39||saving||overtake))guardTime=0;
            if(!narrowApproach&&behind>=0&&!saving&&!overtake&&guardLock<=0&&turn<.36f&&demand<.62f
                &&back>12.45f&&back<Min(32,14+speed*(.39f+.067f*battleTraining))&&dist>back*.74f){
                var rival=field[behind].car;
                float gaining=rival.GroundSpeed-speed;
                float sideShift=Abs(rival.d-v.d);
                // Recognise a closing rival sooner. No second move, no
                // cover alongside, and never shrink the passing corridor.
                bool threat=gaining>.50f+(1-boldness)*.95f+(1-experience)*1.93f||defend&&gaining>-.73f;
                threat|=gaining>1.47f-.86f*attack&&attack>.61f&&side!=0;
                if(threat&&sideShift<1.97f&&gaining<Min(8,back*.43f)){
                    guardSide=side!=0?side:Sign(rival.d-v.d);
                    if(guardSide==0)guardSide=1;
                    guardRoad=guardSide*(defend?1.58f:1.14f);
                    guardTime=defend?4.86f:3.39f;guardLock=guardTime+5.41f;tail=behind;
                    Covers++;
                }
            }
            if(guardTime>0){
                Intent=guardSide<0?Intention.CoverLeft:Intention.CoverRight;
                Target=tail;Gap=-back;return;
            }
            if(front!=focus){focus=front;closeTime=0;}
            Intent=saving?Intention.Conserve:retry>0?Intention.BackOut:Intention.Pace;
            if(front<0||saving||retry>0||speed<7)return;
            var leaderCar=field[front].car;
            float delta=speed-leaderCar.GroundSpeed;
            float push=overtake?1:Sat(.34f*boldness+.15f*confidence+.51f*experience+
                (Order==DriverOrder.Hard?.33f:Order==DriverOrder.Push?.21f:0));
            push+=attack*(1-push)*.58f;
            if(defend)push*=.61f;
            // A real closure needs room for the whole lateral movement.
            // A distant equal-speed car is still a tow, not a free pass.
            float closing=Smooth((delta-.15f)/2.4f);
            float arrival=Max(0,delta)*(2.09f+.46f*push+.36f*battleTraining+.68f*attack);
            float proximity=Clamp(10+speed*(.316f+.113f*push+.216f*closing)+arrival,16,49);
            if(dist>proximity+4){closeTime=0;return;}
            if(dist<proximity)closeTime+=sample;
            float gain=pace.At(v.s+dist+speed*.52f)-field[front].ai.pace.At(leaderCar.s+speed*.52f);
            // Higher-rated drivers recognise a traction advantage before
            // it shows up as closing speed. Safety checks below remain binding.
            bool viable=delta>1.59f-1.36f*push||gain>1.36f-experience-.16f*battleTraining&&delta>-.75f||
                closeTime>2.4f-1.93f*push&&delta>-.94f||overtake&&delta>-1.65f;
            Intent=dist<31?Intention.Tow:Intention.Prepare;
            if(!viable||dist>proximity)return;
            // A rival pulling away at the same power is still worth
            // following. Don't lose the tow for an unreachable gap.
            float launch=Clamp((v.longitudinalG-leaderCar.longitudinalG)*G,-1.25f,1.36f);
            float closingSoon=delta+.58f*launch+Clamp(gain,-.5f,2.4f)*.24f;
            float moveTime=Max(0,2.85f-Abs(v.d-leaderCar.d))*(.596f+.197f*v.rain);
            // Faster opponents can recognise the closing speed before the
            // following controller catches them. Only borrow room for an
            // earlier move on a straight; keep both collision guards.
            moveTime+=attack*straight*Smooth((delta-.31f)/1.65f)*.58f;
            float approach=dist-Max(0,closingSoon)*moveTime;
            if(!overtake&&approach>13.65f&&closingSoon<.11f*(approach-13.65f)-.32f*push)return;
            if(speed<11.5f&&demand>.34f){Intent=Intention.BrakeZone;return;}
            bool wet=v.rain>.54f||v.flood>.33f;
            float findGap=Smooth((closingSoon-.68f)/2.79f)*Smooth((24-approach)/8);
            float loadLimit=.543f+.203f*push-(wet?.127f:0)+findGap*(wet?.042f:.085f);
            if(narrowApproach&&approach>10f||
                turn>loadLimit||demand>loadLimit+.13f||straight<.42f&&approach>18||
                wet&&demand>.31f&&Abs(v.d-v.current.line)>1.73f&&speed>31||
                wet&&dist>18.3f&&demand>.235f&&closingSoon<(dist-9)*.214f){
                Intent=wet?Intention.Wet:Intention.BrakeZone;return;
            }
            float timing=(dist-4.6f)/Max(1,delta);
            if(dist<6.58f||timing<.78f&&Abs(v.d-leaderCar.d)<1.33f){
                Intent=Intention.NoGap;return;
            }
            float left=LaneScore(me,field[front],field,-1,dist,turn,horizon,side);
            float right=LaneScore(me,field[front],field,1,dist,turn,horizon,side);
            const float minimum=.77f;
            if(Max(left,right)<minimum){Intent=Intention.NoGap;return;}
            passSide=left>right?-1f:1f;
            // A radio request breaks a close call between two safe routes.
            // It never reopens a closed corridor or changes a committed pass.
            if(overtake&&RequestedSide!=0&&Min(left,right)>=minimum&&Abs(left-right)<=.45f)
                passSide=Sign(RequestedSide);
            passing=front;Attempts++;attackTime=clearTime=sideInvestment=0;paired=false;
            delayedSide=Clamp(leaderCar.d-leaderCar.current.line,-2.45f,2.45f);
            Intent=passSide<0?Intention.PassLeft:Intention.PassRight;
        }
    }
}
