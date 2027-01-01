using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator EnterTrialRace(){
            StartWeekend(true);
            // An uncapped loading screen can consume thousands of frames
            // while the asset loader is waiting for a busy disk.
            double deadline=Time.realtimeSinceStartupAsDouble+60;
            while(page!=Page.Run&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            Verify(page==Page.Run,"arrived at Run");
        }

        // Exercise both the composed HUD and the HDR camera texture. Hold
        // one timestamp to distinguish true flicker from moving scenery,
        // then discard the GPU surface to exercise a lost frame buffer.
        IEnumerator MirrorCycleChecks(){
            FramePacer.Set(-1);
            var end=new WaitForEndOfFrame();
            var bank=Resources.Load<TextAsset>("Audio/Trackside");
            using(var sha=System.Security.Cryptography.SHA256.Create()){
                string sum=BitConverter.ToString(sha.ComputeHash(bank.bytes)).Replace("-","").ToLowerInvariant();
                Debug.Log("TRACKSIDE "+sum);
            }
            pilot.guide=false;pilot.mirror=true;pilot.art=0;pilot.speedBlur=true;
            pilot.soloNameplates=true;pilot.braking=false;pilot.antialiasing=EdgeResolve.Auto;
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"mirror-cycle.csv"));
            log.WriteLine("case,view,frame,time,average,top,interface,quality,depth");
            foreach(var (site,sky,part,q) in new[]{
                (10,Sky.Day,DayPart.Noon,3),(10,Sky.Day,DayPart.Night,2),
                (10,Sky.Rain,DayPart.Morning,0),(10,Sky.Storm,DayPart.Night,3),
                (3,Sky.Rain,DayPart.Noon,1),(3,Sky.Rain,DayPart.Night,3)}){
                string label=$"{Tracks.Code[site]}-{sky}-{part}-Q{q}";
                pilot.view=0;pilot.quality=q;rig.SetQuality(q);ApplySampling();
                ChangeCar(2);pilot.garage[pilot.SlotIndex]=Setup.Factory(2);
                pilot.plan=new WeekendPlan{laps=2,course=site,mode=Discipline.Sprint,
                    level=3,grid=8,sky=sky,period=part};
                inspectionDt=.25f;
                yield return EnterTrialRace();if(page!=Page.Run)yield break;
                while(!started||race.time<12)yield return null;
                inspectionDt=1f/60;
                yield return WaitFrames(10);
                var pane=Pixels(new Rect(721,27,478,116));
                var tile=new Texture2D(Mathf.RoundToInt(pane.width),Mathf.RoundToInt(pane.height),TextureFormat.RGB24,false);
                var initial=rig.RearView;
                if(!initial){Verify(false,label+" missing feed");VFX.Drop(tile);yield break;}
                var raw=new Texture2D(initial.width,initial.height,TextureFormat.RGBAHalf,false,true);
                try{
                    foreach(string view in new[]{"HUD","Chase","Cabin"}){
                        bool driving=view=="HUD";
                        if(view=="Chase"){
                            Change(Page.Pause);StartReplay();hidden=true;captureVideo=true;
                            subject=0;play=false;rate=1;
                        }
                        if(!driving){
                            SetAngle(view=="Cabin"?Viewpoint.Cockpit:Viewpoint.Chase);
                            Scrub(11);play=false;yield return WaitFrames(20);
                        }
                        bool good=true;
                        double topMin=double.MaxValue,topMax=0;
                        for(int i=0;i<(driving?96:32);i++){
                            yield return null;yield return end;
                            var feed=rig.RearView;
                            if(!feed||!feed.IsCreated()||Shader.GetGlobalTexture("_RearImage")!=feed||
                                feed.width!=raw.width||feed.height!=raw.height){good=false;break;}
                            var saved=RenderTexture.active;
                            try{
                                RenderTexture.active=feed;
                                raw.ReadPixels(new Rect(0,0,raw.width,raw.height),0,0,false);
                            }finally{RenderTexture.active=saved;}
                            var data=raw.GetRawTextureData<ushort>();
                            double mean=0,top=0,screen=0;
                            int count=0,upper=0;
                            for(int y=0;y<feed.height;y+=2)for(int x=0;x<feed.width;x+=2){
                                int n=4*(y*feed.width+x);
                                for(int j=0;j<3;j++)if((data[n+j]&0x7c00)==0x7c00)good=false;
                                float value=Mathf.HalfToFloat(data[n+1]);
                                mean+=value;count++;
                                if(y>=feed.height*.8f){top+=value;upper++;}
                            }
                            mean/=count;top/=upper;
                            if(driving){
                                good&=ShowRearFeed;
                                tile.ReadPixels(new Rect(Mathf.Round(pane.x),Mathf.Round(Screen.height-pane.yMax),
                                    tile.width,tile.height),0,0,false);
                                var rgb=tile.GetRawTextureData<byte>();
                                for(int k=1;k<rgb.Length;k+=3)screen+=rgb[k];
                                screen/=tile.width*tile.height;
                                if(i==24){
                                    var snap=ScreenCapture.CaptureScreenshotAsTexture();
                                    File.WriteAllBytes(Path.Combine(inspectionOutput,label+"-HUD.png"),snap.EncodeToPNG());
                                    VFX.Drop(snap);
                                }
                            }else{
                                topMin=Math.Min(topMin,top);topMax=Math.Max(topMax,top);
                            }
                            good&=mean>0&&top>0&&(!driving||screen>0);
                            log.WriteLine(FormattableString.Invariant($"{label},{view},{i},{(driving?race.time:reelTime):F6},{mean:F9},{top:F9},{screen:F4},{q},{feed.depthStencilFormat}"));
                            if(!driving&&i==14)feed.Release();
                        }
                        log.Flush();
                        Verify(good,label+" "+view+" live mirror and valid radiance");
                        if(!driving)Verify(topMax-topMin<=.0001+.01*topMax,label+" "+view+" steady sky after recreation");
                    }
                }finally{captureVideo=false;VFX.Drop(raw);VFX.Drop(tile);}
                Back();yield return ReturnToClub();
            }
        }

        // A moving replay at a fixed cadence, with and without spray. The
        // crop travels with the sprung body. Natural lamp switching, camera
        // shift and changing cloud radiance are logged separately.
        IEnumerator FlickerChecks(bool grid){
            FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=true;pilot.soloNameplates=true;
            pilot.speedBlur=true;pilot.braking=false;pilot.art=0;pilot.view=0;
            pilot.antialiasing=EdgeResolve.Auto;
            var end=new WaitForEndOfFrame();
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"frames.csv"));
            log.WriteLine("case,pass,n,time,station,film,shower,heavy,jitterX,jitterY,shift,centre,msaa,stop,lamp,plates,drivers,sky,plateX,plateY,lampX,lampY,car,seated");
            using var names=new StreamWriter(Path.Combine(inspectionOutput,"tags.csv"));
            names.WriteLine("case,n,slot,depth,x,y,alpha");
            Texture2D tile=null,mirror=null;
            int w=Mathf.Min(512,Screen.width),h=Mathf.Min(270,Screen.height);
            tile=new Texture2D(w,h,TextureFormat.RGB24,false);
            var film=rig.film;
            var focus=new (int site,Sky weather,DayPart period,int car,int tier)[]{
                (3,Sky.Rain,DayPart.Noon,5,3),(3,Sky.Rain,DayPart.Morning,2,2),
                (3,Sky.Storm,DayPart.Night,5,3),(3,Sky.Day,DayPart.Noon,5,3),
                (10,Sky.Day,DayPart.Noon,2,3),(10,Sky.Rain,DayPart.Night,2,2),
                (10,Sky.Storm,DayPart.Night,5,3),(6,Sky.Rain,DayPart.Dusk,18,3),
                (0,Sky.Rain,DayPart.Noon,19,2),(2,Sky.Clearing,DayPart.Noon,1,3),
                (3,Sky.Rain,DayPart.Dusk,0,1),(3,Sky.Rain,DayPart.Night,1,0),
                (3,Sky.Rain,DayPart.Dawn,1,3)
            };
            try{
                for(int test=0;test<(grid?Tracks.Count*8:focus.Length);test++){
                    var (site,sky,period,car,q)=grid?
                        (test%Tracks.Count,(Sky)(test/Tracks.Count),(DayPart)((test+test/Tracks.Count)%6),
                            (test*17+2)%Model.All.Length,(test%Tracks.Count+test/Tracks.Count)%4):focus[test];
                    string label=$"{Tracks.Code[site]}-{sky}-{period}-{car}-Q{q}";
                    pilot.antialiasing=!grid&&q<2?EdgeResolve.Temporal:EdgeResolve.Auto;
                    pilot.quality=q;rig.SetQuality(q);ApplySampling();
                    ChangeCar(car);pilot.garage[pilot.SlotIndex]=Setup.Factory(car);
                    pilot.plan=new WeekendPlan{laps=2,course=site,mode=Discipline.Sprint,
                        level=3,grid=8,sky=sky,period=period};
                    inspectionDt=.37f;
                    // A shower is still dry at six seconds. Include both
                    // live rain and its residual film in the matrix.
                    float start=grid?sky switch{Sky.Showers=>46,Sky.Dynamic=>40,Sky.Clearing=>20,_=>8}:11;
                    yield return EnterTrialRace();if(page!=Page.Run)yield break;
                    while(page==Page.Run&&(!started||race.time<start+(grid?2:5)))yield return null;
                    if(page!=Page.Run){Verify(false,label+" left race");yield break;}
                    inspectionDt=1f/60;
                    int shown=0;
                    for(int k=0;k<(grid?6:26);k++){
                        yield return null;yield return end;
                        shown=Math.Max(shown,visibleRoofs);
                        for(int j=0;j<visibleRoofs;j++){
                            int slot=roofOrder[j];var labelState=roofLabels[slot];
                            float range=Mathf.Min(rig.camera.farClipPlane,LabelRange(Machine.Speed));
                            float alpha=labelState.weight*labelState.edgeFade*Smooth01((range-labelState.depth)/26);
                            names.WriteLine(FormattableString.Invariant($"{label},{k},{slot},{labelState.depth:F2},{labelState.rect.x:F2},{labelState.rect.y:F2},{alpha:F4}"));
                        }
                    }
                    names.Flush();
                    Change(Page.Pause);StartReplay();hidden=true;play=false;rate=1;
                    subject=0;captureVideo=true;SetAngle(Viewpoint.Chase);
                    var actor=cars[0];var cam=rig.camera;
                    var sites=RoadCar.PlateSites(actor.model.file);
                    bool front=false;
                    var paint=actor.plateRenderer;
                    var seated=actor.hull.Find("Driver/Seated");
                    var oldAir=film.rainAir.disabled;
                    void Lock(Camera lens){
                        var eye=actor.hull.TransformPoint(new Vector3(.38f,1.61f,front?7.57f:-7.57f));
                        var at=actor.hull.TransformPoint(new Vector3(0,.64f,front?1.56f:-1.56f));
                        lens.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(at-eye,actor.hull.up));
                        lens.fieldOfView=39;film.aperture=0;
                    }
                    Vector3 Pixel(Vector3 p)=>cam.WorldToScreenPoint(actor.hull.TransformPoint(p));
                    bool valid=true;
                    try{
                        bool nose=!grid&&site==3&&sky==Sky.Rain&&sites.nose.w>0;
                        foreach(string pass in grid?new[]{"Road"}:nose?new[]{"Body","Road","Cabin","Front"}:new[]{"Body","Road","Cabin"}){
                            front=pass=="Front";
                            var mark=front?sites.nose:sites.tail;
                            bool body=front||pass=="Body";
                            film.fixedMeter=body;film.rainAir.disabled=body||oldAir;
                            effects.spray.enabled=!body;
                            if(effects.rain!=null)effects.rain.enabled=!body;
                            SetAngle(pass=="Cabin"?Viewpoint.Cockpit:Viewpoint.Chase);
                            if(body)film.edges.matchTrialLens=Lock;
                            else film.edges.matchTrialLens=null;
                            Scrub(start);
                            yield return WaitFrames(6);
                            play=true;
                            int length=grid?9:40;
                            for(int i=-10;i<length;i++){
                                yield return null;yield return end;
                                if(i<0)continue;
                                var feed=rig.RearView;
                                if(!rig.seeBehind||!feed||!feed.IsCreated()){valid=false;break;}
                                if(!mirror||mirror.width!=feed.width||mirror.height!=feed.height){
                                    if(mirror)VFX.Drop(mirror);
                                    mirror=new Texture2D(feed.width,feed.height,TextureFormat.RGBAHalf,false,true);
                                }
                                var save=RenderTexture.active;
                                try{
                                    RenderTexture.active=feed;
                                    mirror.ReadPixels(new Rect(0,0,feed.width,feed.height),0,0,false);
                                }finally{RenderTexture.active=save;}
                                var pixels=mirror.GetRawTextureData<ushort>();
                                double upper=0;int samples=0;
                                for(int y=0;y<feed.height;y+=5)for(int x=0;x<feed.width;x+=5){
                                    int n=4*(y*feed.width+x);
                                    for(int j=0;j<3;j++)if((pixels[n+j]&0x7c00)==0x7c00)valid=false;
                                    if(y>=feed.height*.8f){upper+=Mathf.HalfToFloat(pixels[n+1]);samples++;}
                                }
                                var p=Pixel(mark.centre);
                                var l=Pixel(front?actor.HeadlampCenter(VehicleLights.Projector(car)):VehicleLights.BrakeCentre(car));
                                int cx=Mathf.Clamp(Mathf.RoundToInt(p.x)-w/2,0,Screen.width-w);
                                int cy=Mathf.Clamp(Mathf.RoundToInt(p.y)-h/2,0,Screen.height-h);
                                var edge=film.edges;
                                valid&=Shader.GetGlobalTexture("_RearImage")==feed;
                                if(mark.w>0)valid&=paint&&paint.enabled&&paint.gameObject.activeInHierarchy;
                                else valid&=RaceNumbersOnly(actor.model.file);
                                var s=rig.climate;
                                int driver=seated?(seated.gameObject.activeInHierarchy?1:0):-1;
                                valid&=driver==(pass=="Cabin"?0:1);
                                if(pass!="Cabin"&&edge.bodyShift>=0&&Mathf.Max(s.shower,rig.roadFilm)>=.52f)
                                    valid&=edge.Offset.sqrMagnitude<=.00186f;
                                log.WriteLine(FormattableString.Invariant($"{label},{pass},{i},{reelTime:F6},{frame[0].station:F5},{rig.roadFilm:F5},{s.shower:F5},{s.heavy:F5},{edge.Offset.x:F6},{edge.Offset.y:F6},{edge.bodyShift:G7},{edge.centralShift:G7},{QualitySettings.antiAliasing},{frame[0].pose.stopLight:F5},{frame[0].pose.lampTravel:F5},{(paint&&paint.enabled?1:0)},{shown},{upper/samples:F7},{p.x-cx:F3},{p.y-cy:F3},{l.x-cx:F3},{l.y-cy:F3},{actor.model.file},{driver}"));
                                if(!grid){
                                    var path=Path.Combine(inspectionOutput,$"{label}-{pass}-{i:00}");
                                    if(pass!="Cabin"){
                                        tile.ReadPixels(new Rect(cx,cy,w,h),0,0,false);
                                        File.WriteAllBytes(path+".rgb",tile.GetRawTextureData());
                                    }
                                    if(i==15){
                                        var snap=ScreenCapture.CaptureScreenshotAsTexture();
                                        File.WriteAllBytes(path+".png",snap.EncodeToPNG());VFX.Drop(snap);
                                    }
                                    if(site==10&&pass!="Body")File.WriteAllBytes(path+".half",mirror.GetRawTextureData());
                                }
                            }
                            play=false;log.Flush();
                        }
                    }finally{
                        film.edges.matchTrialLens=null;film.fixedMeter=false;
                        film.rainAir.disabled=oldAir;effects.spray.enabled=true;
                        if(effects.rain!=null)effects.rain.enabled=true;
                        captureVideo=false;
                    }
                    Verify(valid,label+" mirror, registration, driver and wet offset");
                    Back();yield return ReturnToClub();
                }
            }finally{VFX.Drop(tile);if(mirror)VFX.Drop(mirror);}
        }
    }
}
