using System;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator RecordDrive(string label,float t,float duration,Viewpoint view,bool movie){
            subject=0;SetAngle(view);hidden=true;rate=1;play=false;
            Scrub(t);
            inspectionDt=0;yield return WaitFrames(6);
            Verify(t>=tape.Start&&t+duration<tape.End,label+" fits recorded run");
            if(movie){
                yield return Take(label,(int)view,t,(int)(60*duration));
                yield break;
            }
            play=true;mixCapture.Begin(duration);
            float cover=0,diffuse=0,left=0,right=0,pick=0;
            float until=Time.realtimeSinceStartup+duration+7;
            while(Time.realtimeSinceStartup<until&&!mixCapture.Done){
                yield return null;
                var f=sound.motor.room;
                cover=Mathf.Max(cover,f.enclosure);
                diffuse=Mathf.Max(diffuse,f.diffuse);
                left=Mathf.Max(left,f.leftSend);right=Mathf.Max(right,f.rightSend);
                pick=Mathf.Max(pick,sound.motor.pickup);
            }
            Verify(mixCapture.Done&&mixCapture.Finish(inspectionOutput,label),"audio listener "+label);
            Debug.Log($"SOUND {label} {t:F2} to {reelTime:F2}, cover {cover:F2} diffuse {diffuse:F2} sides {left:F2} {right:F2} pickup {pick:F2}");
            if(label.StartsWith("Bore",StringComparison.Ordinal))Verify(cover>.95f&&left+right>.23f,"reverb at tunnel");
            if(label=="CockpitRain")Verify(sound.motor.wiper>.8f&&sound.motor.cockpit>0,"wet windshield and motor");
            play=false;yield return WaitFrames(8);
            Verify(sound.motor.level==0,"muted on replay pause");
        }
        IEnumerator SoundChecks(bool movie)
        {
            FramePacer.Set(60);
            pilot.quality=3;rig.SetQuality(3);pilot.mirror=false;pilot.guide=false;
            foreach(int venue in new[]{10,3,4,0}){
                pilot.plan=new WeekendPlan{laps=2,course=venue,mode=venue==4?Discipline.TimeTrial:Discipline.Sprint,level=3,
                    sky=venue==3?Sky.Storm:Sky.Day,period=venue==10?DayPart.Night:DayPart.Noon};
                ChangeCar(2);pilot.garage[pilot.SlotIndex]=Setup.Factory(2);
                pilot.view=0;inspectionDt=.236f;
                assistCheck=venue==4;testDrive=default;
                StartWeekend(!assistCheck);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started)yield return null;
                float until=venue==10?5560:venue==4?2320:700;
                while(page==Page.Run&&Player.car.s<until&&race.time<228)yield return null;
                Verify(Player.car.s>=until,"complete audio run "+venue);
                if(page!=Page.Run)yield break;
                Change(Page.Pause);StartReplay();hidden=true;play=false;
                if(venue==10){
                    float t=OnTape(Road.ParkEntry),end=OnTape(Road.ParkExit);
                    yield return RecordDrive("BoreEntry",t-2.4f,6.5f,Viewpoint.Chase,movie);
                    yield return RecordDrive("BoreExit",end-3.8f,6,Viewpoint.Cockpit,movie);
                    if(!movie)yield return RecordDrive("BoreSide",t+1,6,Viewpoint.Trackside,false);
                }else if(venue==3){
                    yield return RecordDrive("CockpitRain",1.82f,6,Viewpoint.Cockpit,movie);
                    if(!movie)yield return RecordDrive("ChaseRain",1.82f,6,Viewpoint.Chase,false);
                }else if(venue==4){
                    int bestFrame=0;float weight=0;
                    for(int i=4*Replay.frames;i<tape.written-5*Replay.frames;i++){
                        float point=tape.samples[i*tape.cars].station;
                        if(point<1970||point>2080)continue;
                        var tyre=tape.samples[i*tape.cars].pose.contactSound;
                        float w=ContactSound.Part(tyre.surface,0);
                        if(w>weight){weight=w;bestFrame=i;}
                    }
                    Debug.Log("SOUND max kerb "+weight+" at "+bestFrame/(float)Replay.frames);
                    Verify(weight>.08f,"loaded tyre on the kerb");
                    float start=Mathf.Max(2,bestFrame/(float)Replay.frames-2.47f);
                    yield return RecordDrive("Kerb",start,5.5f,Viewpoint.Near,movie);
                }else{
                    yield return RecordDrive("Pass",2.6f,5,Viewpoint.Trackside,movie);
                }
                assistCheck=false;testDrive=default;Back();yield return ReturnToClub();
            }
        }
    }
}
