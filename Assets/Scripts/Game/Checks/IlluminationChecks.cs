using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator MeasureOutput(string place){
            var look=rig.film;
            float previous=0;
            foreach(int mode in new[]{1,0,2}){
                look.displayRange=mode;
                look.sampleOutput=true;
                if(mode==0)look.exportPhoto=true;
                yield return null;
                yield return new WaitForEndOfFrame();
                var view=look.sample;
                if(!view){Verify(false,"measurement missing");break;}
                var prior=RenderTexture.active;
                var t=new Texture2D(view.width,view.height,TextureFormat.RGBAFloat,false,true);
                RenderTexture.active=view;
                t.ReadPixels(new Rect(0,0,t.width,t.height),0,0,false);
                RenderTexture.active=prior;
                var p=t.GetRawTextureData<Color>();
                float maximum=0;
                double sum=0;
                int bad=0,over=0,black=0,beyond=0;
                bool p3=look.Headroom>1f&&look.response.active;
                for(int i=0;i<p.Length;i++){
                    Color c=p[i];
                    if(!float.IsFinite(c.r+c.g+c.b))bad++;
                    sum+=c.r*.2126+c.g*.7152+c.b*.0722;
                    if(p3){
                        if(Mathf.Min(c.r,c.g,c.b)<-.0001f||c.maxColorComponent>look.Headroom+.003f)beyond++;
                        c=new Color(.82246197f*c.r+.17753803f*c.g,
                            .0331942f*c.r+.9668058f*c.g,
                            .01708263f*c.r+.07239744f*c.g+.91051993f*c.b);
                        if(c.r<-.002f||c.g<-.002f||c.b<-.002f)bad++;
                    }
                    float top=Mathf.Max(c.r,Mathf.Max(c.g,c.b));
                    maximum=Mathf.Max(top,maximum);
                    if(top>1.001f)over++;
                    if(top<.0002f)black++;
                }
                Debug.Log($"METER {place} mode {mode} headroom {look.Headroom:F3} peak {maximum:F4} mean {sum/p.Length:F5} extended {over} black {black} bad {bad} outside709 {beyond}");
                Verify(bad==0&&maximum<=look.Headroom+.004f&&maximum+.009f>=previous&&
                    (mode==1?over==0:over>0)&&black<p.Length/5,"output transfer "+place+" "+mode);
                previous=maximum;
                if(mode==0){
                    if(look.exported){
                        System.IO.File.WriteAllBytes(System.IO.Path.Combine(inspectionOutput,place+"-Photo.png"),look.exported.EncodeToPNG());
                        VFX.Drop(look.exported);look.exported=null;
                    }else Verify(false,"no PNG readback");
                }
                VFX.Drop(t);
            }
            look.displayRange=0;look.sampleOutput=false;
        }
        IEnumerator IlluminationChecks(){
            pilot.quality=3;rig.SetQuality(3);pilot.mirror=true;
            pilot.guide=false;pilot.speedBlur=true;FramePacer.Set(-1);
            Debug.Log($"DISPLAY support {SystemInfo.hdrDisplaySupportFlags} output {HDROutputSettings.main.available} active {HDROutputSettings.main.active}");
            var output=HDROutputSettings.main;
            if(output.available)Debug.Log($"DISPLAY format {output.graphicsFormat} gamut {output.displayColorGamut} peak {output.maxToneMapLuminance:F2} full frame {output.maxFullFrameToneMapLuminance:F2} paper {output.paperWhiteNits:F2} low {output.minToneMapLuminance:F4} auto {output.automaticHDRTonemapping}");
            if(suite=="meter"){
                bool first=output.active;
                foreach(bool want in new[]{!first,first}){
                    if(!output.available||(SystemInfo.hdrDisplaySupportFlags&HDRDisplaySupportFlags.RuntimeSwitchable)==0)break;
                    output.RequestHDRModeChange(want);
                    yield return WaitFrames(35);
                    Debug.Log($"DISPLAY request {want} available {output.available} active {output.active} format {output.graphicsFormat} auto {output.automaticHDRTonemapping} pending {output.HDRModeChangeRequested}");
                }
                yield break;
            }
            if(suite=="xdr"){
                Verify(output.active&&output.automaticHDRTonemapping,"HDR available and active");
                OpenSettings();optionTab=1;
                yield return Expose("Display-Modes",52);
                Back();yield return WaitPage(Page.Home);
                RequestRange(true);yield return WaitFrames(9);
            }
            int peak=0,others=0;
            void Measure(string place){
                int n=0;
                string group="";
                for(int i=0;i<cars.Length;i++)if(cars[i].Traced){
                    n++;group+=i;
                    if(i!=subject)others++;
                }
                peak=Mathf.Max(peak,n);
                Debug.Log($"OPTICS {place} {rig.HardwareRays} traced {n} of {cars.Length} receivers [{group}] crop {rig.TraceLines}");
                Verify(n==rig.ReceiverCount&&n<=4,"receiver set "+place);
            }
            foreach(var item in new[]{
                (10,Sky.Day,DayPart.Night,"TK"),
                (10,Sky.Storm,DayPart.Night,"Rain"),
                (9,Sky.Day,DayPart.Night,"YM"),
                (12,Sky.Day,DayPart.Dusk,"DY"),
                (6,Sky.Day,DayPart.Noon,"SP"),
                (3,Sky.Rain,DayPart.Morning,"FJ")}){
                var (venue,sky,period,key)=item;
                if(suite=="neon"&&venue!=10||suite=="lightparts"&&venue!=10&&venue!=9)continue;
                pilot.plan=new WeekendPlan{laps=3,course=venue,mode=Discipline.Sprint,level=3,sky=sky,period=period};
                ChangeCar(2);pilot.garage[pilot.SlotIndex]=Setup.Factory(2);
                pilot.view=0;inspectionDt=.1875f;
                StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started)yield return null;
                bool tour=suite=="lampscan"&&venue==10;
                if(tour)inspectionDt=.35f;
                while(race.time<(tour?187f:22f)&&page==Page.Run)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;captureVideo=true;rate=1;
                inspectionDt=1f/60;subject=0;
                foreach(var mode in new[]{Viewpoint.Trackside,Viewpoint.Chase,Viewpoint.Cockpit}){
                    SetAngle(mode);
                    string label=key+"-"+mode;
                    Scrub(mode==Viewpoint.Trackside?9.91f:mode==Viewpoint.Chase?7.55f:13.77f);
                    yield return Expose(label,8);Measure(label);
                    if(suite=="xdr"){
                        if(mode==Viewpoint.Chase)yield return MeasureOutput(label);
                        continue;
                    }
                    if(suite=="lightparts"){
                        if(mode==Viewpoint.Cockpit)continue;
                        foreach(var variant in new[]{"Fixture","Beams","Sky"}){
                            rig.lightTest=variant!="Beams";
                            rig.passTest=variant=="Fixture"?null:"Masts";
                            director.Cut();
                            yield return Expose(label+"-"+variant,4);
                        }
                        rig.lightTest=false;rig.passTest=null;
                        director.Cut();
                        continue;
                    }
                    if(mode==Viewpoint.Cockpit){
                        Verify(!cars[0].Traced,"own cockpit excluded");
                        continue;
                    }
                    if(mode!=Viewpoint.Trackside||!rig.HardwareRays)continue;
                    int alt=-1;
                    for(int i=1;i<cars.Length;i++)if(cars[i].Traced){alt=i;break;}
                    if(alt<0)continue;
                    // Change only the order of TLAS instances. Do not move the lens,
                    // weather clock or light sources when swapping the ray subject.
                    int saved=rig.ReceiverCount,height=rig.TraceLines;
                    rig.rayLeadTest=cars[alt];
                    yield return Expose(key+"-Swap",5);Measure(label+"-swap");
                    Verify(cars[alt].Traced&&rig.ReceiverCount==saved&&rig.TraceLines==height,key+" fixed viewport on subject change");
                    rig.rayLeadTest=null;
                    rig.tracing=false;
                    yield return Expose(key+"-Raster",5);Measure(label+"-raster");
                    Verify(rig.ReceiverCount==0,"inactive cleanup");
                    rig.tracing=true;
                }
                if(tour){
                    foreach(int station in new[]{96,411,788,1279,1920,2488,3143,4029,4575,4804,5314,5823,6581}){
                        SetAngle(Viewpoint.Chase);Scrub(OnTape(station));
                        yield return Expose(key+"-"+station,5);Measure(key+"-"+station);
                    }
                }
                captureVideo=false;Back();yield return ReturnToClub();
            }
            if(rig.HardwareRays)Verify(peak>1&&others>0,"multiple cars traced together "+peak+" peak");
        }
    }
}

