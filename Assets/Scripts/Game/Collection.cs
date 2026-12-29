using System;
using static SimGT.SMath;

namespace SimGT
{
    // Credits are earned in offline events only. The price list is a game
    // balance choice, independent of historic or present-day transaction data.
    public static class ShowroomStock
    {
        static readonly int[] prices={63500,24800,98500,242000,168000,112000};
        public static int Price(int model)=>model<prices.Length?prices[model]:MotorPool.Price[model-MotorPool.First];
        public static int Prize(WeekendPlan plan,int place,bool clean){
            if(plan.OpenLaps)return 0;
            float baseAward=7200+Tracks.Metres[plan.course]*plan.Length*1.21f;
            float rank=1f-.58f*(place-1)/Math.Max(1,plan.Count-1);
            float level=.86f+plan.level*.07f;
            float prestige=plan.mode==Discipline.Cup?1.442f:plan.mode==Discipline.Endurance?1.25f:1;
            float field=.61f+.39f*plan.Count/8;
            return 100*(int)MathF.Round(baseAward*rank*level*prestige*field*(clean?1.25f:1)/100);
        }
    }

    public sealed partial class Pilot
    {
        // Each model keeps its original three tune slots. Further deliveries of
        // that model have an independent paint job, odometer and A/B/C setups.
        // vin 0 is the original. Positive serials keep the same meaning even
        // when additional models are appended to the catalogue.
        public int catalogue=Model.All.Length,vin;
        public int[] deliveries=Array.Empty<int>();
        public bool[] registered=new bool[Model.All.Length];
        public float[] driven=new float[Model.All.Length];
        public long credits=175000;
        public int CollectionCount{
            get{int n=deliveries.Length;foreach(bool b in registered)if(b)n++;return n;}
        }
        public int Parked=>Row(car,vin);
        public int SlotIndex=>Parked*3+Slot;
        public int Slot=>slots[Parked];
        public int Serial(int row)=>row<Model.All.Length?0:row-Model.All.Length+1;
        public int ChassisOf(int row)=>row<Model.All.Length?row:deliveries[row-Model.All.Length];
        public bool Owned(int row)=>row>=Model.All.Length||registered[row];
        public int Row(int model,int serial)=>serial>0&&serial<=deliveries.Length&&deliveries[serial-1]==model?
            Model.All.Length+serial-1:model;
        public Setup Prepared(int model,int serial,int slot)=>garage[3*Row(model,serial)+slot];
        public void Select(int model,int serial=0){
            car=model;vin=Serial(Row(model,serial));
        }
        public int Copies(int model){
            int count=registered[model]?1:0;
            foreach(int m in deliveries)if(m==model)count++;
            return count;
        }
        // A tuned delivery can be the only owned copy while the original
        // slot is still a loaner. Do not duplicate it or rewrite its tunes.
        internal int UnlockMissingModels(){
            int count=0;
            for(int i=0;i<Model.All.Length;i++){
                if(registered[i]||Copies(i)>0)continue;
                registered[i]=true;
                count++;
            }
            return count;
        }
        internal void ReceiveExtraCar(int model){
            int active=car,serial=vin;
            AppendVehicle(Setup.Factory(model));
            Select(active,serial);
        }
        public bool Order(Setup delivery){
            if(delivery==null||(uint)delivery.car>=(uint)Model.All.Length)return false;
            int model=delivery.car,price=ShowroomStock.Price(model);
            if(credits<price)return false;
            ReceiveCar(delivery);
            credits-=price;
            return true;
        }
        void ReceiveCar(Setup delivery){
            int model=delivery.car;
            // Acquiring a previously borrowed car carries over its settings.
            // Paint is changed only on its active tune. Other slots survive.
            if(!registered[model]){
                registered[model]=true;
                Select(model);
                var target=Tune;
                target.paint=delivery.paint;target.finish=delivery.finish;target.enamel=delivery.enamel;
            }else AppendVehicle(delivery);
        }
        void AppendVehicle(Setup delivery){
                int model=delivery.car;
                int n=deliveries.Length;
                Array.Resize(ref deliveries,n+1);deliveries[n]=model;
                Select(model,n+1);
                Array.Resize(ref slots,Parked+1);Array.Resize(ref driven,Parked+1);
                Array.Resize(ref garage,(Parked+1)*3);
                Array.Resize(ref tyreStock,Parked+1);
                tyreStock[Parked]=DeliveryTyres(model)|(1<<delivery.tyre);
                for(int j=0;j<3;j++)garage[Parked*3+j]=delivery.Copy();
        }
        static void Expand<T>(ref T[] current,int previous,int count,int extras,int stride){
            if(current!=null&&previous==count&&current.Length==(count+extras)*stride)return;
            var resized=new T[(count+extras)*stride];
            if(current!=null){
                Array.Copy(current,resized,Math.Min(Math.Min(previous,count)*stride,current.Length));
                int n=Math.Min(extras*stride,current.Length-previous*stride);
                if(n>0)Array.Copy(current,previous*stride,resized,count*stride,n);
            }
            current=resized;
        }
        void RestoreCollection(){
            int count=Model.All.Length;
            bool previous=version<6;
            int old=previous?6:Limit(catalogue,0,count);
            if(old<=0)old=count;
            deliveries??=Array.Empty<int>();
            for(int i=0;i<deliveries.Length;i++)Restrict(ref deliveries[i],0,count-1);
            int extras=deliveries.Length;
            Expand(ref garage,old,count,extras,3);Expand(ref slots,old,count,extras,1);
            Expand(ref tyreStock,old,count,extras,1);
            Expand(ref driven,old,count,extras,1);Expand(ref registered,old,count,0,1);
            Expand(ref tunerRights,old,count,0,1);
            for(int i=0;i<count;i++)tunerRights[i]&=1|(DriftGarage.Includes(i)?2:0)|(Coachbuilder.HasAttack(i)?4:0);
            if(previous){
                for(int j=0;j<Math.Min(old,count);j++)registered[j]=true;
                credits=175000+Math.Min(240000,Math.Max(0,wins)*4000L);
            }
            catalogue=count;
            if(credits<0)credits=0;
            if(CollectionCount==0)registered[car]=true;
            Select(car,vin);
        }
    }
}
