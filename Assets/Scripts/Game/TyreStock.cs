using System;

namespace SimGT
{
    public sealed partial class Pilot
    {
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
