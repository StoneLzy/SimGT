using UnityEngine;

namespace SimGT
{
    public sealed partial class Director
    {
        // School cars can be stationary or staged with an initial velocity.
        // Only the supplied clock advances these moves. Rolling starts use
        // the extra second for the view down the approaching line of cars.
        const float SettleBeforeGreen=.72f;
        internal static int CountdownShot(float remaining,bool study,Viewpoint mode){
            if(!mode.CanLook()||remaining<=SettleBeforeGreen)return 0;
            float beat=study?Beat:1;
            if(remaining>beat*2)return 3;
            if(remaining>beat)return 2;
            return mode.Orbits()?1:0;
        }

        static float CountdownSide(Road road,in Motion state,bool study){
            // Cars on the racing line can be very close to an outside kerb.
            // A formation follows the centre, so keep its shoulder fixed.
            if(!study)return -road.side;
            var node=road.At(state.station);
            var p=state.pose.center;
            float d=(new V2(p.x,p.z)-node.p).Dot(node.t.Right);
            return Mathf.Abs(d)<.3f?-road.side:d>0?-1:1;
        }

        static Vector3 PavedEye(Road road,in Motion state,Vector3 ideal,float clearance){
            var p=new V2(ideal.x,ideal.z);
            var centre=state.pose.center;
            float around=state.station+Vector3.Dot(ideal-centre,state.pose.Forward);
            road.Project(p,around,out float offset,out var patch);
            float left=Mathf.Min(patch.width,patch.left)-.64f;
            float right=Mathf.Min(patch.width,patch.right)-.64f;
            float legal=Mathf.Clamp(offset,-left,right);
            ideal+=patch.t.Right.XYZ()*(legal-offset);
            ideal.y=Mathf.Max(ideal.y,patch.Elevation(legal)+clearance);
            return ideal;
        }

        // First travel along the front wing, then reveal the near shoulder.
        // Both tracks stay on the same side of the action. Aim above the
        // vehicle's centre to leave a clear strip for the countdown.
        static void CountdownPose(Road road,in Motion state,RoadCar car,float aspect,float clock,
            bool study,int shot,out Vector3 eye,out Vector3 aim,out float fov,
            out Vector3 focus,out float iris){
            bool opening=shot==3;
            float beat=study?Beat:1;
            float t=opening?Mathf.InverseLerp(study?GridSeconds:Session.RollIn,beat*2,clock):
                Mathf.InverseLerp(beat*2,beat,clock);
            float travel=Mathf.Lerp(t,SMath.Smooth(t),.55f);
            var pose=state.pose;
            var bounds=car.MotionBounds;
            var model=car.model;
            float side=CountdownSide(road,state,study);
            float scale=Mathf.Clamp(model.length/4.45f,.85f,1.12f);
            float x=opening?Mathf.Lerp(study?2.31f:1.88f,3.86f,travel):Mathf.Lerp(4.97f,4.42f,travel);
            float z=opening?Mathf.Lerp(study?7.87f:8.26f,5.81f,travel):Mathf.Lerp(2.02f,-.37f,travel);
            float level=opening?Mathf.Lerp(study?1.93f:2.42f,1.31f,travel):Mathf.Lerp(1.14f,1.63f,travel);
            float laneHeight=level+(model.height-1.38f)*.36f;
            eye=pose.center+pose.Heading*new Vector3(side*x*scale,laneHeight,model.BumperBias+z*scale);
            eye=PavedEye(road,state,eye,laneHeight*.83f);
            var middle=pose.center+pose.Orientation*bounds.center;
            float ready=study&&opening?SMath.Smooth((clock-2.50f)/(GridSeconds-2.50f)):0;
            float rise=opening?Mathf.Lerp(.32f,.235f,travel)-.058f*ready:.184f;
            aim=middle+Vector3.up*rise+pose.Forward*(opening?.17f:.06f);
            eye.y=Mathf.Max(aim.y+.042f,eye.y);
            float distance=Vector3.Distance(eye,middle);
            float gate=opening?Mathf.Lerp(study?2.37f:2.75f,1.97f,travel):1.65f;
            float fit=FitBox(eye,pose,aim,bounds.center,bounds.extents,aspect);
            // Preserve a clear lower edge for the start button while a
            // lesson is waiting. Ease into the closer lens on confirmation.
            float half=RoundMax(gate/distance,fit*(opening?1.42f+.32f*ready:1.24f),fit*.19f);
            fov=2*Mathf.Atan(half)*Mathf.Rad2Deg;
            focus=middle+pose.Orientation*new Vector3(side*model.width*.26f,-.07f,
                model.length*(opening?.353f:Mathf.Lerp(.26f,.065f,travel)));
            iris=opening?.59f:.72f;
        }

        // Blend only within the external chase view. The exact orbit,
        // field of view, bank and heading chosen by the driver are already
        // evaluated. A cockpit or bonnet view cuts directly to the seat.
        static void CountdownGlide(Road road,in Motion state,RoadCar car,float clock,bool study,
            ref Vector3 eye,ref Vector3 aim,ref float fov,ref float roll,out Vector3 focus,out float iris){
            // The final cut lands on "1". Scale the travel with the time
            // left until the driver's unmodified view takes over.
            float beat=study?Beat:1;
            float amount=SMath.Smooth(Mathf.InverseLerp(SettleBeforeGreen,beat,clock));
            float travel=(beat-SettleBeforeGreen)*2.35f;
            var pose=state.pose;
            var from=eye+pose.Heading*new Vector3(CountdownSide(road,state,study),.19f,-.61f)*travel;
            from=PavedEye(road,state,from,.84f);
            eye=Vector3.Lerp(eye,from,amount);
            var middle=pose.center+pose.Orientation*car.MotionBounds.center;
            aim=Vector3.Lerp(aim,middle+Vector3.up*.09f,amount);
            fov-=5.2f*travel*amount;roll*=1-amount;
            focus=middle-pose.Forward*(car.model.length*.33f);
            iris=amount*.38f;
        }
    }
}
