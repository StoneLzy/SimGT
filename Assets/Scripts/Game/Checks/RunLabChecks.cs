using System;
using System.IO;
using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator RunLab(){
            pilot.quality=3;rig.SetQuality(3);pilot.guide=false;
            pilot.mirror=true;pilot.speedBlur=true;FramePacer.Set(60);
            ChangeCar(5);pilot.view=0;
            pilot.garage[pilot.SlotIndex]=Setup.Factory(5);Refresh();
            bool lab=suite=="worklab",kerb=suite=="kerbfilm"||suite=="kerbshots";
            if(lab){
                yield return Expose("Points-Home",52);
                Change(Page.Garage,6);yield return Expose("Points-Garage",40);
                Change(Page.Parts);ChangePart(1);
                float last=0;
                foreach(int id in Compound.Order){
                    Tune.tyre=id;Refresh();
                    Verify(spec.PP!=last&&spec.PP>0,"tyre "+Compound.All[id].code+" PP "+spec.PP.ToString("F2"));
                    last=spec.PP;
                    yield return Expose("Compound-"+Compound.All[id].code,id==5?44:14);
                }
                ChangePart(0);Tune.Preset(2);Refresh();
                yield return Expose("Points-Preset",36);
                CloseWorkshop();
                Change(Page.Races,1);yield return Expose("Points-Race",36);
                int peaks=0;
                for(int j=0;j<60;j++)if(SectorFlash(j/60f)>.5f&&SectorFlash((j-1)/60f)<=.5f)peaks++;
                Verify(peaks==2,"two distinct sector flashes at 60 Hz");
            }
            pilot.plan=new WeekendPlan{course=kerb?6:0,mode=Discipline.TimeTrial,sky=Sky.Day,period=DayPart.Morning};
            testDrive=default;assistCheck=true;inspectionDt=.24f;
            StartWeekend(false);yield return WaitPage(Page.Run);
            if(kerb){yield return KerbReel();}
            else{
                string folder=Path.Combine(inspectionOutput,"Sector");int frameIndex=0;
                if(!lab)Directory.CreateDirectory(folder);
                var wait=new WaitForEndOfFrame();
                int events=0;
                for(int lap=0;lap<2;lap++){
                    for(int i=1;i<=3;i++){
                        float gate=lap*race.road.length+(i==1?race.road.sector1:i==2?race.road.sector2:race.road.length);
                        inspectionDt=.28f;
                        while(page==Page.Run&&Machine.s<gate-48&&race.time<210)yield return null;
                        if(race.time>=210||page!=Page.Run)break;
                        bool record=!lab&&(lap==0&&i==1||lap==1&&i!=1);
                        pilot.view=lap==1&&i==2?3:0;
                        inspectionDt=1/60f;
                        while(Machine.s<gate-Mathf.Max(8,Machine.GroundSpeed*.48f)&&race.time<210)yield return null;
                        int post=-1;
                        for(int j=0;j<280;j++){
                            yield return null;yield return wait;
                            if(record){
                                var image=ScreenCapture.CaptureScreenshotAsTexture();
                                File.WriteAllBytes(Path.Combine(folder,(frameIndex++).ToString("D5")+".jpg"),image.EncodeToJPG(94));
                                VFX.Drop(image);
                            }
                            if(post<0&&Machine.s>=gate){
                                Verify(Player.lastSector==i&&Player.lastSplit>0&&race.time-Player.lastSplitAt<.020f,"sector "+i+" lap "+lap+" "+Clock(Player.lastSplit));
                                if(i==3&&best!=null)Verify(best.Read(0,out Motion zero)&&zero.station==0&&Mathf.Abs(best.Delta(0,0))<.001f,"ghost frame zero");
                                if(i==3)Verify(Mathf.Abs(Player.last-Player.split1-Player.split2-Player.lastSplit)<.001f,"sectors sum to lap");
                                if(lap==1)Verify(Player.priorSplit>0,"reference held through sector "+i);
                                events++;post=0;
                            }
                            if(post>=0&&++post>(record?214:6))break;
                        }
                        if(lab)yield return Expose("Gate-"+lap+"-"+i,13);
                    }
                }
                Verify(events==6&&Player.completed==2&&Player.best>0,"six gate crossings with ghost lap");
            }
            assistCheck=false;testDrive=default;
            if(page==Page.Run)Change(Page.Pause);
            yield return ReturnToClub();
        }
        bool showTravel;
        float labRate;
        void TravelTrace(){
            var motion=frame[0];var pose=motion.pose;
            float grade=race.road.At(motion.station).grade*100;
            const float x=64,y=64;
            Panel(x,y,373,264,7,Shade(.808f));
            Box(x,y+8,3,36,ice);
            Letter("SPA  /  R35",x+23,y+8,200,35,19,frost);
            Letter(labRate.ToString("0.00")+" x",x+252,y+8,100,35,18,honey,Align.R);
            Box(x+23,y+48,327,1,Snow(.25f));
            Word("纵坡",x+22,y+62,17,mistGrey);
            Digits(grade.ToString("+0.0;-0.0;0.0")+"%",x+58,y+51,105,46,23,grade>=0?mint:honey);
            Digits((pose.speed*3.6f).ToString("F0"),x+190,y+51,100,46,23,frost);
            Letter("km/h",x+301,y+52,58,46,16,pearl);
            Word("悬挂行程",x+22,y+99,17,mistGrey);
            Word("回弹   /   压缩   mm",x+155,y+99,16,cloud,195,Align.R);
            for(int j=0;j<4;j++){
                float ty=y+128+30*j,val=pose.travel[j]*1000,bar=Mathf.Clamp(val,-83,83)*1.19f;
                Letter(j==0?"FL":j==1?"FR":j==2?"RL":"RR",x+23,ty,60,30,17,frost);
                Box(x+63,ty+13,210,5,Snow(.177f));
                Box(x+168,ty+6,1,19,Snow(.72f));
                Box(x+168+Mathf.Min(0,bar),ty+12,Mathf.Abs(bar),7,val>=0?honey:ice);
                Digits(val.ToString("+0;-0;0"),x+282,ty,66,30,17,frost);
            }
        }
        IEnumerator KerbReel(){
            while(page==Page.Run&&Machine.s<1550&&race.time<85)yield return null;
            Verify(Machine.s>=1550&&Player.invalid==Invalid.None,"Spa drive through Eau Rouge and Raidillon");
            Change(Page.Pause);StartReplay();hidden=true;showTravel=true;
            var folder=Path.Combine(inspectionOutput,"Travel");Directory.CreateDirectory(folder);
            int count=0;bool film=suite=="kerbfilm";
            var wait=new WaitForEndOfFrame();
            float peak=0,drop=0,kerb=0;
            for(float t=OnTape(940);t<OnTape(1350);t+=1f/40){
                var r=tape.At(t,0);
                for(int j=0;j<4;j++){
                    peak=Mathf.Max(peak,r.pose.travel[j]);drop=Mathf.Min(drop,r.pose.travel[j]);
                }
                kerb=Mathf.Max(kerb,r.pose.kerbAudio);
            }
            Verify(peak>.05f&&drop<-.022f&&kerb>.02f,$"recorded travel {peak*1000:F1} / {drop*1000:F1} mm over kerb {kerb:F3}");
            for(int segment=0;segment<3;segment++){
                director.PhotoDefault();
                labRate=segment==1?.30f:1;
                float begin=OnTape(segment==0?943:segment==1?1134:1178);
                int length=segment==0?288:segment==1?236:226;
                SetAngle(segment==1?Viewpoint.Free:segment==2?Viewpoint.Cockpit:Viewpoint.Chase);
                director.azimuth=110;director.elevation=5;director.zoom=.838f;
                director.offset=new Vector2(-.094f,-.194f);
                Scrub(begin);yield return WaitFrames(13);
                for(int j=0;j<length;j++){
                    if(!film&&j%34!=0)continue;
                    reelTime=begin+j*labRate/60;
                    if(film){
                        yield return null;yield return wait;
                        var img=ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(folder,(count++).ToString("D5")+".jpg"),img.EncodeToJPG(94));
                        VFX.Drop(img);
                    }else yield return Expose("Suspension-"+segment+"-"+j,4);
                }
            }
            showTravel=false;Back();
        }
    }
}

