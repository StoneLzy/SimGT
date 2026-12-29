Shader "SimGT/Navigation" {
    SubShader{
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
            #include "UnityCG.cginc"
            float4 _Pose;      // transform to map (origin, forward)
            float4 _Page;      // layout width, height, scaled metres, local
            float4 _Focus;     // car station, lap length, look ahead, boost
            struct InputData {
                float4 position:POSITION;
                float2 normal:TEXCOORD0;
                float2 path:TEXCOORD1;
            };
            struct Raster {
                float4 p:SV_POSITION;
                float4 st:TEXCOORD0;
                float2 offset:TEXCOORD1;
            };
            float2 project(float2 q){
                return float2(dot(q,float2(_Pose.w,-_Pose.z)),dot(q,_Pose.zw));
            }
            Raster VS(InputData v){
                Raster o;
                float2 center=project(v.position.xy-_Pose.xy)*_Page.z;
                float lane=v.path.y,local=_Page.w;
                float size=lerp(lerp(3.44,1.83,lane)*_Focus.w,max(2.,abs(v.path.x)*_Page.z),local);
                float2 p=center+project(v.normal)*(size+3.);
                p.y-=_Page.y*.148*local;
                float2 q=p*2./_Page.xy;
                #if UNITY_UV_STARTS_AT_TOP
                q.y=-q.y;
                #endif
                o.p=float4(q,0,1);
                o.st=float4(sign(v.path.x)*(size+3.),v.position.z,size,lane);
                o.offset=p;
                return o;
            }
            half4 PS(Raster i):SV_Target{
                float d=abs(i.st.x),size=i.st.z;
                float aa=clamp(fwidth(i.st.x)*.63,.38,1.03);
                float width=size+lerp(1.81*min(1.,.55+.45*_Focus.w),1.46,_Page.w);
                float opacity=1.-smoothstep(width-aa,width+aa,d);
                float centre=1.-smoothstep(size-aa,size+aa,d);
                float rel=frac((i.st.y-_Focus.x)/_Focus.y)*_Focus.y;
                float front=1.-smoothstep(_Focus.z*.21,_Focus.z,rel);
                float pit=i.st.w;
                float3 asphalt=lerp(float3(.94,.96,.99),float3(.928,.586,.148),front*.882);
                asphalt=lerp(asphalt,float3(.176,.608,.904),pit);
                if(_Page.w>.5){
                    float edge=smoothstep(size-2.11-aa,size-2.11+aa,d);
                    float middle=(1.-smoothstep(.17,1.,d))*step(.45,frac(i.st.y*.13));
                    asphalt=lerp(float3(.061,.087,.121),asphalt,max(edge,.27*middle));
                    float fade=smoothstep(.011,.22,(.5-max(abs(i.offset.x)/_Page.x,abs(i.offset.y)/_Page.y)));
                    opacity*=fade;
                }
                float3 color=lerp(float3(.003,.005,.01),asphalt,centre);
                return half4(color,opacity*(.78+.22*centre)*lerp(1.,.819,pit));
            }
        ENDCG
        Pass{
            CGPROGRAM
            #pragma vertex VS
            #pragma fragment PS
            #pragma target 3.5
            ENDCG
        }
        // At compact scale the projected outside edge can fold across the
        // racing line on a hairpin. Keep the core over its overlapping border.
        Pass{
            Blend One One
            BlendOp Max
            CGPROGRAM
            #pragma vertex VS
            #pragma fragment PS
            #pragma target 3.5
            ENDCG
        }
    }
}
