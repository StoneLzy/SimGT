using System;
using static System.MathF;

namespace SimGT
{
    // A plan is a read-only forecast. It cannot install, purchase or order
    // tyres. On the road it only recommends sets available in this pit.
    public readonly struct StintAdvice
    {
        public readonly Tyre start,available,next;
        public readonly int stopLap,add;
        public readonly float burn,seconds;
        public readonly bool low,another;
        public bool Stop=>stopLap>0;

        // A representative flying lap at 300 PS and 1350 kg. Calibrated
        // against the actual driver, energy and worst (not average) tyre
        // consumption models. Indices are the persistent IDs in Tracks.
        static readonly float[] LitresKm={.360f,.376f,.328f,.349f,.360f,.363f,.340f,.371f,.372f,.368f,.306f,.306f,.324f,.321f,.367f,.329f};
        static readonly float[] Battery={3.70f,6.79f,8.51f,6.98f,6.60f,8.43f,10.5f,7.33f,8.52f,8.83f,9.38f,6.22f,3.57f,28.9f,8.92f,36.43f};
        static readonly float[] RubberKm={.010f,.009f,.009f,.008f,.009f,.008f,.008f,.008f,.008f,.008f,.009f,.009f,.007f,.008f,.008f,.008f};
        static readonly float[] Lap={70.52f,115.27f,165.79f,133.54f,115.95f,146.45f,189.38f,121.23f,142.17f,157.62f,176.49f,121.4f,60.5f,545.58f,160.29f,679.32f};

        static Tyre Dry(Spec car,Discipline mode,float load){
            if(mode==Discipline.Free&&car.setup.driftControls)return Tyre.Drift;
            bool attack=mode==Discipline.TimeTrial;
            bool race=car.model.Competition||car.hp/car.mass>.36f||car.hp>=555;
            // Light, low-powered street cars cannot easily keep slicks hot.
            bool small=!race&&car.hp<115&&car.mass<1100;
            bool longRun=mode==Discipline.Free||mode==Discipline.Endurance;
            if(race){
                if(attack||!longRun&&load*1.69f<.51f)return Tyre.Soft;
                return load*1.065f<.59f?Tyre.RaceMedium:Tyre.Hard;
            }
            if(small&&!attack)return !longRun&&load*.568f<.4f?Tyre.ComfortSoft:Tyre.Touring;
            if(attack||!longRun&&load*1.085f<.48f)return Tyre.SportSoft;
            return load*.79f<.6f?Tyre.Sport:Tyre.SportHard;
        }

        static Tyre InStock(Tyre ideal,int mask,Tyre fallback){
            if((mask&(1<<(int)ideal))!=0)return ideal;
            var target=Compound.All[(int)ideal];
            float best=float.MaxValue;
            foreach(int i in Compound.Order){
                if((mask&(1<<i))==0)continue;
                var c=Compound.All[i];
                float cost=(target.rain!=c.rain?10:0)+(c.drift!=target.drift?3:0)
                    +Abs(target.family-c.family)*.12f+Abs(target.grip-c.grip)+.13f*Abs(target.wear-c.wear);
                if(cost<best){best=cost;fallback=(Tyre)i;}
            }
            return fallback;
        }

        public StintAdvice(Spec car,int track,Sky sky,Discipline mode,int laps,float energy,int stock,
            Entrant live=null,float now=0,float transit=28,float imminentExit=-1){
            this=default;
            bool ev=car.model.Electric,race=car.model.Competition;
            float km=Tracks.Metres[track]*.001f;
            float power=Max(.075f,car.hp/300),mass=Max(.25f,car.mass/1350);
            bool measured=track<LitresKm.Length;
            burn=ev?(measured?Battery[track]:km*1.58f):
                km*(measured?LitresKm[track]:.35f)*Pow(power,.51f)*Pow(mass,.396f)*(race?1.061f:1);
            seconds=(measured?Lap[track]:km*30)*Pow(power,-.171f)*Pow(mass,.064f)*(race?.956f:1);
            bool endurance=mode==Discipline.Endurance;
            float wear=km*(measured?RubberKm[track]:.009f)*Pow(power,.249f)*Pow(mass,.316f)*(race?.946f:1);
            if(endurance)wear*=SMath.Clamp(7.45f/km,1.15f,2.45f);
            int half=Math.Max(1,laps/2);
            int first=mode==Discipline.TimeTrial?1:mode==Discipline.Free?4:endurance?half:Math.Max(1,laps);
            var fitted=live==null?(Tyre)car.setup.tyre:live.car.tyre;
            start=(Tyre)Weather.GridTyre(sky,(int)Dry(car,mode,wear*first));
            available=InStock(start,stock,fitted);
            next=available;
            low=energy<burn*1.13f;
            if(!endurance||laps<2)return;

            float done=0,worn=0;
            int earliest=1;
            bool compulsory=true,booked=false;
            float duty=wear*Compound.All[(int)fitted].wear;
            if(live!=null){
                var v=live.car;
                float distance=v.road.length;
                done=Max(0,v.s/distance);
                earliest=Math.Max(1,live.completed+1);
                if(v.s>earliest*distance+v.road.entry&&!live.Guided)earliest++;
                if(earliest>=laps||live.done||live.Guided)return;
                compulsory=live.stops==0;
                booked=live.service==Service.Booked||live.InspectionSeconds>0;
                if(live.energyPerMetre>0){
                    float sample=SMath.Clamp(live.energyPerMetre*distance,burn*.55f,burn*1.85f);
                    burn=SMath.Lerp(burn,sample,.72f*SMath.Sat(done));
                }
                if(live.last>0)seconds=SMath.Clamp(live.last,seconds*.72f,seconds*1.45f);
                foreach(var wheel in v.wheels)worn=Max(worn,wheel.wear);
                float onSet=v.DistanceOnTyres/distance;
                if(onSet>.42f)duty=SMath.Lerp(duty,worn/onSet,.75f*SMath.Sat(onSet));
            }
            float safe=burn*1.13f;
            float budget=Min(energy/safe,Max(0,.73f-worn)/Max(.001f,duty));
            low=energy<safe*(earliest-done);
            if(!compulsory&&!booked&&budget>=laps-done)return;
            int latest=Math.Max(earliest,(int)Floor(done+budget));
            stopLap=booked?earliest:Math.Clamp(compulsory?half:latest,earliest,Math.Min(latest,laps-1));
            float atStop=Max(0,energy-burn*(stopLap-done));
            int quantum=ev?5:1;
            float needed=(laps-stopLap)*safe-atStop;
            int tank=car.model.EnergyCapacity;
            add=Math.Min(tank,Math.Max(0,(int)Ceiling(needed/quantum))*quantum);
            another=needed+atStop>tank;
            float exit=stopLap==earliest&&imminentExit>=now?imminentExit:
                now+(stopLap-done)*seconds+transit+add/(ev?16:3.4f);
            var rain=Weather.Recommend(sky,exit);
            var ideal=rain!=Tyre.Sport?rain:Dry(car,mode,(laps-stopLap)*wear);
            next=InStock(ideal,stock,fitted);
            another|=(laps-stopLap)*wear*Compound.All[(int)next].wear>.8f;
        }
    }

    public sealed partial class Session
    {
        public StintAdvice TeamStrategy(){
            int stock=0;
            foreach(var tyre in TyreOptions)stock|=1<<tyre;
            int track=Array.IndexOf(Tracks.Code,road.code);
            if(track<0)return default;
            var v=player.car;
            return new StintAdvice(v.spec,track,sky,mode,laps,v.Stored,stock,player,time,
                road.PitArc(road.exit)/PitSpeed+ServiceSeconds+3,PitOutTime(player));
        }
    }
}
