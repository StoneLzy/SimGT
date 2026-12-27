using System.IO;
using UnityEngine;

namespace SimGT
{
    // Rotate a fit that is mirror-symmetric about the solar meridian.
    // This only describes diffuse skylight. Its integral on a fully
    // exposed horizontal receiver is unchanged. Lamps, direct sunlight
    // and the three diffuse bounces are transferred independently.
    internal sealed class SkyAperture
    {
        const int bands=24;
        readonly Vector3[] table=new Vector3[2*bands*4];
        readonly Vector4[] weights=new Vector4[6];
        static readonly int shapeId=Shader.PropertyToID("_SkyShape");
        internal SkyAperture(){
            using var f=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Radiance/SkyShape").bytes,false));
            if(f.ReadInt32()!=0x314D4753||f.ReadInt32()!=bands||f.ReadInt32()!=4)
                throw new InvalidDataException("Unsupported angular sky table");
            for(int k=0;k<table.Length;k++)
                table[k]=new Vector3(f.ReadSingle(),f.ReadSingle(),f.ReadSingle());
        }

        Vector3 Band(int row,float t,float haze){
            int other=row+4*bands;
            return Vector3.LerpUnclamped(Vector3.LerpUnclamped(table[row],table[row+4],t),
                Vector3.LerpUnclamped(table[other],table[other+4],t),haze);
        }

        internal void Upload(ComputeShader shader,Weather w,Vector3 sun,bool enable){
            float index=Atmosphere.HeightIndex(w.altitude,bands);
            int layer=Mathf.Min((int)index,bands-2);
            float t=index-layer;
            int i=4*layer;
            float diffuse=enable?Mathf.Clamp01(1-w.night):0;
            float cover=w.overcast;
            // The sky away from cloud is drawn as a mixture of the
            // transport table and a measured horizon. The latter already
            // contributes to the long-range SH, so only assign the
            // unobstructed fraction to the solar lobe in the local field.
            float clear=diffuse*(1-cover)*(.75f-.19f*w.cloud);
            // A relative (1+2 sin(elevation)) profile. Its projected
            // average is 7/3. The constant is already in the dome term.
            float diffuseCloud=diffuse*cover*(6f/7f);
            float reciprocal=1f/Mathf.Sqrt(Mathf.Max(.0001f,sun.x*sun.x+sun.z*sun.z));
            float c=sun.x*reciprocal,s=sun.z*reciprocal;
            weights[0]=Band(i,t,w.haze)*clear+Vector3.one*diffuseCloud;
            weights[1]=Band(i+1,t,w.haze)*clear;
            Vector3 first=Band(i+2,t,w.haze)*clear;
            Vector3 second=Band(i+3,t,w.haze)*clear;
            weights[2]=first*c;weights[3]=first*s;
            weights[4]=second*(c*c-s*s);weights[5]=second*(2*c*s);
            // The older, isotropic field dimmed every vertical receiver by
            // 13.6%. Keep that prior only for the unmodelled part of the
            // dome and at night. Cosine visibility is already in the data.
            weights[0].w=.136f*(1-clear-diffuse*cover);
            shader.SetVectorArray(shapeId,weights);
        }
    }
}
