using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Read the actual scene after the frame was presented. The slots
        // can change when the watched vehicle changes or a lamp is hidden,
        // so identify each uploaded emitter by its surveyed position.
        IEnumerator GridLightChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.art=0;
            var end=new WaitForEndOfFrame();
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"gridlights.csv"));
            log.WriteLine("run,frame,time,started,slot,model,auto,command,travel,pose,beam,source,tail,eyeX,eyeY,eyeZ,leftX,leftY,rightX,rightY");
            var cases=new[]{
                ("Rain","Trueno",10,Sky.Storm,DayPart.Night),
                ("Restart","Trueno",10,Sky.Storm,DayPart.Night),
                ("Dry","R35",10,Sky.Day,DayPart.Night),
                ("Team","NSX",10,Sky.Day,DayPart.Night),
                ("Day","Trueno",2,Sky.Day,DayPart.Morning),
                ("Cycle","Roadster",2,Sky.Day,DayPart.Cycle)
            };
            foreach(var (run,model,track,sky,part) in cases){
                bool restart=run=="Restart",team=run=="Team",dry=run=="Dry",rain=run=="Rain";
                bool on=part!=DayPart.Morning,skip=restart||dry;
                int hz=rain||restart?60:30;
                inspectionDt=1f/hz;testDrive=default;
                if(restart)Restart();
                else{
                    int id=Array.FindIndex(Model.All,m=>m.file==model);
                    ChangeCar(id);pilot.view=0;
                    pilot.plan=new WeekendPlan{course=track,mode=Discipline.Sprint,grid=8,sky=sky,period=part,directing=team};
                    StartWeekend();
                }
                yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                int state=0,feed=0,badPose=0,frames=0,go=-1;
                bool tapped=false,restored=false;
                var cam=rig.camera;
                int count=cars.Length;
                Verify(race.directing==team&&cars[0].model.file==model&&count>1,run+" field");
                for(int j=0;j<4*hz;j++){
                    yield return null;
                    if(skip&&j==3){controls.camera=true;RaceKeys();controls.camera=false;}
                    if(skip&&(j==hz||j==hz*2)){
                        controls.lights=true;RaceKeys();controls.lights=false;
                        tapped|=!Player.lowBeam&&Player.manualLights;
                        restored|=Player.lowBeam&&!Player.manualLights;
                    }
                    yield return end;
                    if(started&&go<0)go=j;
                    var lights=Shader.GetGlobalVectorArray("_RoadLights");
                    var stops=Shader.GetGlobalVectorArray("_RoadStops");
                    int n=Shader.GetGlobalInt("_LightCount");
                    float t=started?race.time:-countdown;
                    for(int i=0;i<count;i++){
                        var vehicle=cars[i];
                        var e=race.field[i];
                        var p=frame[i].pose;
                        bool toggling=skip&&i==0&&j>=hz&&j<3*hz;
                        bool auto=race.LightsAt(e);
                        if(!toggling&&(auto!=on||e.lowBeam!=on||e.manualLights))state++;
                        if(!p.recordedLamps||!toggling&&(Mathf.Abs(e.lampTravel-(on?1:0))>.001f||
                           Mathf.Abs(p.lampTravel-e.lampTravel)>.001f||Mathf.Abs(vehicle.Beam-e.lampTravel)>.001f))badPose++;
                        Vector3 head=vehicle.HeadlampCenter(VehicleLights.Projector(vehicle.setup.car));
                        Vector3 centre=vehicle.hull.TransformPoint(0,head.y,head.z);
                        Vector3 delta=vehicle.hull.right*head.x;
                        Vector3 left=cam.WorldToScreenPoint(centre-delta),right=cam.WorldToScreenPoint(centre+delta);
                        float source=0,tail=0;
                        for(int k=0;k<n;k++){
                            if(((Vector3)lights[k]-centre).sqrMagnitude>.0001f)continue;
                            source=lights[k].w;tail=stops[k].w;break;
                        }
                        if(vehicle.Beam>.995f&&(source<.4f||tail<.035f)||vehicle.Beam<.001f&&source>.001f)feed++;
                        var eye=vehicle.hull.InverseTransformPoint(cam.transform.position);
                        log.WriteLine(FormattableString.Invariant($"{run},{j},{t:F5},{(started?1:0)},{i},{vehicle.model.file},{(auto?1:0)},{(e.lowBeam?1:0)},{e.lampTravel:F4},{p.lampTravel:F4},{vehicle.Beam:F4},{source:F4},{tail:F4},{eye.x:F5},{eye.y:F5},{eye.z:F5},{left.x:F2},{Screen.height-left.y:F2},{right.x:F2},{Screen.height-right.y:F2}"));
                    }
                    if(j==0)EdgeShot($"Lamps-{run}-First");
                    if(!skip&&j==hz/2)EdgeShot($"Lamps-{run}-Front");
                    if(skip&&(j==hz-3||j==2*hz-3||j==3*hz-3))
                        EdgeShot($"Lamps-{run}-"+(j<hz?"On":j<2*hz?"Off":"Back"));
                    if(!skip&&j==hz+hz/2)EdgeShot($"Lamps-{run}-Tail");
                    if(j==go)EdgeShot($"Lamps-{run}-Go");
                    frames++;
                    if(go>=0&&j-go>=4)break;
                }
                log.Flush();
                Verify(go>=0&&frames>hz*3&&(!skip||gridSkipped&&tapped&&restored),run+" start, skip and manual override");
                Verify(state==0&&badPose==0&&feed==0,$"{run} complete lamp path {state}/{badPose}/{feed}");
                if(rain){
                    controls.lights=true;RaceKeys();controls.lights=false;
                    yield return WaitFrames(39);
                    Verify(Player.manualLights&&!Player.lowBeam&&cars[0].Beam<.001f,"previous manual state cleared by next restart");
                }
                Change(Page.Pause);yield return WaitFrames(2);
                if(!rain)yield return ReturnToClub();
            }
        }
    }
}
