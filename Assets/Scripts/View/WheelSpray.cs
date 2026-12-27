using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    // Build a swept volume along the rear axle path, with shared clipping
    // planes at bends. Using the actual recorded axle poses makes a rewind
    // or a paused photograph agree with the view during the live race.
    public sealed class WheelSpray:IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Vertex
        {
            public Vector3 world;
            public Vector4 origin,delta,plane0,plane1,wheel,passage;
        }
        struct Sample
        {
            public Vector3 at,normal;
            public float age,speed,brake,left,right;
        }
        static readonly float[] ages={0,.073f,.183f,.342f,.569f,.892f,1.322f};
        static readonly int[] box={
            0,2,3,3,1,0,4,5,7,7,6,4,
            0,4,6,6,2,0,1,3,7,7,5,1,
            0,1,5,5,4,0,2,6,7,7,3,2
        };
        const MeshUpdateFlags flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
        readonly Sample[] rail=new Sample[ages.Length];
        readonly Vertex[] corners;
        readonly Material material;
        readonly Mesh mesh,screen;
        readonly Material merge;
        readonly CommandBuffer resolve;
        Camera lens;
        RenderTexture accumulated;
        readonly MeshRenderer renderer;
        readonly Session session;
        int used;
        internal bool enabled=true,noLighting;
        internal int wakes=>used;
        internal bool compose=true,drawVolumes=true;
        internal int integration=10;
        public WheelSpray(Transform parent,Session race){
            session=race;
            int limit=(ages.Length-1)*race.field.Length;
            corners=new Vertex[limit*8];
            var indices=new ushort[limit*36];
            for(int j=0;j<limit;j++)for(int i=0;i<36;i++)indices[j*36+i]=(ushort)(j*8+box[i]);
            mesh=new Mesh{name="Rear axle wakes"};mesh.MarkDynamic();
            mesh.SetVertexBufferParams(corners.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1,VertexAttributeFormat.Float32,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord2,VertexAttributeFormat.Float32,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord3,VertexAttributeFormat.Float32,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord4,VertexAttributeFormat.Float32,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord5,VertexAttributeFormat.Float32,4));
            mesh.SetIndexBufferParams(indices.Length,IndexFormat.UInt16);
            mesh.SetIndexBufferData(indices,0,0,indices.Length,flags);
            mesh.subMeshCount=1;
            mesh.bounds=new Bounds(Vector3.zero,Vector3.one*5200);
            material=VFX.Paint("Spray");material.renderQueue=3077;
            merge=VFX.Paint("SprayMix");
            resolve=new CommandBuffer{name="Wheel spray integration"};
            screen=new Mesh{name="Aerial veil"};
            screen.vertices=new[]{new Vector3(-1,-1,0),new Vector3(-1,3,0),new Vector3(3,-1,0)};
            screen.triangles=new[]{0,1,2};
            screen.bounds=mesh.bounds;
            renderer=VFX.Draw(parent,"Atomised water",screen,merge,VFX.Effects,false,false);
            renderer.enabled=false;
        }
        public void Draw(Motion[] frame,Replay history,float time,float water,Camera cam,int quality,bool trackside){
            resolve.Clear();
            used=0;
            if(!enabled||water<.04f||history==null||time<=history.Start){
                renderer.enabled=false;
                return;
            }
            for(int i=0;i<frame.Length;i++){
                var model=session.field[i].car.spec.model;
                int length=0;
                for(int k=0;k<ages.Length;k++){
                    float stamp=Mathf.Max(history.Start,time-ages[k]);
                    CarPose p=k==0?frame[i].pose:history.At(stamp,i).pose;
                    Vector3 anchor=p.center-p.Forward*(model.wheelbase*.5f+.15f);
                    anchor.y=(p.heights.z+p.heights.w)*.5f-model.radiusR;
                    float age=time-stamp;
                    // Large drops are swept forward briefly. Fine mist is
                    // entrained in the wake, then drifts with the crosswind.
                    anchor+=p.Forward*(p.speed*.049f*(1f-Mathf.Exp(-age*5.19f)));
                    anchor.x+=age*age*.483f;anchor.z-=age*age*.206f;
                    if(k>0){
                        float d=(anchor-rail[k-1].at).sqrMagnitude;
                        if(d<.003f||d>1936f)break;
                    }
                    // Each axle samples its own pair of tracks. Use water
                    // at the time and place of emission, also in replays.
                    rail[k]=new Sample{at=anchor,age=age,speed=p.speed,brake=p.stopLight,
                        left=p.film.z*(.864f+.634f*p.water.z),right=p.film.w*(.864f+.634f*p.water.w)};
                    length++;
                    if(stamp<=history.Start)break;
                }
                for(int j=0;j<length;j++){
                    var dir=rail[Math.Min(length-1,j+1)].at-rail[Math.Max(0,j-1)].at;
                    rail[j].normal=dir.normalized;
                }
                for(int k=length-2;k>=0;k--){
                    ref Sample start=ref rail[k];
                    ref Sample end=ref rail[k+1];
                    float speed=(start.speed+end.speed)*.5f;
                    float volume=(start.left+start.right+end.left+end.right)*.25f;
                    float flow=volume*Mathf.SmoothStep(0,1,Mathf.InverseLerp(3,38,speed));
                    // Skip sections whose maximum optical contribution is
                    // below the threshold even on the wake centreline.
                    if(flow<.004f||k>=5&&flow<.098f||k>=4&&flow<.031f)continue;
                    Add(start,end,model.trackR*.5f,flow,Passage(frame,i,start.at,end.at));
                }
            }
            renderer.enabled=compose&&used>0;
            if(used==0)return;
            material.SetInt("_Samples",integration);
            material.SetFloat("_WakeLighting",noLighting?0:1);
            mesh.SetVertexBufferData(corners,0,0,used*8,0,flags);
            mesh.SetSubMesh(0,new SubMeshDescriptor(0,used*36),flags);
            if(lens!=cam) {
                if(lens)lens.RemoveCommandBuffer(CameraEvent.AfterDepthTexture,resolve);
                lens=cam;lens.AddCommandBuffer(CameraEvent.AfterDepthTexture,resolve);
            }
            // Resolve a smooth volume in angular space. At 1080p a 3:1
            // ratio centres every ray on a real depth sample. Keep
            // ballistic debris and silhouettes at display resolution.
            float scale=quality==3?1f/3:quality==2?.2857143f:.25f;
            scale=Mathf.Min(scale,(quality==3?432:quality==2?328:256)/(float)Mathf.Max(1,cam.pixelHeight));
            // A long lens frames only ~4.5 m vertically at the subject.
            // One ray per five pixels still resolves a 7 cm fan with 3-5
            // independent rays. Droplets and silhouette tests stay full res.
            if(trackside)scale=Mathf.Min(scale,quality>=2?.20f:.166667f);
            int w=Mathf.Max(64,Mathf.CeilToInt(cam.pixelWidth*scale));
            int h=Mathf.Max(48,Mathf.CeilToInt(cam.pixelHeight*scale));
            if(!accumulated||accumulated.width!=w||accumulated.height!=h){
                VFX.Release(ref accumulated);
                accumulated=VFX.Target(w,h,0,"Scattered light");
                merge.SetTexture("_Wake",accumulated);
                merge.SetVector("_Tap",new Vector4(1f/w,1f/h,w,h));
            }
            resolve.SetRenderTarget(accumulated);
            resolve.ClearRenderTarget(false,true,Color.clear);
            if(drawVolumes)resolve.DrawMesh(mesh,Matrix4x4.identity,material,0,0);
            resolve.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
        }
        static Vector4 V(Vector3 p,float w)=>new Vector4(p.x,p.y,p.z,w);
        // Incoming air is split by the nose of a following car. Select
        // the nearest intersecting body per section of the recorded wake.
        // The same field is sampled from all camera angles.
        static Vector4 Passage(Motion[] poses,int owner,Vector3 a,Vector3 b){
            Vector4 best=Vector4.zero;
            Vector3 edge=b-a;
            float inv=1/Mathf.Max(.0001f,edge.sqrMagnitude),cost=1.54f;
            for(int id=0;id<poses.Length;id++){
                if(id==owner)continue;
                ref readonly var p=ref poses[id].pose;
                if(p.speed<3)continue;
                Vector3 axis=p.Forward;
                var centre=p.center-axis*1.25f;
                var dp=a+edge*Mathf.Clamp01(Vector3.Dot(centre-a,edge)*inv)-centre;
                float along=Vector3.Dot(dp,axis);
                float d=along*along*.027f+Mathf.Max(0,dp.sqrMagnitude-along*along)*.082f;
                if(d>=cost)continue;
                cost=d;
                best=new Vector4(p.center.x,p.center.z,axis.x,axis.z);
            }
            return best;
        }
        void Add(Sample a,Sample b,float track,float flow,Vector4 passage){
            Vector3 delta=b.at-a.at;
            float length=delta.magnitude;
            var z=delta/length;
            float l0=Vector3.Dot(a.normal,z);
            float l1=Vector3.Dot(b.normal,z);
            if(Mathf.Min(l0,l1)<.54f)return;
            // Tighten the raster footprint to the expanding volume. An
            // axially padded frustum keeps the slanted joint planes covered.
            float gain=.46f+Mathf.Min(1.07f,flow)*.54f;
            float side=track+.266f+b.age*gain*4.36f,top=.249f+b.age*gain*5.34f;
            Vector3 x=Vector3.Cross(Vector3.up,z).normalized;
            Vector3 y=Vector3.Cross(z,x);
            float extent=Mathf.Max(side,top);
            float f0=extent*Mathf.Sqrt(Mathf.Max(0,1-l0*l0))/l0+.08f;
            float f1=extent*Mathf.Sqrt(Mathf.Max(0,1-l1*l1))/l1+.08f;
            var v=new Vertex{
                origin=V(a.at,length),delta=V(z,gain),passage=passage,
                plane0=V(a.normal,a.age),plane1=V(b.normal,b.age),
                wheel=new Vector4(track,flow,.5f*(a.brake+b.brake),Mathf.Clamp(
                    (a.left+b.left-a.right-b.right)/Mathf.Max(.1f,a.left+b.left+a.right+b.right),-.92f,.92f))
            };
            float frontAge=Mathf.Min(b.age,a.age+(b.age-a.age)*(f0+f1)/length)*gain;
            float noseWidth=track+.266f+frontAge*4.36f,noseHeight=.249f+frontAge*5.34f;
            for(int i=0;i<8;i++){
                float w=i<4?noseWidth:side,h=i<4?noseHeight:top;
                v.world=a.at+z*(i<4?-f0:length+f1)+x*((i&1)==0?-w:w)+y*((i&2)==0?-.054f:h);
                corners[8*used+i]=v;
            }
            used++;
        }
        public void Dispose(){
            if(lens)lens.RemoveCommandBuffer(CameraEvent.AfterDepthTexture,resolve);
            resolve.Release();VFX.Release(ref accumulated);
            VFX.Drop(material);VFX.Drop(mesh);VFX.Drop(merge);VFX.Drop(screen);
        }
    }
}
