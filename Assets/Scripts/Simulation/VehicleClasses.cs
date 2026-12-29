using System;

namespace SimGT
{
    // Shared with the dealer. A car's identity never changes when parts are
    // installed. "Classic" is a period filter and can overlap other groups.
    internal static class VehicleClasses
    {
        internal static bool Everyday(Model m)=>m.file is "Fit" or "City" or "Swift" or "Uno" or "Golf" or "Corolla" or "Bug" or "Cooper" or "Yaris" or "Prius";
        internal static bool Racing(Model m)=>m.Competition||m.file=="FordGT";
        internal static bool Performance(Model m)=>m.file is "Trueno" or "Civic" or "E30" or "E36" or "Kenmeri" or "Quattro" or "Abarth" or "Hako" or "Mustang" or "R34" or "Altezza" or "GRYaris" or "M3Comp" or "Evo3" or "Evo9" or "EvoX" or "Evo9Wide";
        internal static bool Sports(Model m)=>!Everyday(m)&&!Performance(m)&&!Racing(m);
        internal static bool Classic(Model m)=>m.year<2000;
    }

#if SIMGT_ONLINE
    internal enum RoomClass:byte { Any, Everyday, Classic, Performance, Sports, Hypercar, Race, GT3, Prototype }
    internal readonly struct RoomRules
    {
        internal readonly RoomClass group;
        internal readonly int min,max;
        internal const int Ceiling=1200;
        internal RoomRules(RoomClass category,int lower,int upper){
            group=category;min=lower;max=upper;
        }
        // Zero is the unbounded end. Rules use 26 bits; leave high bits
        // reserved and reject malformed packets instead of widening a limit.
        internal uint Code=>(uint)group|((uint)min<<4)|((uint)max<<15);
        internal bool Valid=>group<=RoomClass.Prototype&&min>=0&&min<=Ceiling&&max>=0&&max<=Ceiling&&(max==0||max>=min);
        internal static bool Decode(uint word,out RoomRules rules){
            rules=new RoomRules((RoomClass)(word&15),(int)((word>>4)&2047),(int)(word>>15));
            return rules.Valid;
        }
        internal bool ModelAllowed(int id,int cup){
            if((uint)id>=Model.All.Length||!Championship.Get(cup).Allows(id))return false;
            Model m=Model.All[id];
            switch(group){
                case RoomClass.Any:return true;
                case RoomClass.Everyday:return VehicleClasses.Everyday(m);
                case RoomClass.Classic:return VehicleClasses.Classic(m);
                case RoomClass.Performance:return VehicleClasses.Performance(m);
                case RoomClass.Sports:return VehicleClasses.Sports(m)&&EntryList.StockPP(id)<650;
                case RoomClass.Hypercar:return VehicleClasses.Sports(m)&&EntryList.StockPP(id)>=650;
                case RoomClass.Race:return VehicleClasses.Racing(m);
                case RoomClass.GT3:return GTClasses.Name(m.file) is "GT3" or "GTD PRO";
                case RoomClass.Prototype:return GTClasses.Name(m.file)=="PROTO";
                default:return false;
            }
        }
        internal bool InRange(float pp){
            // Same two-decimal units as the car card. Both endpoints count.
            float points=MathF.Round(pp*100f);
            return points>=min*100&&(max==0||points<=max*100);
        }
        internal bool LoanAllowed(int id,int cup)=>ModelAllowed(id,cup)&&!Model.All[id].TunerOnly&&InRange(EntryList.StockPP(id));
        internal bool Allows(Setup t,int cup)=>ModelAllowed(t.car,cup)&&
            (min==0&&max==0||InRange(new Spec(t.Copy()).PP));
        internal int Loans(int cup){
            int count=0;
            for(int i=0;i<Model.All.Length;i++)if(LoanAllowed(i,cup))count++;
            return count;
        }
    }
#endif
}
