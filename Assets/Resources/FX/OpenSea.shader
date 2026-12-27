Shader "SimGT/Open water"
{
    // Low grazing views from the racing line. Only the sea uses this
    // pass. The infield pools use the short-range standing water shader.
    SubShader {
        Tags{"RenderType"="Opaque" "Queue"="Geometry+405"}
        Pass {
            Cull Back ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "SimLight.cginc"
            struct v2f {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                float coast:TEXCOORD1;
            };
            v2f vert(float4 vertex:POSITION,float2 uv:TEXCOORD0){
                v2f o;
                float3 p=mul(unity_ObjectToWorld,vertex).xyz;
                float3 ray=p-_WorldSpaceCameraPos;
                float r=max(length(ray),1.);
                float farZ=_ProjectionParams.z*.976;
                float nearZ=min(2240.,farZ*.77);
                float reach=farZ-nearZ;
                float depth=r<=nearZ?r:nearZ+reach*(1.-rcp(1.+(r-nearZ)/reach));
                o.pos=UnityWorldToClipPos(_WorldSpaceCameraPos+ray*(depth/r));
                o.world=p;
                o.coast=uv.x;
                return o;
            }
            half4 frag(v2f i):SV_Target {
                float3 delta=i.world-_WorldSpaceCameraPos;
                float r=max(1.,length(delta));
                float3 v=-delta/r;
                float2 q=i.world.xz;
                float t=_RaceClock;
                float tide=sgFieldNoise(.0217*q+.077*t);
                float shift=sgFieldNoise(.012*q-.018*t);
                float phase=dot(q,float2(.161,.49))-1.18*t+tide*2.;
                float scale=1.-smoothstep(1200.,3200.,r);
                float wave=sin(phase)*scale;
                float2 ripple=float2(sgFieldNoise(q*float2(.39,.74)-.114*t),
                    sgFieldNoise(q*float2(.41,1.19)+.163*t))-.5;
                float wind=.4+_RainAir*.62;
                float3 n=normalize(float3(.027*wave+.131*wind*ripple.x,1.,.049*wave+.183*wind*ripple.y));
                float crest=smoothstep(.6,1.15,tide+.157*wave+.241*ripple.y);
                float wash=1.-smoothstep(7.,59.,i.coast+16.*shift);
                float shelf=1.-smoothstep(83.,741.,i.coast+175.*shift);
                float bore=sin(.38*i.coast+1.24*t+4.4*shift);
                float foam=wash*saturate(.55+.37*bore+.563*crest+1.29*ripple.x);
                foam+=.168*wind*crest*scale;
                float3 upper=diffuseSky(float3(0,1,0));
                float3 light=upper+_SunEnergy.rgb*saturate(_SunDir.y)*cloudShade(i.world);
                float3 sea=lerp(float3(.009,.049,.096),float3(.019,.169,.168),shelf);
                sea*=.73+.29*shift+.19*tide;
                float3 overcast=lerp(sea,float3(.069,.097,.105),.67*_RainAir);
                float3 colour=lerp(overcast,.617,saturate(foam))*light;
                float grazing=1.-saturate(dot(n,v));
                float3 horizon=lerp(upper,airLight(-v),.56);
                float fresnel=.035+.57*pow(grazing,5.);
                colour=lerp(colour,horizon*float3(.286,.371,.515),fresnel*(1.-.87*foam));
                float alignment=saturate(dot(n,normalize(_SunDir.xyz+v)));
                float sunGlint=exp2((alignment-1.)*lerp(913.,177.,wind));
                colour+=_SunEnergy.rgb*(sunGlint*.374+.053*pow(alignment,42.))*(.17+1.4*tide);
                return half4(fogged(colour,v,r),1.);
            }
            ENDCG
        }
    }
}
