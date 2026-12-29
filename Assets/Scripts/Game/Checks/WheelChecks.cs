using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator PrototypeArches(){
            if(!Pilot.Trial)yield break;
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);rig.film.fixedMeter=true;
            foreach(string file in new[]{"Porsche963","Ferrari499P","Hybrid"}){
                int id=System.Array.FindIndex(Model.All,m=>m.file==file);
                bool liner=file=="Hybrid";
                pilot.registered[id]=true;pilot.slots[id]=0;pilot.garage[id*3]=Setup.Factory(id);
                hidden=false;Change(Page.Garage);ChangeCar(id);rotate=false;
                yield return Expose(file+"-Garage",42);
                Verify(display.wheelhouse.enabled==liner,"garage arches "+file);
                detailFrom=Page.Garage;Change(Page.Showcase);rotate=false;hidden=true;garageSlide=0;
                foreach(int angle in new[]{31,142,4}){
                    director.azimuth=angle;director.elevation=angle==4?68:20;director.radius=7.2f;
                    director.Cut();director.Studio(display,0,0,false,true);
                    yield return Expose(file+"-"+angle,16);
                    Verify(display.wheelhouse.enabled==liner,"showroom arches "+file);
                    for(int i=0;i<4;i++)Verify(display.DiscSeated(i),"wheel "+file+" "+i);
                }
            }
        }
        IEnumerator WheelChecks(){
            FramePacer.Set(60);rig.film.fixedMeter=true;
            Change(Page.Showcase);detailFrom=Page.Dealer;rotate=false;hidden=true;garageSlide=0;
            bool pair=suite=="wheelpair";
            var end=new WaitForEndOfFrame();
            for(int j=0;j<Model.All.Length;j++){
                ChangeCar(j);
                string code=Current.file;
                Verify(display.wheelhouse&&display.wheelhouse.transform.parent==display.hull,"fitted chassis "+code);
                bool fitted=display.wheelhouse.enabled;
                Verify(fitted==(code!="Ferrari499P"&&code!="Porsche963"),"factory wheel wells "+code);
                for(int v=0;v<(pair?3:1);v++){
                    var recipe=Setup.Factory(j);
                    if(v==1){recipe.rims=3;recipe.ride=-36;recipe.camberF=42;}
                    if(v==2){recipe.ride=20;recipe.rims=2;}
                    display.Fit(recipe);
                    var p=CarPose.Static(Current);
                    if(v==1){p.wheelTurn=new Vector4(.57f,.47f,0,0);p.travel.x=.038f;}
                    if(v==2){p.wheelTurn=new Vector4(-.46f,-.58f,0,0);p.travel.y=-.051f;}
                    display.Pose(p);
                    director.azimuth=v==0?89:v==1?-51:139;
                    director.elevation=v==0?1.2f:v==1?5.32f:7.86f;
                    director.radius=7.43f;
                    director.Cut();director.Studio(display,0,0,false,true);
                    for(int f=0;f<4;f++)Verify(display.DiscSeated(f),"hub "+j+"."+v+"."+f);
                    for(int layer=0;layer<(pair?2:1);layer++){
                        display.wheelhouse.enabled=pair?layer==1:fitted;
                        yield return WaitFrames(layer==0?7:3);
                        yield return end;
                        var image=ScreenCapture.CaptureScreenshotAsTexture();
                        string file=code+"-"+v+"-"+(display.wheelhouse.enabled?"on":"off");
                        File.WriteAllBytes(Path.Combine(inspectionOutput,file+".jpg"),image.EncodeToJPG(96));
                        VFX.Drop(image);
                    }
                }
                display.wheelhouse.enabled=fitted;
            }
        }
    }
}
