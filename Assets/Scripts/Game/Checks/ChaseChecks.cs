using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        IEnumerator ChaseChecks(){
            FramePacer.Set(-1);
            pilot.quality=3;rig.SetQuality(3);pilot.mirror=false;
            pilot.speedBlur=false;pilot.view=0;pilot.chaseFlex=0;
            OpenSettings();optionTab=2;TestPoint(0,0);yield return Expose("Chase-Settings",48);
            foreach(int value in new[]{0,17,39,50,73,100}){
                TestPoint(89+851*(.337f+.329f*value/100),262+1.5f*DrivingRowHeight,true);
                yield return WaitFrames(2);
                Verify(pilot.chaseFlex==value-50,"continuous slider "+value+" vs "+(pilot.chaseFlex+50));
            }
            TestPoint(0,0);injectCursor=false;
            Back();yield return WaitFrames(5);
            ChangeCar(5);pilot.garage[pilot.SlotIndex]=Setup.Factory(5);
            pilot.plan=new WeekendPlan{course=0,mode=Discipline.Sprint,startMode=1,grid=3,level=4,sky=Sky.Day,laps=2};
            inspectionDt=.12f;StartWeekend(true);
            yield return WaitPage(Page.Run,1800);if(page!=Page.Run)yield break;
            for(int i=0;i<700&&(!started||race.time<31);i++)yield return null;
            Change(Page.Pause);StartReplay();hidden=true;
            inspectionDt=1f/60;captureVideo=true;subject=0;play=false;rate=1;
            float peak=0,when=0;
            for(float s=tape.Start+4;s<tape.End-.6f;s+=.025f){
                var p=tape.At(s,0).pose;
                float a=Mathf.Abs(Mathf.DeltaAngle(p.yaw*Mathf.Rad2Deg,tape.At(s-.43f,0).pose.yaw*Mathf.Rad2Deg));
                if(a>peak&&p.speed>11){peak=a;when=s;}
            }
            Verify(peak>11,"actual bend on tape "+peak);
            if(peak<1)yield break;
            foreach(var angle in new[]{Viewpoint.Chase,Viewpoint.Near}){
                float prior=-1;Vector3 pivot=default;
                for(int i=0;i<=100;i+=25){
                    pilot.chaseFlex=i-50;
                    SetAngle(angle);Scrub(when-1.35f);play=true;
                    yield return WaitFrames(81);
                    play=false;
                    yield return Expose(angle+"-"+i.ToString("D3"),0);
                    var p=frame[0].pose;
                    if(i==0)pivot=p.center;
                    Vector3 d=p.center-rig.camera.transform.position;
                    float error=Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,p.yaw*Mathf.Rad2Deg));
                    Verify(error>prior+.12f&&Mathf.Abs(when-reelTime)<.022f&&(pivot-p.center).sqrMagnitude<.0001f,
                        $"{angle} {i}% side {error:F2} deg at {reelTime:F3} target {when:F3} s");
                    prior=error;
                }
            }
            captureVideo=false;
        }
    }
}
