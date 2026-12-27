using System;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Supply ordinary driver inputs to the human time-trial path. Never
        // bypass the timing gates or write to a real profile from a test.
        bool assistCheck;
        Command InspectionCar(){
            if((race.ticks&3)==0)testDrive=Player.ai.Race(4*SMath.Step,Player,race.field);
            return testDrive;
        }
        float OnTape(float s){
            float a=tape.Start,b=tape.End;
            for(int k=0;k<18;k++){
                float m=(a+b)*.5f;
                if(tape.At(m,0).station>s)b=m;else a=m;
            }
            return .5f*(a+b);
        }
        IEnumerator JapanRun(){
            pilot.quality=3;rig.SetQuality(3);pilot.guide=false;
            pilot.mirror=true;pilot.speedBlur=true;
            FramePacer.Set(60);
            bool fujiRoll=suite=="fujiroll",film=suite=="eastfilm"||fujiRoll,solo=suite=="clocked";
            bool service=NewTrackCheck>=0||suite=="eastpit"||suite=="alpspit"||suite=="imolapit";
            foreach(int venue in fujiRoll?new[]{3}:NewTrackCheck>=0?new[]{NewTrackCheck}:suite=="alpspit"?new[]{7}:suite=="imolapit"?new[]{8}:new[]{2,3}){
                string code=Tracks.Code[venue];
                var sky=service?Sky.Clearing:film&&venue==3?Sky.Sunset:Sky.Day;
                pilot.plan=new WeekendPlan{course=venue,sky=sky,laps=service?4:1,
                    mode=solo?Discipline.TimeTrial:service?Discipline.Endurance:Discipline.Sprint};
                ChangeCar(5);pilot.view=0;
                pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
                testDrive=default;assistCheck=solo;
                inspectionDt=.241f;
                StartWeekend(!solo);yield return WaitPage(Page.Run);
                Verify(race.road.code==code&&frame.Length==(solo?1:8)&&pilot.car==5,code+" R35 start");
                if(!film&&!solo&&!service)yield return Expose(code+"-Grid",6);
                while(!started)yield return null;
                if(solo){
                    while(page==Page.Run&&race.time<260&&Player.completed==0)yield return null;
                    Verify(Player.completed==1&&Player.previous==Invalid.None,code+" time trial lap "+Player.last);
                    Verify(best!=null&&best.course==venue&&Record.laps==1&&Record.best>55,code+" best lap");
                    if(best!=null){
                        Verify(best.Read(best.time*.5f,out var pose)&&pose.station>800,code+" midpoint ghost");
                        while(page==Page.Run&&Player.lapTime<4.2f&&Player.completed==1)yield return null;
                        yield return Expose(code+"-Trial",4);
                    }
                    assistCheck=false;testDrive=default;
                    Change(Page.Pause);
                    yield return ReturnToClub();continue;
                }
                if(service){
                    while(!Player.InBox&&race.time<535&&page==Page.Run)yield return null;
                    Verify(Player.InBox,code+" entered its garage");
                    float t=race.time-Player.boxTime;
                    while(Player.Guided&&race.time<t+95&&page==Page.Run)yield return null;
                    Verify(Player.stops==1&&!Player.Guided,code+" served and released");
                    Change(Page.Pause);StartReplay();hidden=true;
                    playAngle=5;
                    if(NewTrackCheck>=0){
                        foreach(int target in new[]{-135,0,118,214,314,352,388,420,455,522,649,729,841}){
                            float a=t-43,b=Mathf.Min(tape.End,t+89);
                            for(int k=0;k<19;k++){
                                float middle=(a+b)*.5f;
                                if(tape.At(middle,0).station<race.road.length+target)a=middle;else b=middle;
                            }
                            playAngle=0;Scrub((a+b)*.5f);
                            yield return Expose(code+"-Pit-"+target,6);
                            if(venue==9&&target>=352&&target<=455){
                                var body=frame[0].pose.center;
                                var eye=rig.camera.transform.position;
                                Verify(frame[0].serviceLane&&eye.y-body.y>.36f&&eye.y-body.y<3.73f,
                                    "T1 chase lens in tunnel "+target);
                            }
                        }
                        playAngle=5;
                    }
                    foreach(float step in new[]{-8.1f,-3.8f,1.88f,3.2f,5.26f,11.2f,18f,26f}){
                        Scrub(t+step);
                        yield return Expose(code+"-Service-"+Mathf.RoundToInt(step*10),6);
                    }
                    Verify(tape.At(t+2,0).serviceLane&&tape.At(t+2,0).pit>1,code+" replay retained service phase");
                    Back();yield return ReturnToClub();continue;
                }
                if(!film){
                    while(Machine.s<503&&race.time<45)yield return null;
                    yield return Expose(code+"-Race",4);
                    pilot.view=3;
                    yield return Expose(code+"-Cockpit",6);
                    pilot.view=0;
                }
                while(page==Page.Run&&race.time<220)yield return null;
                Verify(Player.done&&Player.completed==1,code+" crossed the timing line");
                yield return WaitPage(Page.Finish);
                for(int j=0;j<480&&!race.Classified;j++)yield return null;
                Verify(race.Classified&&Player.contacts==0&&Player.resets==0,code+" classification");
                if(!film)yield return Expose(code+"-Finish",6);
                StartReplay();hidden=true;
                if(film){
                    foreach(var clip in fujiRoll?new[]{(472,3,180),(1540,5,180),(3501,0,180)}:venue==2?
                          new[]{(2463,0,211),(2451,5,187),(4821,3,162),(-210,5,272),(-213,0,264)}:
                          new[]{(302,5,223),(472,3,204),(1540,5,206),(3501,0,298),(-345,5,276)}){
                        float t=OnTape(clip.Item1<0?race.road.length+clip.Item1:clip.Item1);
                        int n=Mathf.Min(clip.Item3,(int)((tape.End-t-.1f)*60));
                        Verify(n>=100,code+" clip length "+n);
                        yield return Take(code+"-"+clip.Item1+"-"+clip.Item2,clip.Item2,t,n);
                    }
                }else{
                    int[] values=venue==2?
                        new[]{276,399,603,763,1054,1491,1947,2290,2467,2519,2534,2549,2650,2951,3666,3967,4490,4890,4915,5081,5389,5488,5592,5633,5760}:
                        new[]{276,574,711,872,1150,1479,1722,1873,2131,2420,2684,2895,3166,3465,3592,3720,3933,4278,4491,4541};
                    foreach(int view in new[]{0,5}){
                        playAngle=view;
                        foreach(int station in values){
                            Scrub(OnTape(station));
                            yield return Expose(code+"-"+view+"-"+station,6);
                            Verify(Mathf.Abs(frame[0].station-station)<.43f,code+" station "+station);
                        }
                    }
                    Scrub(OnTape(venue==2?2534:3592));playAngle=5;
                    yield return WaitFrames(4);
                    Vector3 position=rig.camera.transform.position;
                    SelectSubject(1);yield return WaitFrames(4);
                    SelectSubject(-1);yield return WaitFrames(4);
                    Verify((rig.camera.transform.position-position).sqrMagnitude<.0001f,code+" same camera after switching drivers");
                    play=true;rate=-1;
                    yield return WaitFrames(13);
                    play=false;rate=1;
                    yield return Expose(code+"-Reverse",4);
                }
                Back();yield return ReturnToClub();
            }
        }
        IEnumerator LaunchCheck(){
            pilot.quality=3;rig.SetQuality(3);rig.film.fixedMeter=true;
            pilot.guide=false;pilot.mirror=false;
            FramePacer.Set(-1);
            foreach(int venue in new[]{2,3,0,1}){
                string code=Tracks.Code[venue];
                pilot.plan=new WeekendPlan{course=venue,sky=Sky.Day,laps=2};
                ChangeCar(5);pilot.view=0;
                StartWeekend(true);yield return WaitPage(Page.Run);
                inspectionDt=.147f;
                while(!started||race.time<22)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;playAngle=5;
                Verify(cars.Length==8&&pilot.car==5,code+" R35 launch");
                if(suite=="launchfilm"){
                    yield return Take(code+"-Start",5,.32f,734);
                }else{
                    foreach(int t in new[]{1,16,32,42,48,55,63,71,78,87,98,113,124,145}){
                        Scrub(t*.1f);
                        yield return Expose(code+"-"+t,4);
                    }
                    Scrub(3.2f);yield return WaitFrames(5);
                    Vector3 position=rig.camera.transform.position;
                    SelectSubject(1);yield return WaitFrames(4);
                    SelectSubject(-1);yield return WaitFrames(5);
                    Verify((rig.camera.transform.position-position).sqrMagnitude<.0001f,code+" consistent launch camera");
                }
                Back();yield return ReturnToClub();
            }
        }
        // Repeat the identical telemetry segment through the same lens.
        // This isolates renderer costs from differences in distance, game
        // clock, presentation pacing and the order of camera cuts.
        IEnumerator JapanCost(){
            bool night=suite=="lightcost";
            bool isolate=suite=="isolate",sweep=isolate||suite=="segment"||night;
            pilot.quality=3;rig.SetQuality(3);rig.film.fixedMeter=true;
            pilot.mirror=true;pilot.guide=true;
            FramePacer.Set(-1);
            foreach(int venue in new[]{2,3}){
                pilot.plan=new WeekendPlan{course=venue,sky=night?Sky.Storm:Sky.Day,laps=2,period=night?DayPart.Night:DayPart.Noon};
                ChangeCar(5);pilot.view=0;
                StartWeekend(true);yield return WaitPage(Page.Run);
                inspectionDt=.147f;
                while(!started||race.time<30)yield return null;
                Change(Page.Pause);StartReplay();
                Verify(cars.Length==8&&pilot.car==5,"Grid from a long lens");
                var scene=stage.root.GetComponentsInChildren<MeshRenderer>();
                float contact=rig.film.contact;
                foreach(var mode in night?
                    new[]{"First","Lamps","Cast","Masts","Floor","Probe","Film","Trace","Road","Bodies","MSAA","Last"}:isolate?
                    new[]{"First","Shadow","Pack","Fleet","Bodies","Grass","Walls","Road","Lamps","Last"}:sweep?
                    new[]{"First","Trace","Probe","Hills","Trees","Film","Focus","Contact","Motion","MSAA","Last"}:
                    new[]{"First","Last"}){
                    rig.probeTest=mode=="Probe"?3:0;
                    rig.tracing=mode!="Trace";
                    rig.passTest=mode;
                    rig.lightTest=mode=="Lamps";
                    rig.film.processing=mode!="Film";
                    rig.film.contact=mode=="Contact"?0:contact;
                    rig.film.defocusTest=mode=="Focus";
                    pilot.speedBlur=mode!="Motion";
                    rig.camera.allowMSAA=mode!="MSAA";
                    foreach(var r in scene){
                        string shader=r.sharedMaterial.shader.name;
                        r.enabled=!(mode=="Hills"&&shader=="SimGT/Distant ranges"||
                            mode=="Trees"&&(r.name.Contains("Bark")||shader=="SimGT/Cutouts"));
                    }
                    captureVideo=true;inspectionDt=1/60f;
                    Scrub(night?1.19f:sweep?5.14f:1.28f);playAngle=5;rate=1;hidden=false;
                    yield return WaitFrames(8);
                    play=true;
                    yield return TestInterval(Tracks.Code[venue]+"-"+(night?"Lamp-":"")+mode,night?172:sweep?159:471);
                    play=false;captureVideo=false;
                }
                rig.passTest=null;
                Back();yield return ReturnToClub();
                if(isolate||night)yield break;
            }
        }
        IEnumerator JapanRates(){
            pilot.quality=3;rig.SetQuality(3);
            pilot.mirror=true;pilot.guide=true;
            bool lap=suite=="eastlap";
            bool free=suite=="eastfree",severe=suite=="wet60"||suite=="alpswet60"||suite=="imolawet60";
            FramePacer.Set(free?-1:60);
            foreach(int venue in suite.StartsWith("alps")?new[]{7}:suite.StartsWith("imola")?new[]{8}:suite=="euro60"?new[]{4,5,6}:new[]{2,3}){
                foreach(var sky in severe?new[]{Sky.Storm,Sky.Dynamic}:new[]{Sky.Day,Sky.Rain}){
                    string name=Tracks.Code[venue]+"-"+sky;
                    pilot.plan=new WeekendPlan{course=venue,sky=sky,period=severe?(sky==Sky.Storm?DayPart.Night:DayPart.Morning):DayPart.Noon,laps=lap?1:2};
                    ChangeCar(5);pilot.view=0;
                    StartWeekend(true);yield return WaitPage(Page.Run);
                    float enter=sky==Sky.Dynamic?41f:0;
                    inspectionDt=enter>0?.33f:.117f;while(!started||race.time<enter)yield return null;
                    inspectionDt=0;
                    Verify(frame.Length==8&&rig.quality==3&&pilot.car==5,name+" eight cars");
                    if(lap){
                        yield return TestInterval(name+"-lap",20000,true);
                        yield return WaitPage(Page.Finish);
                        Verify(Player.done,name+" finished");
                    }else{
                        yield return TestInterval(name+"-chase",508);
                        pilot.view=3;director.Cut();
                        yield return TestInterval(name+"-cabin",432);
                        Change(Page.Pause);
                    }
                    StartReplay();
                    Scrub(enter+1.14f);playAngle=5;play=true;
                    yield return TestInterval(name+"-TV",lap?18000:410,lap);
                    Back();yield return ReturnToClub();
                }
            }
        }
    }
}
