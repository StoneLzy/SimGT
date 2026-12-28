using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using GraphicsFormat=UnityEngine.Experimental.Rendering.GraphicsFormat;
using GraphicsFormatUsage=UnityEngine.Experimental.Rendering.GraphicsFormatUsage;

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
            public Vector4 origin,delta,plane0,plane1,wheel,passage,bank,window;
        }
        // The main path visits every camera ray once. Bin up to 64 ordered
        // sections by projected extent, then integrate just its active bits.
        [StructLayout(LayoutKind.Sequential)]
        struct Cell{public uint low,high;}
        [StructLayout(LayoutKind.Sequential)]
        struct Section{
            public Vector4 window,origin,delta,plane0,plane1,wheel,passage,bank;
        }
        const int cols=32,rows=18;
        readonly Cell[] cells=new Cell[cols*rows];
        readonly Section[] sections;
        ComputeBuffer maskBuffer,sectionBuffer;
        bool tiled,usingTiles;
        bool tileSupport=SystemInfo.supportsComputeShaders&&SystemInfo.maxComputeBufferInputsFragment>=2;
        internal bool proxy;
        struct Sample
        {
            public Vector3 at,normal,ground;
            public float age,speed,brake,left,right;
        }
        static readonly float[] ages={0,.073f,.183f,.342f,.569f,.892f,1.322f};
        const MeshUpdateFlags flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
        readonly Sample[] rail=new Sample[ages.Length];
        readonly Vector3[] frustum=new Vector3[8];
        Vector2 tanLimit;
        float angularMargin;
        Matrix4x4 eye;
        readonly Vertex[] corners;
        readonly Material material;
        readonly Mesh mesh,screen;
        readonly Material merge;
        readonly CommandBuffer resolve;
        Camera lens;
        static readonly int veilID=Shader.PropertyToID("_WheelVeil");
        static readonly int momentsID=Shader.PropertyToID("_VeilMoments");
        static readonly int gridID=Shader.PropertyToID("_VeilGrid");
        readonly RenderTargetIdentifier[] columns=new RenderTargetIdentifier[2];
        readonly CommandBuffer clearPane;
        RenderTexture accumulated,moments;
        bool layered;
        bool allowLayers=SystemInfo.supportedRenderTargetCount>=2&&
            SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat,GraphicsFormatUsage.Render)&&
            SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat,GraphicsFormatUsage.Blend)&&
            SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat,GraphicsFormatUsage.Linear);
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
            sections=new Section[limit];
            corners=new Vertex[limit*3];
            var triangles=new ushort[corners.Length];
            for(int j=0;j<triangles.Length;j++)triangles[j]=(ushort)j;
            mesh=new Mesh{name="Rear axle wakes"};mesh.MarkDynamic();
            mesh.SetVertexBufferParams(corners.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1,VertexAttributeFormat.Float32,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord2,VertexAttributeFormat.Float32,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord3,VertexAttributeFormat.Float32,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord4,VertexAttributeFormat.Float32,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord5,VertexAttributeFormat.Float32,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord6,VertexAttributeFormat.Float32,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord7,VertexAttributeFormat.Float32,4));
            mesh.SetIndexBufferParams(triangles.Length,IndexFormat.UInt16);
            mesh.SetIndexBufferData(triangles,0,0,triangles.Length,flags);
            mesh.subMeshCount=1;
            mesh.bounds=new Bounds(Vector3.zero,Vector3.one*5200);
            material=VFX.Paint("Spray");material.renderQueue=3077;
            merge=VFX.Paint("SprayMix");
            resolve=new CommandBuffer{name="Wheel spray integration"};
            clearPane=new CommandBuffer{name="Release camera spray bindings"};
            clearPane.SetGlobalVector(gridID,Vector4.zero);
            clearPane.SetGlobalTexture(veilID,Texture2D.blackTexture);
            clearPane.SetGlobalTexture(momentsID,Texture2D.blackTexture);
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
            eye=cam.worldToCameraMatrix;
            var projection=cam.projectionMatrix;
            tanLimit=new Vector2((1.01f+Mathf.Abs(projection.m02))/Mathf.Abs(projection.m00),
                                 (1.01f+Mathf.Abs(projection.m12))/Mathf.Abs(projection.m11));
            angularMargin=tanLimit.y*Mathf.Max(.014f,20f/Mathf.Max(1,cam.pixelHeight));
            tiled=tileSupport&&!proxy&&sections.Length<=64;
            if(tiled){
                if(maskBuffer==null){
                    try{
                        maskBuffer=new ComputeBuffer(cells.Length,8);
                        sectionBuffer=new ComputeBuffer(sections.Length,128);
                    }catch(Exception ex){
                        Debug.LogWarning("Spray reverting to projected volumes. "+ex.Message);
                        ReleaseBuffers();
                        tileSupport=tiled=false;
                    }
                }
                Array.Clear(cells,0,cells.Length);
            }
            for(int i=0;i<frame.Length;i++){
                var spec=session.field[i].car.spec;
                var model=spec.model;
                int length=0;
                for(int k=0;k<ages.Length;k++){
                    float stamp=Mathf.Max(history.Start,time-ages[k]);
                    CarPose p=k==0?frame[i].pose:history.At(stamp,i).pose;
                    // Fit the emitting plane through the actual rear contact
                    // points. Suspension roll is not the transverse grade.
                    Vector3 fwd=p.Forward;
                    float across=(p.heights.w-p.heights.z)/spec.fit.trackR;
                    float along=((p.heights.x+p.heights.y-p.heights.z-p.heights.w)*.5f+
                        model.radiusR-model.radiusF)/model.wheelbase;
                    Vector3 grade=p.Right*across+fwd*along;
                    Vector3 anchor=p.center-fwd*(model.wheelbase*.5f);
                    float age=time-stamp;
                    // Large drops are swept forward briefly. Fine mist is
                    // entrained in the wake, then drifts with the crosswind.
                    Vector3 drift=fwd*(p.speed*.049f*(1f-Mathf.Exp(-age*5.19f))-.15f);
                    drift.x+=age*age*.483f;drift.z-=age*age*.206f;
                    anchor+=drift;
                    anchor.y=(p.heights.z+p.heights.w)*.5f-model.radiusR+Vector3.Dot(grade,drift);
                    if(k>0){
                        float d=(anchor-rail[k-1].at).sqrMagnitude;
                        if(d<.003f||d>1936f)break;
                    }
                    // Each axle samples its own pair of tracks. Use water
                    // at the time and place of emission, also in replays.
                    rail[k]=new Sample{at=anchor,ground=Vector3.up-grade,age=age,speed=p.speed,brake=p.stopLight,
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
                    Add(start,end,spec.fit.trackR*.5f,flow,Passage(frame,i,start.at,end.at));
                }
            }
            renderer.enabled=compose&&used>0;
            if(used==0)return;
            material.SetInt("_Samples",integration);
            material.SetFloat("_WakeLighting",noLighting?0:1);
            if(usingTiles!=tiled){
                usingTiles=tiled;
                if(tiled){
                    material.EnableKeyword("SG_TILED_WAKE");
                    material.SetBuffer("_WakeCells",maskBuffer);
                    material.SetBuffer("_WakeSections",sectionBuffer);
                }
                else material.DisableKeyword("SG_TILED_WAKE");
            }
            if(tiled){
                maskBuffer.SetData(cells);
                sectionBuffer.SetData(sections,0,0,used);
                material.SetVector("_WakeBins",new Vector4(cols*.5f/tanLimit.x,rows*.5f/tanLimit.y,cols,rows));
            }else{
                mesh.SetVertexBufferData(corners,0,0,used*3,0,flags);
                mesh.SetSubMesh(0,new SubMeshDescriptor(0,used*3),flags);
            }
            if(lens!=cam) {
                if(lens){
                    lens.RemoveCommandBuffer(CameraEvent.AfterDepthTexture,resolve);
                    if(layered)lens.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha,clearPane);
                }
                lens=cam;lens.AddCommandBuffer(CameraEvent.AfterDepthTexture,resolve);
                if(layered)lens.AddCommandBuffer(CameraEvent.AfterForwardAlpha,clearPane);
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
                merge.SetTexture(veilID,accumulated);
                merge.SetVector(gridID,new Vector4(1f/w,1f/h,w,h));
                VFX.Release(ref moments);
            }
            // Keep the original single-target path on lower settings and on
            // devices without blendable, filterable half floats. Both MRTs
            // need an explicit alpha for each contributing plume segment.
            bool split=allowLayers&&quality>=2;
            if(split&&!moments){
                moments=new RenderTexture(w,h,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear){
                    name="Air depth moments",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
                };
                if(!moments.Create()){
                    VFX.Release(ref moments);
                    split=allowLayers=false;
                }
            }
            if(split!=layered){
                layered=split;
                if(layered){
                    material.EnableKeyword("SG_LAYERED_WAKE");
                    merge.EnableKeyword("SG_LAYERED_WAKE");
                    // Composite just before the panes. Only spray in front
                    // of the glass attenuates its reflected light.
                    merge.renderQueue=2999;
                    lens.AddCommandBuffer(CameraEvent.AfterForwardAlpha,clearPane);
                }else{
                    material.DisableKeyword("SG_LAYERED_WAKE");
                    merge.DisableKeyword("SG_LAYERED_WAKE");
                    merge.renderQueue=3077;
                    lens.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha,clearPane);
                    VFX.Release(ref moments);
                }
            }
            material.SetVector("_WakePixel",new Vector4(1f/w,1f/h,0,0));
            if(layered){
                columns[0]=accumulated;columns[1]=moments;
                resolve.SetRenderTarget(columns,BuiltinRenderTextureType.None);
            }else resolve.SetRenderTarget(accumulated);
            resolve.ClearRenderTarget(false,true,Color.clear);
            if(drawVolumes)resolve.DrawMesh(tiled?screen:mesh,Matrix4x4.identity,material,0,0);
            resolve.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
            // Bind only on the camera which integrated this frame. Never
            // reuse the main lens coordinates for probes or rear mirrors.
            if(layered&&compose&&drawVolumes&&(cam.cullingMask&(1<<VFX.Effects))!=0){
                resolve.SetGlobalTexture(veilID,accumulated);
                resolve.SetGlobalTexture(momentsID,moments);
                resolve.SetGlobalVector(gridID,new Vector4(1f/w,1f/h,w,h));
            }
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
            Vector3 cross=Vector3.Cross(Vector3.up,z);
            if(cross.sqrMagnitude<.001f)return;
            cross.Normalize();
            Vector3 up=Vector3.Cross(z,cross);
            float grade0=Mathf.Clamp(-Vector3.Dot(a.ground,cross)/Mathf.Max(.1f,Vector3.Dot(a.ground,up)),-.8f,.8f);
            float grade1=Mathf.Clamp(-Vector3.Dot(b.ground,cross)/Mathf.Max(.1f,Vector3.Dot(b.ground,up)),-.8f,.8f);
            // Rotate the whole frustum to the mean bank. Interpolate only
            // the residual twist between measured planes at the two ends.
            float mid=(grade0+grade1)*.5f;
            float cos=1f/Mathf.Sqrt(1f+mid*mid),sin=mid*cos;
            Vector3 x=cross*cos+up*sin,y=up*cos-cross*sin;
            float twist0=(grade0-mid)/(1f+grade0*mid);
            float twist1=(grade1-mid)/(1f+grade1*mid);
            float twist=Mathf.Max(Mathf.Abs(twist0),Mathf.Abs(twist1));
            float pad=side*twist;
            float width=side+top*twist,roof=top+pad;
            float f0=(width*Mathf.Abs(Vector3.Dot(a.normal,x))+roof*Mathf.Abs(Vector3.Dot(a.normal,y)))/l0+.08f;
            float f1=(width*Mathf.Abs(Vector3.Dot(b.normal,x))+roof*Mathf.Abs(Vector3.Dot(b.normal,y)))/l1+.08f;
            var v=new Vertex{
                origin=V(a.at,length),delta=V(z,gain),passage=passage,
                bank=new Vector4(cos,sin,twist0,twist1),
                plane0=V(a.normal,a.age),plane1=V(b.normal,b.age),
                wheel=new Vector4(track,flow,.5f*(a.brake+b.brake),Mathf.Clamp(
                    (a.left+b.left-a.right-b.right)/Mathf.Max(.1f,a.left+b.left+a.right+b.right),-.92f,.92f))
            };
            float frontAge=Mathf.Min(b.age,a.age+(b.age-a.age)*(f0+f1)/length)*gain;
            float noseWidth=track+.266f+frontAge*4.36f,noseHeight=.249f+frontAge*5.34f;
            for(int i=0;i<8;i++){
                float w=i<4?noseWidth:side,h=i<4?noseHeight:top;
                w+=h*twist;
                v.world=a.at+z*(i<4?-f0:length+f1)+x*((i&1)==0?-w:w)+y*((i&2)==0?-.054f-pad:h+pad);
                frustum[i]=eye.MultiplyPoint3x4(v.world);
            }
            Enclose(v);
            used++;
        }
        static void Include(ref Vector4 box,Vector3 p){
            float x=p.x/(-p.z),y=p.y/(-p.z);
            box.x=Mathf.Min(box.x,x);box.y=Mathf.Min(box.y,y);
            box.z=Mathf.Max(box.z,x);box.w=Mathf.Max(box.w,y);
        }
        // Keep all raster edges outside the optical footprint. A quad has a
        // shared diagonal through its interior, visible under repeated blends.
        // Bound first, then extend one triangle to cover the opposite corner.
        void Enclose(Vertex v){
            const float near=-.016f;
            Vector4 bounds=new Vector4(1e6f,1e6f,-1e6f,-1e6f);
            for(int i=0;i<8;i++){
                Vector3 p=frustum[i];
                if(p.z>near)continue;
                Include(ref bounds,p);
                for(int edge=1;edge<=4;edge*=2){
                    Vector3 q=frustum[i^edge];
                    if(q.z<=near)continue;
                    Vector3 hit=p+(q-p)*((near-p.z)/(q.z-p.z));
                    hit.z=near;
                    Include(ref bounds,hit);
                }
            }
            float x0=Mathf.Max(-tanLimit.x,bounds.x-angularMargin),y0=Mathf.Max(-tanLimit.y,bounds.y-angularMargin);
            float x1=Mathf.Min(tanLimit.x,bounds.z+angularMargin),y1=Mathf.Min(tanLimit.y,bounds.w+angularMargin);
            if(x1<=x0||y1<=y0)x0=y0=x1=y1=0;
            v.window=new Vector4(x0,y0,x1,y1);
            if(tiled){
                if(x1<=x0)return;
                sections[used]=new Section{
                    window=v.window,origin=v.origin,delta=v.delta,plane0=v.plane0,
                    plane1=v.plane1,wheel=v.wheel,passage=v.passage,bank=v.bank
                };
                float xUnit=cols*.5f/tanLimit.x,yUnit=rows*.5f/tanLimit.y;
                int left=Mathf.Max(0,(int)(x0*xUnit+cols*.5f-.001f));
                int right=Mathf.Min(cols-1,(int)(x1*xUnit+cols*.5f+.001f));
                int bottom=Mathf.Max(0,(int)(y0*yUnit+rows*.5f-.001f));
                int top=Mathf.Min(rows-1,(int)(y1*yUnit+rows*.5f+.001f));
                uint bit=1u<<(used&31);
                uint low=used<32?bit:0,high=used<32?0:bit;
                for(int j=bottom;j<=top;j++){
                    int last=j*cols+right;
                    for(int k=j*cols+left;k<=last;k++){
                        cells[k].low|=low;
                        cells[k].high|=high;
                    }
                }
                return;
            }
            for(int i=0;i<3;i++){
                v.world=new Vector3(i==1?1:0,i==2?1:0,0);
                corners[3*used+i]=v;
            }
        }
        void ReleaseBuffers(){
            maskBuffer?.Release();maskBuffer=null;
            sectionBuffer?.Release();sectionBuffer=null;
        }
        public void Dispose(){
            if(lens){
                lens.RemoveCommandBuffer(CameraEvent.AfterDepthTexture,resolve);
                if(layered)lens.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha,clearPane);
            }
            Shader.SetGlobalVector(gridID,Vector4.zero);
            Shader.SetGlobalTexture(veilID,null);
            Shader.SetGlobalTexture(momentsID,null);
            resolve.Release();clearPane.Release();
            ReleaseBuffers();
            VFX.Release(ref moments);VFX.Release(ref accumulated);
            VFX.Drop(material);VFX.Drop(mesh);VFX.Drop(merge);VFX.Drop(screen);
        }
    }
}
