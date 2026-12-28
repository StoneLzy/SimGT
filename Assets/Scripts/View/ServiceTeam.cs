using UnityEngine;
using System;

namespace SimGT
{
    // Every bay owns its tools. All animation follows the recorded clock,
    // including wheel exchange, so rewinding a multi-car stop is reversible.
    public sealed class ServiceTeam:IDisposable
    {
        const int Layer=VFX.Auxiliary;
        readonly Transform root;
        readonly CoachPaint materials;
        readonly ModelAsset model;
        readonly Bay[] bays=new Bay[8];
        readonly Material contact;
        readonly Mesh plane;
        static float Ease(float t,float a,float b)=>SMath.Smooth((t-a)/(b-a));
        static Transform Group(string name,Transform parent)=>VFX.Group(name,parent,Layer).transform;
        public ServiceTeam(Transform parent){
            root=Group("Tyre crews",parent);
            materials=new CoachPaint(Setup.Factory(0),false,0);
            model=VFX.Package("Crew");
            contact=VFX.Paint("Veil",0);contact.SetFloat("_Strength",.735f);contact.renderQueue=2471;
            plane=VFX.Rectangle();
        }
        Transform Part(Transform parent,string name){
            foreach(var part in model.parts)if(part.name==name)
                return VFX.Draw(parent,name,part.mesh,materials.Get(part.surface),Layer).transform;
            throw new InvalidOperationException("Crew mesh missing "+name);
        }
        Transform Shade(Transform parent,Vector3 size){
            var tr=VFX.Draw(parent,"Footprint",plane,contact,VFX.Effects,false,false).transform;
            tr.localScale=size;return tr;
        }
        sealed class Corner
        {
            readonly Transform frame,legs,chest,helmet,gun,spare,stub,shade,jack,lever;
            readonly Transform[] upper=new Transform[2],lower=new Transform[2];
            readonly int index;
            readonly float side,axle,track,radius,tyreWidth;
            readonly RoadCar view;
            readonly TyrePrinting fresh;
            bool removed;
            public Corner(ServiceTeam station,Transform root,RoadCar car,int i){
                view=car;index=i;
                side=i%2==1?1:-1;axle=i<2?1:-1;
                var f=car.model;
                track=(i<2?car.fit.trackF:car.fit.trackR)*.5f;
                tyreWidth=i<2?car.fit.widthF:car.fit.widthR;radius=i<2?f.radiusF:f.radiusR;
                frame=Group("Station "+i,root);
                legs=station.Part(frame,"Overall");
                chest=station.Part(legs,"Jacket");
                chest.localPosition=new Vector3(0,.485f,.635f);
                helmet=station.Part(chest,"Shell");
                helmet.localPosition=new Vector3(0,.627f,-.154f);
                gun=station.Part(frame,"Impact wrench");
                for(int j=0;j<2;j++){
                    upper[j]=station.Part(frame,"Sleeve");
                    lower[j]=station.Part(frame,"Gauntlet");
                }
                stub=station.Part(frame,"Stub");
                stub.localScale=new Vector3(side*tyreWidth/.248f,radius/.334f,radius/.334f);
                stub.gameObject.SetActive(false);
                // Use this exact vehicle's selected rubber, rim, centre cap,
                // material and factory UVs on the fresh set as well.
                spare=Group("Fresh set",frame);
                foreach(Transform part in car.rollers[i]){
                    if(!part.gameObject.activeSelf||part.name.EndsWith("Rotor",StringComparison.Ordinal))continue;
                    var mesh=part.GetComponent<MeshFilter>();
                    if(!mesh)continue;
                    var original=part.GetComponent<MeshRenderer>();
                    var tr=VFX.Draw(spare,part.name,mesh.sharedMesh,original.sharedMaterial,Layer).transform;
                    var mounted=car.TyreAt(i);
                    if(mounted!=null&&original==mounted.renderer)fresh=new TyrePrinting(tr.GetComponent<MeshRenderer>(),mounted);
                    tr.localScale=part.localScale;
                    tr.SetLocalPositionAndRotation(part.localPosition,part.localRotation);
                }
                shade=station.Shade(frame,new Vector3(.953f,1,1.035f));
                var floor=station.Shade(legs,new Vector3(1.136f,1,1.43f));
                floor.localPosition=new Vector3(0,.033f,.597f);
                if(i<2){
                    jack=station.Part(root,"Jack");
                    lever=station.Part(jack,"Arm");
                    lever.localPosition=new Vector3(0,.067f,.34f);
                    var floorJack=station.Shade(jack,new Vector3(.515f,1,1.223f));
                    floorJack.localPosition=new Vector3(0,.037f,.13f);
                }
            }
            public void Clear(){
                var wheel=view.rollers[index];
                if(wheel)wheel.localPosition=Vector3.zero;
                view.TyreAt(index)?.Set(view.pose.fittedTyre>0?view.pose.fittedTyre-1:view.setup.tyre);
                if(removed){stub.gameObject.SetActive(false);removed=false;}
            }
            static void Bone(Transform limb,Vector3 start,Vector3 end){
                Vector3 d=end-start;
                limb.SetLocalPositionAndRotation(start,Quaternion.FromToRotation(Vector3.up,d));
                limb.localScale=new Vector3(1,d.magnitude,1);
            }
            void Reach(int j,Vector3 hand){
                float sign=j==0?-1:1;
                var shoulder=frame.InverseTransformPoint(chest.TransformPoint(sign*.192f,.404f,-.049f));
                var reach=hand-shoulder;
                float length=Mathf.Max(.01f,reach.magnitude);
                var axis=reach/length;
                float d=Mathf.Min(length,.668f);
                hand=shoulder+axis*d;
                var bend=Vector3.ProjectOnPlane(new Vector3(.82f*sign,-.71f,.473f),axis).normalized;
                // Two-bone inverse kinematics in the upright's coordinates.
                float along=.5f*(d+(.327f*.327f-.347f*.347f)/d);
                float elbowRoom=Mathf.Sqrt(Mathf.Max(.0017f,.327f*.327f-along*along));
                var elbow=shoulder+axis*along+bend*elbowRoom;
                Bone(upper[j],shoulder,elbow);
                Bone(lower[j],elbow,Vector3.Lerp(elbow,hand,.921f));
            }
            public void Show(CarPose pose,float seconds,bool close){
                var f=view.model;
                var hub=view.hubs[index];
                var roll=view.rollers[index];
                var q=pose.Orientation;
                float face=track+tyreWidth*.5f;
                var ground=pose.center+q*new Vector3(side*face,0,axle*f.wheelbase*.5f);
                frame.SetPositionAndRotation(ground,q*Quaternion.Euler(0,side*90,0));
                float t=ServiceAction.LocalTime(seconds,index,f.wheelbase);
                float approach=Ease(t,0,.75f)*(1-Ease(t,4.79f,5.75f));
                float tighten=ServiceAction.Tighten(t);
                float fromAxle=Ease(t,1.296f,1.94f)*(1-Ease(t,3.278f,3.933f));
                float outTurn=Ease(t,1.727f,2.551f);
                float inTurn=1-Ease(t,2.51f,3.402f);
                float exchange=outTurn*inTurn;
                bool fitted=t>=2.534f;
                int oldSet=pose.fittedTyre>0?pose.fittedTyre-1:view.setup.tyre;
                int newSet=pose.freshTyre>0?pose.freshTyre-1:oldSet;
                view.TyreAt(index)?.Set(fitted?newSet:oldSet);
                fresh?.Set(fitted?oldSet:newSet);
                float rolled=fitted?inTurn:outTurn;
                float direction=axle*side*(fitted?-1:1);
                float slide=direction*.816f*rolled;
                float spareSlide=direction*-.816f;
                var outer=frame.InverseTransformPoint(hub.position);
                var pulled=outer+new Vector3(slide,(radius-outer.y)*rolled,.413f*fromAxle-.091f*rolled);
                var rotation=hub.rotation*Quaternion.AngleAxis(pose.wheelSpin[index]*Mathf.Rad2Deg,Vector3.right);
                Quaternion angle(float dir,float amount)=>frame.rotation*Quaternion.Euler(0,dir*amount*9,0)*Quaternion.Inverse(frame.rotation)*rotation;
                if(fromAxle>0){
                    roll.SetPositionAndRotation(frame.TransformPoint(pulled),angle(direction,rolled));
                }else roll.localPosition=Vector3.zero;
                if(removed!=(fromAxle>.322f&&close)){
                    removed=!removed;stub.gameObject.SetActive(removed);
                }
                if(removed)stub.SetPositionAndRotation(hub.position,hub.rotation);
                spare.localPosition=new Vector3(spareSlide,radius,outer.z+.322f);
                spare.rotation=angle(-direction,1);
                shade.localPosition=new Vector3(spareSlide,.031f,outer.z+.322f);
                float sweeping=axle*side*(outTurn*(1-Ease(t,2.379f,2.749f))-inTurn*Ease(t,2.379f,2.749f));
                // Rotate the pelvis around the grounded knee. Offset the
                // hip to counter the rotation around the tyre face.
                var hipTurn=Quaternion.Euler(0,-sweeping*16,0);
                var support=new Vector3(-.247f,.118f,.383f);
                legs.SetLocalPositionAndRotation(support-hipTurn*support+
                    new Vector3(sweeping*.246f,-.009f,.023f+(1-approach)*.14f+fromAxle*.107f),hipTurn);
                chest.localRotation=Quaternion.Euler(-23.08f*approach+9*fromAxle-sweeping*1.52f,-sweeping*15,-sweeping*16);
                helmet.localRotation=Quaternion.Euler(-21f+2.3f*approach,-sweeping*12,5.3f*sweeping);
                float theta=(t-1)*Mathf.PI*3.9f;
                float contact=outer.y+Mathf.Sin(theta)*.044f*tighten;
                float chatter=Mathf.Sin(t*117)*.00264f*tighten;
                float park=Ease(t,1.104f,1.47f)*(1-Ease(t,3.863f,4.148f));
                var nose=Vector3.Lerp(new Vector3(.044f*Mathf.Cos(theta)*tighten,
                    contact+chatter,.108f-.145f*tighten+(1-approach)*.149f),new Vector3(-.206f,.081f,.462f),park);
                gun.SetLocalPositionAndRotation(nose,Quaternion.Euler(4*(1-tighten)*(1-park),62*park,91*park));
                float grasp=Ease(t,1.066f,1.392f)*(1-Ease(t,3.914f,4.212f));
                for(int j=0;j<2;j++){
                    Vector3 handle=nose+gun.localRotation*(j==0?new Vector3(-.019f,-.094f,.211f):new Vector3(.021f,.05f,.14f));
                    var grip=new Vector3(sweeping*.754f+(j==0?-1:1)*radius*.63f,
                        Mathf.Lerp(outer.y,radius,exchange)+radius*.627f,.008f+fromAxle*.333f);
                    Reach(j,Vector3.Lerp(handle,grip,grasp));
                }
                if(index<2){
                    float end=index==0?f.bumper:f.length-f.bumper;
                    jack.SetPositionAndRotation(pose.center+q*new Vector3(0,0,(end-.08f+.475f*(1-approach))*axle),
                        q*Quaternion.Euler(0,index==0?0:180,0));
                    lever.localRotation=Quaternion.Euler(15.2f*pose.lift,0,0);
                }
            }
        }
        sealed class Bay
        {
            readonly Corner[] corners=new Corner[4];
            readonly GameObject root;
            public Bay(ServiceTeam team,RoadCar view,int id){
                root=Group("Bay "+(id+1),team.root).gameObject;
                root.SetActive(false);
                for(int i=0;i<4;i++)corners[i]=new Corner(team,root.transform,view,i);
            }
            public void Show(in Motion state,bool close){
                if(!root.activeSelf)root.SetActive(true);
                foreach(var p in corners)p.Show(state.pose,state.pit,close);
            }
            public void Hide(){
                if(!root.activeSelf)return;
                foreach(var p in corners)p.Clear();
                root.SetActive(false);
            }
        }
        public void Prepare(RoadCar car,int i){bays[i]??=new Bay(this,car,i);}
        public void Show(RoadCar[] cars,Motion[] frame,Camera cam=null){
            for(int i=0;i<frame.Length;i++){
                if(frame[i].pit<0){bays[i]?.Hide();continue;}
                float distance=cam?(frame[i].pose.center-cam.transform.position).sqrMagnitude:0;
                if(distance>152*152){bays[i]?.Hide();continue;}
                Prepare(cars[i],i);
                bays[i].Show(frame[i],distance<24*24);
            }
        }
        public void Dispose(){
            foreach(var bay in bays)bay?.Hide();
            root.gameObject.SetActive(false);VFX.Drop(root.gameObject);
            VFX.Drop(contact);VFX.Drop(plane);materials.Dispose();
        }
    }
}
