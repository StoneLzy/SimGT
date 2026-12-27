Shader "SimGT/Static sun occluders" {
    SubShader {
        Pass {
            // Compare metric depth in target space, towards the sun. No
            // clip-space depth, reversed-Z flag or external depth buffer.
            Cull Off ZWrite Off ZTest Always Blend One One BlendOp Max
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment nearest
            #include "UnityCG.cginc"
            float4x4 _CasterVP;
            struct v2f { float4 pos:SV_POSITION;float z:TEXCOORD0; };
            v2f vert(float4 p:POSITION) {
                float3 uvz=mul(_CasterVP,p).xyz;
                v2f o;
                float2 ndc=uvz.xy*2.-1.;
                #if UNITY_UV_STARTS_AT_TOP
                ndc.y=-ndc.y;
                #endif
                o.pos=float4(ndc,.5,1);
                o.z=uvz.z;
                return o;
            }
            float nearest(v2f i):SV_Target{return i.z;}
            ENDCG
        }
    }
}
