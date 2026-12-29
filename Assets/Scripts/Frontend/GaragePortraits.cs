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
                for(int kind=2;kind>=0;kind--){
                    if((rights&(1<<kind))==0)continue;
                    var order=Edition.For(id,kind==1,kind==2);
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
            // Track previews also have a stage. The isolated portrait camera
            // can service those views without rendering during a race.
            bool visible=page==Page.Home||page==Page.Garage||page==Page.Parts||
                page==Page.World||page==Page.Region||page==Page.Races||page==Page.Cup||page==Page.Grid;
#if SIMGT_ONLINE
            visible|=page==Page.Lobby;
#endif
            garagePortraitCache?.Tick(this,visible&&rig!=null);
        }
        void ReleaseGaragePortraits(){
            garagePortraitCache?.Dispose();garagePortraitCache=null;portraitFactory=null;
        }
        void GaragePortrait(int row,float x,float y,float width,Color tint,int slot=-1){
            Texture tex=PortraitForRow(row,slot<0?pilot.slots[row]:slot);
            if(!tex){ModelPhoto(pilot.ChassisOf(row),x,y,width,tint);return;}
            Image(pool,x,y+width*.231f,width,width*.18f,Shade(.76f*tint.a));
            Photo(tex,x,y,width,width*.39583333f,tint);
        }
    }
}
