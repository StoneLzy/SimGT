using System.Collections;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        readonly Actions scriptedLook=new Actions();
        bool inspectWheel;
        float wheelSteer;
        void InjectSight(ref float dt){
            dt=1/60f;
            controls.rotate=scriptedLook.rotate;
            controls.movement=scriptedLook.movement;
            controls.glance=page==Page.Run||hidden?scriptedLook.movement:Vector2.zero;
            controls.drag=scriptedLook.drag;
            controls.lookHeld=scriptedLook.lookHeld;
            controls.recenter=scriptedLook.recenter;
        }
        void WheelLens(){
            var car=cars[0];
            var p=frame[0].pose;p.steer=wheelSteer;car.Pose(p);
            var eye=car.SeatPoint(Viewpoint.Cockpit);
            var cam=rig.camera;
            cam.transform.position=eye;
            cam.transform.LookAt(car.Handwheel,car.hull.up);
            cam.fieldOfView=38.5f;
        }
        IEnumerator OrbitChecks(){
            pilot.quality=3;rig.SetQuality(3);FramePacer.Set(60);
            pilot.plan=new WeekendPlan{mode=Discipline.TimeTrial,course=0,sky=Sky.Day,laps=1};
            ChangeCar(2);pilot.view=0;pilot.mirror=false;StartWeekend();
            yield return WaitPage(Page.Run);
            if(page!=Page.Run)yield break;
            inspectionDt=1/15f;
            for(int i=0;i<170&&!started;i++)yield return null;
            inspectionDt=1/60f;hud=false;
            testDrive=new Command{throttle=.68f,analog=true};
            var a=scriptedLook;
            a.rotate=Vector2.right;
            yield return Expose("Right",37);
            Verify(Mathf.Abs(director.Sight.x-90)<1,"right stick broadside");
            float step=0,low=20;
            for(int j=0;j<=90;j++){
                float ang=(90+2*j)*Mathf.Deg2Rad;
                a.rotate=new Vector2(Mathf.Sin(ang),-Mathf.Cos(ang));
                float before=director.Sight.x;
                yield return null;
                step=Mathf.Max(step,Mathf.Abs(Mathf.DeltaAngle(before,director.Sight.x)));
                low=Mathf.Min(low,Vector3.Distance(rig.camera.transform.position,frame[0].pose.center));
                if(j==45)yield return Expose("Nose",22);
            }
            yield return Expose("Left",26);
            Debug.Log($"ORBIT max step {step:F3} deg  min arm {low:F3} m");
            Verify(step<4.5f&&low>4.35f&&Mathf.Abs(director.Sight.x+90)<1,"continuous past nose at speed");
            a.rotate=Vector2.zero;
            yield return WaitFrames(48);
            Verify(director.Sight.magnitude<.23f,"release recentres chase camera");
            pilot.view=1;director.ResetHead();
            a.drag=false;a.movement=new Vector2(-21,7);
            yield return WaitFrames(19);
            a.movement=Vector2.zero;
            yield return Expose("Mouse",16);
            Verify(Mathf.Abs(director.Sight.x+63)<4&&Mathf.Abs(director.Sight.y-9.6f)<1.1f,
                "reduced chase sensitivity, no button required");
            a.drag=false;
            yield return WaitFrames(100);
            Verify(director.Sight.magnitude<.23f,"live mouse timed return");
            testDrive=new Command{brake=.74f,analog=true};
            pilot.view=3;director.ResetHead();
            a.rotate=new Vector2(.91f,.31f);
            yield return Expose("DriverSide",35);
            Verify(director.Sight.x>83&&director.Sight.x<=105,"can glance through driver window");
            var window=director.Sight;
            a.rotate=Vector2.zero;a.drag=false;a.movement=new Vector2(-33,-10);
            yield return WaitFrames(54);
            a.movement=Vector2.zero;yield return WaitFrames(18);
            // From the right window, 54 reports at the lower default rate
            // cross the centre but should no longer hit the opposite stop.
            Vector2 expected=window+new Vector2(-33*.078f,-10*.065f)*54;
            Verify(Vector2.Distance(director.Sight,expected)<3.1f,
                $"reduced cockpit mouse response {director.Sight}, expected {expected}");
            a.movement=new Vector2(-33,-10);yield return WaitFrames(32);
            a.movement=Vector2.zero;
            yield return Expose("CabinLimit",20);
            Verify(Mathf.Abs(director.Sight.x+105)<.3f&&Mathf.Abs(director.Sight.y+32)<.3f,"no button required for cockpit yaw and pitch limits");
            a.drag=false;a.recenter=true;yield return WaitFrames(2);a.recenter=false;
            yield return Expose("Ahead",48);
            Verify(director.Sight.magnitude<.2f,"manual re-centre");
            inspectWheel=true;wheelSteer=0;
            yield return Expose("R34-Straight",14);
            wheelSteer=.31f;
            yield return Expose("R34-Steer",15);
            inspectWheel=false;
            pilot.view=2;director.ResetHead();a.rotate=Vector2.left;
            yield return Expose("Bonnet",46);
            Verify(Mathf.Abs(director.Sight.x+64)<.32f,"bonnet limited yaw");
            pilot.view=4;director.ResetHead();a.rotate=Vector2.right;
            yield return Expose("Bumper",46);
            Verify(Mathf.Abs(director.Sight.x-64)<.32f,"bumper limited yaw");
            pilot.view=5;director.ResetHead();a.rotate=Vector2.left;
            yield return Expose("Passenger",44);
            Verify(DrivingLens==Viewpoint.Passenger&&director.Sight.x<-90,"passenger independent look");
            a.rotate=Vector2.zero;Change(Page.Pause);StartReplay();play=false;
            SetAngle(Viewpoint.Chase);a.drag=true;a.movement=new Vector2(21,0);
            yield return WaitFrames(9);
            Verify(director.Sight==Vector2.zero,"timeline drag never orbits");
            a.lookHeld=true;
            yield return WaitFrames(12);
            a.drag=a.lookHeld=false;
            yield return Expose("ReplayOrbit",83);
            Verify(director.Sight.x>83,"replay keeps chosen viewpoint");
            SetAngle(Viewpoint.Cockpit);
            Verify(director.Sight==Vector2.zero,"switching lens clears orbit");
        }
    }
}
