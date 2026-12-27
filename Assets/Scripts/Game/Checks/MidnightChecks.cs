using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator ShadowVolumeChecks(){
            var probe=Resources.Load<ComputeShader>("FX/FloodReadback");
            int kernel=probe.FindKernel("Silhouettes");
            var volume=FloodShadows.LoadVolumes();
            var lamps=new[]{new Vector4(-2,5.75f,4,.38f),new Vector4(-11,9,17,.86f),
                            new Vector4(0,21,-5,1),new Vector4(12,5,4,.49f)};
            const int stride=128*160;
            int slices=12*(Model.All.Length+1);
            using var data=new ComputeBuffer(stride*slices,4);
            probe.SetVectorArray("_FloodTest",lamps);
            probe.SetTexture(kernel,"_BodyFields",volume);
            probe.SetBuffer(kernel,"_TestAtlas",data);
            probe.Dispatch(kernel,16,20,slices);
            yield return null;
            var values=new float[stride];
            var packet=new byte[stride];
            using var disk=File.Create(Path.Combine(inspectionOutput,"flood.bin"));
            for(int i=0;i<slices;i++){
                data.GetData(values,0,i*stride,stride);
                int count=0;
                for(int j=0;j<stride;j++){
                    packet[j]=(byte)Mathf.RoundToInt(255*values[j]);
                    if(packet[j]>127)count++;
                }
                Verify(count>380&&count<5300,"volume "+i+" footprint "+count);
                disk.Write(packet,0,packet.Length);
            }
            VFX.Drop(volume);
        }
        IEnumerator MidnightChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            bool all=suite=="midnight";
            foreach(var (venue,sky) in new[]{
                (6,Sky.Day),(6,Sky.Storm),(10,Sky.Day),(10,Sky.Storm),(9,Sky.Day),
                (12,Sky.Day),(3,Sky.Rain),(0,Sky.Day),(1,Sky.Day),(2,Sky.Day),
                (3,Sky.Day),(4,Sky.Day),(5,Sky.Day),(7,Sky.Day),(8,Sky.Day),(11,Sky.Day)
            }){
                if(!all&&venue!=6&&venue!=10&&venue!=9&&venue!=12)continue;
                ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
                pilot.garage[pilot.SlotIndex].paint=7;
                pilot.plan=new WeekendPlan{laps=3,course=venue,mode=Discipline.Sprint,level=3,
                    grid=8,sky=sky,period=DayPart.Night};
                inspectionDt=.35f;StartWeekend(true);
                yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                while(!started)yield return null;
                float stop=venue==10?5530f:venue==6?1875:984;
                while(page==Page.Run&&Player.car.s<stop&&race.time<(sky==Sky.Storm?237:201))yield return null;
                Change(Page.Pause);StartReplay();
                hidden=true;play=false;rate=1;inspectionDt=1f/60;subject=0;captureVideo=true;
                string key=Tracks.Code[venue]+sky;
                int seq=0;
                foreach(float station in venue==10?new[]{193f,686f,1623f,4686f,5188f}:
                        venue==6?new[]{193f,658f,965f,1540f}:new[]{193f,658f}){
                    float target=Mathf.Max(station,tape.At(tape.Start,0).station+68f);
                    float moment=OnTape(target);
                    if(moment<tape.Start+.04f||moment>tape.End)continue;
                    Verify(Mathf.Abs(tape.At(moment,0).station-target)<1.2f,key+" station "+target);
                    SetAngle(Viewpoint.Chase);
                    Scrub(moment);
                    director.Cut();
                    string label=key+"-"+seq;
                    yield return Expose(label,10);
                    var met=Shader.GetGlobalVector("_CasterArea");
                    Debug.Log($"NIGHT {label} z={frame[0].station:F1} lamps={met.w} exp={rig.film.exposure:F2}");
                    if(seq==0||venue==6&&seq==3||venue==10&&seq==4){
                        SetAngle(Viewpoint.Cockpit);
                        director.Cut();yield return Expose(label+"-Cabin",8);
                        SetAngle(Viewpoint.Chase);
                    }
                    if((venue==6||venue==10)&&seq==1||venue==10&&seq==4||venue==12&&seq==1){
                        rig.film.fixedMeter=true;
                        foreach(string tag in new[]{"Full","Lamp","Beam","Base","Cast","Repeat"}){
                            rig.lightTest=tag=="Lamp"||tag=="Base";
                            rig.passTest=tag=="Beam"||tag=="Base"?"Masts":tag=="Cast"?"Cast":null;
                            director.Cut();yield return Expose(label+"-"+tag,7);
                        }
                        rig.film.fixedMeter=false;
                    }
                    seq++;
                }
                Verify(seq>=2,"night locations "+key);
                captureVideo=false;Back();yield return ReturnToClub();
            }
        }
    }
}
