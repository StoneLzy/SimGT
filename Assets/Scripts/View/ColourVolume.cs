using UnityEngine;
using UnityEngine.Rendering;

namespace SimGT
{
    // The SDR table survives a still capture in HDR. Switching outputs
    // changes the shoulder but never remaps the stored menu textures.
    internal sealed class ColourVolume
    {
        ComputeShader response;
        RenderTexture normal,extended;
        bool tried,usable;
        int pass;
        float upper,white;
        public RenderTexture active {get;private set;}

        bool Prepare(){
            if(tried)return usable;
            tried=true;
            if(!SystemInfo.supportsComputeShaders||!SystemInfo.supports3DTextures||
                !SystemInfo.supports3DRenderTextures||
                !SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.ARGBHalf))return false;
            response=Resources.Load<ComputeShader>("FX/ColourVolume");
            if(!response||!response.HasKernel("Response"))return false;
            pass=response.FindKernel("Response");
            return usable=response.IsSupported(pass);
        }
        bool Generate(ref RenderTexture lut,float limit,float reference){
            if(!lut){
                lut=new RenderTexture(65,65,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear){
                    name=limit>1?"Wide highlights":"Standard highlights",
                    dimension=TextureDimension.Tex3D,volumeDepth=65,enableRandomWrite=true,
                    filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,
                    useMipMap=false,autoGenerateMips=false,hideFlags=HideFlags.DontSave
                };
            }
            if(!lut.IsCreated()&&!lut.Create()){
                VFX.Release(ref lut);
                return usable=false;
            }
            response.SetTexture(pass,"_Table",lut);
            response.SetFloat("_Headroom",limit);
            response.SetFloat("_ReferenceNits",reference);
            response.Dispatch(pass,17,17,17);
            return true;
        }
        public void Bind(Material film,bool wanted,float limit,float diffuse=0){
            film.SetFloat("_Headroom",limit);
            film.SetFloat("_UseVolume",0);
            active=null;
            if(!wanted||!Prepare())return;
            if(limit<=1f){
                if((!normal||!normal.IsCreated())&&!Generate(ref normal,1,250))return;
                active=normal;
            }else{
                float baseNits=diffuse>0?diffuse:HdrLevels.SystemWhite;
                if(!extended||!extended.IsCreated()||Mathf.Abs(upper-limit)>.002f||Mathf.Abs(white-baseNits)>.2f){
                    if(!Generate(ref extended,limit,baseNits))return;
                    upper=limit;white=baseNits;
                }
                active=extended;
            }
            film.SetTexture("_ColourVolume",active);
            film.SetFloat("_UseVolume",1);
        }
        public void Release(){
            active=null;
            VFX.Release(ref normal);
            VFX.Release(ref extended);
        }
    }
}
