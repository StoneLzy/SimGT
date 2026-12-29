using System;
using System.Collections.Generic;

namespace SimGT
{
    // The garage key is a permanent asset/save identity, not a homologation.
    // In particular GT3 RS is a street car. The MC20-based Maserati, C8.R
    // and JAF Supra run in this game's mixed invitational as their own classes.
    public static class GTClasses
    {
        public static string Name(string key)=>key switch {
            "LeMans" or "LMP" or "Hybrid" or "Mazda787B" or "Ferrari499P" or "Porsche963"=>"PROTO",
            "GT1"=>"GT1", "EcoGT"=>"GTE",
            "LMS" or "MustangGT3" or "M4GT3" or "AMGGT3" or "FerrariGT3"=>"GT3",
            "MaseratiGT3"=>"GT2", "SupraGT300"=>"GT300", "CorvetteGT3"=>"GTD PRO",
            _=>"ROAD"
        };

        // Rank a full grid with the correct class first. A short field may
        // include other competition cars, but a GT never draws road cars
        // while there are still distinct race cars available.
        internal static float Separation(string own,string other){
            string a=Name(own),b=Name(other);
            if(a==b)return 0;
            if(a=="ROAD"||b=="ROAD")return 1500;
            if(a=="PROTO"||b=="PROTO")return 500;
            return a=="GT1"||b=="GT1"?32:8;
        }
    }

    public sealed partial class Championship
    {
        public const int ToyotaClub=13,RoadGT=14,InternationalGT=15,Prototypes=16,ClubLight=17;
        public bool Invitation=>invitation;
        bool invitation;

        // Existing seasons keep their original driver/points indices when a
        // later build expands the invitation. New models append at the end.
        public int RegisteredCount(int car,int signed){
            if(!Invitation||signed<6||signed>=Count)return Count;
            return Array.IndexOf(models,car,0,signed)>=0?signed:Count;
        }

        static Championship[] WithInvitations(Championship[] original){
            var all=new List<Championship>(original);
            void Invite(int slot,string title,string name,int pp,string[] keys,
                int[] tracks,int[] laps,Sky[] weather,DayPart[] hours){
                if(all.Count!=slot)return;
                var ids=new List<int>(keys.Length);
                foreach(string key in keys){
                    int id=Array.FindIndex(Model.All,m=>m.file==key);
                    if(id<0)break;
                    ids.Add(id);
                }
                if(ids.Count>=6)
                    all.Add(new Championship(title,name,pp,ids.ToArray(),tracks,laps,weather,hours){invitation=true});
            }
            Invite(ToyotaClub,"丰田车友杯","TOYOTA CLUB",475,
                new[]{"Trueno","Corolla","MR2","Yaris","Supra","Altezza","GRYaris","GRSupra"},
                new[]{0,4,10,3},new[]{3,2,2,2},
                new[]{Sky.Day,Sky.Cloudy,Sky.Day,Sky.Showers},
                new[]{DayPart.Morning,DayPart.Noon,DayPart.Night,DayPart.Dusk});
            Invite(RoadGT,"公路 GT 邀请赛","ROAD GT",625,
                new[]{"Carrera","R35","Ferrari","R8","AMGGT","LC500","GT3RS","M3Comp","SLS","AMGGT16","GRSupra"},
                new[]{11,7,1,9},new[]{2,3,3,2},
                new[]{Sky.Day,Sky.Clearing,Sky.Day,Sky.Day},
                new[]{DayPart.Morning,DayPart.Noon,DayPart.Dusk,DayPart.Night});
            Invite(InternationalGT,"国际 GT 邀请赛","GT INVITATIONAL",725,
                new[]{"LMS","MustangGT3","M4GT3","MaseratiGT3","AMGGT3","SupraGT300","CorvetteGT3","FerrariGT3"},
                new[]{5,2,6,9},new[]{3,2,2,3},
                new[]{Sky.Day,Sky.Cloudy,Sky.Dynamic,Sky.Day},
                new[]{DayPart.Morning,DayPart.Noon,DayPart.Dusk,DayPart.Cycle});
            Invite(Prototypes,"原型车挑战赛","PROTOTYPE CHALLENGE",852,
                new[]{"LeMans","LMP","Hybrid","Mazda787B","Ferrari499P","Porsche963"},
                new[]{14,5,6,15},new[]{3,3,2,1},
                new[]{Sky.Day,Sky.Cloudy,Sky.Showers,Sky.Day},
                new[]{DayPart.Morning,DayPart.Dusk,DayPart.Noon,DayPart.Cycle});
            Invite(ClubLight,"小排量与经典车杯","CLUB LIGHT",427,
                new[]{"AZ1","Prius","Z432","Z240","Trueno","Hako","Roadster","Swift"},
                new[]{0,4,7,13},new[]{3,2,2,1},
                new[]{Sky.Day,Sky.Cloudy,Sky.Day,Sky.Day},
                new[]{DayPart.Dawn,DayPart.Noon,DayPart.Dusk,DayPart.Morning});
            return all.ToArray();
        }
    }
}
