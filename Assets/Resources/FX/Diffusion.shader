Shader "SimGT/Diffusion" {
    Properties { _MainTex ("Scene",2D)="white"{} }
    SubShader {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _Last, _Soft;
        float4 _MainTex_TexelSize;
        float2 _Axis;
        float _Slide, _Travel, _Veil;
        half4 reduce(v2f_img i):SV_Target{
            float2 d=_MainTex_TexelSize.xy*1.28;
            return .25*(tex2D(_MainTex,i.uv+d)+tex2D(_MainTex,i.uv-d)+
                tex2D(_MainTex,i.uv+float2(d.x,-d.y))+tex2D(_MainTex,i.uv+float2(-d.x,d.y)));
        }
        half4 spread(v2f_img i):SV_Target{
            float2 d=_Axis;
            float2 uv=i.uv;
            return .19648355*tex2D(_MainTex,uv)
                +.29690696*(tex2D(_MainTex,uv+d*1.41176)+tex2D(_MainTex,uv-d*1.41176))
                +.094470397*(tex2D(_MainTex,uv+d*3.2941)+tex2D(_MainTex,uv-d*3.2941))
                +.01038136*(tex2D(_MainTex,uv+d*5.17647)+tex2D(_MainTex,uv-d*5.17647));
        }
        half4 exchange(v2f_img i):SV_Target{
            // A smooth travelling shutter and a brief horizontal rack of
            // focus. Keep both endpoints pixel perfect at any aspect ratio.
            float t=smoothstep(0.,1.,_Travel);
            float k=4.*t*(1.-t);
            float2 uv=i.uv;
            float a=smoothstep(-.24,.24,(_Travel-.5)*1.97+(uv.x-.5)*_Slide+.09*(uv.y-.5));
            float2 oldUV=uv+float2(.089*t*_Slide,0.);
            float2 newUV=uv-float2(.075*(1.-t)*_Slide,0.);
            float2 d=float2(.0089*k,0.);
            half3 col=0.;
            [unroll] for(int j=-4;j<=4;j++){
                float f=1.-abs(j)*.175;
                col+=f*lerp(tex2D(_Last,oldUV+d*j).rgb,tex2D(_MainTex,newUV+d*j).rgb,a);
            }
            return half4(col/5.5,1.);
        }
        float4 _Layout;
        half4 scenery(v2f_img i):SV_Target{
            float aspect=_Layout.x/_Layout.w;
            float t=_Layout.y;
            float2 uv=i.uv-.5;
            uv*=min(1.,float2(aspect,1./aspect));
            float k=smoothstep(0.,1.,_Layout.z);
            float2 still=.5+uv*.934;
            float s=.925-.013*sin(t*.287)-.037*(1.-k);
            float2 live=.5+uv*s+float2(.024*sin(.144*t),.019*sin(.079*t));
            float3 p=tex2D(_MainTex,live).rgb;
            if(k<.999)p=lerp(tex2D(_Last,still).rgb,p,k);
            return half4(p,1.);
        }
        half4 cover(v2f_img i):SV_Target{
            half3 raw=tex2D(_MainTex,i.uv).rgb;
            half3 soft=tex2D(_Soft,i.uv).rgb;
            return half4(lerp(raw,soft,_Veil),1.);
        }
        ENDCG
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment reduce
            ENDCG
        }
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment spread
            ENDCG
        }
        Pass {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment exchange
            ENDCG
        }
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment cover
            ENDCG
        }
        Pass {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment scenery
            ENDCG
        }
    }
}
