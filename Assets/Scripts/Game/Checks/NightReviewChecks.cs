using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    // Standalone QA for the actual Pause -> Instant replay route. Only read
    // back the primary lens. The first frame, not a restored still, matters.
    public sealed partial class ClubGame
    {
        IEnumerator NightReviewChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.mirror=false;pilot.guide=false;pilot.ghost=false;pilot.braking=false;
            pilot.exposure=100;pilot.speedBlur=true;pilot.art=0;pilot.view=0;
            var ready=new WaitForEndOfFrame();
            var meter=new Texture2D(2,1,TextureFormat.RGBAFloat,false,true);
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"nightreview.csv"));
            log.WriteLine("file,mode,frame,t,station,subject,view,rate,running,cut,shot,depth,fov,px,py,ppm,eyeX,eyeY,eyeZ,carX,carY,carZ,speed,lamp,night,rain,roof,water,wakes,air,zone,strength,fog,mesh,lod,drawn,age,blur,focus,maxDisc,gainR,gainG,gainB,longEV,sceneEV,exposure,mirror,vehicleRays,edges");
            string climate="";
            float step=1f/60;
            bool movie=suite=="nighttake";
            bool quick=movie||suite=="nightseek";
            if(movie){
                pilot.audio.music=0;
                mixCapture=rig.camera.gameObject.AddComponent<MixCapture>();
            }
            void Note(string key,int i,bool write,bool png=false){
                var m=frame[Watch];
                var c=cars[Watch];
                var l=rig.film;var cam=rig.camera;
                Vector3 eye=cam.transform.position;
                var point=m.pose.center+m.pose.Orientation*new Vector3(0,c.model.height*.487f,c.model.BumperBias);
                var screen=cam.WorldToScreenPoint(point);
                float ppm=cam.pixelHeight*.5f/Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f)/Mathf.Max(.01f,screen.z);
                var w=rig.climate;
                float t=ReplayView?reelTime:race.time;
                int shot=ReplayView&&Lens==Viewpoint.Trackside?director.ShotIndex(t):-1;
                Vector4 path=Shader.GetGlobalVector("_LensPath");
                float fog=Shader.GetGlobalVector("_Mist").w;
                float planar=Shader.GetGlobalFloat("_MirrorsActive");
                Color fast=default,slow=default;
                if(l.Reading){
                    var prior=RenderTexture.active;
                    try{
                        RenderTexture.active=l.Reading;
                        meter.ReadPixels(new Rect(0,0,2,1),0,0,false);
                        fast=meter.GetPixel(0,0);slow=meter.GetPixel(1,0);
                    }finally{RenderTexture.active=prior;}
                }
                string name="";
                if(write){
                    name=$"{climate}-{key}-{i:D3}."+(png?"png":"jpg");
                    var image=ScreenCapture.CaptureScreenshotAsTexture();
                    try{File.WriteAllBytes(Path.Combine(inspectionOutput,name),png?image.EncodeToPNG():image.EncodeToJPG(98));}
                    finally{VFX.Drop(image);}
                }
                log.WriteLine(FormattableString.Invariant($"{name},{climate}-{key},{i},{t:F6},{m.station:F3},{Watch},{Lens},{(ReplayView?rate:1):F3},{(ReplayView&&!play?0:1)},{(director.CutThisFrame?1:0)},{shot},{screen.z:F4},{cam.fieldOfView:F5},{screen.x:F3},{Screen.height-screen.y:F3},{ppm:F3},{eye.x:F4},{eye.y:F4},{eye.z:F4},{point.x:F4},{point.y:F4},{point.z:F4},{m.pose.speed:F4},{m.pose.lampTravel:F3},{w.night:F5},{w.rainfall:F5},{rig.shelter:F4},{rig.roadFilm:F5},{effects.spray.wakes},{(l.rainAir!=null&&l.rainAir.Active?1:0)},{path.x:F4},{path.y:F5},{fog:F7},{c.DrawnMesh},{c.LensBands},{c.DrawnBands},{l.edges.Age},{l.motion:F5},{l.focalDistance:F4},{l.maxDisc:F4},{fast.r:F5},{fast.g:F5},{fast.b:F5},{fast.a:F5},{slow.b:F5},{l.exposure:F5},{planar},{rig.ReceiverCount},{l.edges.setting}"));
            }
            IEnumerator Region(string tag,int count,int every=16,int warm=0){
                int fromCut=200;
                for(int i=-warm;i<count;i++){
                    yield return null;
                    yield return ready;
                    fromCut=director.CutThisFrame?0:fromCut+1;
                    if(i<0)continue;
                    Note(tag,i,i<2||i==count-1||fromCut<3||every!=0&&i%every==0);
                }
                log.Flush();
            }
            IEnumerator At(string tag,Viewpoint lens,float at,int n=12,int every=0,int warm=0){
                SetAngle(lens);rate=1;Scrub(at-(warm+1)*step);ToggleReplay();
                yield return Region(tag,n,every,warm);
            }
            void Components(string k){
                rig.film.rainAir.disabled=k=="Air";
                rig.film.rainAir.factors=k=="Masts"?new Vector4(1,0,1,1):
                    k=="Beams"?new Vector4(1,1,0,1):Vector4.one;
                Shader.SetGlobalFloat("_OmitFalling",k=="Streaks"?1:0);
                rig.film.defocusTest=k=="Focus";
                rig.planar=k!="Floor";pilot.speedBlur=k!="Shutter";
                rig.probeTest=k=="Cube"?2:0;
                rig.rainMist=k=="Clear"?0:2;
                effects.spray.enabled=k!="Wake";
                effects.rain.enabled=k!="Drops";
                foreach(var item in cars)item.detailProbe=k=="FullMesh"?0:-1;
            }
            IEnumerator Isolate(string prefix,float at){
                SetAngle(Viewpoint.Trackside);rate=1;
                foreach(string layer in new[]{"Raw","Air","Masts","Beams","Clear","Focus","Wake","Drops","Streaks","Shutter","Floor","Cube","FullMesh","Repeat"}){
                    Components(layer);
                    // Equal warm-up and cubemap parity for every moving sample.
                    Scrub(at-12*step);ToggleReplay();
                    for(int j=0;j<12;j++){yield return null;yield return ready;}
                    Note(prefix+layer,0,true,true);log.Flush();
                }
            }
            try{
                foreach(var condition in new[]{Sky.Storm,Sky.Rain}){
                    if(quick&&condition!=Sky.Storm)continue;
                    climate=condition.ToString();
                    bool downpour=condition==Sky.Storm;
                    int id=downpour?5:2;
                    pilot.plan=new WeekendPlan{laps=3,course=10,grid=8,level=3,mode=Discipline.Sprint,
                        period=DayPart.Night,sky=condition};
                    ChangeCar(id);pilot.garage[pilot.SlotIndex]=Setup.Factory(id);
                    pilot.garage[pilot.SlotIndex].paint=downpour?7:3;
                    assistCheck=true;testDrive=default;inspectionDt=.321f;
                    StartWeekend();yield return WaitPage(Page.Run,1800);
                    if(page!=Page.Run)yield break;
                    hud=false;
                    while(page==Page.Run&&(!started||race.time<10.52f))yield return null;
                    if(page!=Page.Run)yield break;
                    // Same 60 Hz update and presentation as the paired replay.
                    recordingReel=true;inspectionDt=step;
                    yield return Region("Drive",48,8,32);
                    float last=race.time;
                    // Restore normal UI and pause before using the exact action
                    // bound to Instant replay. Do not seed a replay camera.
                    recordingReel=false;inspectionDt=.423f;
                    while(page==Page.Run&&race.time<31.54f)yield return null;
                    Change(Page.Pause);yield return WaitFrames(5);
                    captureVideo=true;inspectionDt=step;
                    if(movie)OpenReelSound();
                    StartReplay();
                    Verify(playFrom==Page.Pause&&page==Page.Playback&&play&&Lens==Viewpoint.Trackside,
                        climate+" opened instant replay from pause");
                    if(!ReplayView)yield break;
                    if(movie){
                        // No pre-seek, manual edit, lens override or artificial
                        // warm-up. Keep the actual first frame and all cuts.
                        hidden=true;recordingReel=true;
                        const int total=15*60;
                        int edits=0,gaps=0;
                        float prior=reelTime;
                        for(int j=0;j<total;j++){
                            yield return null;yield return ready;
                            if(Mathf.Abs(reelTime-prior-step)>.0001f||!play||rate!=1
                               ||Lens!=Viewpoint.Trackside||subject!=0||!ReplayView)gaps++;
                            if(director.CutThisFrame)edits++;
                            prior=reelTime;
                            mixCapture.Print(sound.motor);
                            Note("Broadcast",j,true);
                        }
                        log.Flush();
                        Verify(gaps==0&&edits>=2,$"Continuous instant replay {edits} cuts, {gaps} breaks");
                        Verify(mixCapture.Count==total*1600&&mixCapture.Finish(inspectionOutput,"Broadcast"),
                            "Instant replay 800 stereo pairs per frame");
                        recordingReel=captureVideo=play=false;
                        sound.FilmPrint(false);Back();
                        Verify(page==Page.Pause,"restored paused race after broadcast");
                        assistCheck=false;testDrive=default;
                        yield return ReturnToClub();
                        yield break;
                    }
                    yield return Region("Entry",5,0);
                    hidden=true;
                    float first=reelTime;
                    int span=Mathf.Clamp(Mathf.CeilToInt((11.27f-first)/step),64,570);
                    yield return Region("Review",span,25);
                    yield return At("Match",Viewpoint.Chase,last-47*step,48,8,32);
                    SetAngle(Viewpoint.Trackside);
                    yield return Region("Return",16,4);
                    SelectSubject(1);yield return Region("Rival",14,6);
                    SelectSubject(-1);yield return Region("Subject",15,6);
                    SelectAngle(1);yield return Region("Cabin",18,8);
                    SetAngle(Viewpoint.Trackside);Scrub(10.2f);rate=-1;ToggleReplay();
                    yield return Region("Reverse",42,10);
                    rate=.25f;yield return Region("Slow",25,8);
                    for(int j=0;j<8;j++){
                        Scrub(17.7f-j*.96f);
                        yield return null;yield return ready;
                        Note("Seek",j,true);
                    }
                    rate=1;ToggleReplay();yield return Region("Resume",24,6);
                    yield return At("Long",Viewpoint.Trackside,5.95f,14,2,16);
                    yield return At("Short",Viewpoint.Trackside,9.86f,14,2,16);
                    yield return At("Near",Viewpoint.Trackside,16.97f,13,3,16);
                    yield return At("Fly",Viewpoint.Trackside,24.57f,13,3,16);
                    if(downpour&&!quick){
                        yield return Isolate("Far",5.95f);
                        yield return Isolate("Mid",9.86f);
                        yield return Isolate("Close",16.97f);
                    }
                    play=false;captureVideo=false;Back();
                    Verify(page==Page.Pause,climate+" restored live pause after seek");
                    if(downpour&&!quick){
                        Change(Page.Run);inspectionDt=.658f;
                        while(page==Page.Run&&Player.car.s<5410&&race.time<261)yield return null;
                        Verify(page==Page.Run&&Player.car.s>5300,"Tokyo covered road reached");
                        if(page==Page.Run&&Player.car.s>5300){
                            Change(Page.Pause);StartReplay();captureVideo=true;inspectionDt=step;
                            hidden=true;
                            yield return Region("TunnelEntry",24,6);
                            foreach(int station in new[]{672,1128,1698,2941,4360,4510,4810,5121,5232}){
                                float t=OnTape(station);
                                yield return At("Road"+station,Viewpoint.Trackside,t,6,0,13);
                                yield return At("Car"+station,Viewpoint.Chase,t,5,0,13);
                            }
                            captureVideo=false;play=false;Back();
                        }
                    }
                    assistCheck=false;testDrive=default;yield return ReturnToClub();
                }
            }finally{
                Shader.SetGlobalFloat("_OmitFalling",0);
                if(movie&&recordingReel)sound.FilmPrint(false);
                recordingReel=assistCheck=captureVideo=false;
                testDrive=default;VFX.Drop(meter);
            }
        }
    }
}
