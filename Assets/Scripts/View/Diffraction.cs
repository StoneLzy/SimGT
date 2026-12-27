using UnityEngine;

namespace SimGT
{
    // SourceArt/iris.py integrates a nine-blade pupil over wavelength.
    // Four colour lobes describe its radial energy on a virtual sensor.
    // The exact same linear scene can feed HDR and an SDR photograph.
    internal sealed class Diffraction
    {
        readonly RenderTexture[] bands=new RenderTexture[4];
        RenderTexture combined;
        Texture2D weights;
        int count;

        static RenderTexture Temp(int w,int h){
            var t=RenderTexture.GetTemporary(Mathf.Max(2,w),Mathf.Max(2,h),0,RenderTextureFormat.ARGBHalf);
            t.filterMode=FilterMode.Bilinear;
            t.wrapMode=TextureWrapMode.Clamp;
            return t;
        }
        static void Smooth(RenderTexture source,RenderTexture target,float size,Material film){
            var scratch=Temp(target.width,target.height);
            film.SetVector("_BlurDir",new Vector4(size*source.width/target.width,0,0,0));
            Graphics.Blit(source,scratch,film,1);
            film.SetVector("_BlurDir",new Vector4(0,size,0,0));
            Graphics.Blit(scratch,target,film,1);
            RenderTexture.ReleaseTemporary(scratch);
        }
        public void Gather(RenderTexture source,Material film,int quality,bool race){
            count=!race||quality==0?1:quality==1?3:4;
            int divisor=quality==0?7:quality==1?5:4;
            int w=source.width/divisor,h=source.height/divisor;
            film.SetFloat("_Pupil",count>1?1:0);
            bands[0]=Temp(w,h);
            Graphics.Blit(source,bands[0],film,0);
            if(count==1){
                Smooth(bands[0],bands[0],1.29f,film);
                if(quality>0)Smooth(bands[0],bands[0],2.53f,film);
                film.SetTexture("_GlowTex",bands[0]);
                return;
            }
            if(!weights){
                weights=new Texture2D(4,10,TextureFormat.RGBAHalf,false,true){
                    name="Lens diffraction integrals",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
                weights.LoadRawTextureData(Resources.Load<TextAsset>("Radiance/Iris").bytes);
                weights.Apply(false,true);
            }
            float scale=Mathf.Clamp(h/270f,.55f,1.62f);
            // Pass 0 is the sensor footprint. Each following axis pass
            // integrates the previous, already low-pass filtered band.
            bands[1]=Temp(w,h);
            Smooth(bands[0],bands[1],.805f*scale,film);
            bands[2]=Temp(w/2,h/2);
            Smooth(bands[1],bands[2],.958f*scale,film);
            if(count>3){
                bands[3]=Temp(w/4,h/4);
                Smooth(bands[2],bands[3],1.427f*scale,film);
            }
            combined=Temp(w,h);
            film.SetTexture("_Iris",weights);
            film.SetTexture("_Middle",bands[1]);
            film.SetTexture("_Spread",bands[2]);
            film.SetTexture("_Veiling",bands[count-1]);
        }
        public void Resolve(Material film){
            if(count<2)return;
            Graphics.Blit(bands[0],combined,film,9);
            film.SetTexture("_GlowTex",combined);
        }
        public void End(){
            for(int i=0;i<count;i++){
                RenderTexture.ReleaseTemporary(bands[i]);bands[i]=null;
            }
            if(combined){RenderTexture.ReleaseTemporary(combined);combined=null;}
            count=0;
        }
        public void Release(){End();VFX.Drop(weights);weights=null;}
    }
}
