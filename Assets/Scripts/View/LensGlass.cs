using UnityEngine;

namespace SimGT
{
    // After exposure and before type. The menu only ever sees the scene,
    // so letters, cursors and other controls stay crisp above the diffusion.
    [RequireComponent(typeof(Camera))]
    public sealed class LensGlass:MonoBehaviour
    {
        Material material;
        RenderTexture soft,scene,outgoing;
        float age=1,sign=1,duration=.34f;
        Texture plate,previous;
        float mixTime=1,elapsed;
        public void Backplate(Texture image){
            if(plate==image)return;
            previous=plate?plate:image;plate=image;
            elapsed=0;
            mixTime=previous==plate?1:0;
        }
        public Material cartography;
        public bool HasPlate=>plate!=null||cartography;
        public bool frames;
        public float dim;
        public Texture Blur=>soft;
        public void Exchange(int direction,float seconds=.34f){
            if(!enabled||!scene||!frames)return;
            // Freeze the last composite, including a partially completed
            // pan. A second press mid-change can reverse without a jump.
            (outgoing,scene)=(scene,outgoing);
            sign=direction<0?-1:1;
            age=0;duration=seconds;
        }
        public void Step(float dt){
            age=Mathf.Min(1,age+dt/duration);
            elapsed+=dt;mixTime=Mathf.Min(1,mixTime+dt/.46f);
        }
        void OnRenderImage(RenderTexture src,RenderTexture dest){
            if(cartography){Graphics.Blit(cartography.mainTexture,dest,cartography);return;}
            if(!material)material=VFX.Paint("Diffusion");
            int w=Mathf.Max(72,src.width/5),h=Mathf.Max(48,src.height/5);
            if(soft&&(w!=soft.width||h!=soft.height))Clear();
            if(!soft)soft=VFX.Target(w,h,0,"Frosted glass",true);
            if((frames||plate)&&!scene)scene=VFX.Target(src.width,src.height,0,"In view",false);
            var temp=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGBHalf);
            temp.filterMode=FilterMode.Bilinear;temp.wrapMode=TextureWrapMode.Clamp;
            RenderTexture frame=src;
            if(plate){
                material.SetTexture("_Last",previous);
                material.SetVector("_Layout",new Vector4((float)src.width/src.height,elapsed,mixTime,(float)plate.width/plate.height));
                Graphics.Blit(plate,scene,material,4);
                frame=scene;
            }else if(frames){
                if(age<1&&outgoing){
                    material.SetTexture("_Last",outgoing);
                    material.SetFloat("_Slide",sign);material.SetFloat("_Travel",age);
                    Graphics.Blit(src,scene,material,2);
                }else Graphics.Blit(src,scene);
                frame=scene;
            }
            Graphics.Blit(frame,temp,material,0);
            material.SetVector("_Axis",new Vector4(1.96f/w,0,0,0));
            Graphics.Blit(temp,soft,material,1);
            material.SetVector("_Axis",new Vector4(0,1.96f/h,0,0));
            Graphics.Blit(soft,temp,material,1);
            material.SetVector("_Axis",new Vector4(1.427f/w,.816f/h,0,0));
            Graphics.Blit(temp,soft,material,1);
            RenderTexture.ReleaseTemporary(temp);
            if(dim>.001f){
                material.SetTexture("_Soft",soft);
                material.SetFloat("_Veil",dim);
                Graphics.Blit(frame,dest,material,3);
            }else Graphics.Blit(frame,dest);
        }
        void Clear(){
            VFX.Release(ref soft);VFX.Release(ref scene);VFX.Release(ref outgoing);
            age=1;
        }
        void OnDisable(){Clear();}
        void OnDestroy(){Clear();VFX.Drop(material);}
    }
}
