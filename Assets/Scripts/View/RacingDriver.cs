using UnityEngine;

namespace SimGT
{
    /// <summary>Per-model steering shaft, two-bone inverse kinematics and a
    /// continuous shuffle at large lock. All motion is reconstructed from
    /// the interpolated race pose, including when seeking a replay.</summary>
    public sealed class RacingDriver
    {
        readonly Transform body,head,torso;
        readonly Transform[] biceps=new Transform[2],sleeves=new Transform[2],hands=new Transform[2];
        readonly Vector3 column,seat,axis;
        readonly Quaternion tilt;
        readonly float grip;
        static readonly float[] radius={.17f,.159f,.161f,.166f,.17f,.17f};
        static readonly float[] rake={0,.573f,.182f,.376f,0,.20f};
        static readonly float[] reach={.524f,.562f,.554f,.577f,.521f,.523f};
        static readonly float[] height={-.01f,-.008f,-.008f,-.028f,-.014f,-.017f};
        public static Vector3 SteeringAxis(int id)=>new Vector3(0,-(id<rake.Length?rake[id]:MotorPool.Rake[id-MotorPool.First]),1).normalized;
        public RacingDriver(Transform hull,Vector3 column,int id,CoachPaint finishes,int layer,DriverCard profile=null)
        {
            var car=Model.All[id];
            this.column=column;int row=id-MotorPool.First;
            grip=row<0?radius[id]:MotorPool.GripRadius[row];
            axis=SteeringAxis(id);
            tilt=Quaternion.FromToRotation(Vector3.forward,axis);
            seat=new Vector3(car.driverX,car.eye+(row<0?height[id]:-.012f),column.z-(row<0?reach[id]:MotorPool.Reach[row]));
            var driver=VFX.Group("Driver",hull,layer).transform;
            body=VFX.Group("Seated",driver,layer).transform;
            torso=VFX.Group("HANS",body,layer).transform;
            head=VFX.Group("Helmet",body,layer).transform;
            if(car.hasKers)head.localScale=Vector3.one*.917f;
            var kit=VFX.Package("Driver");
            var properties=profile==null?null:new MaterialPropertyBlock();
            foreach(var part in kit.parts){
                Transform Draw(Transform parent){
                    var renderer=VFX.Draw(parent,part.name,part.mesh,finishes.Get(part.surface),layer,false,true);
                    Racewear.Apply(properties,renderer,part.name,profile);
                    return renderer.transform;
                }
                if(part.name=="Harness"){Draw(torso);continue;}
                if(part.name=="Helmet"||part.name=="Visor"||part.name=="Gasket"){
                    Draw(head);continue;
                }
                for(int j=0;j<2;j++){
                    var t=Draw(driver);
                    switch(part.name){
                        case "Upper arm":biceps[j]=t;break;
                        case "Forearm":sleeves[j]=t;break;
                        case "Glove":hands[j]=t;if(j==0)t.localScale=new Vector3(-1,1,1);break;
                    }
                }
            }
        }
        public void Distance(bool far){
            // The helmet and harness remain visible in an open car.
            for(int j=0;j<2;j++){
                biceps[j].gameObject.SetActive(!far);
                sleeves[j].gameObject.SetActive(!far);
                hands[j].gameObject.SetActive(!far);
            }
        }
        public void Cockpit(bool inside)=>body.gameObject.SetActive(!inside);
        static void Segment(Transform t,Vector3 from,Vector3 to,Vector3 top){
            Vector3 dir=to-from;
            t.localPosition=from;
            t.localRotation=Quaternion.LookRotation(dir,top);
            t.localScale=new Vector3(1,1,dir.magnitude/.30f);
        }
        internal static float GripAngle(float angle,int hand,out float release){
            float a=Mathf.Abs(angle);
            // Hold 9 and 3 through normal corners. At hairpin lock the
            // upper hand regrips first while the lower hand keeps control.
            float start=hand*Mathf.Sign(angle)>0?67:108;
            release=0;
            if(a<=start)return angle;
            const float sector=108;
            float part=Mathf.Repeat((a-start)/sector,1);
            float k=Mathf.Clamp01(part/.345f);
            // No snapping at either end of a regrip. Staggered windows
            // ensure that one hand is always in contact with the rim.
            release=16*k*k*(1-k)*(1-k);
            return Mathf.Sign(angle)*(start+sector*(part-Mathf.SmoothStep(0,1,k)));
        }
        public void Pose(in CarPose p,float angle){
            float g=Mathf.Clamp(p.speed*p.steer*.349f,-1,1);
            float reach=Mathf.Clamp(p.steer*8.8f,-3.7f,3.7f);
            float brake=p.brake*Mathf.Clamp01(p.speed*.26f);
            // Lean from the restrained hips. The strap buckle stays in
            // the seat instead of sliding the whole driver on the cushion.
            var hip=new Vector3(0,-.62f,.038f);
            var twist=Quaternion.Euler(1.68f*brake,reach,1.96f*g);
            Vector3 s=seat+hip-twist*hip;
            torso.localPosition=s;
            torso.localRotation=twist;
            head.localPosition=s+twist*new Vector3(-g*.012f,brake*-.006f,.019f+brake*.011f);
            head.localRotation=Quaternion.Euler(2.86f+brake*3.14f,Mathf.Clamp(p.steer*52f,-17,17),g*3.94f);
            float radius=Mathf.Sqrt(grip*grip-.013f*.013f);
            for(int i=0;i<2;i++){
                int dir=i*2-1;
                var upper=s+twist*new Vector3(.185f*dir,-.244f,-.018f);
                float a=GripAngle(angle,dir,out float release);
                Quaternion spin=Quaternion.AngleAxis(a,axis)*tilt;
                Vector3 point=column+spin*new Vector3((radius+.024f*release)*dir,.013f,-.06f*release);
                var hand=hands[i];
                hand.localPosition=point;hand.localRotation=spin;
                Vector3 wrist=point+spin*new Vector3(.020f*dir,-.003f,-.093f);
                Vector3 span=wrist-upper;
                float dist=Mathf.Max(.01f,span.magnitude);
                Vector3 bend=Vector3.ProjectOnPlane(new Vector3(dir*.46f,-1,-.23f),span).normalized;
                float along=(dist*dist+.305f*.305f-.284f*.284f)/(2*dist);
                float away=Mathf.Sqrt(Mathf.Max(.0007f,.305f*.305f-along*along));
                Vector3 elbow=upper+span*(along/dist)+bend*away;
                Segment(biceps[i],upper,elbow,Vector3.forward);
                Segment(sleeves[i],elbow,wrist,Vector3.up);
            }
        }
    }
}
