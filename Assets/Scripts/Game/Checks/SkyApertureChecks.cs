using System.Collections;
using System.IO;
using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Six local irradiance faces are read *before* tone mapping. A finite
        // difference over all occupied cells tests for torched walls, a mirrored
        // azimuth and spill through solid roofs even when the camera pans away.
        float[] AngularFaces(string label){
            var atlas=rig.bounce.Field;
            var req=AsyncGPUReadback.Request(atlas,0,TextureFormat.RGBAFloat);
            req.WaitForCompletion();
            Verify(!req.hasError&&req.layerCount==6,"six angular faces "+label);
            if(req.hasError)return Array.Empty<float>();
            int count=0,bad=0;
            float[] samples=new float[req.layerCount*atlas.width*atlas.height];
            for(int side=0;side<req.layerCount;side++){
                var row=req.GetData<Vector4>(side);
                for(int i=0;i<row.Length;i++){
                    var p=row[i];
                    if(!(p.w>=0&&p.w<=1&&p.x>=0&&p.y>=0&&p.z>=0&&
                        p.x<32&&p.y<32&&p.z<32))bad++;
                    if(p.w>0)count++;
                    samples[i+row.Length*side]=p.x*.2126f+p.y*.7152f+p.z*.0722f;
                }
            }
            Verify(bad==0&&count>6000,label+" finite angular field "+count);
            return samples;
        }

        IEnumerator SkyApertureChecks(){
            FramePacer.Set(-1);
            pilot.quality=3;rig.SetQuality(3);pilot.mirror=false;pilot.braking=false;pilot.guide=false;
            pilot.speedBlur=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            using var table=new StreamWriter(Path.Combine(inspectionOutput,"aperture.csv"));
            table.WriteLine("shot,direction,points,reference,current,mean_diff,change,maximum,repeat,negative,positive");
            try{
                foreach(var (venue,sky,time,model,finish) in new[]{
                    (10,Sky.Day,DayPart.Dawn,35,2),(10,Sky.Day,DayPart.Night,2,3),
                    (9,Sky.Storm,DayPart.Night,32,0),(9,Sky.Rain,DayPart.Noon,5,0),
                    (2,Sky.Day,DayPart.Morning,8,0),(6,Sky.Day,DayPart.Noon,2,3),
                    (8,Sky.Day,DayPart.Dusk,31,5),(12,Sky.Day,DayPart.Dusk,17,0),
                    (3,Sky.Cloudy,DayPart.Morning,5,7),(7,Sky.Day,DayPart.Noon,4,2)}){
                    ChangeCar(model);pilot.garage[pilot.SlotIndex]=Setup.Factory(model);
                    pilot.garage[pilot.SlotIndex].paint=finish;
                    pilot.plan=new WeekendPlan{laps=2,course=venue,mode=Discipline.Sprint,level=3,grid=8,sky=sky,period=time};
                    inspectionDt=.33f;StartWeekend(true);
                    yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                    while(!started||race.time<21f)yield return null;
                    Change(Page.Pause);StartReplay();hidden=true;play=false;rate=1;inspectionDt=1f/60;
                    captureVideo=true;subject=0;
                    var label=$"{Tracks.Code[venue]}-{sky}-{time}";
                    SetAngle(Viewpoint.Free);director.PhotoDefault();director.azimuth=34;director.elevation=3.7f;director.zoom=1.127f;
                    rig.film.fixedMeter=true;
                    Scrub(venue==12?17.97f:6.33f);
                    yield return WaitFrames(9);
                    float[][] fields=new float[3][];
                    for(int pass=0;pass<3;pass++){
                        rig.bounce.flatAperture=pass==0;director.Cut();
                        yield return Expose(label+(pass==0?"-Flat":pass==1?"-Shape":"-Repeat"),9);
                        fields[pass]=AngularFaces(label);
                    }
                    // Keep both values for an independent evaluation of the packed
                    // probe payload. Skip the zero tiles of the sparse 2D array.
                    using var raw=new BinaryWriter(File.Create(Path.Combine(inspectionOutput,label+".bin")));
                    var sun=Shader.GetGlobalVector("_SunDir");
                    var skyRGB=Shader.GetGlobalVector("_SkyEnergy");
                    var w=rig.climate;
                    raw.Write(rig.bounce.Field.width);
                    foreach(float v in new[]{sun.x,sun.z,skyRGB.x,skyRGB.y,skyRGB.z,
                        w.altitude,w.haze,w.cloud,w.overcast,w.night})raw.Write(v);
                    double power=0;
                    int length=fields[0].Length/6;
                    for(int side=0;side<6;side++){
                        int points=0,negative=0,positive=0;
                        double reference=0,current=0,magnitude=0;
                        float peak=0,repeat=0;
                        for(int i=length*side;i<length*(side+1);i++){
                            float a=fields[0][i],b=fields[1][i],diff=Math.Abs(a-b);
                            if(a+b>0){points++;raw.Write(i);raw.Write(a);raw.Write(b);}
                            if(a>b)negative++;else if(b>a)positive++;
                            reference+=a;current+=b;magnitude+=diff;peak=Math.Max(peak,diff);
                            repeat=Math.Max(repeat,Math.Abs(fields[2][i]-b));
                        }
                        power+=magnitude;
                        table.WriteLine(FormattableString.Invariant(
                            $"{label},{side},{points},{reference:F8},{current:F8},{magnitude/Math.Max(points,1):F9},{magnitude:F8},{peak:F9},{repeat:F9},{negative},{positive}"));
                        Verify(points>0&&repeat==0,label+" deterministic sky axis "+side);
                        if(side==3)Verify(magnitude==0,label+" lower lobe has no open sky");
                    }
                    Verify(time==DayPart.Night?power==0:power>.05,label+" sky direction delta "+power);
                    rig.bounce.flatAperture=false;rig.film.fixedMeter=false;
                    captureVideo=false;Back();yield return ReturnToClub();
                }
            }finally{
                rig.bounce.flatAperture=rig.film.fixedMeter=captureVideo=false;
            }
        }
    }
}
