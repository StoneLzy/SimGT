using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    // One diffuse reflection from the passing car lights. Evaluated on the
    // track ribbon in metres, not inferred from the image on the player's
    // screen. The small field travels with the observed vehicle, snaps to
    // whole metres and is shared by rear, side and replay views.
    internal sealed class RoadBounce : IDisposable
    {
        internal const int Size=80;
        const int Segments=32;
        const float Interval=4;
        readonly Vector4[] section=new Vector4[Segments+1],slope=new Vector4[Segments+1];
        static readonly int areaId=Shader.PropertyToID("_RoadBounceArea");
        static readonly int responseId=Shader.PropertyToID("_RoadBounceField");
        static readonly int sectionId=Shader.PropertyToID("_Ribbon");
        static readonly int slopeId=Shader.PropertyToID("_Gradient");
        static readonly int mapId=Shader.PropertyToID("_GroundSource");
        static readonly int valuesId=Shader.PropertyToID("_PatchData");
        static readonly int fieldId=Shader.PropertyToID("_Return");
        static readonly int originId=Shader.PropertyToID("_GroundOrigin");
        static readonly int skyId=Shader.PropertyToID("_WeatherLight");
        ComputeShader shader;
        int flood,resolve;
        bool failed;
        Road road;
        float station;
        bool service;
        Vector3 anchor;
        RenderTexture source,field;
        internal RenderTexture Source=>source;
        internal RenderTexture Irradiance=>field;
        internal bool Active{get;private set;}
        public void Reset(){
            road=null;Off();
        }
        public void Locate(Road surface,in Motion vehicle){
            road=surface;station=vehicle.station;service=vehicle.serviceLane;anchor=vehicle.pose.center;
        }
        void Off(){
            Active=false;Shader.SetGlobalVector(areaId,Vector4.zero);
        }
        static RenderTexture Allocate(int depth,string name){
            var t=new RenderTexture(Size,Size,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear){
                dimension=depth==1?TextureDimension.Tex2D:TextureDimension.Tex2DArray,
                volumeDepth=depth,enableRandomWrite=true,useMipMap=false,autoGenerateMips=false,
                filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,name=name
            };
            if(t.Create())return t;
            VFX.Drop(t);return null;
        }
        bool Prepare(){
            if(failed)return false;
            if(source&&source.IsCreated()&&field&&field.IsCreated())return true;
            failed=true;
            if(!SystemInfo.supportsComputeShaders||!SystemInfo.supports2DArrayTextures||
               !SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.ARGBHalf))return false;
            shader=Resources.Load<ComputeShader>("FX/RoadBounce");
            if(!shader||!shader.HasKernel("Illuminate")||!shader.HasKernel("Integrate"))return false;
            flood=shader.FindKernel("Illuminate");
            resolve=shader.FindKernel("Integrate");
            if(!shader.IsSupported(flood)||!shader.IsSupported(resolve))return false;
            VFX.Release(ref source);VFX.Release(ref field);
            source=Allocate(1,"Incident moving lights");
            field=Allocate(5,"Directional ground return");
            if(!source||!field){VFX.Release(ref source);VFX.Release(ref field);return false;}
            failed=false;
            return true;
        }
        void Ribbon(){
            // Station alignment is independent of camera cuts and lap count.
            // Recover slopes from the same cross sections as the tyres.
            float middle=Mathf.Floor(road.Signed(station)/Interval)*Interval;
            for(int i=0;i<=Segments;i++){
                float s=middle+Interval*(i-Segments/2);
                Sample a=road.At(s);
                var p=a.p;
                var tangent=a.t;
                float height=a.height,grade=a.grade,bank=a.bank,halfWidth=a.width;
                if(service){
                    p=road.ServicePoint(s,a.lane);
                    road.ServiceProfile(s,a.lane,a,out height,out grade,out bank);
                    var from=road.ServicePoint(s-.5f,road.At(s-.5f).lane);
                    var to=road.ServicePoint(s+.5f,road.At(s+.5f).lane);
                    tangent=(to-from).Unit;
                    halfWidth=road.OnLink(s)?3.1f:4.4f;
                }
                V2 g=tangent*grade-tangent.Right*bank;
                section[i]=new Vector4(p.x,p.z,height,halfWidth);
                slope[i]=new Vector4(g.x,g.z,tangent.z,-tangent.x);
            }
        }
        public void Relight(VehicleLights cars,int quality,Weather state,float water,bool skip){
            float amount=Mathf.Max(state.night,Mathf.Max(.46f*state.evening,.18f*state.shower));
            if(skip||road==null||quality<2||cars.Emitters==0||amount<.005f||!Prepare()){
                if(Active)Off();
                return;
            }
            Ribbon();
            var area=new Vector4(Mathf.Floor(anchor.x)-Size*.5f,Mathf.Floor(anchor.z)-Size*.5f,1f/Size,1);
            cars.BindLighting(shader,flood);
            shader.SetVectorArray(sectionId,section);shader.SetVectorArray(slopeId,slope);
            shader.SetVector(originId,area);
            shader.SetVector(skyId,new Vector4(state.night,Mathf.Clamp01(water),amount,service?1:0));
            shader.SetTexture(flood,mapId,source);
            shader.Dispatch(flood,Size/8,Size/8,1);
            shader.SetTexture(resolve,valuesId,source);
            shader.SetTexture(resolve,fieldId,field);
            shader.Dispatch(resolve,Size/8,Size/8,1);
            Shader.SetGlobalVector(areaId,area);Shader.SetGlobalTexture(responseId,field);Active=true;
        }
        public void Dispose(){
            Reset();
            VFX.Release(ref source);VFX.Release(ref field);
        }
    }
}
