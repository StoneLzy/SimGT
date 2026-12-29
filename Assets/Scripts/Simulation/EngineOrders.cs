using System;
using static System.MathF;
using static SimGT.SMath;
namespace SimGT
{
    // Short, angle-normalised secondary pressure components. The timing
    // reference is always a live 720 degree cycle. Each layer contains
    // eight cycles and the primary firing order is largely removed.
    public sealed class EngineOrders
    {
        const int Mask=4095,Rows=16,Stride=Mask+1;
        readonly float[] bank;
        internal readonly Trackside field;
        public EngineOrders(byte[] pcm,byte[] takes=null)
        {
            if(pcm==null||pcm.Length!=3*Rows*Stride*2)throw new ArgumentException("Bad pressure table");
            if(takes!=null)field=new Trackside(takes);
            bank=new float[pcm.Length/2];
            for(int i=0;i<bank.Length;i++)bank[i]=(short)(pcm[i*2]|pcm[i*2+1]<<8)*(1f/32768);
        }
        public static bool TwinRotor(Model m)=>m.file=="Savanna"||m.file=="FD";
        public static bool FourRotor(Model m)=>m.file=="Mazda787B";
        public static int Events(Model m)=>FourRotor(m)?8:TwinRotor(m)?4:m.cylinders;
        public static int Family(Model m){
            if(m.cylinders>8||m.file=="Ferrari"||m.file=="LMP")return 2;
            if(m.cylinders==8||FourRotor(m)||m.file=="Bug"||m.file=="LeMans")return 1;
            return 0;
        }
        public static float Ratio(int events,int family)=>events/(family==0?6f:family==1?8f:10f);
        public float Sample(float angle,float band,int family){
            float p=angle*512;
            int i=(int)p;
            float v=p-i;
            float level=Sat(band)*(Rows-1);
            int row=Math.Min((int)level,Rows-2);
            int block=(family*Rows+row)*Stride;
            int a=block+(i&Mask),b=block+((i+1)&Mask);
            float u=Lerp(bank[a],bank[b],v);
            float w=Lerp(bank[a+Stride],bank[b+Stride],v);
            return Lerp(u,w,level-row);
        }
    }
}
