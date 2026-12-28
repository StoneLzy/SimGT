using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // A licence belongs to the model, but a complete car and an A/B/C
        // sheet belong to one VIN. A different gearbox or set of tyres does
        // not change the silhouette or livery of the delivered edition.
        static bool StillWears(Setup car,Setup order)=>
            car.paint==order.paint&&car.accent==order.accent&&car.finish==order.finish&&
            car.stripes==order.stripes&&car.rimPaint==order.rimPaint&&car.rims==order.rims&&
            car.arches==order.arches&&car.ride==order.ride&&car.splitter==order.splitter&&
            car.wing==order.wing&&car.skirts==order.skirts&&car.diffuser==order.diffuser&&
            car.number==order.number&&car.SameDesign(order);

        Texture2D PortraitForRow(int row){
            int id=pilot.ChassisOf(row);
            int rights=pilot.tunerRights[id];
            if(rights!=0){
                var t=pilot.garage[row*3+pilot.slots[row]];
                for(int kind=1;kind>=0;kind--){
                    if((rights&(1<<kind))==0)continue;
                    var order=Edition.For(id,kind==1);
                    if(order!=null&&StillWears(t,order.build)){
                        var portrait=Motif(order.portrait);
                        if(portrait)return portrait;
                    }
                }
            }
            return Profile(id);
        }
        void GaragePortrait(int row,float x,float y,float width,Color tint){
            Texture2D tex=PortraitForRow(row);
            if(!tex){ModelPhoto(pilot.ChassisOf(row),x,y,width,tint);return;}
            Image(pool,x,y+width*.231f,width,width*.18f,Shade(.76f*tint.a));
            Photo(tex,x,y,width,width*.39583333f,tint);
        }
    }
}
