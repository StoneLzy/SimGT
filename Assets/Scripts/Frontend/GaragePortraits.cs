using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        GaragePortraitCache garagePortraitCache;
        Setup[] portraitFactory;
        // Keep non-visual changes (engine, differential, gearbox) free.
        // Compare the marks themselves, including lettering and order.
        static bool StillWears(Setup car,Setup order)=>
            car.car==order.car&&car.paint==order.paint&&car.accent==order.accent&&car.finish==order.finish&&
            car.stripes==order.stripes&&car.rimPaint==order.rimPaint&&car.rims==order.rims&&
            car.ride==order.ride&&car.RearRide==order.RearRide&&car.roof==order.roof&&
            car.camberF==order.camberF&&car.camberR==order.camberR&&car.toeF==order.toeF&&car.toeR==order.toeR&&
            car.wing==order.wing&&car.splitter==order.splitter&&car.tyre==order.tyre&&
            car.number==order.number&&car.SameBody(order)&&car.SameDesign(order);

        Texture PortraitForRow(int row,int slot){
            int id=pilot.ChassisOf(row);
            var t=pilot.garage[3*row+slot];
            int rights=pilot.tunerRights[id];
            if(rights!=0){
                for(int kind=1;kind>=0;kind--){
                    if((rights&(1<<kind))==0)continue;
                    var order=Edition.For(id,kind==1);
                    if(order!=null&&StillWears(t,order.build)){
                        var portrait=Motif(order.portrait);
                        if(portrait)return portrait;
                    }
                }
            }
            portraitFactory??=new Setup[Model.All.Length];
            var stock=portraitFactory[id]??=Setup.Factory(id);
            if(!StillWears(t,stock)){
                garagePortraitCache??=new GaragePortraitCache();
                var custom=garagePortraitCache.Request(pilot.Serial(row),slot,t,pilot.card.plate);
                if(custom)return custom;
            }
            return Profile(id);
        }
        void QueueGaragePortrait(int row,int slot){
            if(pilot!=null&&(uint)row<(uint)pilot.slots.Length&&(uint)slot<3u)PortraitForRow(row,slot);
        }
        void TickGaragePortraits(){
            garagePortraitCache?.Tick(this,stage!=null&&stage.venue==-1&&rig!=null&&
                (page==Page.Home||page==Page.Garage||page==Page.Parts));
        }
        void ReleaseGaragePortraits(){
            garagePortraitCache?.Dispose();garagePortraitCache=null;portraitFactory=null;
        }
        void GaragePortrait(int row,float x,float y,float width,Color tint){
            Texture tex=PortraitForRow(row,pilot.slots[row]);
            if(!tex){ModelPhoto(pilot.ChassisOf(row),x,y,width,tint);return;}
            Image(pool,x,y+width*.231f,width,width*.18f,Shade(.76f*tint.a));
            Photo(tex,x,y,width,width*.39583333f,tint);
        }
    }
}
