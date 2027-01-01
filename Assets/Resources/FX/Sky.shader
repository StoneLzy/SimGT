Shader "SimGT/Atmosphere"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off ZTest LEqual
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #define SG_STARS
            #define SG_SKY
            #include "SimLight.cginc"
            struct skyV { float4 pos:SV_POSITION;float3 d:TEXCOORD0; };
            skyV vert(float4 vertex:POSITION) {
                skyV o;
                o.pos=UnityObjectToClipPos(vertex);o.d=vertex.xyz;
                // Match the cleared depth exactly on both conventions,
                // including the short frustum of a rear or door mirror.
                #if defined(UNITY_REVERSED_Z)
                    o.pos.z=0.;
                #else
                    o.pos.z=o.pos.w;
                #endif
                return o;
            }
            half4 frag(skyV i):SV_Target {
                if(_InStudio>.5)return half4(lerp(float3(.241,.26,.293),float3(.003,.004,.007),_StudioDark),1);
                float3 c=skyColour(normalize(i.d));
                return half4(lerp(c,float3(.241,.26,.293),_InStudio),1);
            }
            ENDCG
        }
    }
}
