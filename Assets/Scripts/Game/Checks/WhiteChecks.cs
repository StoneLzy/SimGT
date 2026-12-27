using System;
using System.IO;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        void CheckWhitePoint(){
            var shader=Resources.Load<ComputeShader>("FX/WhiteReadback");
            int kernel=shader.FindKernel("ReadWhite");
            const int size=13,n=size*size+6;
            var lights=new Vector4[n];var rows=new Vector4[n*6];
            for(int j=0;j<n-6;j++){
                float r=(j%size-6)*.024f,b=(j/size-6)*.024f;
                lights[j]=new Vector4(Mathf.Pow(2,r),1,Mathf.Pow(2,b),1);
            }
            lights[n-6]=new Vector4(1,.003f,.001f,1);
            lights[n-5]=new Vector4(.003f,.004f,1,1);
            lights[n-4]=new Vector4(.008f,1,.011f,1);
            lights[n-3]=new Vector4(1.56f,.619f,.352f,1);
            lights[n-2]=new Vector4(.329f,.558f,1,1);
            lights[n-1]=new Vector4(.002f,.002f,.002f,1);
            using var a=new ComputeBuffer(n,16);
            using var output=new ComputeBuffer(rows.Length,16);
            a.SetData(lights);shader.SetBuffer(kernel,"_Lamps",a);shader.SetBuffer(kernel,"_Chromatic",output);
            shader.SetInt("_LampCount",n);shader.Dispatch(kernel,(n+63)/64,1,1);
            output.GetData(rows);
            using var log=new StreamWriter(Path.Combine(inspectionOutput,"white.csv"));
            log.WriteLine("id,r,g,b,temperature,tint,weighted_temperature,weighted_tint,swatch,x,y,z");
            float maximum=0;
            for(int i=0;i<n;i++){
                Vector4 v=lights[i],w=rows[6*i];
                for(int j=1;j<6;j++){
                    Vector4 x=rows[6*i+j];
                    if(j==1&&i<n-6)maximum=Mathf.Max(maximum,Mathf.Abs(x.x-x.y),Mathf.Abs(x.z-x.y));
                    log.WriteLine(FormattableString.Invariant($"{i},{v.x:F8},{v.y:F8},{v.z:F8},{w.x:F8},{w.y:F8},{w.z:F8},{w.w:F8},{j},{x.x:F8},{x.y:F8},{x.z:F8}"));
                }
            }
            Debug.Log($"White response {maximum:F7}");
            Verify(maximum<.00003f,"D65 reflectance");
            for(int i=n-6;i<n-3;i++)Verify(Mathf.Abs(rows[6*i].z)+Mathf.Abs(rows[6*i].w)<.0001f,"saturated source ignored "+i);
        }
    }
}
