using System;

namespace SimGT
{
    public sealed partial class Pilot
    {
        // Offline credits, one durable entitlement per chassis and compound.
        // A replacement set in a race never charges the driver's wallet.
        public int[] tyreStock=new int[Model.All.Length];
        static readonly int[] prices={520,1080,3900,2450,1750,450,640,890,1320,3100,1460,1240};
        public static int RubberPrice(int id)=>prices[id];
        public static int DeliveryTyres(int model)=>1<<(int)Tyre.Rain|1<<Setup.Factory(model).tyre;
        public int Stock(int row)=>tyreStock[row];
        public bool HasTyre(int row,int id)=>(tyreStock[row]&(1<<id))!=0;
        public int StartingTyre(int row,Sky weather,int id){
            int wanted=Weather.GridTyre(weather,id);
            if(HasTyre(row,wanted))return wanted;
            return Compound.All[wanted].rain?(int)Tyre.Rain:garage[row*3+slots[row]].tyre;
        }
        void RestoreTyres(){
            for(int i=0;i<tyreStock.Length;i++){
                int mask=DeliveryTyres(ChassisOf(i));
                for(int j=0;j<3;j++)mask|=1<<garage[i*3+j].tyre;
                tyreStock[i]=(mask|tyreStock[i])&((1<<Compound.All.Length)-1);
            }
        }
        public int TyreCost(int row,int requested){
            int due=0,added=requested&~Stock(row);
            for(int i=0;i<prices.Length;i++)if((added&(1<<i))!=0)due+=prices[i];
            return due;
        }
        public bool StockTyres(int row,int requested){
            if(row<0||row>=tyreStock.Length||requested<0||requested>=(1<<Compound.All.Length))return false;
            int bill=TyreCost(row,requested);
            if(bill>credits)return false;
            var old=tyreStock[row];
            credits-=bill;tyreStock[row]|=requested;
            if(Save())return true;
            credits+=bill;tyreStock[row]=old;
            return false;
        }
    }
}
