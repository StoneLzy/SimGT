using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // These controls are only reachable from -simCheck with a fresh profile.
        // No window, listener or sound outside the game is recorded.
        bool recordingReel;
        bool Scouting=>suite=="reelscout"||suite=="reel-clubscout";
        const float PrintStep=1f/60;
        // Optional QA-only cuts.txt in the output directory. Lines select a
        // fixed group/label, with optional start adjustment (seconds), frame
        // count, lens, yaw, pitch, zoom and arc. Never take a filename from it.
        readonly Dictionary<string,string[]> reelCuts=new Dictionary<string,string[]>();
        readonly HashSet<string> reelGroups=new HashSet<string>();
        string reelGroup;
        bool ReelSelection(){
            string path=Path.Combine(inspectionOutput,"cuts.txt");
            if(!File.Exists(path))return true;
            int index=0;
            foreach(string row in File.ReadLines(path)){
                index++;
                var words=row.Split('#')[0].Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
                if(words.Length==0)continue;
                string key=words[0];
                int end=key.IndexOf('/');
                if(end<=0||words.Length>8||reelCuts.ContainsKey(key)){
                    Verify(false,"Invalid shot in cuts.txt line "+index);return false;
                }
                reelGroups.Add(key.Substring(0,end));reelCuts.Add(key,words);
            }
            if(reelGroups.Count!=0)return true;
            Verify(false,"Empty cuts.txt");return false;
        }
        static float ReelNumber(string[] words,int i,float fallback,float min,float max){
            if(words.Length<=i||words[i]=="-")return fallback;
            return float.TryParse(words[i],NumberStyles.Float,CultureInfo.InvariantCulture,out float value)
                &&value>=min&&value<=max?value:float.NaN;
        }
        void OpenReelSound(){
            sound.FilmPrint(true);
            sound.Balance(pilot.audio,false);
            mixCapture.FilmStart();
        }
        IEnumerator ReelShot(string label,Viewpoint lens,float start,int n,
            float yaw=0,float pitch=0,float zoom=1,float arc=0,bool live=false)
        {
            if(reelGroups.Count!=0){
                string id=reelGroup+"/"+label;
                if(!reelCuts.TryGetValue(id,out var edit))yield break;
                reelCuts.Remove(id);
                start+=ReelNumber(edit,1,0,-120,120);
                float frames=ReelNumber(edit,2,n,36,1200);
                yaw=ReelNumber(edit,4,yaw,-360,360);
                pitch=ReelNumber(edit,5,pitch,-6,72);
                zoom=ReelNumber(edit,6,zoom,.8f,4);
                arc=ReelNumber(edit,7,arc,-180,180);
                if(!float.IsFinite(start+frames+yaw+pitch+zoom+arc)||frames!=Mathf.Floor(frames)
                   ||edit.Length>3&&edit[3]!="-"&&(!Enum.TryParse(edit[3],out lens)||!Enum.IsDefined(typeof(Viewpoint),lens))
                   ||live&&(start!=0||edit.Length>3||frames>318)){
                    Verify(false,"Invalid settings for "+id);yield break;
                }
                n=(int)frames;
            }
            recordingReel=true;
            int lead=0;
            if(!live){
                inspectionDt=PrintStep;subject=0;captureVideo=true;rate=1;hidden=true;
                SetAngle(lens);
                if(lens==Viewpoint.Free){
                    director.PhotoDefault();director.azimuth=yaw;director.elevation=pitch;director.zoom=zoom;
                    director.offset=new Vector2(yaw<0?-.24f:.24f,.172f);
                }
                Verify(start>=tape.Start&&start+n*PrintStep<tape.End,label+" on replay");
                lead=Mathf.Clamp(Mathf.FloorToInt((start-tape.Start)*60),0,22);
                Scrub(start-lead*PrintStep);
                yield return WaitFrames(7);
                OpenReelSound();play=true;
            }
            var ready=new WaitForEndOfFrame();
            string folder=Path.Combine(inspectionOutput,label);
            Directory.CreateDirectory(folder);
            int count=0,printed=0,missed=0;
            float last=0;
            Debug.Log($"REEL {label} {Chassis} {lens} {start:F3} {n} {Screen.width}x{Screen.height}");
            using(var log=new StreamWriter(Path.Combine(inspectionOutput,label+".csv"))){
                log.WriteLine("frame,seconds,station,speed,rpm,gear,throttle,kerb,service,cut,angle,x,y,z,motor,peakCue");
                for(int i=-lead;i<n;i++){
                    // Scouts have a short continuous audio sample followed by
                    // sparse, independently settled keyframes. Never use them in an edit.
                    bool still=Scouting&&!live&&i>=24;
                    if(still){
                        if(i%(n/6)!=0&&i!=n-1)continue;
                        Scrub(start+(i-4)*PrintStep);play=true;
                    }
                    if(arc!=0)director.azimuth=yaw+arc*SMath.Smooth(Mathf.Clamp01((i+1f)/n));
                    if(still)yield return WaitFrames(4);
                    yield return null;
                    yield return ready;
                    if(i==0)mixCapture.FilmStart(); // Trim pre-roll without a DSP or lens reset.
                    if(!still)mixCapture.Print(sound.motor);
                    if(i<0)continue;
                    if(!still)printed++;
                    float clock=live?(started?race.time:-countdown):reelTime;
                    if(i!=0&&!still&&Mathf.Abs(clock-last-PrintStep)>(live?.011f:.0001f))missed++;
                    last=clock;
                    if(live)testDrive=FilmTrigger((i+1)*PrintStep,0);
                    if(Scouting&&!still&&i%23!=0&&i!=n-1)continue;
                    var p=frame[0].pose;
                    var eye=rig.camera.transform.position;
                    log.WriteLine(FormattableString.Invariant($"{i},{clock:F6},{frame[0].station:F3},{p.speed:F3},{p.rpm:F1},{p.gear},{p.throttle:F3},{ContactSound.Part(p.contactSound.surface,0):F3},{frame[0].pit:F3},{(director.CutThisFrame?1:0)},{rig.camera.fieldOfView:F3},{eye.x:F3},{eye.y:F3},{eye.z:F3},{sound.motor.rpm:F1},{sound.motor.beepId}"));
                    var image=ScreenCapture.CaptureScreenshotAsTexture();
                    try{
                        File.WriteAllBytes(Path.Combine(folder,i.ToString("D5")+".jpg"),image.EncodeToJPG(98));
                    }finally{VFX.Drop(image);}
                    count++;
                }
            }
            play=false;captureVideo=false;recordingReel=false;sound.FilmPrint(false);
            bool valid=mixCapture.Finish(inspectionOutput,label);
            Verify(valid&&mixCapture.Count==printed*1600,label+" frame-locked isolated stereo mix");
            Verify(missed==0&&(Scouting||count==n),$"{label} {count}/{n} frames, {missed} discontinuities");
            File.WriteAllText(Path.Combine(inspectionOutput,label+".done"),count.ToString());
            yield return null;
        }

        IEnumerator ShowreelChecks(){
            if(!ReelSelection())yield break;
            mixCapture=rig.camera.gameObject.AddComponent<MixCapture>();
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.ghost=false;pilot.speedBlur=true;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            pilot.audio.music=0;
            Verify(Scouting||Screen.width==1920&&Screen.height==1080,"1080p master");
            bool any=false;
            try{
                if(suite=="reel-club"||suite=="reel-clubscout"||suite=="reel-exhibit"){
                    if(suite=="reel-exhibit")yield return ClubExhibit();
                    else yield return ClubRoadPrints();
                    yield break;
                }
                foreach(var seq in new[]{
                    ("grid",2,"R35",0,Sky.Day,DayPart.Morning,0),
                    ("pass",0,"FordGT",0,Sky.Day,DayPart.Morning,18),
                    ("spa",6,"R34",3,Sky.Day,DayPart.Noon,32),
                    ("kerb",4,"R34",0,Sky.Day,DayPart.Noon,-2320),
                    ("imola",8,"GT1",5,Sky.Day,DayPart.Dusk,65),
                    ("daytona",12,"LeMans",0,Sky.Day,DayPart.Dusk,-1740),
                    ("fuji",3,"NSX",0,Sky.Day,DayPart.Dusk,-1960),
                    ("storm",3,"R35",7,Sky.Storm,DayPart.Morning,16),
                    ("pits",9,"LMS",0,Sky.Rain,DayPart.Night,0),
                    ("rain",10,"R35",7,Sky.Storm,DayPart.Night,21),
                    ("city",10,"R34",3,Sky.Day,DayPart.Night,-5560)
                }){
                    var (group,venue,file,paint,sky,period,until)=seq;
                    if(!Scouting&&suite!="showreel"&&suite!="reel-"+group)continue;
                    reelGroup=group;
                    if(reelGroups.Count>0&&!reelGroups.Contains(group))continue;
                    any=true;
                    bool live=group=="grid",service=group=="pits";
                    int id=Array.FindIndex(Model.All,m=>m.file==file);
                    if(id<0)throw new InvalidOperationException("Unknown model "+file);
                    ChangeCar(id);pilot.garage[pilot.SlotIndex]=Setup.Factory(id);
                    pilot.garage[pilot.SlotIndex].paint=paint;
                    assistCheck=group=="kerb";
                    pilot.plan=new WeekendPlan{laps=3,course=venue,grid=service?4:8,level=3,
                        sky=sky,period=period,mode=service?Discipline.Endurance:
                        assistCheck?Discipline.TimeTrial:Discipline.Sprint};
                    inspectionDt=live?PrintStep:assistCheck?.236f:service?.461f:.35f;
                    if(live){
                        recordingReel=true;testDrive=FilmTrigger(0,0);OpenReelSound();
                    }
                    StartWeekend(!live&&!assistCheck);
                    yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                    if(live){
                        Verify(gridCameras,"opening camera moves");
                        yield return ReelShot("Launch",Viewpoint.Chase,0,318,live:true);
                        Change(Page.Pause);testDrive=default;yield return ReturnToClub();continue;
                    }
                    while(page==Page.Run&&!started)yield return null;
                    float stop=0,lap=0;
                    if(service){
                        if(Player.service==Service.None)race.Request(true);
                        while(!Player.InBox&&race.time<410&&page==Page.Run)yield return null;
                        Verify(Player.InBox&&Player.TyreWork,"pit tyre service");
                        if(!Player.InBox)yield break;
                        stop=race.time-Player.boxTime;
                        lap=race.road.length*Mathf.Round(Player.car.s/race.road.length);
                        while(Player.Guided&&race.time<stop+117&&page==Page.Run)yield return null;
                    }else{
                        while(page==Page.Run&&race.time<232&&(until<0?Player.car.s< -until:race.time<until))yield return null;
                    }
                    if(page!=Page.Run){Verify(false,group+" still running");yield break;}
                    Change(Page.Pause);StartReplay();
                    hidden=true;play=false;rate=1;subject=0;
                    switch(group){
                        case "pass":
                            yield return ReelShot("Scream",Viewpoint.Trackside,2.6f,300);
                            yield return ReelShot("GT40",Viewpoint.Free,8.34f,201,141,2,1.158f,30);
                            break;
                        case "spa":
                            yield return ReelShot("Flyby",Viewpoint.Trackside,3.14f,240);
                            yield return ReelShot("Forest",Viewpoint.Chase,20.47f,252);
                            break;
                        case "kerb":
                            int bestFrame=0;float weight=0;
                            for(int i=4*Replay.frames;i<tape.written-5*Replay.frames;i++){
                                var item=tape.samples[i*tape.cars];
                                if(item.station<1970||item.station>2080)continue;
                                float w=ContactSound.Part(item.pose.contactSound.surface,0);
                                if(w>weight){weight=w;bestFrame=i;}
                            }
                            Verify(weight>.08f,"kerb contact");
                            yield return ReelShot("Kerb",Viewpoint.Near,
                                Mathf.Max(2,bestFrame/(float)Replay.frames-2.47f),288);
                            break;
                        case "imola":
                            yield return ReelShot("Rivazza",Viewpoint.Free,56.84f,247,-35,1.8f,1.137f,-28);
                            break;
                        case "daytona":
                            yield return ReelShot("Bank",Viewpoint.Free,OnTape(639),236,15,.83f,1.075f,-33);
                            yield return ReelShot("Oval",Viewpoint.Trackside,OnTape(877),212);
                            yield return ReelShot("Prototype",Viewpoint.Cockpit,OnTape(977),214);
                            break;
                        case "fuji":
                            yield return ReelShot("Sunset",Viewpoint.Free,OnTape(621),238,-18,1.14f,1.041f,32);
                            yield return ReelShot("Brake",Viewpoint.Trackside,OnTape(1470)-.7f,236);
                            break;
                        case "storm":
                            yield return ReelShot("Wipers",Viewpoint.Cockpit,5.42f,298);
                            yield return ReelShot("Downpour",Viewpoint.Chase,8.74f,228);
                            break;
                        case "pits":
                            yield return ReelShot("Approach",Viewpoint.Near,stop-3.83f,220);
                            yield return ReelShot("Tyres",Viewpoint.Trackside,stop+.08f,328);
                            yield return ReelShot("Exit",Viewpoint.Chase,OnTape(lap+326),250);
                            break;
                        case "rain":
                            yield return ReelShot("Glow",Viewpoint.Trackside,5.6f,224);
                            yield return ReelShot("Spray",Viewpoint.Chase,11.28f,268);
                            break;
                        case "city":
                            yield return ReelShot("City",Viewpoint.Free,50.23f,252,25,.6f,1.008f,-15);
                            yield return ReelShot("Tunnel",Viewpoint.Cockpit,OnTape(Road.ParkEntry)-2.4f,283);
                            yield return ReelShot("Passage",Viewpoint.Chase,OnTape(5074.8f),351);
                            break;
                    }
                    assistCheck=false;testDrive=default;Back();yield return ReturnToClub();
                }
                Verify(any,"known reel group");
                Verify(reelCuts.Count==0,"all shots selected");
            }finally{
                reelGroups.Clear();reelCuts.Clear();
                recordingReel=captureVideo=assistCheck=false;testDrive=default;
                sound.FilmPrint(false);
            }
        }
    }
}
