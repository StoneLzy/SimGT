using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Launch, open/wooded run and a crowded or technical section,
        // in metres from each route's own timing line. Use a rolling
        // restart only to reach the sample, then let all eight drivers,
        // the actual vehicle dynamics, camera, mirrors and audio run.
        static (float,float) RingSections(string code)=>code switch{
            "NN"=>(4170,11885),"NG"=>(2650,588),"NE"=>(8410,16255),
            "SP"=>(1055,546),"FJ"=>(1920,3940),"SZ"=>(1710,3730),
            "RB"=>(2130,3580),"TK"=>(2855,510),"TC"=>(1145,1580),
            "LS"=>(1200,2160),"BH"=>(2185,1140),"MN"=>(1610,3310),
            "IM"=>(1860,3350),"YM"=>(2670,4370),"PI"=>(2215,3150),
            "DY"=>(1835,3490),_=>throw new ArgumentException(code)
        };
        void BenchRestart(float station,float speed){
            foreach(var e in race.field){
                float s=station+(Player.startPosition-e.startPosition)*10.5f;
                var m=race.road.At(s);
                float d=(e.startPosition%2==0?-1:1)*Mathf.Min(1.48f,.3f*m.width);
                e.car.Reset(s,d,speed);
                e.started=true;e.followGrid=false;
                frame[e.id]=last[e.id]=now[e.id]=new Motion(e);
            }
            director.Cut();rig.film.edges.Cut();
        }

        // Unity's CPU timestamps also include waits and can arrive several
        // frames late. These two kernel clocks count actual CPU work in
        // the exact same interval. They do not change process priority.
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("libSystem.B.dylib",EntryPoint="clock_gettime_nsec_np")]
        static extern ulong RingCpuTime(int clock);
        IEnumerator RingInterval(string key,int count,FleetMeter meter){
            const int Process=12,Thread=16; // Darwin _time.h
            var cpu=new (ulong main,ulong process)[count];int j=0;
            var interval=TestInterval(key,count,false,meter);
            try{
                while(interval.MoveNext()){
                    if(!FramePacer.measuring){yield return interval.Current;continue;}
                    ulong t=RingCpuTime(Thread),p=RingCpuTime(Process);
                    yield return interval.Current;
                    cpu[j++]=(RingCpuTime(Thread)-t,RingCpuTime(Process)-p);
                }
            }finally{(interval as IDisposable)?.Dispose();}
            Verify(j==count&&cpu[0].main>0,key+" CPU clock matched wall frames");
            var rows=new System.Text.StringBuilder("main_running_ns,player_running_ns\n");
            foreach(var tick in cpu)rows.Append(tick.main).Append(',').Append(tick.process).Append('\n');
            File.WriteAllText(Path.Combine(inspectionOutput,key+"-cpu.csv"),rows.ToString());
        }
#else
        IEnumerator RingInterval(string key,int count,FleetMeter meter)=>TestInterval(key,count,false,meter);
#endif
        IEnumerator RingBenchChecks(){
            string list=Environment.GetEnvironmentVariable("SIMGT_BENCH_VENUES");
            string[] venues=string.IsNullOrEmpty(list)?Tracks.Code:list.Split(',');
            if(!int.TryParse(Environment.GetEnvironmentVariable("SIMGT_BENCH_FRAMES"),out int count))count=240;
            count=Mathf.Clamp(count,120,900);
            bool photograph=Environment.GetEnvironmentVariable("SIMGT_BENCH_FRAMESHOT")=="1";
            bool reference=Environment.GetEnvironmentVariable("SIMGT_BENCH_REFERENCE")=="1";
            pilot.quality=3;rig.SetQuality(3);pilot.speedBlur=true;pilot.mirror=true;
            pilot.guide=false;pilot.antialiasing=EdgeResolve.Auto;ApplySampling();
            FramePacer.Set(-1);
            var d=Screen.mainWindowDisplayInfo;
            Debug.Log($"RING hardware model={SystemInfo.deviceModel} cpu={SystemInfo.processorType} cores={SystemInfo.processorCount} ram={SystemInfo.systemMemorySize} gpu={SystemInfo.graphicsDeviceName} driver={SystemInfo.graphicsDeviceVersion} os={SystemInfo.operatingSystem} panel={d.width}x{d.height} refresh={d.refreshRate.value:F2}");
            foreach(string code in venues){
                int id=Array.IndexOf(Tracks.Code,code);
                var (country,tight)=RingSections(code);
                ChangeCar(2);pilot.garage[pilot.SlotIndex]=Setup.Factory(2);
                pilot.plan=new WeekendPlan{course=id,mode=Discipline.Sprint,laps=3,
                    level=3,grid=8,sky=Sky.Day,period=DayPart.Noon};
                pilot.view=0;inspectionDt=.16f;
                StartWeekend(true);yield return WaitPage(Page.Run,1800);
                if(page!=Page.Run)yield break;
                // Requesting the full public telemetry table preserves its
                // existing eager two-pass update on every planning tick.
                // Do this during the countdown, outside measured intervals.
                if(reference)foreach(var driver in race.field)_=driver.ai.pace.speed;
                while(!started)yield return null;
                inspectionDt=1f/60;
                var cam=rig.camera;
                string roster=string.Join(",",Array.ConvertAll(cars,c=>c.model.file));
                Debug.Log($"RING cars {code} {roster}");
                foreach(string section in new[]{"Grid","Fast","Turns"}){
                    if(section!="Grid")BenchRestart(section=="Fast"?country:tight,section=="Fast"?31f:20f);
                    string key=code+"-"+section;
                    yield return null;
                    float from=race.time;
                    var before=Array.ConvertAll(cars,c=>c.pose.center);
                    using(var meter=new FleetMeter(count)){
                        yield return RingInterval(key,count,meter);
                        meter.Write(inspectionOutput,key);
                    }
                    float travel=float.MaxValue;
                    for(int i=0;i<cars.Length;i++)travel=Mathf.Min(travel,Vector3.Distance(before[i],cars[i].pose.center));
                    // activeTexture is only bound during parts of the camera
                    // callbacks. Check the actual temporal resolve produced by
                    // the last driving frame, before any photographic capture.
                    var image=rig.film.edges.History;
                    int w=image?image.width:0,h=image?image.height:0;
                    Debug.Log($"RING pacing {key} reference={reference}");
                    Debug.Log($"RING frame {key} canvas={Screen.width}x{Screen.height} resolved={w}x{h} scaled={cam.scaledPixelWidth}x{cam.scaledPixelHeight} msaa={QualitySettings.antiAliasing} temporal={rig.film.edges.TemporalFrame} count={count} travel={travel:F1} sim={race.time-from:F4}");
                    Verify(page==Page.Run&&rig.quality==3&&cars.Length==8&&travel>2&&
                        cam.scaledPixelWidth==1920&&cam.scaledPixelHeight==1080&&
                        w==1920&&h==1080&&rig.film.edges.TemporalFrame&&QualitySettings.antiAliasing==4&&
                        FramePacer.Rate==-1&&QualitySettings.vSyncCount==0&&
                        Mathf.Abs((race.time-from)*60-(count+42))<2,
                        key+" eight moving cars at native 1080p max uncapped");
                    if(photograph)yield return Expose(key,1);
                }
                Change(Page.Pause);yield return ReturnToClub();
            }
        }
    }
}
