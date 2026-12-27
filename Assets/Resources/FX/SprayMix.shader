Shader "SimGT/Spray resolve"
{
    Properties{_Wake("Air",2D)="black"{}}
    SubShader {
        Tags{"Queue"="Transparent+77" "RenderType"="Transparent"}
        Cull Off ZWrite Off ZTest Always Blend One OneMinusSrcAlpha
        Pass {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            sampler2D _Wake;
            float4 _Tap;
            struct data{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
            data vert(float4 p:POSITION){
                data o;o.pos=float4(p.xy,0.,1.);
                o.uv=p.xy*.5+.5;
                #if UNITY_UV_STARTS_AT_TOP
                o.uv.y=1.-o.uv.y;
                #endif
                return o;
            }
            float depthAt(float2 uv){return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture,float4(uv,0,0)));}
            half4 frag(data i):SV_Target{
                float2 uv=i.uv;
                half4 coarse=tex2D(_Wake,uv);
                if(coarse.a<.002)return coarse;
                float z=depthAt(uv);
                if(z<.84)return 0.;
                // Evaluate the actual four footprint depths, not a difference
                // between two screen-space neighbours. A steep road can still
                // be continuous, and cutouts narrower than a quad can be sharp.
                float2 p=uv*_Tap.zw-.5;
                float2 f=frac(p);
                float2 a=(floor(p)+.5)*_Tap.xy;
                float2 b=a+float2(_Tap.x,0.);
                float2 c=a+float2(0.,_Tap.y);
                float2 d=a+_Tap.xy;
                float4 distances=float4(depthAt(a),depthAt(b),depthAt(c),depthAt(d));
                float4 dz=abs(distances-z)/max(.92,z);
                if(all(dz<.038))return coarse;
                float4 confidence=1.-smoothstep(.038,.144,dz);
                float4 weights=float4(1.-f.x,f.x,1.-f.x,f.x)*float4(1.-f.y,1.-f.y,f.y,f.y)*confidence;
                float weight=dot(weights,1.);
                float4 sum=tex2Dlod(_Wake,float4(a,0,0))*weights.x+
                    tex2Dlod(_Wake,float4(b,0,0))*weights.y+
                    tex2Dlod(_Wake,float4(c,0,0))*weights.z+
                    tex2Dlod(_Wake,float4(d,0,0))*weights.w;
                // At subpixel features fade into the supported half-space.
                float4 fallback=all(distances>z)?0.:coarse;
                return (sum+fallback*max(0.,.012-weight))/max(.012,weight);
            }
            ENDCG
        }
    }
}
