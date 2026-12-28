Shader "SimGT/Rain light"
{
    SubShader {
        Pass {
            Cull Off ZWrite Off ZTest Always
            Blend One One
            ColorMask RGB
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "RainDepth.cginc"
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            sampler3D _Columns;
            float4 _Slices;
            struct output {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
            output vert(uint vertex:SV_VertexID){
                output o;
                o.uv=float2((vertex<<1)&2,vertex&2);
                o.pos=float4(o.uv*2.-1.,0.,1.);
                return o;
            }
            half4 frag(output i):SV_Target{
                float2 uv=i.uv;
                #if UNITY_UV_STARTS_AT_TOP
                    uv.y=1.-uv.y;
                #endif
                float z=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,uv));
                // The nearest slice spans part of the camera's near field.
                // Reject it entirely on driver, visor and instrument geometry.
                if(z<=1.17)return 0.;
                float slice=rainSlice(saturate(z*_Slices.z))-_Slices.x;
                // The procedural triangle bypasses Unity's GPU projection.
                // Match the optical Y axis to the camera, not the depth UV.
                if(_ProjectionParams.x*_Slices.y<0.)i.uv.y=1.-i.uv.y;
                return half4(tex3Dlod(_Columns,float4(i.uv,slice,0.)).rgb,0.);
            }
            ENDCG
        }
        Pass {
            Cull Front ZWrite Off ZTest Always
            Blend One One
            ColorMask RGB
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex portVertex
            #pragma fragment portPixel
            #pragma multi_compile_local __ SG_DRY_PORT
            #include "LampAir.cginc"
            ENDCG
        }
    }
}
