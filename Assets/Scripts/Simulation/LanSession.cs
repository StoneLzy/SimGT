#if SIMGT_ONLINE
using System;
using static SimGT.SMath;

namespace SimGT
{
    public sealed partial class Session
    {
        internal LanRoom room;
        // Use the order assigned by the host, before mapping the local
        // entrant to zero. The lobby and the race use precisely this list.
        internal static int[] LanLineup(LanRoom lan){
            int[] cars=new int[lan.Total];
            for(int i=0;i<lan.Count;i++)cars[i]=lan.Car(i);
            if(lan.Bots==0)return cars;
            // Roster includes the host's own model. Even if every other
            // human selected a near match there are enough unused entries.
            int[] candidates=EntryList.Roster(cars[0],0,cars.Length);
            int next=lan.Count;
            for(int i=1;i<candidates.Length&&next<cars.Length;i++){
                int id=candidates[i];
                if(Array.IndexOf(cars,id,0,next)<0)cars[next++]=id;
            }
            return cars;
        }
        internal static string LanBotName(int index)=>"AI  ·  "+DriverName(index);
        // Slot zero always drives the local HUD/camera. The starting boxes,
        // number of cars and all official timings belong to the host.
        internal void PlaceDrivers(LanRoom lan){
            if(lan.Total!=field.Length||lan.Slot<0)throw new InvalidOperationException("Room size changed");
            room=lan;
            int[] models=LanLineup(lan);
            float target=lan.Bots>0?EntryList.Target(lan.Tune(0),0):0;
            int hostBox=Math.Min(field.Length-1,4);
            for(int i=0;i<field.Length;i++){
                int k=room.Index(i);
                // Match the single-player launch corridors, including the
                // stagger reversal after the host's fifth grid position.
                int box=k==0?hostBox:k<=hostBox?k-1:k;
                bool bot=k>=room.Count;
                float pos=road.GridLine-7-road.GridPitch*box;
                var point=road.At(pos).p;
                if(i!=0){
                    var t=(bot?EntryList.Opponent(models[k],k,target,Sky.Day,0):room.Tune(k)).ForWeather(sky);
                    int dry=t.tyre;
                    if(bot)t.tyre=Weather.GridTyre(sky,dry);
                    var aids=bot?new Assists{stability=3,tc=3}:room.Aid(k);
                    var v=new Vehicle(road,t,aids,Weather.Film(sky,0,point.x,point.z)){paths=paths};
                    string name=bot?LanBotName(k):room.Name(k);
                    field[i]=new Entrant(i,name,v,bot?Ability(room.Difficulty,k):1){drySet=dry,stall=road.Stall(i)};
                }
                var e=field[i];var car=e.car;
                if(i==0)e.name=room.Name(k);
                car.Reset(pos,box%2==0?-2.25f:2.25f);
                car.Wetness(sky,0);car.aids.corner=car.aids.slowing=0;
                e.rank=box+1;e.started=pos>=0;e.manualDriver=!bot;e.followGrid=true;
                e.energyAtReading=e.energyAtStart=car.Stored;
                e.lowBeam=LightsAt(e);e.lampTravel=-1;e.MoveLights(0);
                if(paths!=null){
                    e.incomingWater=Weather.Rate(sky,0,point.x,point.z)*(1-road.Roof(pos));
                    e.wipers.Prime(car.spec.setup.car,k,e.incomingWater);
                }
            }
            if(lan.Bots>0)BriefDrivers(lan.Seed);
        }
        internal void LanStage(Command input,float dt){
            for(int i=0;i<field.Length;i++){
                var e=field[i];var v=e.car;
                if(i>=room.Count)v.Stage(.78f+.025f*i,dt);
                else{
                    var c=i==0?input:room.Remote(i,this);
                    v.Stage(c.keyboard&&!c.directThrottle&&c.throttle>0?
                        KeyboardDrive.Gas(v.requestedThrottle,c.throttle,dt):c.throttle,dt);
                }
                e.MoveLights(dt);
            }
            GridRain(dt);
        }
        internal void AcceptClassification(){
            Finishers=0;
            foreach(var e in field)if(e.done)Finishers++;
            Classified=Finishers==field.Length;
            if(player.done)PlayerTime=player.finish-player.penalty;
        }
        internal void LanStep(Command c){
            for(int i=1;i<room.Count;i++){
                var e=field[i];
                if(!room.Gone(i))continue;
                if(!e.done){
                    e.done=true;e.flagTime=time;e.finish=86000+i;
                    Finishers++;
                }
                // Retain the timing row but park the silent, non-colliding
                // vehicle outside the listener and traffic volumes.
                e.car.velocity=default;e.car.position=new V2(30000+i*10,30000);
                e.car.vf=e.car.vr=e.car.skid=e.car.impact=e.car.throttle=0;
            }
            StepOnce(c);
            // A retirement can never move ahead of a car still on track.
            for(int i=0;i<field.Length;i++){
                var e=field[i];
                if(e.finish>=86000){
                    e.rank=field.Length;
                    foreach(var q in field)if(q.finish>e.finish)e.rank--;
                    continue;
                }
                e.rank=1;
                foreach(var q in field)if(e!=q&&q.finish<86000&&q.AheadOf(e))e.rank++;
            }
        }
    }
}
#endif
