using static System.MathF;

namespace SimGT
{
    public enum CallOutcome { None, Passed, Clear, Expired, Pit, TargetOut, LostPlace }
    public sealed partial class Session
    {
        // Pace is a standing instruction. A tactical radio call temporarily
        // takes priority and ends after a single contest. No grip, torque,
        // fuel or position changes are applied by the pit wall.
        public DriverOrder PaceOrder{get;private set;}
        public int PassSide=>player.ai.RequestedSide;
        public int MarkedDriver{get;private set;}=-1;
        public float CallRemaining{get;private set;}
        public CallOutcome LastCall{get;private set;}
        public float CallStamp{get;private set;}
        public bool Tactical=>CallRemaining>0;
        public int CleanPasses=>learning?.results[0].passes??0;
        public int SuccessfulCalls{get;private set;}
        int pushTicks,saveTicks;
        public int PushingSeconds=>(int)(pushTicks*SMath.Step);
        public int SavingSeconds=>(int)(saveTicks*SMath.Step);
        int callTicks,firstPasses,clearTicks;
        bool inBattle;
        public bool PreferSide(int side){
            if(!CanCall||side< -1||side>1)return false;
            player.ai.RequestedSide=side;return true;
        }

        int ClosestRival(bool attack){
            int target=-1;
            float gap=float.MaxValue;
            foreach(var e in field){
                if(e.id==0||e.Guided||e.done||e.wrongWay||e.rescueWait>0||e.cooldown>0)continue;
                float distance=(e.car.s-player.car.s)*(attack?1:-1);
                if(distance<0||distance>=gap||distance>=road.length)continue;
                gap=distance;target=e.id;
            }
            return target;
        }
        void BeginCall(DriverOrder order){
            LastCall=CallOutcome.None;inBattle=false;
            MarkedDriver=-1;clearTicks=callTicks=0;
            bool attack=order==DriverOrder.Attack;
            if(attack||order==DriverOrder.Defend){
                MarkedDriver=ClosestRival(attack);
                firstPasses=CleanPasses;
                CallRemaining=attack?32:23;
            }else{
                PaceOrder=order;
                CallRemaining=0;
            }
            player.ai.Radio(order);
        }
        void EndCall(CallOutcome outcome){
            if(outcome==CallOutcome.Passed||outcome==CallOutcome.Clear)SuccessfulCalls++;
            LastCall=outcome;CallStamp=time;MarkedDriver=-1;CallRemaining=0;
            player.ai.Radio(PaceOrder);
        }
        void ReadBattle(){
            // Count time actually driving to an order. Waiting on the grid,
            // pit service, a rescue or a victory lap never fulfils a task.
            if(CanCall&&player.started&&!Forming&&player.car.GroundSpeed>6){
                if(player.ai.Order==DriverOrder.Push||player.ai.Order==DriverOrder.Hard)pushTicks+=20;
                if(player.ai.Order==DriverOrder.Save)saveTicks+=20;
            }
            if(!Tactical||Ended)return;
            if(player.Guided||player.rescueWait>0){EndCall(CallOutcome.Pit);return;}
            if(Forming)return;
            bool attack=player.ai.Order==DriverOrder.Attack;
            const float sample=20*SMath.Step;
            CallRemaining=Max(0,(attack?32:23)-++callTicks*sample);
            if(attack&&CleanPasses>firstPasses){
                EndCall(CallOutcome.Passed);return;
            }
            if(CallRemaining<=0){EndCall(CallOutcome.Expired);return;}
            if(MarkedDriver<0){
                MarkedDriver=ClosestRival(attack);
                if(MarkedDriver<0){
                    if(callTicks>=96)EndCall(CallOutcome.TargetOut);
                    return;
                }
            }
            var other=field[MarkedDriver];
            if(other.Guided||other.done||other.wrongWay||other.rescueWait>0||other.cooldown>0){
                EndCall(CallOutcome.TargetOut);return;
            }
            float gap=player.car.s-other.car.s;
            float length=.5f*(player.car.spec.model.length+other.car.spec.model.length);
            if(attack){
                // An early grid gain is not necessarily an eligible clean
                // pass. End the call once clear but award only via RaceLessons.
                if(gap>length&&player.started&&other.started){
                    if(++clearTicks>=16)EndCall(CallOutcome.Clear);
                }else clearTicks=0;
                return;
            }
            float h=gap/Max(16,other.car.GroundSpeed);
            if(h<.65f)inBattle=true;
            if(gap< -length){
                if(--clearTicks<=-12)EndCall(CallOutcome.LostPlace);
            }else if(inBattle&&h>1.22f&&gap>23){
                if(++clearTicks>=30)EndCall(CallOutcome.Clear);
            }else clearTicks=0;
        }
    }
}
