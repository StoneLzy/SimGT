using UnityEngine;

namespace SimGT
{
    public sealed partial class Director
    {
        // Degrees. x is an azimuth around the car for a chase rig, a head
        // angle for seat and nose cameras. y is an elevation or a nod.
        Vector2 headDrag,headAngle,headVelocity;
        float mouseHold,occlusionLift,liftVelocity;
        bool pulling;
        internal Vector2 Sight=>headAngle;
        public void ResetHead(){
            headDrag=headAngle=headVelocity=Vector2.zero;
            mouseHold=occlusionLift=liftVelocity=0;pulling=false;
        }
        public void LookAt(Vector2 deg){
            headDrag=new Vector2(Mathf.Clamp(deg.x,-105,105),Mathf.Clamp(deg.y,-32,38));
        }
        public void Head(Actions controls,Viewpoint lens,bool replay,bool clear,float dt,float mouseRate=1){
            if(dt<=0)return;
            bool orbit=lens.Orbits();
            bool free=!replay||clear;
            var delta=free?controls.glance:controls.movement;
            bool mouse=free?delta.sqrMagnitude>.012f:controls.lookHeld;
            bool seat=lens.InCar();
            float yaw=seat?105:65;
            float down=seat?38:19,up=seat?32:20;
            var stick=controls.rotate;
            float reach=stick.magnitude;
            // The Input System has already applied the device dead zone.
            // The small extra band suppresses direction jumps near neutral.
            bool tilt=reach>.127f;
            if(tilt&&free)mouse=false;
            if(controls.recenter){
                mouse=tilt=false;mouseHold=0;headDrag=Vector2.zero;
            }
            if(mouse){
                if(!pulling&&(!free||mouseHold<=0))headDrag=headAngle;
                // The pointer delta is already integrated over the frame
                // and normalised to the UI reference resolution. Only cap
                // outliers, e.g. the first report after a pointer warp.
                if(replay)headDrag+=Vector2.Scale(delta,orbit?new Vector2(.35f,.139f):new Vector2(.158f,.125f));
                else{
                    var drag=Vector2.Scale(delta,orbit?new Vector2(.158f,.072f):new Vector2(.078f,.065f));
                    headDrag+=Vector2.ClampMagnitude(drag*mouseRate,Mathf.Clamp(dt*1020f,7,43));
                }
                headDrag.x=orbit?Mathf.DeltaAngle(0,headDrag.x):Mathf.Clamp(headDrag.x,-yaw,yaw);
                headDrag.y=orbit?Mathf.Clamp(headDrag.y,-8,27):Mathf.Clamp(headDrag.y,-up,down);
                mouseHold=.54f;
            }else if(!replay){
                mouseHold=Mathf.Max(0,mouseHold-dt);
                if(mouseHold<=0||tilt)headDrag=Vector2.zero;
            }
            pulling=mouse;
            Vector2 goal=headDrag;
            if(tilt&&!mouse){
                if(orbit){
                    // A sweep through the lower half of the stick passes the
                    // nose continuously, including across +180 / -180.
                    float bearing=Mathf.Atan2(stick.x,-stick.y)*Mathf.Rad2Deg;
                    float weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.127f,.72f,reach));
                    float offset=Mathf.DeltaAngle(headDrag.x,bearing);
                    if(weight<1&&Mathf.Abs(offset)>163&&Mathf.Sign(headAngle.x)!=Mathf.Sign(offset))
                        offset=-offset;
                    goal.x=headDrag.x+offset*weight;
                }else{
                    goal+=Vector2.Scale(stick,seat?new Vector2(96,31):new Vector2(64,19));
                    goal.x=Mathf.Clamp(goal.x,-yaw,yaw);
                    goal.y=Mathf.Clamp(goal.y,-up,down);
                }
            }
            float ease=mouse?.063f:tilt?(orbit?.112f:.132f):.145f;
            float rate=orbit?935:524;
            headAngle.x=orbit
                ?Mathf.SmoothDampAngle(headAngle.x,goal.x,ref headVelocity.x,ease,rate,dt)
                :Mathf.SmoothDamp(headAngle.x,goal.x,ref headVelocity.x,ease,rate,dt);
            headAngle.y=Mathf.SmoothDamp(headAngle.y,goal.y,ref headVelocity.y,ease,390,dt);
            if(orbit)headAngle.x=Mathf.DeltaAngle(0,headAngle.x);
            else headAngle.x=Mathf.Clamp(headAngle.x,-yaw,yaw);
            if(goal==Vector2.zero&&headAngle.sqrMagnitude<.00009f)
                headAngle=headVelocity=Vector2.zero;
        }
        // Keep the car centred under manual input. Preserve the forward
        // framing, horizon damping and camera boom of ordinary racing at rest.
        // A replay can stop or seek in the middle of a pass. Test the
        // actual oriented body at the eye, with a smooth approach from
        // either side, so a low free lens cannot sit inside another car.
        float freeRaise,freeVelocity;
        public float LastClearance {get;private set;}
        float CameraEnvelope(RoadCar subject,Vector3 eye,out float floor){
            floor=0;
            float rise=0;
            if(rig.field==null)return 0;
            foreach(var rival in rig.field){
                if(rival==null||rival==subject||!rival.root||!rival.root.activeSelf)continue;
                var other=rival.pose;
                Vector3 d=eye-other.center;
                if(d.sqrMagnitude>46f)continue;
                Vector3 p=Quaternion.Inverse(other.Orientation)*d;
                var model=rival.model;
                float x=Mathf.Abs(p.x)-model.width*.5f;
                float z=Mathf.Abs(p.z-model.BumperBias)-model.length*.5f;
                float edge=Mathf.Max(x,z);
                if(edge>2.28f||p.y< -1.73f)continue;
                float height=model.height+.204f;
                float up=Mathf.Max(.57f,(other.Orientation*Vector3.up).y);
                float lift=Mathf.Max(0,(height-p.y)/up);
                float smooth=SMath.Smooth((2.28f-edge)/2.084f);
                rise=Mathf.Max(rise,lift*smooth);
                floor=Mathf.Max(floor,lift*SMath.Smooth((.944f-edge)/.813f));
            }
            return rise;
        }
        void ClearLens(RoadCar car,ref Vector3 eye,bool jump,float dt){
            float wanted=CameraEnvelope(car,eye,out float guarantee);
            if(jump||dt<=0){
                freeRaise=wanted;
                freeVelocity=0;
            }else{
                freeRaise=Mathf.SmoothDamp(freeRaise,wanted,ref freeVelocity,
                    wanted>freeRaise?.064f:.26f,16f,dt);
                freeRaise=Mathf.Max(freeRaise,guarantee);
            }
            LastClearance=freeRaise;
            eye.y+=freeRaise;
        }
        float OrbitWeight=>Mathf.SmoothStep(0,1,Mathf.Clamp01(
            Mathf.Max(Mathf.Abs(headAngle.x)/42,Mathf.Abs(headAngle.y)/15)));
        void OrbitEye(Road road,Motion state,RoadCar car,Quaternion basis,Vector3 target,
                      float boom,bool far,float dt,ref Vector3 eye,ref Vector3 aim){
            float weight=OrbitWeight;
            if(weight<=0){occlusionLift=liftVelocity=0;return;}
            float a=headAngle.x*Mathf.Deg2Rad;
            float sin=Mathf.Sin(a),cos=Mathf.Cos(a);
            float bias=car.model.BumperBias;
            var pivot=new Vector3(0,Mathf.Clamp(car.model.height*.462f,.51f,.78f),bias);
            float rise=(far?1.94f:1.481f)-pivot.y;
            float incline=Mathf.Atan2(rise,boom)+headAngle.y*Mathf.Deg2Rad;
            float arm=Mathf.Sqrt(boom*boom+rise*rise)*Mathf.Cos(incline);
            // A long road car at the edge of a low aspect-ratio display
            // needs a little extra room when broadside to the camera.
            float half=car.model.length*.5f+car.model.width*.21f;
            float fit=(half/(Mathf.Max(1.0f,Camera.aspect)*.433f)+.49f);
            arm+=Mathf.Max(0,fit-arm)*sin*sin;
            eye=target+basis*(pivot+new Vector3(arm*sin,Mathf.Tan(incline)*arm,-arm*cos));
            aim=Vector3.Lerp(aim,target+basis*pivot,weight);
            if(state.serviceLane&&road.OnLink(road.Signed(state.station))){occlusionLift=liftVelocity=0;return;}
            V2 flat=new V2(eye.x,eye.z);
            road.Project(flat,state.station-boom*cos,out float off,out Sample patch);
            float margin=(off>0?patch.right:patch.left)-.51f-Mathf.Abs(off);
            float wanted=Mathf.Max(0,patch.Elevation(off)+.7f-eye.y);
            // Rise on approach to a nearby rail instead of snapping from a
            // side profile to a place inside the door or across the fence.
            float over=SMath.Smooth((1.35f-margin)/1.83f);
            wanted=Mathf.Max(wanted,over*Mathf.Max(0,patch.height+4.37f-eye.y));
            if(rig.field!=null){
                Vector3 ray=eye-aim;
                Vector2 d=new Vector2(ray.x,ray.z);
                float inv=1/Mathf.Max(.1f,d.sqrMagnitude);
                foreach(var rival in rig.field){
                    if(rival==null||rival==car)continue;
                    Vector3 gap=rival.pose.center-aim;
                    if(gap.sqrMagnitude>110)continue;
                    // Three overlapping capsules span a rival's wheelbase.
                    // Smooth the envelope so adjacent traffic cannot pump
                    // the camera wildly during an overtake.
                    for(int i=-1;i<=1;i++){
                        Vector3 c=gap+rival.pose.Forward*(i*.235f*rival.model.length);
                        Vector2 here=new Vector2(c.x,c.z);
                        float t=Vector2.Dot(here,d)*inv;
                        if(t<.06f||t>1.37f)continue;
                        t=Mathf.Clamp(t,.17f,1);
                        float lateral=(here-d*t).magnitude-.54f*rival.model.width;
                        float cover=SMath.Smooth((1.54f-lateral)/1.6f);
                        float clearance=(c.y+rival.model.height+.254f)/t-ray.y;
                        wanted=Mathf.Max(wanted,cover*Mathf.Clamp(clearance,0,2.83f));
                    }
                }
            }
            if(dt>0)occlusionLift=Mathf.SmoothDamp(occlusionLift,wanted,ref liftVelocity,
                wanted>occlusionLift?.089f:.32f,22,dt);
            eye.y+=occlusionLift*weight;
        }
    }
}
