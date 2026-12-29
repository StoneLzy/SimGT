using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        // Drive the same inputs as the reference at 240 Hz. For each display
        // cadence compare the relative translation to that same chassis,
        // once at the latest tick and once at the actual rendered instant.
        sealed class GuideCadence
        {
            readonly int hz;
            static readonly int[] varying={144,55,72,41,83,120,60,51,94,46,90};
            double next;
            int draws,count;
            Vector3 previousTick,previousFrame;
            double tickError,frameError,tickJitter,frameJitter;
            float peak;
            public GuideCadence(int rate){hz=rate;}
            public bool Due(int ticks,out float fraction){
                fraction=(float)(next-(ticks-1));
                if(next>=ticks)return false;
                next+=240.0/(hz==0?varying[draws%varying.Length]:hz);
                draws++;
                return true;
            }
            public void Compare(Vector3 tick,Vector3 frame){
                if(count>0){
                    tickJitter+=(tick-previousTick).sqrMagnitude;
                    frameJitter+=(frame-previousFrame).sqrMagnitude;
                }
                previousTick=tick;previousFrame=frame;
                tickError+=tick.sqrMagnitude;frameError+=frame.sqrMagnitude;
                peak=Mathf.Max(peak,frame.magnitude);
                count++;
            }
            public bool Report(StreamWriter csv,string label){
                double Rms(double sum,int n)=>1000*Math.Sqrt(sum/Math.Max(n,1));
                string row=FormattableString.Invariant($"{label},{(hz==0?"variable":hz.ToString())},{count},{Rms(tickError,count):F3},{Rms(frameError,count):F3},{Rms(tickJitter,count-1):F3},{Rms(frameJitter,count-1):F3},{peak*1000:F3}");
                Debug.Log("GUIDE SYNC "+row);csv.WriteLine(row);
                return count>120&&frameError<tickError*.01&&frameJitter<tickJitter&&peak<.015f;
            }
        }

        IEnumerator GuideSyncChecks(){
            if(!Pilot.Trial)yield break;
            using var csv=new StreamWriter(Path.Combine(inspectionOutput,"guide-sync.csv"));
            csv.WriteLine("source,rate,count,tick_position_rms_mm,frame_position_rms_mm,tick_step_rms_mm,frame_step_rms_mm,frame_peak_mm");
            pilot.aids=Instructor.Controls;pilot.mirror=false;pilot.ghost=true;Book.follow=true;
            pilot.plan=new WeekendPlan{mode=Discipline.TimeTrial,course=3,sky=Sky.Day,period=DayPart.Noon};
            for(int i=0;i<DrivingSchool.Count;i++){Book.times[i]=DrivingSchool.Marks[i].gold;Book.medals[i]=3;}
            foreach(string source in new[]{"I01","segment","standard","reference"}){
                if(source=="I01"||source=="segment"){OpenAcademy();StartLesson(source=="I01"?20:32);}
                else if(source=="standard")StartStandard(0,1);
                else{
                    ChangeCar(DrivingSchool.ReferenceCar);
                    pilot.garage[pilot.SlotIndex]=Setup.Factory(DrivingSchool.ReferenceCar);
                    Book.reference=3;
                    StartWeekend();
                }
                yield return WaitPage(Page.Run,4500);
                if(page!=Page.Run)yield break;
                Verify(ghost!=null&&referenceLap!=null,"production guide loaded "+source);
                if(ghost==null||referenceLap==null)yield break;
                // The scene and guide use the normal production load. Run
                // an independent teacher pass synchronously so every cadence
                // shares exactly the same tyres, line and input sequence.
                started=true;studyWaiting=false;
                var personal=source=="reference"?NewLap():null;
                GuideSyncRun(csv,source,personal);
                if(personal!=null){
                    referenceLap=null;best=personal;
                    GuideSyncRun(csv,"personal",null);
                }
                csv.Flush();
                yield return ReturnToClub();
            }
        }
        void GuideSyncRun(StreamWriter csv,string label,BestLap personal){
            var road=race.road;
            race=new Session(road,submitted.Copy(),Instructor.Controls,Discipline.TimeTrial,
                plan.sky,1,3,period:plan.TimeOfDay,initialEnergy:entryEnergy){guidanceLocked=true};
            if(InStudy)exercise.Grid(race);
            var teacher=InLesson?Goals.Teacher(Machine):new Instructor(Machine,Instructor.Skill(PaceLevel),level:PaceLevel);
            var segment=InLesson?new LessonRun(exercise):null;
            var rates=new[]{new GuideCadence(45),new GuideCadence(60),new GuideCadence(120),new GuideCadence(0)};
            bool Read(float time,out Vector3 point){
                point=default;
                if(referenceLap!=null){
                    if(!RoadCar.GuideAt(referenceLap,time,out var pose))return false;
                    point=pose.center;
                }else{
                    if(!best.Read(time,out var sample))return false;
                    point=sample.pose.center;
                }
                return true;
            }
            void Render(float k){
                accumulator=k*SMath.Step;
                frame[0]=Motion.Interpolate(last[0],now[0],k);
            }
            Book.advance=0;Book.resetAtSector=false;
            now[0]=new Motion(Player);
            float duration=referenceLap?.duration??best.time;
            bool sectors=true,lines=true,held=false;
            int gates=0,crossings=0;
            while(race.time<duration+road.ApproachLimit+5){
                bool timed=Player.started;
                int sector=Player.sector;
                last[0]=now[0];
                race.StepOnce(teacher.Drive(race));
                now[0]=new Motion(Player);
                segment?.Sample(race,last[0].station,Goals.Timeout);
                if(Player.completed==0)personal?.Add(Player);
                else personal?.Finish(Player.last);
                if(!timed&&Player.started||Player.completed!=0){
                    float line=Player.completed*road.length;
                    float crossing=Mathf.InverseLerp(last[0].station,now[0].station,line);
                    if(Player.completed==0&&Read(0,out var atZero)){
                        float gap=Vector3.Distance(atZero,Motion.Interpolate(last[0],now[0],crossing).pose.center);
                        Debug.Log($"GUIDE ORIGIN {label} {gap*1000:F3} mm");
                        lines&=gap<.008f;
                    }
                    Book.advance=5;
                    Render(crossing*.5f);PresentGuide(false);
                    bool before=ghost.root.activeSelf;
                    Render((crossing+1)*.5f);PresentGuide(false);
                    float error=PlaybackTime(out _)-(.5f+Player.lapTime*.5f);
                    Debug.Log($"GUIDE CROSS {label} lap {Player.completed} before={before} after={ghost.root.activeSelf} error={error*1000:F4} ms");
                    lines&=!before&&ghost.root.activeSelf&&Mathf.Abs(error)<.00008f;
                    Book.advance=0;crossings++;
                }
                if(Player.completed>0||segment!=null&&segment.Done)break;
                if(!held&&Player.lapTime>2){
                    Book.advance=5;Book.resetAtSector=segment!=null;
                    Render(.45f);PresentGuide(false);
                    float expected=frame[0].pose.lapClock+.5f;
                    bool visible=ghost.root.activeSelf&&Read(expected,out var point)&&
                        Vector3.Distance(point,ghost.pose.center)<.001f;
                    page=Page.Pause;
                    for(int n=0;n<8;n++)PresentGuide(false);
                    page=Page.Run;
                    held=visible&&ghost.root.activeSelf&&Mathf.Abs(PlaybackTime(out _)-expected)<.00001f;
                    Book.advance=0;Book.resetAtSector=false;
                }
                if(timed&&sector!=Player.sector&&segment==null){
                    int gate=sector==0?road.sector1:road.sector2;
                    float at=referenceLap?.TimeAt(gate)??-best.Delta(gate,0);
                    Book.advance=7;Book.resetAtSector=true;
                    Render(1);
                    float time=PlaybackTime(out float fade);
                    float stamp=Player.split1+(sector==0?0:Player.split2);
                    sectors&=Mathf.Abs(time-(at+Player.lapTime-stamp+.7f))<.00008f&&fade<.003f;
                    Book.advance=0;Book.resetAtSector=false;gates++;
                }
                foreach(var rate in rates){
                    if(!rate.Due(race.ticks,out float k)||!Player.started)continue;
                    Render(k);
                    if(frame[0].station<0)continue;
                    var center=frame[0].pose.center;
                    if(Read(Player.lapTime,out var tick)&&Read(PlaybackTime(out _),out var visual))
                        rate.Compare(tick-center,visual-center);
                }
            }
            float actual=segment?.seconds??Player.last;
            Verify(Mathf.Abs(actual-duration)<.0005f,label+" independent drive matches source "+actual+" / "+duration);
            foreach(var rate in rates)Verify(rate.Report(csv,label),label+" frame alignment");
            Verify(held,label+" visible with advance, same pose when paused");
            Verify(lines&&sectors&&(segment!=null||crossings==2&&gates==2),label+" timing lines and sector fade");
            Verify(!Read(-.001f,out _)&&!Read(duration,out _)&&!Read(float.NaN,out _),label+" no out-of-range sampling");
            float prior=Player.lapTime;
            race.Reposition(Player);
            now[0]=last[0]=new Motion(Player);Render(1);
            Verify(Player.resets==1&&Mathf.Abs(PlaybackTime(out _)-prior)<.00008f,label+" recovery preserves clock");
        }
    }
}
