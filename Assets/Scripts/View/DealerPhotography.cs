using System;
using UnityEngine;

namespace SimGT
{
    // Single lighting reference for the dealership, catalogue and VIN portraits.
    // The portrait camera only sees a car. Its reflection is a capture of the
    // empty dealership, never a cubemap from the last race or the current menu.
    public static class DealerPhotography
    {
        public static readonly Vector3 Direction=new Vector3(.33f,.493f,-.80f).normalized;
        public static readonly Color Key=new Color(1.67f,1.491f,1.286f);
        public static readonly Color Sky=new Color(.513f,.596f,.714f);
        public static readonly Color Bounce=new Color(.279f,.267f,.246f);
        public const float Exposure=.568f;
        public const int Size=256;
        public static float Frame(Camera camera,RoadCar car,float aspect){
            var model=car.model;
            // Keep the tyre contact patches in frame. Extend just the upper
            // edge for a tall wing or aerial, using the fitted chassis bounds.
            float half=Mathf.Max(model.height*.70f,model.length*.575f/aspect);
            float aim=model.height*.425f;
            float rise=.5f*Mathf.Max(0,car.MotionBounds.max.y+.058f-(aim+half));
            var target=new Vector3(0,aim+rise,model.BumperBias);
            float distance=model.length*2.48f;
            var direction=new Vector3(1f,.167f,.657f).normalized;
            camera.transform.SetPositionAndRotation(target+direction*distance,Quaternion.LookRotation(-direction));
            camera.aspect=aspect;
            camera.fieldOfView=2*Mathf.Atan2(half+rise,distance)*Mathf.Rad2Deg;
            return distance;
        }

        internal sealed class LightBox : IDisposable
        {
            // No live scene, reflection pass or second light rig in the menus.
            // One shared 256px half-float cube for the duration of the cache.
            Cubemap cube;
            readonly int[] vectors=Array.ConvertAll(new[]{"_SunDir","_SunEnergy","_SkyEnergy","_BounceEnergy",
                "_ProbeOrigin","_ProbeRoad","_Mist","_RainState","_SkyState","_LookFocus"},Shader.PropertyToID);
            readonly Vector4[] values={Direction,Key,Sky,Bounce,new Vector4(0,1.029f,0,0),Vector3.up,
                new Vector4(.221f,.232f,.25f,0),Vector4.zero,Vector4.zero,Vector4.zero};
            readonly int[] floats=Array.ConvertAll(new[]{"_InStudio","_StudioDark","_ProbeWidth","_ReflectPass","_VenuePower"},Shader.PropertyToID);
            readonly float[] levels={2,0,Size,0,0};
            readonly Vector4[] previous;
            readonly float[] previousLevels;
            static readonly int environment=Shader.PropertyToID("_Environment");

            internal LightBox(){
                previous=new Vector4[vectors.Length];
                previousLevels=new float[floats.Length];
                var map=Resources.Load<TextAsset>("Insignia/DealerProbe");
                if(!map||!SystemInfo.SupportsTextureFormat(TextureFormat.RGBAHalf))return;
                var image=map.GetData<ushort>();
                int step=Size*Size*4;
                if(image.Length!=step*6){Debug.LogWarning("Invalid dealer reflection size");return;}
                cube=new Cubemap(Size,TextureFormat.RGBAHalf,true){
                    name="Photographic pavilion",hideFlags=HideFlags.DontSave,filterMode=FilterMode.Trilinear,
                    wrapMode=TextureWrapMode.Clamp};
                for(int i=0;i<6;i++)cube.SetPixelData(image,0,(CubemapFace)i,i*step);
                cube.Apply(true,true);
            }
            public void Capture(Camera camera){
                var old=Shader.GetGlobalTexture(environment);
                for(int i=0;i<vectors.Length;i++)previous[i]=Shader.GetGlobalVector(vectors[i]);
                for(int i=0;i<floats.Length;i++)previousLevels[i]=Shader.GetGlobalFloat(floats[i]);
                try{
                    for(int i=0;i<vectors.Length;i++)Shader.SetGlobalVector(vectors[i],values[i]);
                    for(int i=0;i<floats.Length;i++)Shader.SetGlobalFloat(floats[i],levels[i]);
                    if(cube)Shader.SetGlobalTexture(environment,cube);
                    camera.Render();
                }finally{
                    if(cube)Shader.SetGlobalTexture(environment,old);
                    for(int i=0;i<floats.Length;i++)Shader.SetGlobalFloat(floats[i],previousLevels[i]);
                    for(int i=0;i<vectors.Length;i++)Shader.SetGlobalVector(vectors[i],previous[i]);
                }
            }
            public void Dispose(){if(cube)VFX.Drop(cube);cube=null;}
        }
    }
}
