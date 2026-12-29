using UnityEngine;

namespace SimGT
{
    public sealed partial class Director
    {
        // Pit lane station is tied to the timing loop. Invert its own arc
        // length instead of moving a camera along the race track tangent,
        // which can be on a different level or across the dividing wall.
        static float ServiceStation(Road road,float arc){
            int lo=road.entry,hi=road.exit;
            while(hi-lo>1){
                int mid=lo+(hi-lo)/2;
                if(road.PitArc(mid)<arc)lo=mid;
                else hi=mid;
            }
            return lo+Mathf.InverseLerp(road.PitArc(lo),road.PitArc(hi),arc);
        }

        static V2 ServiceCentre(Road road,float s)=>road.ServicePoint(s,road.FastLane(s,road.At(s).lane));

        static Vector3 ServiceRail(Road road,float s,float side,float height){
            var sample=road.At(s);
            float lane=road.FastLane(s,sample.lane);
            var right=(ServiceCentre(road,s+.84f)-ServiceCentre(road,s-.84f)).Unit.Right;
            road.ServiceProfile(s,lane,sample,out var baseY,out _,out var tilt);
            return (road.ServicePoint(s,lane)+right*side).XYZ(baseY-tilt*side+height);
        }

        Road railRoad;
        Vector4[] entryRail,exitRail;

        // A one-metre rail with a short spatial filter keeps small changes
        // in the surveyed curvature from turning into a rapid zoom. Filter
        // in metres, not time, so the result is independent of speed and FPS.
        static Vector4[] BuildServiceRail(Road road,bool leaving){
            int count=Mathf.CeilToInt(road.PitArc(road.exit))+1;
            var raw=new Vector4[count];
            float sign=leaving?-1:1;
            float marker=road.PitArc(leaving?road.limitOut:road.limitIn);
            for(int arc=0;arc<count;arc++){
                float line=SMath.Smooth((arc-marker+35)/70);
                float wide=leaving?line:1-line;
                var p=ServiceCentre(road,ServiceStation(road,arc));
                var a=ServiceCentre(road,ServiceStation(road,arc+sign*6));
                var b=ServiceCentre(road,ServiceStation(road,arc+sign*12));
                float bend=(b-a).Unit.Dot((a-p).Unit.Right)*sign;
                float curve=SMath.Smooth((Mathf.Abs(bend)-.035f)/.32f);
                float reach=Mathf.Lerp(12.6f+3.35f*wide,7.1f,curve);
                float station=ServiceStation(road,arc+reach*sign);
                float lateral=Mathf.Lerp(-road.side*(1.85f+.31f*wide),-Mathf.Sign(bend)*1.42f,curve);
                if(road.ClubApron){
                    // Tsukuba's team consoles overhang the fast lane.
                    float consoles=SMath.Smooth((station+117)/28)*SMath.Smooth((127-station)/19);
                    lateral=Mathf.Lerp(lateral,.46f,consoles);
                }
                float altitude=1.83f+.31f*wide+(leaving?.26f:0);
                var point=ServiceRail(road,station,lateral,altitude);
                if(!leaving&&road.code=="LS"){
                    // The inside of the Andretti hairpin folds back on
                    // itself. Swing across the open apron over a wider arc
                    // than the car instead of whipping round its tight line.
                    float d=arc-road.PitArc(-325);
                    float hold=SMath.Smooth((37-Mathf.Abs(d))/14);
                    if(hold>0){
                        float yaw=Mathf.Lerp(-22,-141,SMath.Smooth((d+24)/48));
                        var jib=ServiceRail(road,ServiceStation(road,arc),0,3.44f)
                            +V2.Heading(yaw*Mathf.Deg2Rad).XYZ()*11.5f;
                        point=Vector3.Lerp(point,jib,hold);
                    }
                }
                float room=road.code=="YM"&&station>304&&station<540?3.22f-altitude:2.4f;
                raw[arc]=new Vector4(point.x,point.y,point.z,point.y+room);
            }
            var path=new Vector4[count];
            for(int i=0;i<count;i++){
                float weight=0;
                for(int j=-10;j<=10;j++){
                    float w=SMath.Smooth(1-Mathf.Abs(j)/11f);
                    path[i]+=raw[Mathf.Clamp(i+j,0,count-1)]*w;weight+=w;
                }
                path[i]/=weight;
            }
            return path;
        }

        Vector4 ServicePosition(Road road,float arc,bool leaving){
            if(railRoad!=road){
                railRoad=road;
                entryRail=exitRail=null;
            }
            var path=leaving?(exitRail??=BuildServiceRail(road,true)):(entryRail??=BuildServiceRail(road,false));
            int i=Mathf.Clamp((int)arc,0,path.Length-2);
            return Vector4.Lerp(path[i],path[i+1],arc-i);
        }

        // Keep a moving shot clear of the car ahead or the next car being
        // serviced. Measure longitudinal overlap and line of sight separately
        // to avoid an abrupt jump when somebody drives past a parked car.
        float ServiceTraffic(RoadCar car,in CarPose pose,Vector3 eye,Vector3 focus,float apron,float side){
            if(rig.field==null)return 0;
            var sight=eye-focus;sight.y=0;
            float run=Mathf.Max(1,sight.magnitude);
            var forward=sight/run;
            float lift=0;
            foreach(var other in rig.field){
                if(other==null||other==car||!other.root||!other.root.gameObject.activeInHierarchy)continue;
                var offset=other.pose.center-focus;
                if(offset.sqrMagnitude>31*31||Mathf.Abs(offset.y)>4)continue;
                offset.y=0;
                float depth=Vector3.Dot(offset,forward);
                float lateral=(offset-forward*depth).magnitude;
                float near=SMath.Smooth((3.74f-lateral)/2.24f);
                float passage=SMath.Smooth(depth/3.7f)*SMath.Smooth((run+9-depth)/7);
                // A through car crosses the lens in a fraction of a second.
                // Raise the crane before it arrives, not at the crossing.
                float across=side*Vector3.Dot(offset,pose.Right);
                float along=Mathf.Abs(Vector3.Dot(offset,pose.Forward));
                float fast=SMath.Smooth((across-.2f)/1.67f)*SMath.Smooth((8.6f-across)/2.65f);
                float passing=fast*SMath.Smooth((20-along)/13);
                lift=Mathf.Max(lift,Mathf.Lerp(near*passage,passing,apron));
            }
            return lift;
        }

        // One continuous dolly. The exact same time and station give the
        // exact same shot in live driving, a seek, or a reversed replay.
        internal void ServiceShot(Road road,Motion state,RoadCar car,Viewpoint mode,float aspect,float fovOffset,
            out Vector3 eye,out Vector3 aim,out float fov){
            var pose=state.pose;
            var pos=pose.center;
            float local=road.Signed(state.station);
            float stall=float.IsNaN(state.stall)?road.box:state.stall;
            float arc=road.PitArc(local),bay=road.PitArc(stall);
            float distance=Mathf.Abs(arc-bay);
            bool leaving=arc>bay;
            float side=-road.side;
            float toMerge=road.PitArc(road.exit)-arc;

            // Run slightly ahead of the nose on approach and behind the
            // tail on departure. A short rail fits the tighter service links.
            float marker=road.PitArc(leaving?road.limitOut:road.limitIn);
            float line=SMath.Smooth((arc-marker+35)/70);
            float wide=leaving?line:1-line;
            var rail=ServicePosition(road,arc,leaving);

            // Ease to the service mark before the driver turns across the
            // lane. The wheel team's original arc runs through the stop.
            // On a short stop hold the crane at the last service angle and
            // let the car pass it. Never rush the rest of the wheel swing.
            float apron=SMath.Smooth((20-distance)/14);
            float progress=Mathf.Clamp01(state.serviceClock/Session.ServiceSeconds);
            float swing=SMath.Smooth(progress);
            float broadside=Mathf.Sin(Mathf.PI*swing);
            float supply=SMath.Smooth((state.serviceClock-Session.ServiceSeconds)/10);
            eye=rail;
            if(apron>0){
                var floor=road.At(stall);
                float park=road.Bay(stall,stall,floor.lane);
                road.ServiceProfile(stall,park,floor,out var level,out _,out _);
                var mark=road.ServicePoint(stall,park).XYZ(level);
                var path=ServiceCentre(road,stall+1)-ServiceCentre(road,stall-1);
                float anchor=SMath.Smooth((distance-.24f)/(leaving?8.8f:4.8f));
                var turn=Quaternion.Slerp(pose.Orientation,Quaternion.LookRotation(path.XYZ()),anchor);
                var crane=Vector3.Lerp(pos,mark,anchor)+turn*new Vector3(
                    side*(3.28f+.89f*broadside+.49f*supply),
                    1.77f+.547f*swing-.43f*supply,
                    Mathf.Lerp(3.96f,-3.77f,swing)-2.4f*supply);
                eye=Vector3.Lerp(rail,crane,apron);
            }
            var body=car.MotionBounds;
            float centred=SMath.Smooth(distance/10);
            aim=pos+Vector3.up*Mathf.Lerp(.84f,1.08f,centred)
                +pose.Forward*(car.model.BumperBias*.7f);
            float traffic=ServiceTraffic(car,pose,eye,aim,apron,side);
            eye.y+=traffic*Mathf.Lerp(1.74f,1.17f,apron);
            eye.y=Mathf.Min(rail.w,Mathf.Max(eye.y,pos.y+1.24f));
            aim.y=Mathf.Min(aim.y,eye.y-.026f);

            // Match the original wheel-service focal length and pull out
            // gradually on the run to the limiter and the merge.
            float stopGate=2.21f+.54f*broadside+.73f*supply;
            float gate=Mathf.Lerp(stopGate,2.96f+.26f*wide,centred);
            float lens=gate/Mathf.Max(1,Vector3.Distance(eye,aim));
            float fit=FitBox(eye,pose,aim,body.center,body.extents,aspect);
            lens=RoundMax(lens,fit*Mathf.Lerp(1.17f,1.72f,centred),lens*.14f);
            fov=2*Mathf.Rad2Deg*Mathf.Atan(lens);

            // Align a chase camera before the driver regains control. For
            // onboard views keep the external shot until the actual handover.
            if(leaving&&toMerge<36&&mode is Viewpoint.Chase or Viewpoint.Near){
                float settle=SMath.Smooth((36-toMerge)/29);
                bool far=mode==Viewpoint.Chase;
                float speed=SMath.Smooth((pose.speed-8)/62);
                float d=(far?6.13f:4.93f)+.226f*speed;
                var q=Quaternion.Euler(-Mathf.Atan(pose.pitch)*Mathf.Rad2Deg,pose.yaw*Mathf.Rad2Deg,0);
                eye=Vector3.Lerp(eye,pos+q*new Vector3(0,far?1.94f:1.481f,car.model.BumperBias-d),settle);
                aim=Vector3.Lerp(aim,pos+q*new Vector3(0,far?.637f:.599f,far?3.046f:2.552f),settle);
                fov=Mathf.Lerp(fov,(far?51.5f:52.61f)+speed*5.241f+fovOffset,settle);
            }
        }
    }
}
