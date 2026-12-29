using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Fixed positions in metres along the actual ribbon. These are
        // review cameras only. They don't alter the player's camera table.
        static int[] Vistas(string code)=>code switch{
            "RB"=>new[]{-185,325,756,1270,1485,2210,2940,3620,3918},
            "SP"=>new[]{-202,248,610,778,1120,1640,3652,5510,6440},
            "FJ"=>new[]{-220,148,544,1148,1615,1982,2830,3640,4270},
            "TC"=>new[]{-132,182,715,1130,1600,1804},
            "LS"=>new[]{-140,490,1370,1735,2188,2540},
            "SZ"=>new[]{-166,690,1550,2510,3840,5400},
            "BH"=>new[]{-176,122,620,1430,2235,3320},
            "MN"=>new[]{-193,796,1750,3210,3653,5050},
            "IM"=>new[]{-180,586,1077,2290,3410,4298},
            "YM"=>new[]{-210,680,1760,3070,4290,4610},
            "TK"=>new[]{-204,650,1190,2930,4340,5400},
            "PI"=>new[]{-186,326,917,1630,3010,3610},
            "DY"=>new[]{-440,215,1040,1870,2660,3457},
            "NN"=>new[]{-167,54,205,382,854,1382,1589,1832,2200,3570,3690,4010,4180,4535,5100,7350,7885,8000,8910,11715,12017,12035,12055,12090,12120,12163,13410,14215,14310,14405,15200,15290,16920,17909,17940,18410,19145,19830,20312},
            "NG"=>new[]{-475,-280,-120,12,310,548,657,900,1745,2369,2782,3333,3560,4480},
            "NE"=>new[]{-511,-323,-200,52,538,632,695,978,3940,4150,4240,4330,4380,15320,16290,23870},
            _=>Array.Empty<int>()
        };
        // Measure only the additional geometry. SunCache and the common
        // materials stay enabled in every pass. Use identical moving replays
        // at both ends to expose thermal or external workload drift.
        IEnumerator LandscapeCost(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.speedBlur=true;pilot.mirror=true;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            var args=Environment.GetCommandLineArgs();
            int index=Array.IndexOf(args,"-landsite");
            bool wards=suite=="wardcost";
            var sites=wards?new[]{"TK"}:index>=0&&index+1<args.Length?args[index+1].Split(','):new[]{"RB","SP","FJ"};
            foreach(string code in sites){
                int venue=Array.IndexOf(Tracks.Code,code);
                string name=wards?Tracks.Asset[venue]:Scenery.Setting(venue);
                if(name==null){Verify(false,"missing supplement "+code);continue;}
                int station=code switch{"RB"=>697,"SP"=>750,"FJ"=>484,"TK"=>wards?2925:5510,
                    "LS"=>1325,"PI"=>836,"DY"=>153,"YM"=>1721,_=>158};
                ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
                pilot.plan=new WeekendPlan{laps=3,course=venue,mode=Discipline.Sprint,level=3,
                    grid=8,sky=Sky.Day,period=code=="TK"||code=="YM"?DayPart.Night:DayPart.Noon};
                inspectionDt=.35f;StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                while(!started||Player.car.s<station+295&&race.time<205)yield return null;
                Change(Page.Pause);StartReplay();hidden=true;play=false;rate=1;
                inspectionDt=1f/60;captureVideo=true;subject=0;
                var pack=VFX.Package(name);
                var ids=new System.Collections.Generic.HashSet<string>();
                foreach(var p in pack.parts)if(!wards||p.name.Contains("Ward "))ids.Add(p.name);
                var extras=new System.Collections.Generic.List<Renderer>();
                foreach(var r in stage.root.GetComponentsInChildren<Renderer>())
                    if(r.enabled&&ids.Contains(r.gameObject.name))extras.Add(r);
                Verify(extras.Count==ids.Count&&ids.Count>0,"scenery group count "+code+" "+extras.Count);
                float start=OnTape(station);
                Verify(start+2.5f<tape.End,code+" cost segment");
                SetAngle(Viewpoint.Chase);
                try{
                    foreach(var setting in new[]{"Full","Base","Base2","Full2"}){
                        foreach(var r in extras)r.enabled=setting.StartsWith("Full",StringComparison.Ordinal);
                        Scrub(start);director.Cut();play=true;
                        yield return TestInterval(code+"-"+setting,88);
                        play=false;
                    }
                }finally{foreach(var r in extras)r.enabled=true;}
                captureVideo=false;Back();yield return ReturnToClub();
            }
        }

        IEnumerator VergePass(string code,Road road,Camera cam){
            int first=code switch{"RB"=>656,"SP"=>942,"FJ"=>503,"LS"=>1700,"SZ"=>593,"DY"=>1885,_=>0};
            int sign=code is "FJ" or "LS" or "DY"?-1:1;
            int w=Screen.width,h=Screen.height/2;
            var screen=new Texture2D(w,h,TextureFormat.RGBA32,false);
            var previous=new Color32[w*h];
            var wait=new WaitForEndOfFrame();
            int variant=0,largest=0,smallest=int.MaxValue,samples=0;
            float lens=37;
            Vector3 eye=default;
            Quaternion facing=Quaternion.identity;
            void Survey(Camera current){
                if(current!=cam)return;
                cam.transform.SetPositionAndRotation(eye,facing);
                cam.fieldOfView=lens;cam.ResetProjectionMatrix();
                cam.cullingMask=VFX.SceneryMask;
                effects.verge.Show(cam,variant==2?0:3,variant==1);
            }
            using var log=new StreamWriter(Path.Combine(inspectionOutput,code+"-verge.csv"));
            log.WriteLine("frame,station,kmh,lens,metres,groups,reference_groups,mean_diff,pixels_over_8,detail_mean,detail_over_8");
            Camera.onPreCull+=Survey;
            try{
                for(int i=0;i<120;i++){
                    // 75 m/s at 60 Hz. Check a long-lens view as well as
                    // a low bumper view while moving 150 m down the strip.
                    float s=first+i*1.25f;
                    lens=i<60?38:17;
                    var a=road.At(s);var b=road.At(s+(i<60?12:29));
                    eye=a.Point3(sign*(a.width-.36f),i<60?.78f:1.35f);
                    facing=Quaternion.LookRotation(b.Point3(sign*(b.width+1.15f),.205f)-eye);
                    bool pair=i%10==3;
                    int groups=0,full=0,moved=0,detail=0;
                    float mean=0,signal=0;
                    if(i==0||i==60){director.Cut();yield return WaitFrames(9);}
                    for(int pass=0;pass<(pair?3:1);pass++){
                        variant=pass;
                        yield return wait;
                        if(pass==0){
                            groups=effects.verge.DrawnGroups;
                            smallest=Mathf.Min(groups,smallest);largest=Mathf.Max(groups,largest);
                            if(i==23||i==83){
                                var frame=ScreenCapture.CaptureScreenshotAsTexture();
                                File.WriteAllBytes(Path.Combine(inspectionOutput,code+"-"+i+".png"),frame.EncodeToPNG());
                                VFX.Drop(frame);
                            }
                        }else if(pass==1)full=effects.verge.DrawnGroups;
                        if(!pair)continue;
                        screen.ReadPixels(new Rect(0,0,w,h),0,0,false);
                        var data=screen.GetRawTextureData<Color32>();
                        if(pass==0){data.CopyTo(previous);continue;}
                        long sum=0;int visible=0;
                        for(int k=0;k<data.Length;k++){
                            var x=data[k];var y=previous[k];
                            int delta=Math.Abs(x.r-y.r)+Math.Abs(x.g-y.g)+Math.Abs(x.b-y.b);
                            sum+=delta;
                            if(delta>24)visible++;
                        }
                        if(pass==1){mean=(float)sum/(3*w*h);moved=visible;}
                        else{signal=(float)sum/(3*w*h);detail=visible;}
                    }
                    variant=0;
                    if(pair){samples++;Verify(full>=groups&&mean<.75f&&moved<w*h/200,$"{code} clip {i}: {groups}/{full}, error {mean:F5}, changed {moved}");}
                    log.WriteLine(FormattableString.Invariant($"{i},{s:F2},270,{lens},{effects.verge.Reach:F3},{groups},{full},{mean:F6},{moved},{signal:F6},{detail}"));
                }
                Verify(samples==12&&largest>0&&smallest>0,$"{code} 270 km/h, groups {smallest}–{largest}");
            }finally{
                Camera.onPreCull-=Survey;
                VFX.Drop(screen);
                effects.verge.Show(cam,3);
            }
        }
        IEnumerator LandscapeChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(-1);
            pilot.guide=false;pilot.mirror=false;pilot.speedBlur=false;
            pilot.braking=false;pilot.art=0;pilot.view=0;pilot.exposure=100;
            bool atlas=suite=="landatlas",drive=suite=="vergepass";
            string[] args=Environment.GetCommandLineArgs();
            int filter=Array.IndexOf(args,"-landsite");
            string pick=filter>=0&&filter+1<args.Length?args[filter+1]:suite=="eifel44"?"NN,NG,NE":null;
            var cam=rig.camera;
            Vector3 anchor=default;
            Quaternion facing=Quaternion.identity;
            float fov=42;
            int visits=0,photos=0;
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"sightlines.csv"));
            log.WriteLine("label,site,station,x,y,z,lens,groups");
            void Survey(Camera current){
                if(current!=cam)return;
                cam.transform.SetPositionAndRotation(anchor,facing);
                cam.fieldOfView=fov;cam.ResetProjectionMatrix();
                cam.cullingMask=VFX.SceneryMask;
                // The driving camera ran before this diagnostic lens.
                // Rebuild the same procedural draw for the survey frustum.
                effects.verge.Show(cam,3);
            }
            try{
                foreach(string code in (pick!=null?pick.Split(','):atlas?Tracks.Code:drive?new[]{"RB","SP","FJ","LS","SZ","DY"}:new[]{"RB","SP","FJ"})){
                    var course=Array.IndexOf(Tracks.Code,code);
                    if(course<0){Verify(false,"unknown venue "+code);continue;}
                    var light=code=="TK"?DayPart.Night:code=="YM"?DayPart.Dusk:DayPart.Noon;
                    ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
                    pilot.plan=new WeekendPlan{laps=2,course=course,mode=Discipline.Sprint,level=3,
                        grid=4,sky=Sky.Day,period=light};
                    inspectionDt=.32f;StartWeekend(true);
                    yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
                    while(!started||race.time<7.1f)yield return null;
                    Change(Page.Pause);StartReplay();hidden=true;play=false;rate=1;
                    inspectionDt=1f/60;captureVideo=true;subject=0;
                    SetAngle(Viewpoint.Chase);Scrub(3.47f);
                    var road=race.road;
                    if(drive){
                        yield return VergePass(code,road,cam);visits++;
                        captureVideo=false;Back();yield return ReturnToClub();
                        continue;
                    }
                    Camera.onPreCull+=Survey;
                    int[] targets=Vistas(code);
                    int count=atlas?6:targets.Length;
                    for(int j=0;j<count+(atlas?1:3);j++){
                        int index=j<count?Mathf.RoundToInt(j*(targets.Length-1f)/(count-1)):j==count?2:j==count+1?4:0;
                        int station=targets[index];
                        bool aerial=j==count||j==count+2;
                        bool detail=j==count+1;
                        var section=road.At(station);
                        float shift=aerial?(j==count?-24:31):detail?section.width-.31f:0;
                        float height=aerial?(j==count?20:33):detail?.73f:j%3==1?1.25f:2.44f;
                        float look=aerial?104:detail?14:j%3==1?42:74;
                        if(Tracks.Eifel(course)&&!aerial)
                            look=Mathf.Min(look,Mathf.Clamp(1.04f/Mathf.Max(.0001f,Mathf.Abs(section.k)),16,45));
                        var ahead=road.At(station+look);
                        anchor=section.Point3(shift,aerial&&road.Superspeedway?height-section.Elevation(shift):height);
                        var aim=ahead.Point3(detail?ahead.width+1.76f:0,detail?.24f:aerial?0:1.08f);
                        fov=aerial?41:detail?36:j%3==1?47:33;
                        facing=Quaternion.LookRotation(aim-anchor);
                        string label=$"{code}-{j:00}-{road.Index(station):0000}";
                        director.Cut();yield return Expose(label,10);
                        log.WriteLine(FormattableString.Invariant($"{label},{code},{station},{anchor.x:F3},{anchor.y:F3},{anchor.z:F3},{fov:F1},{effects.verge.DrawnGroups}"));
                        photos++;
                    }
                    if(suite=="eifel44"&&code=="NN"){
                        foreach(int station in new[]{70,12090,14400,17920,0}){
                            bool castle=station==0;
                            anchor=castle?new Vector3(550,290,911):road.At(station-25).Point3(-38,46);
                            Vector3 aim=castle?new Vector3(393,243,1174):road.At(station+36).Point3(station==70?20:0,1);
                            facing=Quaternion.LookRotation(aim-anchor);fov=castle?23:49;
                            string label=$"{code}-Vista-{station:0000}";
                            director.Cut();yield return Expose(label,10);
                            log.WriteLine(FormattableString.Invariant($"{label},{code},{station},{anchor.x:F3},{anchor.y:F3},{anchor.z:F3},{fov:F1},{effects.verge.DrawnGroups}"));
                            photos++;
                        }
                    }
                    if(!atlas&&code is "RB" or "SP" or "FJ"){
                        for(int j=0;j<3;j++){
                            int station=code switch{"SP"=>j==0?893:j==1?6514:80,
                                "FJ"=>j==0?3672:j==1?3560:68,_=>j==0?3128:j==1?1328:42};
                            anchor=road.At(station).Point3(j==2?94:0,j==2?41:j==0?5.34f:1.17f);
                            Vector3 aim=code switch{
                                "RB"=>j==0?new Vector3(-90,37.2f,38):new Vector3(-502,90,550),
                                "SP"=>j==0?road.At(960).Point3(23.6f,6):road.At(6590).Point3(-32,11),
                                _=>new Vector3(-779,60,-385)};
                            if(j==2)aim=road.At(station+69).Point3(52,6);
                            facing=Quaternion.LookRotation(aim-anchor);fov=j==2?45:j==1?37:23;
                            string label=$"{code}-{count+3+j:00}-{station:0000}";
                            director.Cut();yield return Expose(label,10);
                            log.WriteLine(FormattableString.Invariant($"{label},{code},{station},{anchor.x:F3},{anchor.y:F3},{anchor.z:F3},{fov:F1},{effects.verge.DrawnGroups}"));
                            photos++;
                        }
                    }
                    Camera.onPreCull-=Survey;log.Flush();visits++;
                    captureVideo=false;Back();yield return ReturnToClub();
                }
            }finally{Camera.onPreCull-=Survey;}
            Verify(visits>0&&(drive||photos>=visits*7),$"landscape {visits} sites {photos} cameras");
        }
    }
}
