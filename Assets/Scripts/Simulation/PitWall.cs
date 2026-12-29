using static System.MathF;
using static SimGT.SMath;

namespace SimGT
{
    // One sample, never a latch. The standing pace and tactical radio call
    // survive a momentary intervention. The driver still owns the rack.
    public readonly struct PitWallInput
    {
        public readonly bool overtake,slipstream;
        public readonly float throttle,brake;
        public readonly int lane;
        public PitWallInput(bool pass,bool tow,float gas,float stop,int side){
            brake=float.IsFinite(stop)?Sat(stop):0;
            throttle=brake>.02f||!float.IsFinite(gas)?0:Sat(gas);
            lane=Limit(side,-1,1);
            overtake=pass;slipstream=tow&&!pass;
        }
        public bool Active=>overtake||slipstream||lane!=0||throttle>0||brake>0;
    }

    public sealed partial class Session
    {
        public PitWallInput Intervention=>player.ai?.live??default;
        public void Intervene(PitWallInput next){
            if(!directing)return;
            player.ai.LiveInput(CanCall&&ticks>0&&player.started&&!Forming?next:default);
        }
    }
    public sealed partial class Driver
    {
        internal PitWallInput live;
        internal void LiveInput(PitWallInput input){
            if(live.overtake&&!input.overtake||live.slipstream!=input.slipstream)
                lookClock=0;
            if(input.overtake&&!live.overtake){retry=0;lookClock=0;}
            live=input;
        }
        bool RequestPass=>live.overtake||Order==DriverOrder.Attack&&!live.slipstream;

        // Steer toward a corridor, not a fixed world-space target. A car in a
        // passing overlap always gets space first. Let ExitPath test turn-out
        // before Control applies the same lane-rate limit as a normal pass.
        void FollowCall(Entrant me,Entrant[] field,float track,float reference,float speed,
                        float demand,ref float offset){
            if(speed<6||me.cooldown>0||demand>.79f||guardTime>0||me.Guided||
               passing>=0||car.outside>0||car.airborne>0)return;
            float desired;
            var r=car.road;
            if(live.lane!=0){
                desired=live.lane*Min(track-.17f,Max(1.95f,track*.73f));
            }else if(live.slipstream){
                float nearest=Min(72,18+1.3f*speed);Entrant tow=null;
                foreach(var e in field){
                    if(e==me||e.Guided||e.done||e.wrongWay||e.cooldown>0||e.car.GroundSpeed<.67f*speed)continue;
                    float gap=r.Signed(e.car.s-car.s);
                    if(gap<nearest&&gap>6.5f+Max(0,speed-e.car.GroundSpeed)*1.6f){nearest=gap;tow=e;}
                }
                if(tow==null)return;
                float delta=tow.car.d-tow.car.current.line;
                desired=reference+Clamp(delta,-3.4f,3.4f);
                Intent=Intention.Tow;Target=tow.id;Gap=nearest;
            }else return;
            desired=Clamp(desired,-track,track);
            foreach(var e in field){
                if(e==me||e.Guided||e.cooldown>0)continue;
                float gap=r.Signed(e.car.s-car.s);
                float closing=(speed-e.car.GroundSpeed)*Sign(gap);
                if(Abs(gap)>8.5f+Clamp(closing,0,14)*1.26f)continue;
                float safe=.5f*(e.car.spec.fit.width+car.spec.fit.width)+.72f;
                if(e.car.d>Min(desired,car.d)-safe&&e.car.d<Max(desired,car.d)+safe)return;
            }
            float influence=1-Smooth((demand-.24f)/.55f);
            offset=Lerp(offset,Clamp(desired-reference,-3.85f,3.85f),influence);
        }
    }
}
