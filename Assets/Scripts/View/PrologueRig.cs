using System;
using UnityEngine;

namespace SimGT
{
    // Local metre-scale stage. There is no decoder, fixed frame sequence or
    // dependency on the active garage, playback camera or player's post chain.
    internal sealed class PrologueRig : IDisposable
    {
        public const float Finish=2.25f;
        const float SettleTime=2.17f;
        public int Draws {get;private set;}
        public float LastPose {get;private set;}
        public int Samples=>colour?colour.antiAliasing:0;
        public int Width=>colour?colour.width:0;
        public int Triangles {get;private set;}
        public bool Failed {get;private set;}
        readonly Matrix4x4[] poses=new Matrix4x4[9];
        ResourceRequest request;
        Material shade;
        ModelAsset body;
        RenderTexture shadow,colour;
        Mesh paving;
        int previous=-1;
        bool light;
        static int active;
        static readonly int rigID=Shader.PropertyToID("_Motion");
        static readonly int posX=Shader.PropertyToID("_ArmX"),posY=Shader.PropertyToID("_ArmY"),
            posZ=Shader.PropertyToID("_ArmZ"),eye=Shader.PropertyToID("_Eye"),
            bend=Shader.PropertyToID("_Curve"),beam=Shader.PropertyToID("_Beam");
        public PrologueRig(bool economy){
            active++;
            light=economy||SystemInfo.graphicsMemorySize>0&&SystemInfo.graphicsMemorySize<3400;
            request=Resources.LoadAsync<ModelAsset>("Insignia/TitleCar");
        }
        public bool Ready(){
            if(Failed)return false;
            if(body)return true;
            if(request==null||!request.isDone)return false;
            body=request.asset as ModelAsset;request=null;
            if(!body||body.parts.Length==0){Failed=true;return false;}
            foreach(var piece in body.parts){
                if(!piece.mesh){Failed=true;return false;}
                Triangles+=(int)piece.mesh.GetIndexCount(0)/3;
            }
            shade=VFX.Paint("Overture");
            if(!shade.shader.isSupported){Failed=true;return false;}
            paving=VFX.Rectangle();
            int sample=light?256:448;
            var channel=SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8)?
                RenderTextureFormat.R8:RenderTextureFormat.ARGB32;
            shadow=new RenderTexture(sample,sample,0,channel,RenderTextureReadWrite.Linear){
                useMipMap=true,autoGenerateMips=false,name="SimGT / Penumbra",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
            if(!shadow.Create()){Failed=true;return false;}
            shade.SetTexture("_Stamp",shadow);
            int limit=light?1280:2560;
            int width=Mathf.Clamp((int)(Mathf.Min(Screen.width,Screen.height*16/9)/16)*16,640,limit);
            var descriptor=new RenderTextureDescriptor(width,width*9/16,RenderTextureFormat.ARGB32,24){
                sRGB=true,msaaSamples=light?2:4,useMipMap=false,autoGenerateMips=false
            };
            descriptor.msaaSamples=Mathf.Max(1,SystemInfo.GetRenderTextureSupportedMSAASampleCount(descriptor));
            colour=new RenderTexture(descriptor){name="SimGT / Prologue",filterMode=FilterMode.Bilinear,
                wrapMode=TextureWrapMode.Clamp};
            if(!colour.Create()){Failed=true;return false;}
            return true;
        }
        // Rebuild Blender's XYZ frame exactly. Rotation order and axle offsets
        // differ from the ordinary gameplay camera (the title stage is Z up).
        static Quaternion XYZ(float ax,float ay,float az)=>
            Quaternion.AngleAxis(az,Vector3.forward)*Quaternion.AngleAxis(ay,Vector3.up)*Quaternion.AngleAxis(ax,Vector3.right);
        void Stage(float seconds){
            const float radius=13.5f;
            float t=Mathf.Clamp01(seconds/Finish);
            float f=1-Mathf.Pow(1-t,2.3f),w=1-t*t*(3-2*t);
            float distance=5.35f*(f-1),theta=distance/radius;
            float cos=Mathf.Cos(theta),sin=Mathf.Sin(theta);
            float breathing=Mathf.SmoothStep(0,1,(seconds-Finish)/SettleTime);
            var camera=XYZ(12+26*w+.22f*breathing,-8-6*w,33+18*w+.96f*breathing);
            float width=1.95f+8.7f*(1-Mathf.Pow(1-t,2.28f))-.134f*breathing;
            var focus=new Vector3(-.184f*width*(1-w*w),.02f*width+.28f*w,width*105/36);
            var pos=camera*focus+new Vector3(0,0,.65f);
            shade.SetVector(posX,camera*Vector3.right);
            shade.SetVector(posY,camera*Vector3.up);
            shade.SetVector(posZ,camera*Vector3.forward);
            shade.SetVector(eye,pos);
            shade.SetVector(bend,new Vector4(cos,sin,radius*(cos-1),radius*sin));
            shade.SetVector(beam,new Vector4(-5*cos+3*sin,5*sin+3*cos,3.3f,f));
            poses[0]=Matrix4x4.Rotate(XYZ(-.0015f*w*Mathf.Rad2Deg,.0087f*Mathf.Rad2Deg,0));
            for(int i=0;i<4;i++){
                float x=(i%2==0?-1:1)*(i<2?.79f:.785f);
                float steer=i<2?Mathf.Atan(2.95f/(radius+x))*Mathf.Rad2Deg:0;
                float roll=-distance*(radius+x)/(radius*.355f)*Mathf.Rad2Deg;
                var centre=new Vector3(x,i<2?1.475f:-1.475f,.355f);
                poses[1+i]=Matrix4x4.TRS(centre,XYZ(roll,0,steer),Vector3.one);
                poses[5+i]=Matrix4x4.TRS(centre,XYZ(0,0,steer),Vector3.one);
            }
            shade.SetMatrixArray(rigID,poses);
        }
        void Car(int pass){
            if(!shade.SetPass(pass)){Failed=true;return;}
            foreach(var piece in body.parts)Graphics.DrawMeshNow(piece.mesh,Matrix4x4.identity);
        }
        public RenderTexture Draw(float seconds){
            if(!colour||Failed)return null;
            if(previous==Time.frameCount)return colour;
            // The prompt keeps animating independently of the settled 3D pose.
            if(seconds>=Finish+SettleTime&&LastPose>=Finish+SettleTime&&colour.IsCreated())return colour;
            previous=Time.frameCount;LastPose=seconds;
            Stage(seconds);
            var restore=RenderTexture.active;
            bool encoding=GL.sRGBWrite;
            try{
                RenderTexture.active=shadow;GL.sRGBWrite=false;
                GL.Clear(false,true,Color.clear);Car(0);
                RenderTexture.active=colour;
                shadow.GenerateMips();
                GL.sRGBWrite=colour.sRGB;
                GL.Clear(true,true,Color.black);
                if(shade.SetPass(1))Graphics.DrawMeshNow(paving,Matrix4x4.identity);
                else Failed=true;
                Car(2);
                Draws++;
            }finally{
                RenderTexture.active=restore;
                GL.sRGBWrite=encoding;
            }
            return colour;
        }
        static void Retire(ModelAsset package){
            if(!package||active!=0)return;
            foreach(var p in package.parts)if(p.mesh)Resources.UnloadAsset(p.mesh);
            Resources.UnloadAsset(package);
        }
        public void Dispose(){
            --active;
            VFX.Release(ref colour);VFX.Release(ref shadow);
            VFX.Drop(shade);VFX.Drop(paving);
            if(request!=null)request.completed+=op=>Retire(((ResourceRequest)op).asset as ModelAsset);
            Retire(body);request=null;body=null;
        }
    }
}
