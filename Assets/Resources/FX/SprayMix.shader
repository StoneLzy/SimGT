Shader "SimGT/Spray resolve"
{
    Properties{_WheelVeil("Air",2D)="black"{}}
    SubShader {
        Tags{"Queue"="Transparent+77" "RenderType"="Transparent"}
        Cull Off ZWrite Off ZTest Always Blend One OneMinusSrcAlpha
        Pass {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local __ SG_LAYERED_WAKE
            #include "UnityCG.cginc"
            float3 _LookFocus;
            // The resolve also uses the third channel of the optical target.
            // Let the shared gather handle ordinary rays, then test missing
            // silhouettes against this wider measurement below.
            #if defined(SG_LAYERED_WAKE)
                #define SG_RESOLVE_FRONT 1
                #undef SG_LAYERED_WAKE
                Texture2D<float4> _VeilMoments;
            #endif
            #include "WakeSampling.cginc"
            struct data{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
            data vert(float4 p:POSITION){
                data o;o.pos=float4(p.xy,0.,1.);
                o.uv=p.xy*.5+.5;
                #if UNITY_UV_STARTS_AT_TOP
                o.uv.y=1.-o.uv.y;
                #endif
                return o;
            }
            half4 frag(data i):SV_Target{
                float2 unused;
                float4 air=wakeColumn(i.uv,unused);
                #if defined(SG_RESOLVE_FRONT)
                    // A narrow roof strip can miss every nearby depth tap.
                    // Recover only the measured foreground fraction, even
                    // when a distant second plume shifts the mean behind it.
                    [branch]if(air.a<.002){
                        float4 allAir=_WheelVeil.SampleLevel(sampler_LinearClamp,i.uv,0.);
                        [branch]if(allAir.a>.002){
                            float z=wakeDepth(i.uv);
                            if(z<.84)return air;
                            float2 ndc=i.uv*2.-1.;
                            #if UNITY_UV_STARTS_AT_TOP
                                ndc.y=-ndc.y;
                            #endif
                            float2 slope=(ndc+UNITY_MATRIX_P._m02_m12)/UNITY_MATRIX_P._m00_m11;
                            float radial=z*sqrt(1.+dot(slope,slope));
                            float focus=min(150.,length(_LookFocus-_WorldSpaceCameraPos));
                            float3 m=_VeilMoments.SampleLevel(sampler_LinearClamp,i.uv,0.).rgb/allAir.a;
                            float width=sqrt(max(.0025,m.y-m.x*m.x));
                            float front=smoothstep(width*.25,width*1.50,radial-focus-m.x);
                            float limit=max(2.,.79*focus);
                            float measured=saturate(m.z)*smoothstep(limit,limit+.16,radial);
                            float4 covered=allAir*max(front,measured);
                            if(covered.a>air.a)air=covered;
                        }
                    }
                #endif
                return air;
            }
            ENDCG
        }
    }
}
