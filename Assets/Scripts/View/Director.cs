using System;
using UnityEngine;

namespace SimGT
{
    public enum Viewpoint{Chase,Near,Bonnet,Cockpit,Bumper,Trackside,Passenger,Centre,Free}

    public static class Viewpoints
    {
        public static bool Orbits(this Viewpoint v)=>v==Viewpoint.Chase||v==Viewpoint.Near;
        public static bool CanLook(this Viewpoint v)=>v.Orbits()||v.InCar()||v==Viewpoint.Bonnet||v==Viewpoint.Bumper;
        public static bool InCar(this Viewpoint v)=>v==Viewpoint.Cockpit||v==Viewpoint.Passenger||v==Viewpoint.Centre;
    }

    public sealed partial class Director
    {
        readonly LightingRig rig;
        Camera Camera=>rig.camera;
        public float azimuth=40, elevation=13, radius=7.65f;
        internal float rangeCheck; // Fixed framing across the cascades, player QA only.
        public float press,zoom=1,exposure=1,aperture,tilt;
        public Vector2 offset;
        float direction,height,forwardPitch,bank,slideView;
        internal RideResponse ride;
        Vector3 lastCenter;
        int lastMode=-99;
        string site;
        Vector4[] lenses, startLenses;
        Vector4 lastLens;
        bool reset=true;
        internal bool CutThisFrame{get;private set;}
        float lastHeading;
        public Director(LightingRig rig){this.rig=rig;}
        public void Cut(){reset=true;}
        public void Prepare(Road road){
            if(site==road.code)return;
            var source=Resources.Load<TextAsset>("Courses/"+road.code+"TV");
            byte[] blob=source?source.bytes:null;
            if(blob==null||blob.Length!=road.length*48)
                throw new InvalidOperationException("Missing broadcast camera table for "+road.code);
            lenses=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,Vector4>(blob.AsSpan()).ToArray();
            var grid=Resources.Load<TextAsset>("Courses/"+road.code+"Grid");
            if(!grid||grid.dataSize!=384*16)
                throw new InvalidOperationException("Missing grid camera table for "+road.code);
            startLenses=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,Vector4>(grid.bytes.AsSpan()).ToArray();
            site=road.code;
            Cut();
        }
        static float Blend(float dt,float k)=>1-Mathf.Exp(-dt*k);
        // Each detent changes apparent size by the same ratio. A return
        // stroke undoes it, and close views keep precise lamp framing.
        float scrollTime,scrollBudget=2,scrollSign;
        internal float DetailZoom(float steps,int percent,float now){
            if(steps==0)return 0;
            // A long inertial gesture can deliver full-scale events on
            // every frame. Accept isolated detents immediately, but limit
            // sustained travel. Do not queue motion after finger release.
            if(scrollSign*steps<0)scrollBudget=2;
            scrollSign=Mathf.Sign(steps);
            scrollBudget=Mathf.Min(2,scrollBudget+14*Mathf.Max(0,now-scrollTime));
            scrollTime=now;
            float accepted=Mathf.Min(scrollBudget,Mathf.Abs(steps));
            scrollBudget-=accepted;
            return radius*(1-Mathf.Exp(-accepted*scrollSign*percent*.00081f))/.428f;
        }
        public void Turn(float dx,float dy,float wheel,bool studio){
            if(studio)directTime=.33f;
            azimuth+=dx*(studio?.226f:.252f);
            elevation=Mathf.Clamp(elevation+dy*.181f,studio?3:1.5f,studio?31.5f:84);
            if(studio)radius=Mathf.Clamp(radius-wheel*.428f,3.11f,12.61f);
            else zoom=Mathf.Clamp(zoom-wheel*.085f,.46f,2.91f);
        }
        static Vector3 Boom(float yaw,float pitch){
            float p=pitch*Mathf.Deg2Rad,y=yaw*Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(y)*Mathf.Cos(p),Mathf.Sin(p),Mathf.Cos(y)*Mathf.Cos(p));
        }
        // Critically damped detents. A reversal changes only the target,
        // preserving the camera's angular speed even halfway round the car.
        float standYaw,standPitch,standRange,standAngle,standHeight;
        float vyaw,vpitch,vrange,vangle,vheight;
        Vector3 aimAt,aimVelocity;
        public Vector3 feature;
        bool standSet;
        float directTime;
        public void Arrival(float swing=0){
            standSet=false;
            standYaw=azimuth+swing;
            feature=Vector3.zero;
        }
        // Measure zoom on the visible surface. When circling from a nearby
        // hub to the opposite bumper, the old focal point is behind the
        // entire car. Apply a continuous dolly to the inspection distance
        // so movement, pitch and wheel zoom stay under the user's control.
        internal static float OpticalDistance(Bounds hull,Vector3 aim,Vector3 axis,float requested){
            Vector3 extent=hull.extents,offset=aim-hull.center;
            float foremost=extent.x*Mathf.Abs(axis.x)+extent.y*Mathf.Abs(axis.y)+
                extent.z*Mathf.Abs(axis.z)-Vector3.Dot(offset,axis);
            float gap=requested*.456f-foremost;
            // Smooth positive part with a continuous derivative through the
            // transition, negligible above the normal working distance.
            return requested+.5f*(Mathf.Sqrt(gap*gap+.043f)-gap);
        }
        public void Studio(RoadCar car,float slide,float dt,bool autoRotate,bool detail,bool gallery=false,bool dark=false){
            rig.RoomLights(detail&&dark);
            rig.FocusCar(car);car.Inside(false);
            float d=car.model.BumperBias;
            if(autoRotate)azimuth+=dt*4.7f;
            Vector3 target=new Vector3(0,.692f,d)+feature;
            var cam=Camera;
            float angle=detail?24.52f:gallery?35.06f:28.64f;
            float vertical=gallery?-.21f:slide>.158f?-.128f:0;
            float damp=directTime>0?.047f:.246f;
            directTime-=dt;
            if(!standSet||dt<=0){
                if(dt<=0)standYaw=azimuth;
                standPitch=elevation+(dt<=0?0:2.24f);
                standRange=radius+(dt<=0?0:.63f);
                standAngle=angle;standHeight=vertical;
                vyaw=vpitch=vrange=vangle=vheight=0;
                aimAt=target;aimVelocity=Vector3.zero;
                standSet=true;
            }
            standYaw=Mathf.SmoothDampAngle(standYaw,azimuth,ref vyaw,damp,230,dt);
            standPitch=Mathf.SmoothDamp(standPitch,elevation,ref vpitch,damp,114,dt);
            standRange=Mathf.SmoothDamp(standRange,radius,ref vrange,damp,24,dt);
            standAngle=Mathf.SmoothDamp(standAngle,angle,ref vangle,.212f,53,dt);
            standHeight=Mathf.SmoothDamp(standHeight,vertical,ref vheight,.194f,1.65f,dt);
            aimAt=Vector3.SmoothDamp(aimAt,target,ref aimVelocity,.221f,9.33f,dt);
            float yaw=standYaw*Mathf.Deg2Rad;
            float span=Mathf.Abs(Mathf.Sin(yaw))*car.model.length+Mathf.Abs(Mathf.Cos(yaw))*car.model.width;
            float limit=detail?5.04f:slide>.16f?4.02f:5.31f;
            float distance=standRange*Mathf.Max(1,span/limit);
            Vector3 beam=Boom(standYaw,standPitch);
            var envelope=car.MotionBounds;
            envelope.center=car.hull.TransformPoint(envelope.center);
            envelope.Expand(new Vector3(.04f,.17f,.06f));
            float optic=OpticalDistance(envelope,aimAt,beam,distance);
            Vector3 eye=aimAt+beam*optic;
            cam.transform.position=eye;
            cam.transform.LookAt(aimAt);
            float aspect=Mathf.Clamp(cam.aspect,1.21f,2.5f);
            float framing=standAngle*Mathf.Max(1,1.75f/aspect);
            cam.fieldOfView=framing;
            cam.nearClipPlane=.064f;
            // A subtle off-axis composition leaves the vehicle in the clean
            // portion of the frame without distorting the lens.
            cam.ResetProjectionMatrix();
            var proj=cam.projectionMatrix;
            proj.m02=-2*slide;
            proj.m12=standHeight;
            cam.projectionMatrix=proj;
            cam.transform.Rotate(1.65f,0,0,Space.Self);
            rig.film.focalDistance=(eye-aimAt).magnitude;
            rig.film.aperture=detail?1.173f:rig.gallery?.843f:0;
            rig.film.exposure=(rig.gallery?.857f:1.01f)*exposure;
            rig.film.motion=0;rig.film.rain=0;rig.seeBehind=false;
            rig.Capture(Vector3.zero,Vector3.up);
        }
        // A 36 mm horizontal gate keeps focal lengths meaningful on both
        // 16:9 and 16:10 displays. Moving the eye with a lens change keeps
        // the car's scale while distant objects grow relative to it.
        static readonly int[] photoLenses={24,35,40,50,70,85,105,135,200};
        const int normalLens=2;
        int photoLens=normalLens;
        internal int FocalMM=>photoLenses[photoLens];
        internal void StepLens(int direction){
            int next=Mathf.Clamp(photoLens+direction,0,photoLenses.Length-1);
            if(photoLens==next)return;
            photoLens=next;
            Cut();
        }
        public void PhotoDefault(){
            photoLens=normalLens;
            azimuth=137;elevation=10;zoom=1;offset=Vector2.zero;aperture=.81f;exposure=1;tilt=0;
            Cut();
        }
        float PhotoArm(RoadCar car,Vector3 drift,Vector3 target){
            float range=6.861f*zoom*FocalMM/photoLenses[normalLens];
            // Clear the visible body on a wide lens, including an angled,
            // low shot. Preserve the user's azimuth and the pan offset.
            var bounds=car.MotionBounds;
            var inv=Quaternion.Inverse(car.hull.rotation);
            Vector3 d=inv*drift,localAim=inv*(target-car.hull.position),e=bounds.extents;
            float near=Vector3.Dot(bounds.center-localAim,d)+Mathf.Abs(d.x)*e.x+
                       Mathf.Abs(d.y)*e.y+Mathf.Abs(d.z)*e.z+.23f;
            float gap=range-near;
            return near+.5f*(gap+Mathf.Sqrt(gap*gap+.011f));
        }
        // At 135-200 mm the eye can be well beyond a second kerb. Trace
        // the line to the tyre, not just the height at the end of the arm.
        // Raise the eye only as the segment approaches a retaining fence.
        static void PhotoSight(Road road,Motion state,Vector3 target,ref Vector3 eye){
            Vector3 ray=eye-target;
            float flat=Mathf.Sqrt(ray.x*ray.x+ray.z*ray.z);
            if(flat<8.5f)return;
            int steps=Mathf.CeilToInt(flat*.69f);
            float station=state.station,required=eye.y;
            for(int j=1;j<=steps;j++){
                float t=(float)j/steps;
                if(t*flat<3)continue;
                var spot=target+ray*t;
                station=road.Project(new V2(spot.x,spot.z),station,out float off,out var patch);
                float edge=(off>0?patch.right:patch.left)-Mathf.Abs(off);
                float fence=SMath.Smooth((2.4f-edge)/2.6f)*(1-SMath.Smooth((-edge-2.5f)/5f));
                float deck=patch.Elevation(Mathf.Clamp(off,-patch.left,patch.right));
                float foot=target.y-.64f;
                float safe=deck+.23f+fence*5.73f;
                // Very close edges shade the foreground, but should not
                // suddenly send the eye vertically above the vehicle.
                float rise=Mathf.Min((safe-foot)/t,flat*.87f);
                required=Mathf.Max(required,foot+rise*SMath.Smooth((flat*t-3)/3f));
            }
            eye.y=Mathf.Lerp(eye.y,required,SMath.Smooth((flat-8.5f)/5));
        }
        // Independent service links can pass many metres above or below
        // the asphalt. Constrain an orbit in the local cross-section of
        // the link, including during the blend at either end of the pit.
        bool ServiceLens(Road road,in Motion state,ref Vector3 eye,float minHeight){
            if(!state.serviceLane)return false;
            float at=road.Signed(state.station);
            if(!road.OnLink(at)&&!road.OnLink(at+7)&&!road.OnLink(at-7))return false;
            V2 flat=new V2(eye.x,eye.z);
            V2 P(float u)=>road.ServicePoint(u,road.At(u).lane);
            for(int i=0;i<4;i++){
                V2 chord=P(at+.43f)-P(at-.43f);
                float step=(flat-P(at)).Dot(chord)*.86f/Mathf.Max(.034f,chord.Sq);
                at+=Mathf.Clamp(step,-7,7);
                if(Mathf.Abs(step)<.003f)break;
            }
            var sample=road.At(at);
            V2 right=(P(at+.53f)-P(at-.53f)).Unit.Right;
            road.ServiceProfile(at,sample.lane,sample,out float baseY,out _,out float tilt);
            float side=(flat-P(at)).Dot(right);
            bool narrow=road.code=="YM"&&at>290&&at<721;
            float edge=narrow?2.54f:3.1f;
            V2 wall=right*(Mathf.Clamp(side,-edge,edge)-side);
            eye.x+=wall.x;eye.z+=wall.z;
            baseY-=tilt*Mathf.Clamp(side,-edge,edge);
            eye.y=Mathf.Max(baseY+minHeight,eye.y);
            if(narrow&&at>322&&at<527){
                float roof=SMath.Smooth((at-322)/26)*SMath.Smooth((527-at)/29);
                eye.y=Mathf.Lerp(eye.y,Mathf.Min(baseY+3.48f,eye.y),roof);
            }
            return true;
        }
        public void Track(Road road,Motion state,RoadCar car,Pilot pilot,Viewpoint mode,bool backwards,float dt,
            bool photo=false,float hit=0,bool pitCamera=true,Replay tape=null,int subject=0,float launch=0,
            float formation=0,bool broadcast=false,float startClock=-1,bool study=false,float motionClock=-1)
        {
            rig.FocusCar(car);
            var pose=state.pose;
            var cam=Camera;
            cam.ResetProjectionMatrix();
            Vector3 pos=pose.center;
            var sample=road.At(state.station);
            if(state.serviceLane){
                float local=road.Signed(state.station);
                if(road.OnLink(local)){
                    road.ServiceProfile(local,sample.lane,sample,out sample.height,out sample.grade,out sample.bank);
                    sample.t=V2.Heading(pose.yaw);
                }
            }
            bool inPit=pitCamera&&!photo&&launch<=0&&formation<=0&&mode!=Viewpoint.Free&&
                (tape==null||mode==Viewpoint.Trackside)&&(state.serviceLane||state.pit>=0);
            bool countdown=startClock>=0&&launch<=0&&!photo&&!inPit&&!backwards&&tape==null&&!broadcast&&mode.CanLook();
            int shot=countdown?CountdownShot(startClock,study,mode):inPit||backwards||photo?0:GridShot(launch,mode);
            bool glide=shot==1&&mode.Orbits();
            int variant=shot>0&&!glide?(countdown?140:120)+shot:inPit?91:backwards?87:(int)mode;
            bool snap=reset||lastMode!=variant||(lastCenter-pos).sqrMagnitude>225;
            bool jump=snap;
            float heading=pose.yaw*Mathf.Rad2Deg;
            float change=snap?0:Mathf.DeltaAngle(lastHeading,heading);
            lastHeading=heading;
            // Only the boom trails the yaw. A cut or manual orbit hands
            // framing back immediately, with no delayed steering input.
            bool follow=mode.Orbits()&&!photo&&!backwards&&!inPit&&shot==0;
            float flex=follow?(pilot.chaseFlex+50)*.01f:0;
            float prior=Mathf.DeltaAngle(direction,heading-change);
            float lag=follow&&!snap?ChaseResponse.Offset(prior,change,dt,pose.speed,flex):0;
            direction=heading-lag*(1-OrbitWeight);
            float slope=Mathf.Atan(sample.grade)*Mathf.Rad2Deg;
            float pitchTarget=Mathf.Lerp(slope,Mathf.Atan(pose.pitch)*Mathf.Rad2Deg,.316f);
            forwardPitch=snap?pitchTarget:Mathf.Lerp(forwardPitch,pitchTarget,Blend(dt,8.66f));
            float yawRate=dt>0?change/dt:0;
            bank=snap?0:Mathf.Lerp(bank,Mathf.Clamp(-pose.steer*pose.speed*1.08f-yawRate*.0045f,-2.01f,2.01f),Blend(dt,3.84f));
            height=snap?pos.y:Mathf.Lerp(height,pos.y,Blend(dt,17.71f));
            height=pos.y+Mathf.Clamp(height-pos.y,-.142f,.142f);
            float speed=Mathf.SmoothStep(0,1,Mathf.Clamp01((pose.speed-8)/62));
            float fov=57;
            Vector3 aim=pos+Vector3.up*.791f,eye=pos;
            Vector3 up=Vector3.up;
            float roll=0;
            var normal=new Vector3(-sample.Slope.x,1,-sample.Slope.z).normalized;
            var frame=Quaternion.Euler(-forwardPitch,direction,0);
            bool inside=shot==0&&!backwards&&!inPit&&mode.InCar();
            bool rollingView=motionClock>=0&&!photo&&!backwards&&!inPit&&shot==0&&mode.CanLook()&&
                !state.serviceLane&&formation<=0&&launch<=0;
            if(rollingView){
                var t=pose.travel;
                ride.Advance(motionClock,snap,pilot.rideMotion,pose.speed,t.x,t.y,t.z,t.w,
                    Mathf.Max(pose.impact,hit));
            }else ride=default;
            float sight=mode.Orbits()?1-OrbitWeight:1-SMath.Smooth((headAngle.magnitude-4)/40);
            // A rival shares its rendering layer with the rest of the grid.
            // Place its rear lens outside the wing so we can keep both car
            // layers visible, including our own car when it is following.
            bool rival=broadcast&&subject!=0;
            float tail=rival?car.MotionBounds.min.z-.06f:0;
            car.Inside(inside,mode==Viewpoint.Cockpit);
            cam.cullingMask=VFX.AllMask;
            cam.nearClipPlane=.093f;
            Vector3 subjectFocus=default;
            float iris=0;
            if(shot>0&&!glide){
                if(countdown)CountdownPose(road,state,car,cam.aspect,startClock,study,shot,
                    out eye,out aim,out fov,out subjectFocus,out iris);
                else StartingPose(shot,launch,false,ref eye,ref aim,ref fov,ref roll,out subjectFocus,out iris);
            }else if(inPit){
                ServiceShot(road,state,car,mode,cam.aspect,pilot.fov,out eye,out aim,out fov);
            }else if(backwards){
                eye=pos+pose.Orientation*new Vector3(0,1.045f,rival?tail:-1.43f);
                aim=eye+pose.Orientation*new Vector3(0,-.041f,-1);
                fov=68;
                if(!rival)cam.cullingMask&=~(1<<VFX.Own);
            }else if(mode==Viewpoint.Trackside){
                Prepare(road);
                Compose(road,state,car.model,cam.aspect,tape,subject,rig.climate.clock,out eye,out aim,out fov,ref jump,broadcast);
            }else if(mode==Viewpoint.Free){
                var drift=pose.Heading*Boom(azimuth,elevation);
                aim=pos+pose.Orientation*new Vector3(0,.661f,car.model.BumperBias);
                eye=aim+drift*(photo?PhotoArm(car,drift,aim):6.861f*zoom);
                var orient=Quaternion.LookRotation(aim-eye);
                aim+=orient*new Vector3(offset.x,offset.y,0);
                roll=tilt;fov=photo?2*Mathf.Rad2Deg*Mathf.Atan(18/(cam.aspect*FocalMM)):28;
                // Clamp an orbit camera to the inside of retaining walls.
                if(!ServiceLens(road,state,ref eye,.145f)){
                    V2 flat=new V2(eye.x,eye.z);
                    // Project() refines the station by at most 15 m. Start
                    // distant telephoto views at their predicted road position.
                    float guess=state.station;
                    if(photo)guess+=sample.t.Dot(flat-sample.p);
                    road.Project(flat,guess,out float off,out Sample patch);
                    eye.y=Mathf.Max(eye.y,patch.Elevation(off)+.137f);
                    float margin=(off>0?patch.right:patch.left)-Mathf.Abs(off);
                    float over=SMath.Smooth((1.66f-margin)/1.53f);
                    eye.y+=over*Mathf.Max(0,patch.height+4.66f-eye.y);
                    if(photo)PhotoSight(road,state,pos+pose.Orientation*new Vector3(0,.661f,car.model.BumperBias),ref eye);
                }
                ClearLens(car,ref eye,snap,dt);
            }else if(inside){
                bool rider=mode==Viewpoint.Passenger,high=mode==Viewpoint.Centre;
                float turn=Mathf.Clamp(pose.steer*17.3f,-6,6);
                float seatYaw=rider?Mathf.Sign(car.model.driverX)*14.6f:0;
                float nod=high?5.7f:rider?5.2f:2.35f;
                var q=Quaternion.Euler(-pose.pitch*Mathf.Rad2Deg*(high?1:.83f),
                    heading+(high?0:turn*(rider?.526f:1)),Mathf.Atan(pose.roll)*Mathf.Rad2Deg*(high?1:road.Superspeedway?.873f:.55f));
                q*=Quaternion.Euler(nod+headAngle.y,seatYaw+headAngle.x,0);
                float mount=sight*(high?.38f:1f);
                q*=Quaternion.Euler(ride.Pitch*mount,0,ride.Roll*mount);
                eye=car.SeatPoint(mode)+pose.Orientation*new Vector3(0,ride.Lift*mount,ride.Fore*mount);
                aim=eye+q*Vector3.forward;
                up=q*Vector3.up;
                float neutral=(high?64:rider?69:66.5f)+pilot.fov;
                fov=neutral+speed*(high?0:2.3f)+ride.Width*.47f*mount;
                cam.nearClipPlane=.023f;
                Rect pane=car.mirrors.Project(car.hull.InverseTransformPoint(eye),nod,seatYaw,neutral,cam.aspect);
                rig.Behind(pos+pose.Orientation*new Vector3(0,car.model.eye+.04f,rival?tail:-1.81f),
                    pose.Orientation*Quaternion.Euler(2,180,0),pane,includeOwn:rival);
            }else if(mode==Viewpoint.Bonnet||mode==Viewpoint.Bumper){
                bool high=mode==Viewpoint.Bonnet;
                var q=Quaternion.Euler(-pose.pitch*Mathf.Rad2Deg*.73f-forwardPitch*.27f,heading,Mathf.Atan(pose.roll)*Mathf.Rad2Deg*(road.Superspeedway?.747f:.382f));
                eye=pos+pose.Orientation*(high?new Vector3(0,car.model.height-.122f,1.031f):new Vector3(0,.387f,car.model.bumper+.187f));
                q*=Quaternion.Euler(headAngle.y,headAngle.x,0);
                q*=Quaternion.Euler(ride.Pitch*.5f*sight,0,ride.Roll*.43f*sight);
                aim=eye+q*new Vector3(0,high?-.07f:-.017f,1);
                up=q*Vector3.up;
                fov=(high?61:65)+speed*3+pilot.fov+.71f*ride.Width*sight;
                if(!high&&!rival)cam.cullingMask&=~(1<<VFX.Own);
            }else{
                bool far=mode==Viewpoint.Chase;
                // In a drift tune let the chase boom follow part of the path
                // angle. Keep the exit and the sliding rear axle in view,
                // then hand the full orbit back to manual look immediately.
                float slip=Mathf.Abs(pose.driftAngle);
                float sliding=SMath.Smooth((slip-6f)/14f)*SMath.Smooth((pose.speed-5)/8f)*
                    SMath.Smooth((63f-slip)/24f);
                float desired=Mathf.Clamp(pose.driftAngle*.51f,-15,15)*sliding;
                slideView=snap?desired:Mathf.Lerp(slideView,desired,Blend(dt,7.2f));
                if(Mathf.Abs(slideView)>.001f)
                    frame=Quaternion.Euler(-forwardPitch,direction+slideView*(1-OrbitWeight),0);
                float distance=(far?6.13f:4.93f)+.226f*speed;
                var target=new Vector3(pos.x,height,pos.z);
                eye=target+frame*new Vector3(0,far?1.94f:1.481f,-distance+car.model.BumperBias);
                aim=target+frame*new Vector3(0,far?.637f:.599f,far?3.046f:2.552f);
                // Subtle sightline into the turn, independent of FOV and
                // boom length. Manual orbit always has absolute priority.
                float room=Mathf.Clamp01((flex-.25f)*2);
                aim+=frame*Vector3.right*(Mathf.Clamp(lag,-16,16)*(.015f*room*(1-OrbitWeight)));
                fov=(far?51.5f:52.61f)+speed*5.241f+pilot.fov+ride.Width*sight;
                eye+=frame*new Vector3(0,.77f*ride.Lift-.026f*ride.Width,.86f*ride.Fore)*sight;
                aim.y-=ride.Pitch*.041f*sight;
                OrbitEye(road,state,car,frame,target,distance,far,dt,ref eye,ref aim);
                roll=(bank*.56f+ride.Roll*.57f+(road.Superspeedway?Mathf.Atan(pose.roll)*Mathf.Rad2Deg*.273f:0))*(1-OrbitWeight);
                if(!ServiceLens(road,state,ref eye,.64f)){
                    V2 flat=new V2(eye.x,eye.z);
                    road.Project(flat,state.station-distance,out float off,out Sample patch);
                    float border=(off>0?patch.right:patch.left)-.49f;
                    if(OrbitWeight<1&&Mathf.Abs(off)>border&&Mathf.Abs((new V2(pos.x,pos.z)-sample.p).Dot(sample.t.Right))<sample.width+2.61f){
                        eye+=patch.t.Right.XYZ()*(Mathf.Sign(off)*border-off)*(1-OrbitWeight);
                    }
                    eye.y=Mathf.Max(eye.y,patch.Elevation(off)+.64f);
                }
                if(glide){
                    if(countdown)CountdownGlide(road,state,car,startClock,study,
                        ref eye,ref aim,ref fov,ref roll,out subjectFocus,out iris);
                    else StartingPose(shot,launch,true,ref eye,ref aim,ref fov,ref roll,out subjectFocus,out iris);
                }
            }
            if(!inside){
                rig.seeBehind=false;
                if((shot==0||glide)&&pilot.mirror&&mode!=Viewpoint.Free&&mode!=Viewpoint.Trackside&&!inPit)
                    rig.Behind(pos+pose.Orientation*new Vector3(0,1.15f,rival?tail:-1.719f),
                        pose.Orientation*Quaternion.Euler(2,180,0),includeOwn:rival);
            }
            if(rangeCheck>0){
                eye=aim+(eye-aim).normalized*rangeCheck;
                fov=2*Mathf.Atan(3.81f/rangeCheck)*Mathf.Rad2Deg;
            }
            Quaternion rot=Quaternion.LookRotation(aim-eye,up)*Quaternion.AngleAxis(roll,Vector3.forward);
            cam.transform.SetPositionAndRotation(eye,rot);
            cam.fieldOfView=fov;
            bool editorial=mode==Viewpoint.Free||mode==Viewpoint.Trackside||inPit;
            rig.film.aperture=shot>0?iris:photo?aperture:editorial?(mode==Viewpoint.Free?.938f:.817f):0;
            // The focal surface is a plane perpendicular to the optical
            // axis. Keep it on the near half of the body in close orbits.
            Vector3 badge=pos+pose.Orientation*new Vector3(0,car.model.height*.487f,car.model.BumperBias);
            float focus=Vector3.Dot((shot>0?subjectFocus:badge)-eye,cam.transform.forward);
            rig.film.focalDistance=Mathf.Max(.21f,focus-(editorial?.367f:0));
            rig.film.exposure=pilot.exposure*.01f*rig.metering*(photo?exposure:1);
            rig.film.rain=shot==0&&!photo&&!inPit&&(mode==Viewpoint.Bumper||mode==Viewpoint.Bonnet)?.486f*rig.climate.shower*(1-rig.shelter):0;
            CutThisFrame=jump;
            rig.film.Shutter(cam,rig.field,dt,rig.climate.clock,jump,!photo&&pilot.speedBlur);
            bool chase=mode==Viewpoint.Chase&&tape==null&&!photo&&!backwards&&!inPit&&(shot==0||glide);
            rig.Capture(pos,normal,jump,shot>0||editorial,chase);
            lastCenter=pos;lastMode=variant;reset=false;
        }
    }
}
