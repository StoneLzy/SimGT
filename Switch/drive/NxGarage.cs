using System;

namespace SimGT
{
    // Collection.cs is the same partial Pilot used by the desktop build.
    // The NX adapter supplies the fields normally hosted by Unity's Pilot.
    public sealed partial class Pilot
    {
        public DriverCard card=new DriverCard();
        public bool ghost=true;
        internal Func<bool> WriteProfile;
        bool Save()=>WriteProfile!=null&&WriteProfile();
        int version=10;
        public int car=2,wins,titles,raceSerial;
        public TeamCareer career=new TeamCareer();
        public TeamBook team=new TeamBook();
        internal void InstallSeasons(Series[] races,int[] best,int selected){
            seasons=races;finishes=best;tour=seasons[selected];
            RestoreSeasons();
        }
        public int[] slots=new int[Model.All.Length];
        public Setup[] garage=new Setup[Model.All.Length*3];
        public int[] tunerRights=new int[Model.All.Length];
        public Setup Tune=>garage[SlotIndex];
        static void Restrict(ref int n,int lo=0,int hi=3)=>n=SMath.Limit(n,lo,hi);
        internal void RestoreNx(int model,int serial,bool[] owned,int[] extras) {
            deliveries=extras;
            registered=owned;
            car=model;vin=serial;
            RestoreCollection();
            for(int i=0;i<garage.Length;i++)garage[i]=Setup.Factory(ChassisOf(i/3));
            RestoreTyres();
            RestoreSeasons();
        }
    }
}
