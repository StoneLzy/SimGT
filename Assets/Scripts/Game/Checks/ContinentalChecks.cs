using UnityEngine;
using System.Collections;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        int NewTrackCheck{
            get{
                for(int id=9;id<Tracks.Count;id++){
                    var name=Tracks.Code[id].ToLowerInvariant();
                    if(suite==name||suite==name+"pit"||suite==name+"night"||suite==name+"rain"||suite==name+"dusk")return id;
                }
                return -1;
            }
        }
        // Inspect the linear buffer before the roughness mip chain and
        // tonemapper can turn a single invalid value into a black stain.
        void CheckRoadMirror(string label){
            var surface=Shader.GetGlobalTexture("_FloorMirror") as RenderTexture;
            if(!surface){Verify(false,label+" missing planar reflection");return;}
            RenderTexture prior=RenderTexture.active;
            var raw=new Texture2D(surface.width,surface.height,TextureFormat.RGBAFloat,false,true);
            try{
                RenderTexture.active=surface;
                raw.ReadPixels(new Rect(0,0,surface.width,surface.height),0,0,false);
                var pixels=raw.GetRawTextureData<Color>();int bad=0;
                for(int i=0;i<pixels.Length;i++){
                    Color c=pixels[i];
                    if(!float.IsFinite(c.r+c.g+c.b))bad++;
                }
                Verify(bad==0,label+" mirror invalid pixels "+bad+"/"+pixels.Length);
            }finally{RenderTexture.active=prior;Destroy(raw);}
        }
        IEnumerator Continental(){
            pilot.quality=3;rig.SetQuality(3);pilot.guide=false;pilot.mirror=false;
            FramePacer.Set(60);
            bool clock=suite=="cycling";
            if(!clock&&NewTrackCheck<0){
                var migrated=JsonUtility.FromJson<Pilot>("{\"version\":7,\"rainMist\":0}");
                migrated.Validate();
                Verify(migrated.rainMist==2,"previous profile uses standard visibility");
                OpenSettings();optionTab=1;
                yield return Expose("Visibility-Options",36);
                Back();
            }
            foreach(int venue in NewTrackCheck>=0?new[]{NewTrackCheck}:clock?new[]{5}:suite=="alps"?new[]{7}:suite=="ridges"?new[]{7,6}:suite=="imola"?new[]{8}:new[]{4,5,6,7,8}){
                string code=Tracks.Code[venue];
                ChangeCar(5);pilot.view=0;
                pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
                pilot.plan=new WeekendPlan{course=venue,laps=clock?9:1,grid=8,
                    sky=NewTrackCheck>=0?(suite.EndsWith("rain")?Sky.Storm:Sky.Day):clock?Sky.Day:venue==4?Sky.Cloudy:venue==8?Sky.Showers:venue>=6?Sky.Dynamic:Sky.Day,
                    period=suite.EndsWith("night")?DayPart.Night:suite.EndsWith("dusk")?DayPart.Dusk:clock?DayPart.Cycle:venue==5?DayPart.Morning:DayPart.Noon};
                Change(Page.Races,1);
                yield return Expose(clock?"Time-Plan":code+"-Plan",39);
                StartWeekend(true);
                yield return WaitPage(Page.Run);
                Verify(race.road.code==code&&frame.Length==8&&pilot.car==5,"grid "+code);
                if(clock){
                    foreach(int t in new[]{4,28,53,109,201,365,385,407,444,572,683,724}){
                        inspectionDt=.64f;
                        while(page==Page.Run&&race.time<t)yield return null;
                        Verify(page==Page.Run,"still racing "+t);
                        if(page!=Page.Run)break;
                        inspectionDt=1f/60;
                        yield return Expose("Time-"+t,7);
                        Verify(Player.lowBeam==Weather.AutomaticLights(race.sky,race.period,race.time),"automatic lights "+t);
                        Verify(Mathf.Abs(rig.climate.localHour-Weather.LocalHour(race.period,race.time))<.01f,"clock "+t);
                    }
                    if(page==Page.Run)Change(Page.Pause);
                    StartReplay();hidden=true;playAngle=5;
                    foreach(int t in new[]{415,652,707}){
                        if(t<tape.Start||t>tape.End)continue;
                        Scrub(t);
                        yield return Expose("Time-Replay-"+t,7);
                        Verify(Mathf.Abs(rig.climate.localHour-Weather.LocalHour(race.period,t))<.01f,"replay clock "+t);
                    }
                }else{
                    inspectionDt=.22f;
                    while(!started)yield return null;
                    yield return Expose(code+"-Grid",5);
                    while(race.time<13)yield return null;
                    pilot.view=3;yield return Expose(code+"-Cabin",5);pilot.view=0;
                    inspectionDt=.4f;
                    while(page==Page.Run&&race.time<305)yield return null;
                    Verify(Player.done&&Player.completed==1,"timing line "+code);
                    if(page==Page.Run)Change(Page.Pause);
                    else yield return WaitPage(Page.Finish);
                    StartReplay();hidden=true;
                    var stations=venue==4?new[]{175,646,1018,1575,2232,3341,3775}:
                        venue==5?new[]{394,746,1450,2148,3580,4521,5672}:
                        venue==7?new[]{201,419,553,1104,1383,1399,1418,1531,2164,2672,3097,3420,3745,3976,4259}:
                        // IM starts 218 m past the control line. Sample the recorded grid and both sides of its first handoff.
                        venue==8?new[]{205,222,428,451,679,831,1309,1678,2311,2715,2835,3078,3344,3885,4121,4520,4831}:
                        venue==9?new[]{117,302,378,467,729,1097,1391,1522,1920,2570,2802,3115,3610,3869,4074,4275,4436,4507,4550,4625,4999,5188}:
                        venue==10?new[]{96,301,411,565,656,788,902,974,1279,1460,1704,1920,2116,2488,2846,3143,3447,3832,4029,4108,4274,4473,4575,4804,4940,5118,5314,5481,5652,5823,6201,6581}:
                        venue==11?new[]{112,209,382,494,606,806,977,1106,1336,1577,1837,1902,2041,2210,2530,2786,2988,3122,3230,3342,3491,3800,3980,4242,4388}:
                        venue==12?new[]{55,253,450,612,751,974,1132,1292,1479,1667,1849,2101,2312,2497,2646,2750,2913,3188,3351,3572,3767,3967}:
                        new[]{275,791,972,1389,1865,2118,2318,2630,3975,5432,6560,6820};
                    foreach(int angle in new[]{0,5}){
                        playAngle=angle;
                        foreach(int station in stations){
                            Scrub(OnTape(station));
                            yield return Expose(code+"-"+angle+"-"+station,5);
                            Verify(Mathf.Abs(frame[0].station-station)<.52f,"replay "+code+" "+station);
                            if(angle==0&&suite.EndsWith("rain")&&(station==4473||station==5314||station==977||station==974||station==4436))CheckRoadMirror(code+" "+station);
                            if(venue==10&&station==4804){
                                var sample=frame[0].pose;
                                Verify(sample.recordedLamps&&sample.lampTravel>.95f,"park tunnel automatic low beams");
                                if(suite.EndsWith("rain"))Verify(sample.film.sqrMagnitude<.01f,"dry running surface under the park");
                            }
                            if(venue==10&&station==5314&&suite=="tk")Verify(frame[0].pose.lampTravel<.05f,"return to daylight");
                        }
                    }
                }
                Back();yield return ReturnToClub();
            }
        }
    }
}
