using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    // The preintegrated circuit lighting has no cars. Mask only the part
    // attributable to blocked luminaires. Opposing lamps cast independent
    // penumbrae and an exchange in their order cannot turn either one off.
    internal sealed class FloodShadows:IDisposable
    {
        const int MaxLights=5, MaxStamps=8*MaxLights;
        const float Width=112f;
        const int Pixels=896;
        readonly float[] weight=new float[MaxLights+1];
        readonly int[] indices=new int[MaxLights+1];
        readonly Vector4[] origins=new Vector4[8],u=new Vector4[8],v=new Vector4[8],
            local=new Vector4[8],du=new Vector4[8],dv=new Vector4[8];
        readonly Vector4[] light=new Vector4[MaxStamps],bounds=new Vector4[MaxStamps],area=new Vector4[MaxStamps];
        static readonly int coverID=Shader.PropertyToID("_CasterCells"),gridID=Shader.PropertyToID("_CasterArea"),
            posID=Shader.PropertyToID("_RoadPoint"),uID=Shader.PropertyToID("_RoadRight"),vID=Shader.PropertyToID("_RoadAlong"),
            offsetID=Shader.PropertyToID("_LocalRoad"),duID=Shader.PropertyToID("_LocalRight"),dvID=Shader.PropertyToID("_LocalAlong"),
            lampID=Shader.PropertyToID("_ActiveHead"),boxID=Shader.PropertyToID("_Penumbra"),sizeID=Shader.PropertyToID("_Stamp");
        Texture3D volumes;
        Material silhouette;
        CommandBuffer stamp;
        RenderTexture coverage;
        public static void Clear()=>Shader.SetGlobalVector(gridID,Vector4.zero);
        internal static Texture3D LoadVolumes(){
            var asset=Resources.Load<TextAsset>("Radiance/BodyFields");
            using var stream=new MemoryStream(asset.bytes,false);
            using var read=new BinaryReader(stream);
            const int w=9*48,h=4*36,d=2*168;
            int magic=read.ReadInt32(),width=read.ReadInt32(),height=read.ReadInt32(),depth=read.ReadInt32();
            int models=read.ReadInt32();
            bool legacy=width==192&&height==180&&depth==336;
            bool club=width==240&&height==108&&depth==504;
            bool launch=width==288&&height==108&&depth==504;
            bool repack=legacy||club||launch||((width==336||width==384)&&height==144&&depth==336);
            if(magic!=0x31534753||(!repack&&(width!=w||height!=h||depth!=d))||
               models!=Model.All.Length||models>=(width/48)*(height/36)*(depth/168)||read.ReadSingle()!=.06f)
                throw new InvalidDataException("Lamp shadow volumes");
            using var unzip=new DeflateStream(stream,CompressionMode.Decompress);
            using var raw=new BinaryReader(unzip);
            int bytes=width*height*depth;
            var pixels=raw.ReadBytes(bytes);
            if(pixels.Length!=bytes)throw new InvalidDataException("Incomplete car shadow volumes");
            if(repack){
                // Repack only old development catalogues once on load. The
                // surface shader and the diagnostic compute kernel then share
                // one constant page layout. The last tile is the 458 roof.
                var expanded=new byte[w*h*d];
                int across=width/48,rows=height/36;
                for(int i=0;i<=models;i++){
                    int src=i%across*48+(i/across%rows*36+i/(across*rows)*168*height)*width;
                    int dst=i%9*48+(i/9%4*36+i/36*168*h)*w;
                    for(int z=0;z<168;z++)
                        for(int y=0;y<36;y++)
                            Buffer.BlockCopy(pixels,src+(y+z*height)*width,expanded,dst+(y+z*h)*w,48);
                }
                pixels=expanded;
            }
            var table=new Texture3D(w,h,d,TextureFormat.R8,false){
                name="Axle space visibility",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            table.SetPixelData(pixels,0);
            table.Apply(false,true);
            return table;
        }
        internal void Prepare(){
            if(coverage||!SystemInfo.supports3DTextures||!SystemInfo.SupportsTextureFormat(TextureFormat.R8)||
               !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGHalf))return;
            volumes=LoadVolumes();
            coverage=new RenderTexture(Pixels,Pixels,0,RenderTextureFormat.RGHalf,RenderTextureReadWrite.Linear){
                name="Moving silhouettes under floodlights",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            coverage.Create();
            silhouette=VFX.Paint("FloodShade");
            silhouette.SetTexture("_BodyFields",volumes);
            // Carbon at the nose can see the sun in a coarse shadow map
            // while its own bumper is in the way. Reuse the same distance
            // field in the surface shader. No second CPU copy or volume.
            Shader.SetGlobalTexture("_BodyFields",volumes);
            Shader.SetGlobalFloat("_BodyOccluders",1);
            stamp=new CommandBuffer{name="Moving floodlight shadows"};
        }
        static Vector4 Pack(Vector3 p,float w)=>new Vector4(p.x,p.y,p.z,w);
        // The same asymmetric distribution as the Tokyo lamp bake. Fade
        // between rows at the portal, before choosing the contributing set.
        static float Projector(Vector3 to,Vector4 a,float power){
            bool tube=a.w>.54f;
            float f=1f/Mathf.Max(to.y,.81f);
            float x=-(to.x*a.x+to.z*a.y)*f-(tube?0:.437f);
            float y=(to.x*a.y-to.z*a.x)*f;
            float k=y*y;
            float lobe=Mathf.Exp(-.6931472f*x*x*(tube?.642f:1.236f));
            float reach=tube?Mathf.InverseLerp(11.75f,8f,to.y)*Mathf.Lerp(.572f,.248f,power):power;
            return (.032f+lobe*(1+1.68f*k/(1.294f+k))/(1+.021f*k*k*k))*(tube?.86f:1.073f)*reach;
        }
        float Order(Vector3 point,Vector3 up,int limit,int headCount,Vector4[] heads,Vector4[] axes,bool enclosed,float power){
            Array.Clear(weight,0,weight.Length);
            float total=0;
            for(int j=0;j<headCount;j++){
                Vector3 to=(Vector3)heads[j]-point;
                float d2=to.sqrMagnitude;
                if(d2>=3721f||to.y<.25f)continue;
                float altitude=Vector3.Dot(to,up);
                if(altitude<=2.55f)continue;
                float reach=1-d2/3721f;
                float w=heads[j].w*reach*reach/(d2+3f);
                w*=Mathf.Clamp01(altitude-2.55f);
                if(enclosed)w*=Projector(to,axes[j],power);
                total+=w;
                if(w<=weight[limit])continue;
                int q=limit;
                while(q>0&&weight[q-1]<w){
                    weight[q]=weight[q-1];indices[q]=indices[q-1];q--;
                }
                weight[q]=w;indices[q]=j;
            }
            return total;
        }
        internal void Draw(RoadCar[] cars,Vector3 eye,int quality,int headCount,Vector4[] heads,Vector4[] axes,bool enclosed,float power){
            if(!coverage||cars==null||quality<2||headCount==0){Clear();return;}
            Vector3 min=eye-new Vector3(Width*.5f,0,Width*.5f);
            const float density=Pixels/Width;
            min.x=Mathf.Round(min.x*density)/density;
            min.z=Mathf.Round(min.z*density)/density;
            int n=0,c=0;
            foreach(var car in cars){
                if(car==null||!car.root||!car.root.activeInHierarchy||car.ghost||c>=8)continue;
                var pose=car.pose;var spec=car.model;
                Vector3 p=pose.center;p.y=car.groundGrade.z;
                var relative=p-min;
                if(relative.x< -13||relative.z< -13||relative.x>Width+13||relative.z>Width+13)continue;
                var road=VFX.Attitude(pose.yaw,car.groundGrade.y,car.groundGrade.x);
                var right=road*Vector3.right;var forward=road*Vector3.forward;var up=road*Vector3.up;
                int limit=quality>=3?MaxLights:3;
                float total=Order(p+forward*spec.BumperBias,up,limit,headCount,heads,axes,enclosed,power);
                if(total<.0005f)continue;
                var inv=car.hull.worldToLocalMatrix;
                int index=car.setup.Hardtop?Model.All.Length:car.setup.car;
                origins[c]=Pack(p,index);
                u[c]=Pack(right,car.setup.wing);
                v[c]=Pack(forward,0);
                local[c]=inv.MultiplyPoint3x4(p);
                du[c]=inv.MultiplyVector(right);
                dv[c]=inv.MultiplyVector(forward);
                float h=Mathf.Max(spec.height,car.setup.wing==2?1.5f:1.25f)+.193f+.144f*pose.lift;
                Vector2 size=new Vector2(spec.width*.5f+.289f,spec.length*.5f+Mathf.Abs(spec.BumperBias)+.237f);
                for(int j=0;j<limit;j++){
                    float w=weight[j];
                    if(w<=.0001f)break;
                    float k=Mathf.Clamp01((w-weight[limit])/(.0001f+.43f*w));
                    float strength=(w/(.004f+total))*Mathf.Clamp01(w*211)*k*k*(3-2*k);
                    strength*=1-car.passage;
                    if(strength<.00048f)continue;
                    int id=indices[j];
                    var bank=axes[id];
                    Vector3 s=(Vector3)heads[id]-p;
                    float height=Vector3.Dot(s,up);
                    float span=h/Mathf.Max(.45f,height-h);
                    Vector2 dir=new Vector2(-Vector3.Dot(s,right),-Vector3.Dot(s,forward));
                    span=Mathf.Min(span,9.2f/Mathf.Max(.1f,dir.magnitude));
                    Vector2 delta=span*dir;
                    float radius=Mathf.Sqrt(bank.z*bank.z+bank.w*bank.w)*.763f;
                    Vector2 high=size*(1+span)+Vector2.one*(.2f+radius*span);
                    Vector2 low=Vector2.Min(-size,delta-high);
                    Vector2 top=Vector2.Max(size,delta+high);
                    bounds[n]=new Vector4(low.x,low.y,top.x,top.y);
                    light[n]=Pack(inv.MultiplyPoint3x4(heads[id]),strength);
                    area[n]=new Vector4(c,radius,height,h);
                    n++;
                }
                c++;
            }
            if(n==0){Clear();return;}
            Vector4 grid=new Vector4(min.x,min.z,1f/Width,n);
            silhouette.SetVector(gridID,grid);
            silhouette.SetVectorArray(posID,origins);
            silhouette.SetVectorArray(uID,u);
            silhouette.SetVectorArray(vID,v);
            silhouette.SetVectorArray(offsetID,local);
            silhouette.SetVectorArray(duID,du);
            silhouette.SetVectorArray(dvID,dv);
            silhouette.SetVectorArray(lampID,light);
            silhouette.SetVectorArray(boxID,bounds);
            silhouette.SetVectorArray(sizeID,area);
            stamp.Clear();
            stamp.SetRenderTarget(coverage);
            stamp.ClearRenderTarget(false,true,Color.clear);
            stamp.DrawProcedural(Matrix4x4.identity,silhouette,0,MeshTopology.Triangles,n*6);
            Graphics.ExecuteCommandBuffer(stamp);
            Shader.SetGlobalTexture(coverID,coverage);
            Shader.SetGlobalVector(gridID,grid);
        }
        public void Dispose(){
            Clear();
            VFX.Release(ref coverage);
            Shader.SetGlobalFloat("_BodyOccluders",0);
            Shader.SetGlobalTexture("_BodyFields",null);
            VFX.Drop(volumes);volumes=null;
            VFX.Drop(silhouette);silhouette=null;
            stamp?.Release();stamp=null;
        }
    }
}
