using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // The exact receiver function used by the race shaders. Compare
        // its outputs with independent offline rays from the same points.
        IEnumerator CheckSunCache(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            var trace=Resources.Load<ComputeShader>("FX/SunReadback");
            int kernel=trace.FindKernel("TraceLanes");
            using(var log=new StreamWriter(Path.Combine(inspectionOutput,"occlusion.csv"))){
                log.WriteLine("venue,index,time,altitude,x,y,z,strength,mix,count,rebuilds");
                for(int venue=0;venue<Tracks.Count;venue++){
                    rig.Conditions(venue,Sky.Day,DayPart.Cycle);
                    var nodes=courses[venue].nodes;
                    int count=(nodes.Length+4)/5*3;
                    var p=new Vector4[count*2];int k=0;
                    foreach(float lateral in new[]{-3.75f,0,3.75f}){
                        for(int i=0;i<nodes.Length;i+=5){
                            var a=nodes[i];var g=a.SlopeAt(lateral);
                            p[k++]=a.Point(lateral).XYZ(a.Elevation(lateral)+.03f);
                            p[k++]=new Vector3(-g.x,1,-g.z).normalized;
                        }
                    }
                    using var input=new ComputeBuffer(count*2,16);
                    using var result=new ComputeBuffer(count,8);
                    input.SetData(p);
                    trace.SetBuffer(kernel,"_TestPoints",input);trace.SetBuffer(kernel,"_TestShade",result);
                    trace.SetInt("_TestCount",count);
                    var values=new Vector2[count];var original=new Vector2[count];
                    int j=0;
                    using var writer=new BinaryWriter(File.Create(Path.Combine(inspectionOutput,Tracks.Code[venue]+".bin")));
                    for(int i=0;i<count;i++){
                        Vector3 x=p[2*i];writer.Write(x.x);writer.Write(x.y);writer.Write(x.z);
                    }
                    foreach(float second in new[]{12.221f,12.221f,12.401f,32.1875f,77.77f,117.429f,180.293f,
                            190.51f,230.248f,262.199f,328.589f,369.222f,387.53f,408.11f,431f,551f,706f,12.221f}){
                        int draws=rig.horizon.Draws;
                        Weather w=Weather.At(Sky.Day,second,Tracks.Temperate(venue),DayPart.Cycle);
                        rig.AdvanceSky(w,0);
                        Vector3 d=Shader.GetGlobalVector("_SunDir");
                        Vector4 m=Shader.GetGlobalVector("_SunCoverage");
                        int changes=rig.horizon.Draws-draws;
                        if(w.night>=.999f){Verify(m.z==0&&changes==0,"skip horizon at night");continue;}
                        Verify(m.z>0,"sun depth data "+j);
                        if(m.z<=0)continue;
                        rig.horizon.Bind(trace,kernel);
                        trace.Dispatch(kernel,(count+127)/128,1,1);
                        result.GetData(values);
                        float error=0;
                        for(int l=0;l<count;l++){
                            writer.Write(values[l].x);writer.Write(values[l].y);
                            if(j==0)original[l]=values[l];
                            else if(second==12.221f)error=Mathf.Max(error,(values[l]-original[l]).magnitude);
                        }
                        Verify(error<.000001f,"scrubbing is deterministic "+venue);
                        if(j==1)Verify(changes==0,"held timestamp reuses both layers");
                        if(j==2)Verify(changes==1,"adjacent tick updates one layer");
                        log.WriteLine(System.FormattableString.Invariant($"{Tracks.Code[venue]},{j++},{second:F4},{w.altitude:F3},{d.x:F8},{d.y:F8},{d.z:F8},{m.z:F6},{m.w:F6},{count},{changes}"));
                    }
                    log.Flush();
                    Debug.Log($"SUN TEST {venue} count {count} stamps {j}");
                    yield return null;
                }
                rig.Conditions(6,Sky.Day,DayPart.Morning);
                var sun=Weather.At(Sky.Day,22.5f,true,DayPart.Morning);
                rig.AdvanceSky(sun,0);
                int start=rig.horizon.Draws;
                foreach(int q in new[]{2,1,0,3}){
                    rig.SetQuality(q);
                    rig.AdvanceSky(sun,0);
                    var cov=Shader.GetGlobalVector("_SunCoverage");
                    Verify(q>1?cov.x==(q==3?3072:2048)&&cov.z>0:cov.z==0,"sun resolution "+q);
                }
                Verify(rig.horizon.Draws-start==4,"two pairs for the two cache resolutions");
                rig.Conditions(6,Sky.Storm,DayPart.Noon);
                Verify(Shader.GetGlobalVector("_SunCoverage").z==0,"skip full cloud cover");
                rig.Conditions(-1,Sky.Day);
                Verify(Shader.GetGlobalVector("_SunCoverage").z==0,"showroom drops solar occlusion");
            }
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            foreach(var row in new[]{
                (10,DayPart.Dawn),(10,DayPart.Noon),(6,DayPart.Morning),(1,DayPart.Dusk),
                (9,DayPart.Dusk),(2,DayPart.Noon),(3,DayPart.Morning),(12,DayPart.Dusk)}){
                var (site,part)=row;
                ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
                pilot.plan=new WeekendPlan{laps=3,course=site,mode=Discipline.Sprint,level=3,grid=8,sky=Sky.Day,period=part};
                inspectionDt=.25f;
                StartWeekend(true);yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                while(!started)yield return null;
                while(page==Page.Run&&race.time<27)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;captureVideo=true;play=false;subject=0;
                inspectionDt=1/60f;
                SetAngle(Viewpoint.Chase);
                rig.film.fixedMeter=true;
                foreach(int time in new[]{4,13,24}){
                    Scrub(time+.431f);play=false;
                    string name=Tracks.Code[site]+part+"-"+time;
                    foreach(string tag in new[]{"Current","Fixed","Return"}){
                        rig.passTest=tag=="Fixed"?"Horizon":null;
                        director.Cut();yield return Expose(name+"-"+tag,10);
                    }
                }
                rig.film.fixedMeter=false;captureVideo=false;Back();yield return ReturnToClub();
            }
        }
    }
}
