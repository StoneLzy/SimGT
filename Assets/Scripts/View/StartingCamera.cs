using UnityEngine;

namespace SimGT
{
    public sealed partial class Director
    {
        // One camera, three dollies. Plan the entire travel on the stationary
        // grid, including the approach to the driving camera. Never switch
        // shoulder or clamp an individual frame during the move.
        internal const float GridSeconds=3.27f;
        const float Beat=GridSeconds/3;
        internal static int GridDigit(float remaining)=>remaining>Beat*2?3:remaining>Beat?2:remaining>0?1:0;
        internal static int GridShot(float remaining,Viewpoint view)
        {
            if(remaining<=0||remaining<=(view.Orbits()?.093f:.485f))return 0;
            return GridDigit(remaining);
        }

        struct Dolly
        {
            public Vector3 from,to,look,end,focus,lastFocus;
            public float angle;
        }
        Dolly nose,shoulder,tail;

        static bool ClearTravel(Road road,Motion state,RoadCar subject,RoadCar[] field,in Dolly shot)
        {
            for(int j=0;j<5;j++){
                Vector3 e=Vector3.Lerp(shot.from,shot.to,j*.25f);
                road.Project(new V2(e.x,e.z),state.station,out float off,out var patch);
                // Stay over the paved width. A view inside the guardrail
                // can still be behind the pit boards, fences or start masts.
                float limit=Mathf.Min(patch.width,off<0?patch.left:patch.right);
                if(Mathf.Abs(off)>limit-.28f||e.y<patch.Elevation(off)+.215f)return false;
                if(subject.MotionBounds.SqrDistance(Quaternion.Inverse(state.pose.Orientation)*(e-state.pose.center))<.28f*.28f)return false;
            }
            // All eye positions and their lines to the car are inside this
            // volume in the *other* car's frame, not just the two endpoints.
            foreach(var other in field){
                if(other==null||other==subject)continue;
                Vector3 origin=other.pose.center;
                if((state.pose.center-origin).sqrMagnitude>225)continue;
                Quaternion q=Quaternion.Inverse(other.pose.Orientation);
                Bounds path=new Bounds(q*(state.pose.center-origin),Vector3.zero);
                path.Encapsulate(q*(shot.from-origin));
                path.Encapsulate(q*(shot.to-origin));
                path.Encapsulate(q*(shot.look-origin));
                path.Encapsulate(q*(shot.end-origin));
                var box=other.MotionBounds;
                box.Expand(.77f);
                if(path.Intersects(box))return false;
            }
            return true;
        }

        // Fit once across the move. A per-frame fit would pump the zoom
        // as the nearest corner passes the edge of the frame.
        static float WideAngle(in Dolly shot,CarPose p,Model m,float aspect)
        {
            float tangent=.212f;
            for(int j=0;j<3;j++){
                Vector3 eye=Vector3.Lerp(shot.from,shot.to,.5f*j);
                Quaternion q=Quaternion.Inverse(Quaternion.LookRotation(Vector3.Lerp(shot.look,shot.end,.5f*j)-eye));
                for(int i=0;i<12;i++){
                    float z=((i>>2)-1)*.484f;
                    float h=(i&2)==0?.012f:m.height*(z==0?.997f:.79f);
                    Vector3 v=q*(p.center-eye+p.Orientation*new Vector3(((i&1)-.5f)*m.width,h,m.BumperBias+z*m.length));
                    tangent=Mathf.Max(tangent,Mathf.Max(Mathf.Abs(v.x)/(.884f*aspect),Mathf.Abs(v.y)/.808f)/Mathf.Max(v.z,.25f));
                }
            }
            return 2*Mathf.Rad2Deg*Mathf.Atan(tangent);
        }

        internal bool PlanStart(Road road,Motion state,RoadCar car)
        {
            CarPose p=state.pose;
            var m=car.model;
            float aspect=Camera.aspect;
            road.Project(new V2(p.center.x,p.center.z),state.station,out float offset,out _);
            float w=m.width,h=m.height,l=m.length;
            float scale=Mathf.Clamp((w*.44f+l*.62f)/3.51f,.827f,1.063f);
            float close=Mathf.Clamp((w+h)/3.17f,.824f,1.081f);
            Vector3 front=car.HeadlampCenter(VehicleLights.Projector(car.setup.car));
            Vector3 stop=VehicleLights.BrakeCentre(car.setup.car);
            for(int pass=0;pass<4;pass++){
                float side=(offset>0?-1:1)*((pass&1)==0?1:-1);
                float reach=scale*(pass>=2?.767f:1);
                Vector3 Pos(float x,float y,float z)=>p.center+p.Orientation*new Vector3(x*side,y,m.BumperBias+z);
                // The optical centres are surveyed on the hull. Use its ride
                // and rake, including any tuning, instead of the axle plane.
                Vector3 lamp=car.hull.TransformPoint(side*front.x,front.y,front.z);
                Vector3 brake=car.hull.TransformPoint(side*stop.x,stop.y,stop.z);
                // Approach across the nose at lamp level, lifting to the
                // shoulder. Focus stays on the near front wing, not the seat.
                nose=new Dolly{
                    from=Pos(1.795f*reach,.342f*h,.5f*l+2.367f*reach),
                    to=Pos(3.779f*reach,.661f*h,.5f*l+1.393f*reach),
                    look=Pos(-.047f*w,.485f*h,.069f*l),end=Pos(.021f*w,.483f*h,.082f*l),
                    focus=lamp,lastFocus=Vector3.Lerp(lamp,Pos(.418f*w,.46f*h,.326f*l),.636f)
                };
                // A short slider on a longer lens. Leave the far tail and
                // circuit soft but keep the lens glass and shut line in focus.
                shoulder=new Dolly{
                    from=Pos(.5f*w+1.656f*close,.482f*h,-.5f*l-1.113f*close),
                    to=Pos(.5f*w+.897f*close,.664f*h,-.5f*l-1.718f*close),
                    look=Vector3.Lerp(Pos(.338f*w,.507f*h,-.391f*l),brake,.37f),
                    end=Vector3.Lerp(Pos(.179f*w,.487f*h,-.435f*l),brake,.427f),
                    focus=brake,lastFocus=brake,
                    angle=2*Mathf.Rad2Deg*Mathf.Atan((m.Competition?.286f:.269f)*Mathf.Max(1,1.605f/aspect))
                };
                // Move behind the car and return the track to the centre.
                // The chase-view endpoint is evaluated by Track itself.
                tail=new Dolly{
                    from=Pos(1.265f*reach,1.356f*h,-.5f*l-2.573f*scale),
                    to=Pos(0,1.96f,-6.13f),
                    look=Pos(.011f*w,.526f*h,-.079f*l),end=Pos(0,.663f,2.644f),
                    focus=Pos(.153f*w,.54f*h,-.427f*l),lastFocus=Pos(0,.665f,-.371f*l),
                    angle=2*Mathf.Rad2Deg*Mathf.Atan(.337f*Mathf.Max(1,1.625f/aspect))
                };
                if(!ClearTravel(road,state,car,rig.field,nose)||!ClearTravel(road,state,car,rig.field,shoulder)
                    ||!ClearTravel(road,state,car,rig.field,tail))continue;
                nose.angle=WideAngle(nose,p,m,aspect);
                return true;
            }
            // An unusually obstructed, custom or narrow grid always retains
            // the chosen driving camera instead of accepting a bad shot.
            return false;
        }

        void StartingPose(int shot,float remaining,bool chase,ref Vector3 eye,ref Vector3 aim,
            ref float fov,ref float roll,out Vector3 focus,out float iris)
        {
            var line=shot==3?nose:shot==2?shoulder:tail;
            float t=Mathf.Clamp01((Beat*shot-remaining)/(shot!=1?Beat:Beat-(chase?.093f:.485f)));
            float soft=t*t*(3-2*t);
            // Cut on movement. Only the move into an actual driving view
            // slows to rest. A bonnet/seat view is never reached through metal.
            t=shot==1&&chase?1-(1-t)*(1-t)*(1+.735f*t):Mathf.Lerp(t,soft,.26f);
            if(shot==1&&chase){
                eye=Vector3.Lerp(line.from,eye,t);
                aim=Vector3.Lerp(line.look,aim,t);
                fov=Mathf.Lerp(line.angle,fov,t);
                roll*=t;
            }else{
                if(shot==1)t*=.531f;
                eye=Vector3.Lerp(line.from,line.to,t);
                aim=Vector3.Lerp(line.look,line.end,t);
                fov=line.angle+(shot==1?5.45f*t:0);
            }
            focus=Vector3.Lerp(line.focus,line.lastFocus,t);
            iris=shot==3?.674f:shot==2?.816f:.488f*(1-t);
        }
    }
}
