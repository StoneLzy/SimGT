using UnityEngine;
using System.Collections;
using System;
using System.IO;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator EyeChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.speedBlur=true;
            using var readings=new StreamWriter(Path.Combine(inspectionOutput,"exposure.csv"));
            readings.WriteLine("time,period,camera,station,cover,gainR,gainG,gainB,slowEV,slowWarmth,slowTint,sceneEV,probeEV,exposure");
            var pixels=new Texture2D(2,1,TextureFormat.RGBAFloat,false,true);
            foreach(var period in new[]{DayPart.Noon,DayPart.Night}){
                pilot.plan=new WeekendPlan{laps=3,course=10,mode=Discipline.Sprint,level=3,sky=Sky.Day,period=period};
                ChangeCar(2);pilot.garage[pilot.SlotIndex]=Setup.Factory(2);
                pilot.view=0;inspectionDt=.35f;
                StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started)yield return null;
                while(race.time<169f&&page==Page.Run)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;captureVideo=true;rate=1;
                subject=0;inspectionDt=1f/60;
                float start=OnTape(4320),stop=OnTape(5365);
                Verify(stop>start+8f,"tunnel on tape");
                foreach(var lens in new[]{Viewpoint.Chase,Viewpoint.Cockpit}){
                    if(lens==Viewpoint.Cockpit&&suite=="citymeter")continue;
                    SetAngle(lens);Scrub(start);yield return WaitFrames(8);
                    Verify(rig.film.hasDistribution,"histogram active");
                    int k=0,stamp=0;
                    float lastEV=0,largest=0,shortest=100,brightest=-100;
                    int[] marks={4350,4466,4512,4591,4800,5032,5166,5206,5270,5348};
                    var finish=new WaitForEndOfFrame();
                    play=true;
                    while(reelTime<stop&&page==Page.Playback&&k<3300){
                        yield return finish;
                        var prior=RenderTexture.active;
                        RenderTexture.active=rig.film.Reading;
                        pixels.ReadPixels(new Rect(0,0,2,1),0,0,false);
                        RenderTexture.active=prior;
                        Color fast=pixels.GetPixel(0,0),slow=pixels.GetPixel(1,0);
                        float station=tape.At(reelTime,0).station;
                        float gain=Mathf.Log(fast.g,2);
                        if(k>0)largest=Mathf.Max(largest,Mathf.Abs(gain-lastEV));
                        shortest=Mathf.Min(shortest,gain);brightest=Mathf.Max(brightest,gain);
                        lastEV=gain;k++;
                        readings.WriteLine(FormattableString.Invariant($"{reelTime:F4},{period},{lens},{station:F2},{rig.shelter:F5},{fast.r:F6},{fast.g:F6},{fast.b:F6},{fast.a:F6},{slow.r:F6},{slow.g:F6},{slow.b:F6},{slow.a:F6},{rig.film.exposure:F6}"));
                        if(stamp<marks.Length&&station>=marks[stamp]){
                            var frame=ScreenCapture.CaptureScreenshotAsTexture();
                            File.WriteAllBytes(Path.Combine(inspectionOutput,$"{period}-{lens}-{marks[stamp++]}.png"),frame.EncodeToPNG());
                            VFX.Drop(frame);
                        }
                    }
                    play=false;
                    Debug.Log($"ADAPT {period} {lens} samples {k} min {shortest:F4} max {brightest:F4} largest step {largest:F4}");
                    Verify(k>480&&stamp==marks.Length&&float.IsFinite(largest)&&largest<.049f,"continuous adaptation");
                }
                captureVideo=false;Back();yield return ReturnToClub();
            }
            VFX.Drop(pixels);
        }

        void CheckResponse(){
            const int n=257;
            (string name,Color rgb)[] shapes={
                ("grey",Color.white),("signal",new Color(1,.006f,.003f)),("orange",new Color(1,.174f,.011f)),
                ("blue",new Color(.019f,.074f,1)),("sky",new Color(.224f,.516f,1)),
                ("leaf",new Color(.262f,1,.093f)),("street",new Color(1,.463f,.183f)),
                ("pearl",new Color(1,.968f,.89f)),("red",Color.red),("green",Color.green),("violet",Color.blue)
            };
            // Sweep every edge of the display RGB cube, including cyan,
            // magenta and yellow. Include a set of softer paint colours.
            int basis=shapes.Length;
            Array.Resize(ref shapes,basis+96);
            for(int j=0;j<96;j++){
                Color tint=Color.HSVToRGB(j%48/48f,j<48?1:.822f,1,true);
                shapes[basis+j]=($"edge{j:00}",tint);
            }
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"response.csv"));
            log.WriteLine("profile,headroom,tint,index,energy,r,g,b,primaries");
            var chart=new Texture2D(n,shapes.Length,TextureFormat.RGBAFloat,false,true){filterMode=FilterMode.Point};
            float Level(int id)=>id==0?0:Mathf.Pow(2,-13f+19f*(id-1f)/(n-2));
            for(int y=0;y<shapes.Length;y++){
                for(int x=0;x<n;x++){
                    Color c=shapes[y].rgb*Level(x);c.a=1;
                    chart.SetPixel(x,y,c);
                }
            }
            chart.Apply();
            var prior=RenderTexture.active;
            var image=RenderTexture.GetTemporary(n,shapes.Length,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            try{
                foreach(bool fallback in new[]{false,true}){
                    foreach(float lim in new[]{1f,3.35f,5.45f}){
                        rig.film.ColourTest(chart,image,lim,fallback);
                        RenderTexture.active=image;
                        var result=new Texture2D(n,shapes.Length,TextureFormat.RGBAFloat,false,true);
                        result.ReadPixels(new Rect(0,0,n,shapes.Length),0,0,false);
                        int wrong=0;
                        float priorGrey=0,spread=0;
                        for(int y=0;y<shapes.Length;y++){
                            for(int x=0;x<n;x++){
                                Color c=result.GetPixel(x,y);
                                if(!float.IsFinite(c.r+c.g+c.b)||Mathf.Min(c.r,c.g,c.b)<-.0002f||Mathf.Max(c.r,c.g,c.b)>lim+.002f)wrong++;
                                if(y==0){
                                    if(c.g+.0003f<priorGrey)wrong++;
                                    priorGrey=c.g;
                                    spread=Mathf.Max(spread,Mathf.Abs(c.r-c.g),Mathf.Abs(c.b-c.g));
                                }
                                log.WriteLine(FormattableString.Invariant($"{(fallback?"approx":"volume")},{lim},{shapes[y].name},{x},{Level(x):G9},{c.r:G9},{c.g:G9},{c.b:G9},{(lim>1&&!fallback?"P3":"709")}"));
                            }
                        }
                        VFX.Drop(result);
                        Debug.Log($"COLOR headroom {lim} fallback {fallback} error {wrong} neutral {spread:F6} top {priorGrey:F5}");
                        Verify(wrong==0&&spread<.008f&&priorGrey>.98f*lim,"bounded neutral response");
                    }
                }
            }finally{
                RenderTexture.active=prior;
                RenderTexture.ReleaseTemporary(image);
                VFX.Drop(chart);
            }
        }
        IEnumerator PaletteChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.speedBlur=true;rig.film.fixedMeter=true;
            foreach(var item in new[]{(6,DayPart.Noon,"SP"),(10,DayPart.Night,"TK"),(12,DayPart.Dusk,"DY")}){
                var (venue,period,key)=item;
                pilot.plan=new WeekendPlan{laps=3,course=venue,mode=Discipline.Sprint,level=3,sky=Sky.Day,period=period};
                ChangeCar(2);pilot.garage[pilot.SlotIndex]=Setup.Factory(2);
                pilot.view=0;inspectionDt=.1875f;
                StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started)yield return null;
                while(race.time<22f&&page==Page.Run)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;captureVideo=true;rate=1;
                inspectionDt=1f/60;subject=0;
                SetAngle(Viewpoint.Trackside);Scrub(9.91f);yield return WaitFrames(7);
                Verify(rig.film.response.active&&rig.film.response.active.IsCreated(),"volume bound");
                if(venue==6){CheckResponse();CheckWhitePoint();}
                var tune=cars[0].setup.Copy();
                foreach((int paint,string colour) in new[]{(3,"Blue"),(1,"Red"),(12,"Orange"),(2,"Pearl"),(6,"Black")}){
                    tune.paint=paint;cars[0].Fit(tune);
                    director.Cut();
                    yield return Expose(key+"-"+colour,7);
                    if(paint==12){
                        pilot.exposure=400;
                        yield return Expose(key+"-TwoStops",6);
                        pilot.exposure=100;
                    }
                }
                captureVideo=false;Back();yield return ReturnToClub();
            }
        }

        // Test only. Present linear radiance steps specifically through
        // the final camera, not inside a test render target or menu atlas.
        IEnumerator CheckDisplayTransfer(){
            pilot.plan=new WeekendPlan{laps=2,course=10,mode=Discipline.Sprint,level=3,sky=Sky.Day,period=DayPart.Night};
            ChangeCar(2);pilot.garage[pilot.SlotIndex]=Setup.Factory(2);
            inspectionDt=1f/60f;StartWeekend(true);yield return WaitPage(Page.Run,1800);
            if(page!=Page.Run)yield break;
            var chart=new Texture2D(16,16,TextureFormat.RGBAHalf,false,true){filterMode=FilterMode.Point};
            var levels=new[]{0f,.0002f,.001f,.003f,.005f,.01f,.02f,.05f,.1f,.18f,.35f,.5f,.75f,1f,2f,4f};
            for(int y=0;y<16;y++)for(int x=0;x<16;x++){
                Color tint=y==7?Color.red:y==6?Color.green:y==5?Color.blue:y<5||y>8?Color.black:Color.white;
                // D65 P3 primaries in extended linear 709. Stay just inside
                // the red edge of the BT.2020 container. A pre-matrix clamp
                // loses the differences between these and ordinary patches.
                if(y==9)tint=new Color(0,0,1.0982736f);
                if(y==10)tint=new Color(-.22494018f,1.04205696f,-.07863605f);
                if(y==11)tint=new Color(1.22494018f,-.04205696f,-.01963756f);
                if(y>=9&&y<=11)tint=Color.Lerp(tint,Color.white,.007f);
                Color c=levels[x]*tint;c.a=1;chart.SetPixel(x,y,c);
            }
            chart.Apply();
            var display=HDROutputSettings.main;
            string title="request,active,format,tint,code,linear,readbackR,readbackG,readbackB,pngR,pngG,pngB,nits";
            using var rows=new StreamWriter(Path.Combine(inspectionOutput,"transfer.csv"));
            rows.WriteLine(title);
            photoBusy=true;rig.film.referenceChart=chart;
            try{
                foreach(bool hdr in new[]{false,true}){
                    RequestRange(hdr);
                    yield return WaitFrames(35);
                    yield return new WaitForEndOfFrame();
                    int w=Screen.width,h=Screen.height;
                    var raw=new Texture2D(w,h,TextureFormat.RGBAFloat,false,true);
                    if(!display.active)raw.ReadPixels(new Rect(0,0,w,h),0,0,false);
                    Verify(rig.film.outputEncoding!=null,"display chart submitted");
                    var png=ScreenCapture.CaptureScreenshotAsTexture();
                    string format=rig.film.outputEncoding;
                    string transfer=display.available?display.graphicsFormat.ToString():"SDR";
                    Debug.Log($"CHART HDR={display.active} support={display.available} output={format} source={rig.film.encoding} capture={png.graphicsFormat} display={transfer}");
                    for(int y=5;y<=11;y++)for(int x=0;x<16;x++){
                        int u=(2*x+1)*w/32,v=(2*y+1)*h/32;
                        Color a=display.active?Color.clear:raw.GetPixel(u,v),b=png.GetPixel(u,v);
                        rows.WriteLine(FormattableString.Invariant($"{hdr},{display.active},{format},{y},{x},{levels[x]},{a.r:F6},{a.g:F6},{a.b:F6},{b.r:F6},{b.g:F6},{b.b:F6},{(display.active?display.paperWhiteNits:0)}"));
                        if(y==8&&(x==0||x==6||x==9||x==13||x==15))Debug.Log($"RAMP {levels[x]:F5} raw {a.r:F5} png {b.r:F5}");
                    }
                    File.WriteAllBytes(Path.Combine(inspectionOutput,hdr?"Display.png":"Monitor.png"),png.EncodeToPNG());
                    VFX.Drop(png);VFX.Drop(raw);
                }
            }finally{
                photoBusy=false;rig.film.referenceChart=null;VFX.Drop(chart);
            }
            Change(Page.Pause);yield return ReturnToClub();
        }
    }
}

