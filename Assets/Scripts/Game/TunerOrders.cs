using System;

namespace SimGT
{
    // Each tune is keyed by the stable model id and a separate variant bit.
    // The road book, invitation cars and A/B/C slots never use these ids.
    internal sealed class Edition
    {
        public readonly int car,kit;
        public readonly bool drift,attack;
        public readonly string title,detail,collection,portrait;
        public readonly Setup build;
        public readonly Spec spec;
        public readonly string rating;
        public int Bit=>attack?4:drift?2:1;
        public static readonly string[] Groups={"山路俱乐部","城市巡游","经典复兴","赛道工坊",DriftGarage.Group};
        static readonly Edition[] cards=new Edition[Model.All.Length*3];
        public static Edition InGroup(int car,int group){
            if((uint)group>=(uint)Groups.Length||(uint)car>=(uint)Model.All.Length)return null;
            if(Groups[group]==DriftGarage.Group)return For(car,true);
            if(Groups[group]==Coachbuilder.AttackGroup&&Coachbuilder.HasAttack(car))return For(car,false,true);
            return Coachbuilder.Collection(car)==Groups[group]?For(car,false):null;
        }
        public static Edition For(int car,bool drift,bool attack=false){
            if((uint)car>=(uint)Model.All.Length||drift&&!DriftGarage.Includes(car))return null;
            if(attack&&(drift||!Coachbuilder.HasAttack(car)))return null;
            int index=car*3+(attack?2:drift?1:0);
            return cards[index]??=new Edition(car,drift,attack);
        }
        Edition(int id,bool sideways,bool track){
            car=id;drift=sideways;attack=track;
            collection=attack?Coachbuilder.AttackGroup:drift?DriftGarage.Group:Coachbuilder.Collection(car);
            title=attack?Coachbuilder.AttackName:drift?DriftGarage.Title(car):Coachbuilder.Title(car);
            detail=attack?Coachbuilder.AttackDetail:drift?DriftGarage.Detail(car):Coachbuilder.Detail(car);
            portrait=(attack?"Attack":drift?"Drift":"Tuner")+Model.All[car].file;
            build=attack?Coachbuilder.Attack(car):drift?DriftGarage.Make(car):Coachbuilder.Make(car);
            spec=new Spec(build);rating=spec.PP.ToString("F2");
            // A single Cr. price covers the visible package, preparation and
            // its tyre entitlement, independent of the price of a bare car.
            var a=build;
            int power=(attack?42000:0)+a.turbo*2300+a.ecu*820+a.intake*480+a.exhaust*580+a.cooling*420;
            int body=a.arches*1690+(a.splitter+a.skirts+a.diffuser)*470+a.wing*780;
            int running=a.weight*1240+a.brakes*540+a.strut*1280+(a.rims>0?1520:0);
            int setup=a.rack*1150+(a.clutchLsd>0?2100:0)+Pilot.RubberPrice(a.tyre);
            kit=((power+body+running+setup+2800+99)/100)*100;
        }
    }

    public sealed partial class Pilot
    {
        public int[] tunerRights=new int[Model.All.Length];
        internal bool Licensed(Edition offer)=>(tunerRights[offer.car]&offer.Bit)!=0;
        internal int Quote(Edition offer,bool whole)=>(whole?ShowroomStock.Price(offer.car):0)+(Licensed(offer)?0:offer.kit);
        internal int KitTarget(int model){
            if(car==model&&Owned(Parked))return Parked;
            if(registered[model])return model;
            int serial=Array.IndexOf(deliveries,model);
            return serial<0?-1:Model.All.Length+serial;
        }
        internal int KitSlot(int row){
            var stock=Setup.Factory(ChassisOf(row));
            // Prefer a free non-active slot. A full card opens a reversible
            // draft in the active slot. A purchase alone never writes it.
            int active=slots[row];
            for(int i=1;i<=3;i++){
                int index=(active+i)%3;
                if(WorkshopSession.Same(garage[3*row+index],stock))return index;
            }
            return active;
        }
        internal bool Purchase(Edition offer,bool whole,int quote){
            if(offer==null||quote<0||quote!=Quote(offer,whole)||credits<quote)return false;
            int target=KitTarget(offer.car);
            if(!whole&&target<0)return false;
            if(whole){
                var original=Setup.Factory(offer.car);
                // Never consume a borrowed setup. Reuse its delivery row
                // only when all three slots and its odometer are pristine.
                bool empty=target<0&&driven[offer.car]==0;
                for(int i=0;empty&&i<3;i++)empty=WorkshopSession.Same(garage[3*offer.car+i],original);
                if(empty){
                    registered[offer.car]=true;
                    Select(offer.car);
                }else AppendVehicle(original);
                slots[Parked]=0;
                garage[SlotIndex]=offer.build.Copy();
            }else Select(offer.car,Serial(target));
            tunerRights[car]|=offer.Bit;
            tyreStock[Parked]|=1<<offer.build.tyre;
            credits-=quote;
            return true;
        }
    }
}
