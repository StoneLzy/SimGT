using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Recreate both Daytona cuts of the launch film. Export the geometry
        // in screen space as well as the four combinations of caster and
        // contact visibility. No renderer, exposure or lens substitutions.
        IEnumerator BankShadeChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=pilot.mirror=pilot.ghost=pilot.braking=pilot.speedBlur=false;
            pilot.art=0;pilot.view=0;pilot.exposure=100;
            int model=Array.FindIndex(Model.All,m=>m.file=="LeMans");
            ChangeCar(model);pilot.garage[pilot.SlotIndex]=Setup.Factory(model);
            pilot.garage[pilot.SlotIndex].paint=0;
            pilot.plan=new WeekendPlan{laps=3,course=12,level=3,grid=8,
                mode=Discipline.Sprint,sky=Sky.Day,period=DayPart.Dusk};
            inspectionDt=.35f;StartWeekend(true);
            yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
            while(page==Page.Run&&(!started||Player.car.s<1740&&race.time<145))yield return null;
            Change(Page.Pause);StartReplay();hidden=true;play=false;rate=1;subject=0;
            captureVideo=true;inspectionDt=1f/60;
            float initial=OnTape(877)+.95f;
            Verify(cars.Length==8&&tape.End>initial+2.7f,"complete Daytona tape");
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"bank-shade.csv"));
            log.WriteLine("cut,slot,seconds,fov,car,model,station,bank,distance,range,point,x,y,depth,clearance,grade_error,enabled");
            var lens=rig.camera;
            bool omit=false;
            void Bare(Camera c){
                if(c==lens&&omit)Shader.SetGlobalFloat("_GripEnabled",0);
            }
            Camera.onPreCull+=Bare;
            rig.film.fixedMeter=true;
            try{
                foreach(bool close in new[]{true,false}){
                    var cutName=close?"Bank":"Oval";
                    SetAngle(close?Viewpoint.Free:Viewpoint.Trackside);
                    if(close){
                        director.PhotoDefault();director.elevation=.83f;director.zoom=1.075f;
                        director.offset=new Vector2(.24f,.172f);
                    }
                    foreach(int f in close?new[]{72,128,180,208,226,238,239,240,250,262,273}:new[]{12,28,43,55,68,80,94,107,122,139}){
                        if(close)director.azimuth=15-33*SMath.Smooth(Mathf.Clamp01(f/284f));
                        Scrub((close?OnTape(639):initial)+f/60f);
                        string key=$"{cutName}-{f:D3}";
                        yield return WaitFrames(6);
                        bool ablate=close&&(f==128||f==180||f==240||f==262);
                        foreach(string pass in ablate?
                            new[]{"Full","Off","Matte","Blank","Old","OldContact","OldFinish","Fibre","Cavity","NoKit","Again"}:
                            new[]{"Full","Off","Matte","Blank","Again"}){
                            rig.contact.nominalEnvelope=pass=="Old"||pass=="OldContact";
                            Shader.SetGlobalFloat("_NominalContact",rig.contact.nominalEnvelope?1:0);
                            Shader.SetGlobalVector("_AeroStudy",new Vector4(
                                pass=="Old"||pass=="OldFinish"?1:0,pass=="Fibre"?1:0,pass=="Cavity"?1:0,0));
                            if(ablate)foreach(var car in cars)
                                if(car.lip&&car.setup.splitter>0)car.lip.gameObject.SetActive(pass!="NoKit");
                            omit=pass=="Blank";
                            rig.passTest=pass=="Off"?"NoGrip":pass=="Matte"||omit?"Bodies":null;
                            director.Cut();
                            yield return Expose(key+"-"+pass,8);
                            float enabled=Shader.GetGlobalFloat("_GripEnabled");
                            Verify(enabled==(omit||pass=="Off"?0:1),key+" "+pass+" contact state");
                            if(pass!="Full")continue;
                            var path=Shader.GetGlobalVector("_LensPath");
                            for(int i=0;i<cars.Length;i++){
                                var car=cars[i];
                                var p=frame[i].pose;
                                float s=frame[i].station;
                                var axis=car.groundGrade;
                                var m=car.model;
                                if(close&&f==240)Debug.Log(FormattableString.Invariant($"NOSE {i} {m.file} {m.bumper:F5} {car.lipReach.y:F5} {car.setup.splitter}"));
                                void Point(string label,Vector3 world){
                                    var hit=race.road.Ground(new V2(world.x,world.z),s);
                                    float clearance=world.y-hit.h;
                                    world.y=hit.h;
                                    Vector3 v=world-p.center;
                                    float err=axis.z+axis.x*Vector3.Dot(v,p.Right)+axis.y*Vector3.Dot(v,p.Forward)-hit.h;
                                    Vector3 t=lens.WorldToScreenPoint(world);
                                    float d=Vector3.Distance(lens.transform.position,world);
                                    float range=d-Mathf.Min(d,path.x)*.925f*path.z;
                                    log.WriteLine(FormattableString.Invariant($"{cutName},{f},{reelTime:F6},{lens.fieldOfView:F4},{i},{m.file},{s:F4},{axis.x:F6},{d:F4},{range:F4},{label},{t.x:F3},{Screen.height-t.y:F3},{t.z:F3},{clearance:F6},{err:F6},{enabled}"));
                                }
                                for(int j=0;j<4;j++){
                                    var hub=car.hubs[j];
                                    Point("W"+j,hub.position-hub.up*(j<2?m.radiusF:m.radiusR));
                                }
                                Point("B",car.hull.TransformPoint(0,0,m.BumperBias));
                                for(int k=-1;k<=1;k+=2)
                                    for(int j=-1;j<=1;j++)
                                        Point((k>0?"F":"R")+(j+1),car.hull.TransformPoint(j*m.width*.446f,0,m.BumperBias+k*m.length*.493f));
                            }
                        }
                        log.Flush();
                    }
                }
            }finally{
                Camera.onPreCull-=Bare;
                rig.contact.nominalEnvelope=false;
                Shader.SetGlobalFloat("_NominalContact",0);
                Shader.SetGlobalVector("_AeroStudy",Vector4.zero);
                foreach(var car in cars)if(car.lip&&car.setup.splitter>0)car.lip.gameObject.SetActive(true);
                rig.passTest=null;rig.film.fixedMeter=captureVideo=false;
            }
            Back();yield return ReturnToClub();
        }
    }
}
