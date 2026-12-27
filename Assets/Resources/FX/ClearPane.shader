Shader "SimGT/Dry cabin glazing"
{
    SubShader {
        Tags{"Queue"="Transparent+161" "RenderType"="Transparent" "DisableBatching"="True"}
        Cull Off ZWrite Off ColorMask RGB
        // Without refracting drops the two optical terms can be applied in
        // tile memory. Match the wet shader at zero coverage, channel by channel.
        Pass {
            Blend DstColor Zero
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vertex
            #pragma fragment absorb
            #include "UnityCG.cginc"
            float4 vertex(float4 pos:POSITION):SV_POSITION{return UnityObjectToClipPos(pos);}
            half4 absorb():SV_Target{return half4(.971,.985,.991,1);}
            ENDCG
        }
        Pass {
            Blend One One
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vertex
            #pragma fragment reflected
            #include "SimLight.cginc"
            struct data{float4 pos:SV_POSITION;float3 world:TEXCOORD0;float3 n:TEXCOORD1;};
            data vertex(float4 pos:POSITION,float3 n:NORMAL){
                data o;
                o.pos=UnityObjectToClipPos(pos);
                o.world=mul(unity_ObjectToWorld,pos).xyz;
                o.n=UnityObjectToWorldNormal(n);
                return o;
            }
            half4 reflected(data i):SV_Target{
                float3 view=normalize(i.world-_WorldSpaceCameraPos);
                float3 n=normalize(i.n);
                float3 env=simReflect(i.world,reflect(view,normalize(n+float3(0.,0.,.03))),1.371);
                float angle=1.-abs(dot(n,view));
                float fresnel=.0027+.058*pow(saturate(angle),4.);
                return half4(min(env,2.1)*fresnel,0.);
            }
            ENDCG
        }
    }
}
