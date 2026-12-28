Shader "SimGT/Atmosphere"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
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
