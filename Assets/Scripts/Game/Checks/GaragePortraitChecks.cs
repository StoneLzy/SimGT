using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Screenshot readback belongs only to this offline suite. The garage
        // consumes the finished GPU texture without a GPU-to-CPU transfer.
        IEnumerator InspectGarageCard(int row,int slot,string label,Action<RenderTexture,int> save){
            RenderTexture image=null;
            for(int i=0;i<100;i++){
                image=PortraitForRow(row,slot) as RenderTexture;
                if(image&&image.IsCreated())break;
                yield return null;
            }
            Verify(image&&image.IsCreated(),label+" materialized");
            if(!image||!image.IsCreated())yield break;
            var previous=RenderTexture.active;
            var tex=new Texture2D(image.width,image.height,TextureFormat.RGBA32,false,false);
            try{
                RenderTexture.active=image;
                tex.ReadPixels(new Rect(0,0,image.width,image.height),0,0);
                tex.Apply();
                int detail=0,opaque=0,n=0,signature=0;
                foreach(var c in tex.GetPixels32()){
                    if(c.a>=128)opaque++;
                    if(c.a>0&&c.a<255)detail++;
                    unchecked{signature=signature*31+c.r*256+c.g*7+c.b+c.a;}
                    n++;
                }
                Verify(opaque>n*.09f&&opaque<n*.74f&&detail>30,label+" cutout "+opaque+"/"+n);
                File.WriteAllBytes(Path.Combine(inspectionOutput,label+".png"),tex.EncodeToPNG());
                save(image,signature);
            }finally{RenderTexture.active=previous;VFX.Drop(tex);}
        }

        IEnumerator GaragePortraitChecks(){
            if(!Pilot.Trial)yield break;
            int id=Array.FindIndex(Model.All,m=>m.file=="GRSupra");
            Verify(id==55,"GR Supra independent road car");
            if(id<0)yield break;
            pilot.credits=50000000;pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);
            pilot.registered[id]=true;pilot.slots[id]=0;
            pilot.garage[id*3]=Setup.Factory(id);
            ChangeCar(id);detailFrom=Page.Garage;Change(Page.Showcase);hidden=true;rotate=false;
            director.radius=7.46f;director.azimuth=31;director.elevation=8;director.Cut();
            director.Studio(display,0,0,false,true);
            if(!display.LowBeam)ToggleDisplayLamps();
            yield return Expose("A90-Lamps",24);
            if(display.LowBeam)ToggleDisplayLamps();
            for(int wing=0;wing<=2;wing++){
                var test=Setup.Factory(id);test.wing=wing;ShowPreview(test);director.Cut();
                // Cut resets the driving rig. The showroom's separate spring
                // needs a zero time step for identical rear three-quarter views.
                director.azimuth=-139;director.elevation=8;
                director.Studio(display,0,0,false,true);
                yield return Expose("A90-Wing"+wing,12);
                var eye=rig.camera.transform.position;
                Verify(eye.x< -3&&eye.z< -3,"A90 rear quarter "+wing);
                Verify(display.wing.gameObject.activeSelf==(wing==1)&&display.blade.gameObject.activeSelf==(wing==2),
                    "A90 single rear wing "+wing);
            }
            hidden=false;Change(Page.Garage);ChangeCar(id);rotate=false;
            yield return WaitFrames(5);
            Verify(PortraitForRow(id,0)==Profile(id),"stock catalogue unchanged");
            var blue=Setup.Factory(id);blue.enamel=0x0066cd+1;blue.rims=7;blue.wing=1;
            blue.ride=-23;blue.SelectArches(2);
            var line=Mark.New(0,Stencil.Band,27,0xecebde);
            line.w=914;line.h=59;line.y=-177;blue.AddMark(line);
            var gold=blue.Copy();gold.enamel=0xf7b127+1;gold.rims=9;gold.wing=2;
            gold.tyre=(int)Tyre.SportSoft;
            Change(Page.Parts);bench.Set(blue);bench.Switch(1);bench.Set(gold);bench.Switch(0);
            Verify(StoreWork(),"save two independent garage sheets");
            CloseWorkshop();Change(Page.Garage);ChangeCar(id);rotate=false;
            yield return WaitFrames(8);
            RenderTexture first=null,second=null,copy=null,edited=null;
            int a=0,b=0,c=0,d=0;
            yield return InspectGarageCard(id,0,"Card-A",(tex,hash)=>{first=tex;a=hash;});
            yield return InspectGarageCard(id,1,"Card-B",(tex,hash)=>{second=tex;b=hash;});
            Verify(first&&second&&first!=second&&a!=b,"different sheets have distinct images");
            var red=Setup.Factory(id);red.enamel=0xb11534+1;red.rims=11;red.alloy=0xfbe6b4+1;
            Verify(pilot.Order(red),"deliver second A90");
            int row=pilot.Parked;
            Verify(row!=id&&pilot.Serial(row)!=0,"second VIN");
            ChangeCar(id,pilot.Serial(row));
            yield return InspectGarageCard(row,0,"Card-VIN2",(tex,hash)=>{copy=tex;c=hash;});
            Verify(copy&&copy!=first&&c!=a&&c!=b,"same model, other VIN");
            yield return Expose("Garage-Delivered",25);
            Change(Page.Parts);var green=bench.Edit.Copy();green.enamel=0x27834b+1;green.rims=3;
            green.wing=2;green.splitter=1;green.SelectArches(1);
            bench.Set(green);Verify(StoreWork(),"update same VIN and sheet");
            CloseWorkshop();Change(Page.Garage);ChangeCar(id,pilot.Serial(row));rotate=false;
            yield return InspectGarageCard(row,0,"Card-Edited",(tex,hash)=>{edited=tex;d=hash;});
            Verify(edited&&d!=c&&first==PortraitForRow(id,0)&&second==PortraitForRow(id,1),"targeted invalidation");
            Change(Page.Home);yield return WaitFrames(8);Change(Page.Garage);rotate=false;
            yield return Expose("Garage-Reopen",20);
            Verify(edited&&PortraitForRow(row,0)==edited,"reopened garage retained custom picture");
            OpenGarageIndex();yield return Expose("Garage-Copies",26);
            Verify(display.root.GetComponentInChildren<Renderer>().gameObject.layer!=15&&
                rig.camera.enabled&&rig.camera.cullingMask!=(1<<15),"main view restored");
        }
    }
}
