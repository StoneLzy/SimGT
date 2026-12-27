Shader "SimGT/QA/Circuit receivers"
{
    SubShader {
        Pass {
            Cull Off ZTest LEqual ZWrite On
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "SimLight.cginc"
            SamplerState sampler_LinearClamp;
            #include "NearbyLight.cginc"
            UNITY_DECLARE_SCREENSPACE_SHADOWMAP(_VergeMask);
            float _ReceiverGroup;
            struct varying {
                float4 pos:SV_POSITION;
                float3 p:TEXCOORD0;
                float3 n:TEXCOORD1;
                float4 screen:TEXCOORD2;
            };
            varying vert(float4 p:POSITION,float3 n:NORMAL){
                varying v;
                v.pos=UnityObjectToClipPos(p);
                v.screen=ComputeScreenPos(v.pos);
                v.p=mul(unity_ObjectToWorld,p).xyz;
                v.n=UnityObjectToWorldNormal(dot(n,n)>1.e-7?n:float3(0,1,0));
                return v;
            }
            float y709(float3 c){return dot(c,float3(.2126,.7152,.0722));}
            // The camera and receiver shaders are unchanged. Revisit the same
            // geometry while the screen-space light mask is still bound.
            void frag(varying i,out float4 receiver:SV_Target0,out float4 axisDistance:SV_Target1,
                      out float4 exposure:SV_Target2,out float4 bounced:SV_Target3){
                float3 V=_WorldSpaceCameraPos-i.p;
                float d=length(V);V/=max(d,.001);
                float3 n=i.n*rsqrt(max(dot(i.n,i.n),1.e-8));
                if(dot(n,V)<-.002)n=-n;
                float realtime=UNITY_SAMPLE_SCREEN_SHADOW(_VergeMask,i.screen);
                float farCover=-1.;
                [branch]if(_SunCoverage.z>.0005)farCover=1.-_SunCoverage.z*solarOcclusion(i.p,n);
                OutdoorLight area=exterior(i.p,n,d,realtime,_ReceiverGroup<1.5?1.:.22);
                float direct=area.shade/max(.001,cloudShade(i.p));
                float mask=UnityComputeShadowFade(UnityComputeShadowFadeDistance(i.p,i.screen.w));
                receiver=float4(i.p,_ReceiverGroup);
                axisDistance=float4(n,d);
                exposure=float4(realtime,farCover,direct,mask);
                bounced=float4(y709(bounce(n)*area.indirect),y709(nearbyLight(area,n,1.)),
                                y709(nearbyLight(area,n,lensRange(d))),area.shelter);
            }
            ENDCG
        }
    }
}
