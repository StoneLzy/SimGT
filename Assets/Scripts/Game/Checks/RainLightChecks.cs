using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
namespace SimGT
{
    public sealed partial class ClubGame
    {
        // This green registration target is above and left of the optical
        // axis. Procedural triangles on Metal and scene texture UVs can
        // have different Y conventions, independent of the camera matrix.
        bool proofStartsAtTop;
        IEnumerator ProbeRain(RainVolume air,RenderTexture proof){
            var marker=new Texture3D(16,16,2,TextureFormat.RGBA32,false);
            var samples=new Color32[512];
            for(int z=0;z<2;z++)for(int i=0;i<4;i++)
                samples[z*256+(11+i/2)*16+3+i%2]=new Color32(0,255,0,0);
            marker.SetPixels32(samples);marker.Apply();
            try{
                air.registration=marker;
                yield return Expose("Marker",5);
                var capture=ScreenCapture.CaptureScreenshotAsTexture();
                float north=0,south=0;
                for(int side=0;side<2;side++)for(int j=-4;j<=4;j++)for(int i=-4;i<=4;i++){
                    var c=capture.GetPixel(capture.width/4+i,capture.height*(1+2*side)/4+j);
                    float g=c.g-(c.r+c.b)*.5f;
                    if(side==0)south+=g;else north+=g;
                }
                VFX.Drop(capture);
                Verify(north>south+6,$"rain registration north {north:F2} south {south:F2}");
                if(proof){
                    // A raw 3D/2D readback has its own row order, independent
                    // of the projection used by the actual player camera.
                    var copy=AsyncGPUReadback.Request(proof,0,TextureFormat.RGBAFloat);
                    copy.WaitForCompletion();
                    Verify(!copy.hasError,"registration readback");
                    if(!copy.hasError){
                        var rgb=copy.GetData<Vector4>();
                        float rowA=rgb[proof.height/4*proof.width+proof.width/4].y;
                        float rowB=rgb[proof.height*3/4*proof.width+proof.width/4].y;
                        Verify(Mathf.Abs(rowB-rowA)>.64f,$"proof orientation {rowA:F3}/{rowB:F3}");
                        proofStartsAtTop=rowA>rowB;
                    }
                }
            }finally{air.registration=null;VFX.Drop(marker);}
        }

        IEnumerator AirCost(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=true;pilot.speedBlur=true;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            foreach(var (course,sky) in new[]{(10,Sky.Day),(10,Sky.Storm),(6,Sky.Storm)}){
                ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
                pilot.plan=new WeekendPlan{laps=3,course=course,mode=Discipline.Sprint,level=3,
                    grid=8,sky=sky,period=DayPart.Night};
                inspectionDt=.35f;StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started||Player.car.s<951&&race.time<123)yield return null;
                Change(Page.Pause);StartReplay();hidden=false;play=false;rate=1;
                inspectionDt=1f/60;subject=0;captureVideo=true;
                var air=rig.film.rainAir;
                try{
                    foreach(var angle in new[]{Viewpoint.Chase,Viewpoint.Cockpit}){
                        SetAngle(angle);
                        float start=OnTape(angle==Viewpoint.Chase?129:367);
                        foreach(string key in new[]{"Full","Base","Base2","Full2"}){
                            air.disabled=key.StartsWith("Base",StringComparison.Ordinal);
                            Scrub(start);director.Cut();play=true;
                            yield return TestInterval($"{Tracks.Code[course]}-{sky}-{angle}-{key}",126);
                            Verify(Mathf.Abs(reelTime-start-168f/60)<.09f&&air.Active!=air.disabled,"same path "+angle+" "+key);
                            play=false;
                        }
                    }
                }finally{air.disabled=false;}
                captureVideo=false;Back();yield return ReturnToClub();
            }
        }
        void InspectWetRoad(string tag){
            var mirror=Shader.GetGlobalTexture("_FloorMirror") as RenderTexture;
            Verify(mirror&&Shader.GetGlobalFloat("_MirrorsActive")>.5f,"planar puddles "+tag);
            if(!mirror)return;
            var prior=RenderTexture.active;
            var copy=new Texture2D(mirror.width,mirror.height,TextureFormat.RGBAHalf,false,true);
            try{
                RenderTexture.active=mirror;
                copy.ReadPixels(new Rect(0,0,copy.width,copy.height),0,0,false);
                using var stream=File.Create(Path.Combine(inspectionOutput,$"{tag}-{copy.width}x{copy.height}.rgba16f"));
                var pixels=copy.GetRawTextureData();
                stream.Write(pixels,0,pixels.Length);
            }finally{
                RenderTexture.active=prior;VFX.Drop(copy);
            }
        }

        IEnumerator RainLightChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            var air=rig.film.rainAir;
            bool full=suite=="rainlight",movie=suite=="rainmove",registered=false;
            var end=new WaitForEndOfFrame();
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"rainlight.csv"));
            log.WriteLine("tag,station,seconds,rain,heavy,roof,active,width,height,depth,peak,mean,peakLocalLinear,bad,dashMaxLinear,dashMeanLinear");
            foreach(var (course,sky,period) in new[]{
                (10,Sky.Storm,DayPart.Night),(6,Sky.Storm,DayPart.Night),
                (3,Sky.Storm,DayPart.Noon),(10,Sky.Rain,DayPart.Night),
                (3,Sky.Rain,DayPart.Noon),(10,Sky.Day,DayPart.Night),
                (6,Sky.Day,DayPart.Night),(3,Sky.Day,DayPart.Noon)
            }){
                if(!full&&sky!=Sky.Storm&&!(movie&&(sky==Sky.Rain||course==10&&sky==Sky.Day)))continue;
                if(!full&&!movie&&course==6)continue;
                ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
                pilot.garage[pilot.SlotIndex].paint=7;
                pilot.plan=new WeekendPlan{laps=3,course=course,mode=Discipline.Sprint,level=3,
                    grid=8,sky=sky,period=period};
                inspectionDt=.35f;StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started)yield return null;
                int first=course==3?490:193,second=course==3?1002:686;
                int stop=full&&course==10&&sky!=Sky.Rain?5450:course==6?1770:course==3?1190:1040;
                while(page==Page.Run&&Player.car.s<stop&&race.time<234)yield return null;
                Change(Page.Pause);StartReplay();
                hidden=true;play=false;rate=1;inspectionDt=1f/60;subject=0;captureVideo=true;
                int n=0;
                float meter=rig.film.adaptation;
                RenderTexture proof=null;
                if(full){
                    rig.film.adaptation=0;
                    proof=RenderTexture.GetTemporary(480,270,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
                    air.Inspect(proof);
                }
                try{
                    foreach(int s in stop>5200?new[]{193,686,1535,4465,4720,5165,5217}:new[]{first,second}){
                        float t=OnTape(s);
                        Verify(t>tape.Start+.1f&&t<=tape.End&&Mathf.Abs(tape.At(t,0).station-s)<.61f,"moving rain camera at "+s);
                        foreach(var angle in new[]{Viewpoint.Chase,Viewpoint.Cockpit,Viewpoint.Trackside}){
                            if(angle==Viewpoint.Trackside&&(s!=second||!full))continue;
                            if(movie&&(s!=(course==10&&sky!=Sky.Day?second:first)||angle==Viewpoint.Trackside))continue;
                            string tag=$"{Tracks.Code[course]}-{sky}-{s}-{angle}";
                            SetAngle(angle);Scrub(t);director.Cut();
                            if(movie){
                                // A per-frame seek is a hard cut. Play through a
                                // lead-in so camera damping, probes, exposure and
                                // temporal reconstruction evolve as in a race.
                                Scrub(t-.5f);
                                yield return WaitFrames(9);
                                play=true;
                                int cuts=0;
                                int age=rig.film.edges.Age;
                                float clockError=0;
                                for(int i=-29;i<120;i++){
                                    yield return null;yield return end;
                                    int next=rig.film.edges.Age;
                                    if(i>=0&&rig.film.edges.TemporalFrame&&next<=age)cuts++;
                                    age=next;
                                    clockError=Mathf.Max(clockError,Mathf.Abs(reelTime-(t+i/60f)));
                                    if(i<0)continue;
                                    var photo=ScreenCapture.CaptureScreenshotAsTexture();
                                    File.WriteAllBytes(Path.Combine(inspectionOutput,$"{tag}-{i:D3}.jpg"),photo.EncodeToJPG(95));
                                    VFX.Drop(photo);
                                }
                                play=false;
                                Verify(clockError<.003f&&cuts==0,$"{tag} continuous {clockError:F5}s, cuts={cuts}, age={age}");
                                continue;
                            }
                            rig.film.fixedMeter=true;
                            if(!registered&&angle==Viewpoint.Chase){
                                yield return ProbeRain(air,proof);registered=true;director.Cut();
                            }
                            yield return Expose(tag,6);n++;
                            if(full&&sky==Sky.Storm&&angle==Viewpoint.Chase)InspectWetRoad(tag);
                            var w=rig.climate;
                            var target=air.Exposure;
                            bool should=w.shower>.009f||course==10&&period==DayPart.Night;
                            Verify(air.Active==should,"weather gate "+tag);
                            int bad=0;
                            float peak=0,mean=0,lum=0;
                            if(target){
                                var request=AsyncGPUReadback.Request(target,0,TextureFormat.RGBAFloat);
                                request.WaitForCompletion();
                                if(!request.hasError){
                                    for(int z=0;z<request.layerCount;z++){
                                        var cells=request.GetData<Vector4>(z);
                                        for(int i=0;i<cells.Length;i+=5){
                                            var p=cells[i];
                                            if(float.IsNaN(p.sqrMagnitude)||float.IsInfinity(p.sqrMagnitude)||
                                                p.x<0||p.y<0||p.z<0)bad++;
                                            peak=Mathf.Max(peak,Mathf.Max(p.x,Mathf.Max(p.y,p.z)));
                                            mean+=(p.x+p.y+p.z)/3f;
                                            lum=Mathf.Max(lum,p.w);
                                        }
                                    }
                                    mean*=5f/(target.width*target.height*target.volumeDepth);
                                    Verify(bad==0&&peak<32&& (peak>1e-7f||rig.shelter>.65f),"finite rain light "+tag);
                                }else Verify(false,"volume readback "+tag);
                            }
                            // Inspect the actual additive term before the exposure meter,
                            // lens and quantization. Screen y=0 may be at the top on Metal.
                            float maxDash=0,meanDash=0;
                            if(target&&proof&&angle==Viewpoint.Cockpit){
                                var copy=AsyncGPUReadback.Request(proof,0,TextureFormat.RGBAFloat);
                                copy.WaitForCompletion();
                                Verify(!copy.hasError,"dashboard readback "+tag);
                                if(!copy.hasError){
                                    var rgb=copy.GetData<Vector4>();
                                    int count=0;
                                    for(int y=0;y<56;y++)for(int x=134;x<330;x++){
                                        int row=proofStartsAtTop?proof.height-1-y:y;
                                        var p=rgb[row*proof.width+x];
                                        float m=Mathf.Max(p.x,Mathf.Max(p.y,p.z));
                                        maxDash=Mathf.Max(maxDash,m);meanDash+=m;count++;
                                    }
                                    meanDash/=count;
                                    Verify(maxDash<.00001f&&meanDash<.00000012f,"air blocked in cockpit "+tag);
                                }
                            }
                            log.WriteLine(FormattableString.Invariant($"{tag},{frame[0].station:F2},{w.clock:F3},{w.shower:F3},{w.heavy:F3},{rig.shelter:F3},{air.Active},{(target?target.width:0)},{(target?target.height:0)},{(target?target.volumeDepth:0)},{peak:G7},{mean:G7},{lum:G7},{bad},{maxDash:G7},{meanDash:G7}"));
                            log.Flush();
                            if(should&&((s==first||s==second)&&angle!=Viewpoint.Trackside||s==4720||s==5217)){
                                foreach(string key in new[]{"ClearAir","Sky","Poles","Beams","Flip","NoDrops","NoStreaks","Repeat"}){
                                    if((key=="Flip"||key=="Sky"||key=="Poles"||key=="Beams")&&
                                        (course!=10||sky!=Sky.Storm||s!=first))continue;
                                    if(sky==Sky.Day&&key!="ClearAir"&&key!="Repeat")continue;
                                    air.disabled=key=="ClearAir";
                                    air.reverseAxis=key=="Flip";
                                    air.factors=key=="Sky"?new Vector4(1,0,0,0):key=="Poles"?new Vector4(0,1,0,0):key=="Beams"?new Vector4(0,0,1,0):Vector4.one;
                                    if(effects.rain!=null)effects.rain.enabled=key!="NoDrops";
                                    Shader.SetGlobalFloat("_OmitFalling",key=="NoStreaks"?1:0);
                                    director.Cut();yield return Expose(tag+"-"+key,6);
                                }
                            }
                            rig.film.fixedMeter=false;
                        }
                    }
                    Verify(movie||n>=4,"rain light coverage "+sky+" "+n);
                }finally{
                    Shader.SetGlobalFloat("_OmitFalling",0);
                    rig.film.adaptation=meter;
                    if(proof){air.Inspect(null);RenderTexture.ReleaseTemporary(proof);}
                    rig.film.fixedMeter=false;air.disabled=air.reverseAxis=false;air.factors=Vector4.one;
                    if(effects.rain!=null)effects.rain.enabled=true;
                }
                captureVideo=false;Back();yield return ReturnToClub();
            }
        }
    }
}
