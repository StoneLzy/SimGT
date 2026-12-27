using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Follow the specular reflection across a junction in the nearest
        // source map. Toggle only the interpolation of light support, never
        // the weather, geometry, auto-exposure or projector intensity.
        IEnumerator BankMixChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            foreach(var (venue,sky) in new[]{(10,Sky.Storm),(10,Sky.Day),(9,Sky.Day),(12,Sky.Day)}){
                ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
                pilot.garage[pilot.SlotIndex].paint=7;
                pilot.plan=new WeekendPlan{laps=3,course=venue,mode=Discipline.Sprint,level=3,
                    grid=8,sky=sky,period=DayPart.Night};
                inspectionDt=.35f;StartWeekend(true);
                yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                while(!started||Player.car.s<965&&race.time<132)yield return null;
                Change(Page.Pause);StartReplay();
                hidden=true;play=false;rate=1;inspectionDt=1f/60;subject=0;captureVideo=true;
                rig.probeTest=2;
                var tex=Shader.GetGlobalTexture("_MastBlends") as Texture2D;
                bool support=Shader.GetGlobalFloat("_ContinuousMasts")>.5f;
                Verify(support&&tex&&tex.format==TextureFormat.RGBA64&&tex.width*2==tex.height,
                    "bank footprints "+Tracks.Code[venue]+" "+SystemInfo.graphicsDeviceType);
                if(!support)yield break;
                var shots=venue==10&&sky==Sky.Storm?new[]{680f,682f,684f,685f,686f,687f,688f,689f,690f,692f}:
                    venue==10?new[]{193f,686f,690f}:new[]{193f,658f};
                try{
                    foreach(float s in shots){
                        float moment=OnTape(s);
                        string key=$"{Tracks.Code[venue]}-{sky}-{s:F0}";
                        Verify(Mathf.Abs(tape.At(moment,0).station-s)<.5f,key+" position");
                        SetAngle(Viewpoint.Chase);Scrub(moment);director.Cut();yield return WaitFrames(9);
                        rig.film.fixedMeter=true;
                        foreach(string name in new[]{"Full","Hard","Repeat"}){
                            Shader.SetGlobalFloat("_ContinuousMasts",name=="Hard"?0:1);
                            director.Cut();yield return Expose(key+"-"+name,6);
                            Verify((Shader.GetGlobalFloat("_ContinuousMasts")>.5f)==(name!="Hard"),key+" "+name);
                        }
                        rig.film.fixedMeter=false;
                    }
                }finally{
                    Shader.SetGlobalFloat("_ContinuousMasts",1);
                    rig.film.fixedMeter=false;rig.probeTest=0;
                }
                captureVideo=false;Back();yield return ReturnToClub();
            }
        }
    }
}
