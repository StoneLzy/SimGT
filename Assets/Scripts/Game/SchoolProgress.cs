namespace SimGT
{
    public sealed partial class Pilot
    {
        public SchoolBook school=new SchoolBook();
        public ResultSlip LessonResult(int id,LessonRun run)
        {
            var slip=school.Record(id,run);
            credits+=slip.paid;
            if(slip.gift<0&&slip.goldGift<0)return slip;
            int parked=car,serial=vin;
            // Use the dealership's delivery path so duplicate prizes get
            // their own serial, tyre inventory, odometer and three tune slots.
            if(slip.gift>=0)ReceiveCar(Setup.Factory(slip.gift));
            if(slip.goldGift>=0)ReceiveCar(Setup.Factory(slip.goldGift));
            Select(parked,serial);
            return slip;
        }
    }
}
