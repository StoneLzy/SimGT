Shader "SimGT/Specular origins" {
    SubShader {
        Pass {
            Cull Off ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4x4 _OpticVP;
            struct Data {float4 pos:SV_POSITION; float3 world:TEXCOORD0; float3 n:TEXCOORD1;};
            Data vert(float4 v:POSITION,float3 normal:NORMAL){
                Data o;
                o.world=mul(unity_ObjectToWorld,v).xyz;
                o.n=UnityObjectToWorldNormal(normal);
                o.pos=mul(_OpticVP,float4(o.world,1));
                return o;
            }
            float4 frag(Data i):SV_Target {
                float3 n=normalize(i.n);
                float2 o=n.xy/max(1.e-6,abs(n.x)+abs(n.y)+abs(n.z));
                if(n.z<0.)o=(1.-abs(o.yx))*float2(o.x<0.?-1.:1.,o.y<0.?-1.:1.);
                float2 bits=round(saturate(o*.5+.5)*4095.);
                return float4(i.world,1.+bits.x+bits.y*4096.);
            }
            ENDCG
        }
    }
}
