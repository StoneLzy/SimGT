using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Read the real graded input and the corresponding resolve from one
        // live frame. This preserves jitter, MSAA and all transparency passes.
        // Files store the edge filter's sqrt(Y), sqrt(Y history), linear depth
        // x 16, in little-endian ushort triplets. Rows start at the bottom.
        static int ReadRainOrder(RenderTexture texture,Texture2D crop,ushort[] data,int pass)
        {
            var saved=RenderTexture.active;
            try{
                RenderTexture.active=texture;
                int x=(texture.width-crop.width)/2;
                int y=Mathf.Min(texture.height-crop.height,(texture.height-crop.height)/2+texture.height/14);
                crop.ReadPixels(new Rect(x,y,crop.width,crop.height),0,0,false);
                var colour=crop.GetPixels();
                int marked=0;
                for(int i=0;i<colour.Length;i++){
                    var c=colour[i];
                    if(c.a<0)marked++;
                    float root=Mathf.Sqrt(Mathf.Max(0,.25f*c.r+.5f*c.g+.25f*c.b));
                    data[3*i+pass]=(ushort)Mathf.RoundToInt(65535*Mathf.Clamp01(root));
                    if(pass==0)data[3*i+2]=(ushort)Mathf.RoundToInt(Mathf.Clamp(Mathf.Abs(c.a)*16,0,65535));
                }
                return marked;
            }finally{RenderTexture.active=saved;}
        }

        IEnumerator RainOrderChecks()
        {
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            var film=rig.film;
            var end=new WaitForEndOfFrame();
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"order.csv"));
            log.WriteLine("group,pass,frame,time,width,height,age,dx,dy,rain,heavy,blur,speed");
            using var signs=new StreamWriter(Path.Combine(inspectionOutput,"markers.csv"));
            signs.WriteLine("group,pass,frame,total,negativeInput,negativeHistory");
            int width=Mathf.Min(Screen.width,768),height=Mathf.Min(Screen.height,240);
            var crop=new Texture2D(width,height,TextureFormat.RGBAHalf,false,true);
            var data=new ushort[3*width*height];
            var buffer=new byte[data.Length*2];
            float adaptation=film.adaptation;
            try{
                foreach(var (course,sky,part,station) in new[]{
                    (10,Sky.Rain,DayPart.Night,686),(10,Sky.Storm,DayPart.Night,686),
                    (3,Sky.Rain,DayPart.Noon,490),(3,Sky.Storm,DayPart.Noon,490),
                    (6,Sky.Storm,DayPart.Night,193)
                }){
                    ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
                    pilot.garage[pilot.SlotIndex].paint=7;
                    pilot.plan=new WeekendPlan{laps=3,course=course,mode=Discipline.Sprint,level=3,
                        grid=8,sky=sky,period=part};
                    inspectionDt=.35f;StartWeekend(true);yield return WaitPage(Page.Run,1800);
                    if(page!=Page.Run)yield break;
                    while(!started||Player.car.s<station+235&&race.time<234)yield return null;
                    Change(Page.Pause);StartReplay();hidden=true;play=false;rate=1;
                    inspectionDt=1f/60;subject=0;captureVideo=true;
                    // Lock every reflection face and exposure to eliminate
                    // scheduling differences between the paired passes.
                    film.adaptation=0;film.fixedMeter=true;film.sampleOutput=true;rig.probeTest=2;
                    float time=OnTape(station);
                    Verify(time>tape.Start+.63f&&time<tape.End-.12f,"rain sampling on tape "+course+" "+sky);
                    foreach(var (view,blur) in new[]{
                        (Viewpoint.Chase,false),(Viewpoint.Cockpit,false),(Viewpoint.Chase,true)
                    }){
                        if((blur||view==Viewpoint.Cockpit)&&!((course==10&&sky==Sky.Storm)||(course==3&&sky==Sky.Rain)))continue;
                        pilot.speedBlur=blur;
                        string group=$"{Tracks.Code[course]}-{sky}-{station}-{view}"+(blur?"-Shutter":"");
                        foreach(string pass in new[]{"Full","Match","NoTag","ClearNoTag","Clear"}){
                            // The glass and spray can mark samples even with
                            // falling streaks hidden. Use each resolve's own
                            // clear reference to cancel their contribution.
                            Shader.SetGlobalFloat("_OmitFalling",pass=="Clear"||pass=="ClearNoTag"?1:0);
                            Shader.SetGlobalFloat("_TrialSkipRainTag",pass=="NoTag"||pass=="ClearNoTag"?1:0);
                            SetAngle(view);Scrub(time-.5f);
                            yield return WaitFrames(6);
                            play=true;
                            int previous=0;
                            bool exact=true;
                            for(int j=-29;j<4;j++){
                                yield return null;yield return end;
                                if(j<0)continue;
                                var edges=film.edges;
                                exact&=edges.TemporalFrame&&edges.Age>8&&(j==0||edges.Age==previous+1)
                                    &&Mathf.Abs(time+j/60f-reelTime)<.002f&&(film.motion>0)==blur;
                                previous=edges.Age;
                                int pre=ReadRainOrder(film.sample,crop,data,0);
                                int post=ReadRainOrder(edges.History,crop,data,1);
                                signs.WriteLine($"{group},{pass},{j},{width*height},{pre},{post}");
                                Buffer.BlockCopy(data,0,buffer,0,buffer.Length);
                                File.WriteAllBytes(Path.Combine(inspectionOutput,$"{group}-{pass}-{j}.bin"),buffer);
                                log.WriteLine(FormattableString.Invariant($"{group},{pass},{j},{reelTime:F6},{width},{height},{edges.Age},{edges.Offset.x:F7},{edges.Offset.y:F7},{rig.climate.shower:F5},{rig.climate.heavy:F5},{film.motion:F5},{frame[0].pose.speed:F4}"));
                            }
                            play=false;log.Flush();signs.Flush();
                            Verify(exact,group+" "+pass+" continuous matched rain samples");
                        }
                    }
                    Shader.SetGlobalFloat("_OmitFalling",0);
                    Shader.SetGlobalFloat("_TrialSkipRainTag",0);
                    film.sampleOutput=false;film.fixedMeter=false;film.adaptation=adaptation;
                    rig.probeTest=0;captureVideo=false;Back();yield return ReturnToClub();
                }
            }finally{
                Shader.SetGlobalFloat("_OmitFalling",0);
                Shader.SetGlobalFloat("_TrialSkipRainTag",0);
                film.sampleOutput=false;film.fixedMeter=false;film.adaptation=adaptation;
                rig.probeTest=0;captureVideo=false;VFX.Drop(crop);
            }
        }
    }
}
