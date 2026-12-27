using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        static Vector2 ProjectToDisplay(Matrix4x4 matrix,Vector3 p){
            Vector3 ndc=matrix.MultiplyPoint(p);
            return new Vector2(ndc.x*Screen.width,ndc.y*Screen.height)*.5f;
        }
        void CheckFloor(int i){
            var main=rig.camera.projectionMatrix*rig.camera.worldToCameraMatrix;
            var floor=Shader.GetGlobalMatrix("_PlaneVP");
            float gap=0;
            // The contact plane is invariant under the mirror transform.
            // Also sample a point above each corner to verify handedness.
            for(int j=0;j<8;j++){
                bool front=(j&2)==0;
                var car=display.model;
                float track=front?car.trackF:car.trackR;
                Vector3 p=new Vector3((j&1)==0?track*.5f:-track*.5f,
                    (j&4)==0?0:front?car.radiusF:car.radiusR,(front?.5f:-.5f)*car.wheelbase);
                Vector2 ground=ProjectToDisplay(floor,p);
                p.y=-p.y;
                gap=Mathf.Max(gap,(ProjectToDisplay(main,p)-ground).magnitude);
            }
            Verify(gap<.04f,$"plane {i} projection {gap:F5} px");
        }
        IEnumerator ShowroomFilm(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);rig.film.fixedMeter=true;
            int n=0;
            var atEnd=new WaitForEndOfFrame();
            detailFrom=Page.Dealer;Change(Page.Showcase);rotate=false;hidden=true;
            foreach(var shot in new[]{
                (3,-8f,-61f,12f,6f,7.97f),(2,82f,27f,5f,12f,7.88f),(5,15f,69f,16f,5f,7.96f)
            }){
                var (id,start,end,low,high,span)=shot;
                ChangeCar(id);yield return WaitFrames(3);
                for(int j=-5;j<220;j++){
                    float t=Mathf.Clamp01(j/219f);
                    t=Mathf.Lerp(t,Mathf.SmoothStep(0,1,t),.57f);
                    director.azimuth=Mathf.Lerp(start,end,t);
                    director.elevation=Mathf.Lerp(low,high,t);
                    director.radius=span-.558f*Mathf.Sin(Mathf.PI*t);
                    garageSlide=0;director.Studio(display,0,0,false,true,false);
                    yield return null;
                    yield return atEnd;
                    if(j<0)continue;
                    if(j%24==0)CheckFloor(n);
                    Texture2D frameImage=ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(inspectionOutput,$"{n:D5}.jpg"),frameImage.EncodeToJPG(94));
                    VFX.Drop(frameImage);n++;
                }
            }
            Verify(n==660,"studio moving frames "+n);
        }
        IEnumerator PolishCheck(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);rig.film.fixedMeter=true;
            if(suite=="varnish"){
                detailFrom=Page.Dealer;Change(Page.Showcase);ChangeCar(2);rotate=false;hidden=true;
                garageSlide=0;director.radius=7.75f;director.azimuth=42;director.elevation=10;
                yield return WaitFrames(2);
                director.Cut();director.Studio(display,0,0,false,true,false);
                foreach(int tone in new[]{3,7,1,2,6}){
                    for(int mode=0;mode<5;mode++){
                        var recipe=Setup.Factory(2);
                        recipe.paint=tone;recipe.finish=mode;recipe.accent=tone==3?10:15;
                        display.Fit(recipe);
                        yield return Expose($"Coat-{tone}-{mode}",5);
                        CheckFloor(tone*5+mode);
                    }
                }
                yield break;
            }
            int index=0;
            foreach(var test in new[]{
                (3,39f,12f,6.42f,Page.Dealer),(3,39f,12f,7.78f,Page.Showcase),
                (2,68f,5f,7.85f,Page.Showcase),(5,25f,14f,7.65f,Page.Showcase),
                (6,-57f,4f,7.96f,Page.Showcase),(11,-122f,9f,7.98f,Page.Showcase),
                (4,142f,17f,6.96f,Page.Showcase),(2,52f,8f,6.72f,Page.Garage),
                (3,-40f,13f,7.5f,Page.Parts),(5,50f,11f,6.11f,Page.Dealer),
                (3,-17f,15f,4.78f,Page.Showcase),(28,134f,4f,7.49f,Page.Showcase),
                (1,-60f,11f,7.91f,Page.Showcase),(0,34f,8f,6.92f,Page.Showcase),
                (3,42f,10f,6.42f,Page.Dealer),(5,-59f,7f,7.11f,Page.Showcase)
            }){
                var (id,yaw,pitch,distance,where)=test;
                detailFrom=Page.Dealer;
                if(where==Page.Dealer){ChangeCar(id);OpenDealer();}
                else {Change(where);ChangeCar(id);}
                rotate=false;hidden=where==Page.Showcase||where==Page.Dealer;
                director.azimuth=yaw;director.elevation=pitch;director.radius=distance;
                garageSlide=where==Page.Showcase?0:where==Page.Parts?.177f:.139f;
                bool offAxis=where==Page.Dealer||where==Page.Garage;
                yield return WaitFrames(2);
                director.Cut();
                director.Studio(display,garageSlide,0,false,where==Page.Showcase,offAxis);
                yield return Expose($"Finish-{index}",offAxis?30:10);
                CheckFloor(index);
                index++;
            }
        }
    }
}

