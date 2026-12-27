using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Rendered in the standalone player. Never use image readbacks for
        // the timing trial. All four modes follow the exact same replay.
        void EdgeShot(string label){
            var frame=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(inspectionOutput,label+".png"),frame.EncodeToPNG());
            VFX.Drop(frame);
            var e=rig.film.edges;
            float centre=e.centralShift==float.MaxValue?-1:e.centralShift;
            Debug.Log(System.FormattableString.Invariant($"EDGE {label} frame {Time.frameCount} t {reelTime:F4} age {e.Age} shift ({e.Offset.x:F7}, {e.Offset.y:F7}) near {e.bodyShift:F7} centre {centre:F7} downpour {rig.climate.heavy:F7}"));
        }
        // Check the actual depth orientation after MSAA and the film pass.
        // A depth texture may use a different Y convention from the display.
        void CheckEdgeDepth(string label){
            var history=rig.film.edges.History;
            var saved=RenderTexture.active;
            int h=history.height;
            var scan=new Texture2D(1,h,TextureFormat.RGBAFloat,false,true);
            try{
                RenderTexture.active=history;
                scan.ReadPixels(new Rect(history.width/2,0,1,h),0,0,false);
                float Z(float v)=>scan.GetPixel(0,Mathf.RoundToInt(v*h)).a;
                float road=Z(.087f),tail=Z(.399f),roof=Z(.514f),sky=Z(.792f);
                Debug.Log($"EDGE depth {label} road {road:F3} tail {tail:F3} roof {roof:F3} sky {sky:F3}");
                Verify(road>.2f&&road<18&&tail>.8f&&tail<16&&sky>road,label+" depth orientation");
            }finally{RenderTexture.active=saved;VFX.Drop(scan);}
        }
        IEnumerator StaticGrid(string label){
            var e=rig.film.edges;
            var wait=new WaitForEndOfFrame();
            yield return wait;
            e.Cut();
            for(int j=0;j<16;j++){
                e.reference=j;
                yield return null;yield return wait;
            }
            EdgeShot(label+"-Grid");
            Verify(e.Age==16,label+" sixteen independent film exposures");
            e.reference=-1;
            e.Cut();
        }
        IEnumerator SamplingMenu(){
            OpenSettings();optionTab=1;
            yield return Expose("Antialiasing-options",63);
            for(int mode=0;mode<=4;mode++){
                pilot.antialiasing=mode;ApplyOptions();
                var copy=JsonUtility.FromJson<Pilot>(JsonUtility.ToJson(pilot));copy.Validate();
                Verify(copy.antialiasing==mode,"sampling profile "+mode);
                yield return WaitFrames(4);
            }
            Back();ChangeCar(5);
            Change(Page.Showcase);detailFrom=Page.Dealer;rotate=false;hidden=true;garageSlide=0;
            var e=rig.film.edges;
            foreach(int quality in new[]{0,1,2,3}){
                pilot.quality=quality;pilot.antialiasing=0;ApplyOptions();
                yield return Expose("Studio-Auto-"+quality,49);
                Verify(e.TemporalFrame==(quality>=2)&&e.Active,"automatic preset "+quality);
            }
            pilot.antialiasing=EdgeResolve.Off;ApplyOptions();
            yield return WaitFrames(5);
            Verify(!e.Active&&!rig.camera.allowMSAA,"all sampling disabled");
            pilot.antialiasing=EdgeResolve.Hardware;ApplyOptions();
            yield return WaitFrames(5);
            Verify(!e.Active&&rig.camera.allowMSAA&&QualitySettings.antiAliasing==4,"hardware only");
            pilot.antialiasing=EdgeResolve.Temporal;pilot.art=1;ApplyOptions();
            yield return Expose("Studio-Ink",15);
            Verify(!e.TemporalFrame&&e.Active,"ink spatial fallback");
        }

        // Scrubbing to a timestamp alone loses the damped chase camera's
        // roll and pitch. Preserve its actual transforms with each sample.
        struct SampleLens
        {
            internal float t,fov,focus;
            internal Vector3 eye;
            internal Quaternion direction;
            internal SampleLens(ClubGame game){
                var camera=game.rig.camera;
                t=game.reelTime;eye=camera.transform.position;direction=camera.transform.rotation;
                fov=camera.fieldOfView;focus=game.rig.film.focalDistance;
            }
            internal void Restore(Camera camera){
                camera.transform.SetPositionAndRotation(eye,direction);
                camera.fieldOfView=fov;
            }
        }
        IEnumerator SamplingChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=suite=="aacost";
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            if(suite=="aascope"){yield return SamplingMenu();yield break;}
            var e=rig.film.edges;
            var wait=new WaitForEndOfFrame();
            foreach(var (key,venue,car,paint,time,sky,start,view) in new[]{
                ("Wiper",3,5,7,DayPart.Morning,Sky.Storm,6.12f,Viewpoint.Cockpit),
                ("Chrome",3,5,7,DayPart.Morning,Sky.Day,51.04f,Viewpoint.Free),
                ("Field",6,2,3,DayPart.Noon,Sky.Day,6.32f,Viewpoint.Chase),
                ("Night",10,2,3,DayPart.Night,Sky.Day,50.23f,Viewpoint.Free),
                ("Rain",10,5,7,DayPart.Night,Sky.Storm,9.51f,Viewpoint.Chase)
            }){
                if((key=="Wiper")!=(suite=="aawiper"))continue;
                if(suite=="aacost"&&view==Viewpoint.Free)continue;
                ChangeCar(car);pilot.garage[pilot.SlotIndex]=Setup.Factory(car);
                pilot.garage[pilot.SlotIndex].paint=paint;
                pilot.plan=new WeekendPlan{laps=3,course=venue,mode=Discipline.Sprint,level=3,grid=8,sky=sky,period=time};
                inspectionDt=.35f;StartWeekend(true);
                yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                while(!started||race.time<start+8)yield return null;
                Change(Page.Pause);StartReplay();
                hidden=true;play=false;rate=1;inspectionDt=1f/60;subject=0;captureVideo=true;
                SetAngle(view);rig.film.fixedMeter=suite!="aacost";
                if(view==Viewpoint.Free){
                    director.PhotoDefault();
                    director.azimuth=key=="Night"?148:27;
                    director.elevation=key=="Night"?4:.82f;director.zoom=1.01f;
                    director.offset=new Vector2(.24f,.172f);
                }
                float yaw=director.azimuth;
                var matched=new SampleLens[25];
                SampleLens locked=default;
                void Match(Camera camera){
                    locked.Restore(camera);
                    rig.film.focalDistance=locked.focus;
                }
                if(suite=="aaframe"){
                    Scrub(start);yield return WaitFrames(20);
                    locked=new SampleLens(this);e.matchTrialLens=Match;
                }
                Verify(cars.Length==8&&start+5.4f<tape.End,key+" sample coverage");
                foreach(var (tag,mode) in new[]{
                    ("Hardware",EdgeResolve.Hardware),("Spatial",EdgeResolve.Spatial),
                    ("Auto",EdgeResolve.Auto),("Again",EdgeResolve.Hardware)
                }){
                    if(tag=="Again"&&suite!="aacost")continue;
                    pilot.antialiasing=mode;ApplySampling();
                    director.azimuth=yaw;Scrub(start);
                    yield return WaitFrames(12);
                    if(suite=="aacost"){
                        play=true;
                        yield return TestInterval(key+"-"+tag,240);
                        play=false;
                        Verify(Mathf.Abs((reelTime-start)*60-282)<1.2f,key+" matched replay "+tag);
                    }else if(suite=="aaflow"||suite=="aawiper"){
                        play=true;
                        for(int j=1;j<=24;j++){
                            if(view==Viewpoint.Free)director.azimuth=yaw-.174f*j;
                            yield return null;yield return wait;
                            if(j>16){
                                matched[j]=new SampleLens(this);
                                EdgeShot($"{key}-{j:00}-{tag}");
                                if(view==Viewpoint.Chase&&mode==EdgeResolve.Auto&&j==20)CheckEdgeDepth(key);
                            }
                        }
                        play=false;
                        Verify(Mathf.Abs((reelTime-start)*60-24)<.1f,key+" 60 Hz sequence "+tag);
                        if(mode!=EdgeResolve.Auto)continue;
                        for(int j=17;j<=24;j++){
                            if(view==Viewpoint.Free)director.azimuth=yaw-.174f*j;
                            locked=matched[j];e.matchTrialLens=Match;
                            Scrub(locked.t);
                            yield return WaitFrames(4);
                            yield return StaticGrid($"{key}-{j:00}");
                        }
                    }else if(mode==EdgeResolve.Auto){
                        yield return wait;
                        e.Cut();
                        for(int j=0;j<=32;j++){
                            if(j==32&&key=="Chrome")rig.film.exportPhoto=true;
                            yield return null;yield return wait;
                            if(j==0)EdgeShot(key+"-Cut");
                            if(j==25||j==27||j==31)EdgeShot(key+"-Phase"+j);
                        }
                        EdgeShot(key+"-Auto");
                        Verify(e.Age==33,key+" temporal accumulation with shutter disabled");
                        if(key=="Chrome"){
                            var photo=rig.film.exported;
                            Verify(photo&&photo.width==Screen.width&&photo.height==Screen.height,"SDR photo without HUD");
                            if(photo)File.WriteAllBytes(Path.Combine(inspectionOutput,"Chrome-Photo.png"),photo.EncodeToPNG());
                            VFX.Drop(photo);rig.film.exported=null;
                        }
                        yield return null;
                        yield return StaticGrid(key);
                        // First sample after a real change of camera.
                        e.matchTrialLens=null;
                        SetAngle(Viewpoint.Cockpit);
                        yield return null;yield return wait;
                        Verify(e.Age==1&&e.Offset==Vector2.zero,key+" cut clears history");
                        EdgeShot(key+"-Inside");
                    }else yield return Expose(key+"-"+tag,6);
                }
                e.matchTrialLens=null;
                rig.film.fixedMeter=false;captureVideo=false;Back();yield return ReturnToClub();
            }
        }
    }
}
