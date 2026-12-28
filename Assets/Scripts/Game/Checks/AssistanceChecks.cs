using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        void CheckPointer(){
            var lens=new Director(rig);
            var pointer=new Actions();
            float Sweep(int fps,float rate,Viewpoint seat=Viewpoint.Chase){
                lens.ResetHead();
                int steps=fps/2;
                pointer.glance=new Vector2(360f/steps,0);
                for(int i=0;i<steps;i++)lens.Head(pointer,seat,false,false,1f/fps,rate);
                pointer.glance=Vector2.zero;
                for(int i=0;i<fps/3;i++)lens.Head(pointer,seat,false,false,1f/fps,rate);
                return lens.Sight.x;
            }
            float normal=Sweep(60,1);
            Verify(Mathf.Abs(normal-56.88f)<.4f&&Mathf.Abs(Sweep(30,1)-Sweep(144,1))<.3f,
                $"pointer yaw per 360 logical pixels {normal:F2} deg, 30–144 Hz");
            Verify(Mathf.Abs(Sweep(60,.5f)-normal*.5f)<.3f&&Mathf.Abs(Sweep(60,2)-normal*2)<.5f,
                "mouse sensitivity range");
            Verify(Mathf.Abs(Sweep(60,1,Viewpoint.Cockpit)-28.08f)<.3f,"gentle cockpit yaw");
            lens.ResetHead();pointer.glance=new Vector2(9000,0);
            lens.Head(pointer,Viewpoint.Chase,false,false,1/60f);
            pointer.glance=Vector2.zero;
            for(int i=0;i<15;i++)lens.Head(pointer,Viewpoint.Chase,false,false,1/60f);
            Verify(lens.Sight.x>1&&lens.Sight.x<18,"single pointer burst bounded");
            Verify(Actions.ScrollSteps(1,false)==1&&Actions.ScrollSteps(-120,true)==-1&&
                   Actions.ScrollSteps(.125f,false)==.125f,"normalised, Windows-native and fractional wheel deltas");
            lens.radius=7.3f;
            lens.Turn(0,0,lens.DetailZoom(1,100,1),true);
            Verify(lens.radius>6.6f&&lens.radius<6.85f,"showroom one-detent dolly");
            lens.Turn(0,0,lens.DetailZoom(-1,100,1.1f),true);
            Verify(Mathf.Abs(lens.radius-7.3f)<.001f,"one detent back restores framing");
            for(int i=0;i<18;i++)lens.Turn(0,0,lens.DetailZoom(1,100,2+i/120f),true);
            Verify(lens.radius>5&&lens.radius<6,"touchpad inertia bounded");
        }

        static float FrameMean(){
            var frame=ScreenCapture.CaptureScreenshotAsTexture();
            var pixels=frame.GetPixels32();
            double sum=0;
            for(int i=0;i<pixels.Length;i++){
                var c=pixels[i];sum+=.2126*c.r+.7152*c.g+.0722*c.b;
            }
            VFX.Drop(frame);
            return (float)(sum/(255*pixels.Length));
        }

        IEnumerator AssistanceChecks(){
            CheckPointer();
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);rig.film.fixedMeter=true;
            pilot.aids.corner=2;pilot.aids.slowing=2;
            var saved=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(pilot));
            saved.Validate();
            Verify(saved.aids.corner==2&&saved.aids.slowing==2&&saved.mouseLook==100&&saved.showcaseZoom==100,
                "guidance and camera settings survive a profile round trip");
            saved.aids.corner=19;saved.aids.slowing=-5;saved.mouseLook=0;saved.showcaseZoom=0;
            saved.Validate();
            Verify(saved.aids.corner==3&&saved.aids.slowing==0&&saved.mouseLook==100&&saved.showcaseZoom==100,
                "legacy sensitivity and invalid settings safely normalised");
            OpenSettings();yield return Expose("Assistance",33);
            optionTab=2;yield return Expose("Pointer",26);
            foreach(bool pavilion in new[]{true,false}){
                int car=pavilion?2:0;
                string venue=pavilion?"Pavilion":"Atelier";
                ChangeCar(car);detailFrom=pavilion?Page.Dealer:Page.Garage;
                Change(Page.Showcase);rotate=false;garageSlide=0;
                director.azimuth=29;director.elevation=9;director.radius=7.45f;
                if(display.LowBeam)display.ToggleLights();
                display.MoveLights(0);
                yield return Expose(venue+"-Controls",28);
                hidden=true;
                director.Studio(display,0,0,false,true);
                yield return Expose(venue+"-Day",7);
                yield return new WaitForEndOfFrame();
                float day=FrameMean();
                SetDarkRoom(true);display.MoveLights(0);
                yield return Expose(venue+"-Low",12);
                yield return new WaitForEndOfFrame();
                float lit=FrameMean();
                Verify(rig.ViewingLights&&display.Beam>.99f&&Shader.GetGlobalInt("_LightCount")==1,
                    venue+" uses the car's own low beams");
                display.ToggleLights();display.MoveLights(0);
                yield return Expose(venue+"-Off",10);
                yield return new WaitForEndOfFrame();
                float dim=FrameMean();
                Debug.Log($"SHOWROOM {venue}  day {day:F4}  dipped {lit:F4}  off {dim:F4}");
                Verify(lit<day*.8f&&dim>.01f&&lit>dim+.0003f&&Shader.GetGlobalInt("_LightCount")==0,
                    venue+" shaded room and independent lamp control");
                display.ToggleLights();display.MoveLights(0);
                director.azimuth=141;director.Studio(display,0,0,false,true,false,true);
                yield return Expose(venue+"-Rear",11);
                SetDarkRoom(false);display.MoveLights(0);
                yield return WaitFrames(4);
                Verify(!rig.ViewingLights&&!display.LowBeam&&Shader.GetGlobalFloat("_StudioDark")==0,
                    venue+" prior lighting restored");
                SetDarkRoom(true);yield return WaitFrames(2);
                Change(Page.Setup);
                yield return WaitFrames(2);
                Verify(!darkRoom&&!rig.ViewingLights&&!display.LowBeam,"leaving inspection restores daylight");
            }
        }
    }
}
