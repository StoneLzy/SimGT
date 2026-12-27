Shader "SimGT/Tyre and loose ground"
{
    SubShader {
        Tags{"Queue"="Transparent+88" "RenderType"="Transparent" "DisableBatching"="True"}
        Cull Front ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            sampler3D _Vortex;
            float4 _SkyEnergy,_SunEnergy,_SunDir,_Mist;
            float _RaceClock;
            struct app {
                float4 vertex:POSITION;
                float4 center:TEXCOORD0;
                float4 axis:TEXCOORD1;
                float4 scale:TEXCOORD2;
            };
            struct v2f {
                float4 pos:SV_POSITION;
                float4 world:TEXCOORD0;
                float4 screen:TEXCOORD1;
                nointerpolation float4 center:TEXCOORD2;
                nointerpolation float4 axis:TEXCOORD3;
                nointerpolation float3 scale:TEXCOORD4;
            };
            v2f vert(app v){
                v2f o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.world=float4(v.vertex.xyz,-UnityObjectToViewPos(v.vertex).z);
                o.screen=ComputeScreenPos(o.pos);
                o.center=v.center;o.axis=v.axis;o.scale=v.scale.xyz;
                return o;
            }
            half4 frag(v2f i):SV_Target{
                // Solve the ray segment inside the ellipsoid, clipping the
                // far end against the tyres, body, track and other cars.
                float3 eye=_WorldSpaceCameraPos;
                float3 d=i.world.xyz-eye;
                float len=max(length(d),.001);
                d/=len;
                float3 z=i.axis.xyz;
                float3 x=normalize(float3(z.z,0,-z.x)),y=cross(z,x);
                float3 s=eye-i.center.xyz;
                float3 p=float3(dot(s,x),dot(s,y),dot(s,z))*i.scale;
                float3 v=float3(dot(d,x),dot(d,y),dot(d,z))*i.scale;
                float inv=rcp(dot(v,v));
                float center=-dot(p,v)*inv;
                float3 nearest=p+center*v;
                float r=1.-dot(nearest,nearest);
                if(r<=0.)discard;
                float halfChord=sqrt(r*inv);
                float2 uv=i.screen.xy/i.screen.w;
                #if UNITY_UV_STARTS_AT_TOP
                    if(_ProjectionParams.x>0.)uv.y=1.-uv.y;
                #endif
                float opaque=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,uv));
                float a=max(.046,center-halfChord);
                float b=min(min(len,opaque*len/max(.01,i.world.w)),center+halfChord);
                float stride=(b-a)/3.;
                if(stride<=.0001)discard;
                // World-space billows common to adjacent samples. No UV
                // islands, camera-facing discs or animated sprite atlas.
                float age=i.center.w;
                float dust=step(i.axis.w,0.);
                float3 advect=float3(.419,.43,-.238)*age;
                float3 offset=(eye-advect)*.406+float3(-.072,-.098,.046)*_RaceClock;
                float path=0.;
                [unroll] for(int j=0;j<3;j++){
                    float t=a+(j+.5)*stride;
                    float3 h=nearest+(t-center)*v;
                    float4 n=tex3Dlod(_Vortex,float4(offset+t*.406*d,0.));
                    float mass=saturate(1.-dot(h,h));
                    float erosion=saturate((n.r+.86*n.g+.63*n.a)*1.712-1.556);
                    path+=mass*mass*(.027+1.722*erosion)*(.54+.817*n.b);
                }
                float mu=saturate(dot(d,_SunDir.xyz));
                float3 lit=_SkyEnergy.rgb*.457+_SunEnergy.rgb*(.119+.171*pow(mu,6.));
                float3 colour=lit*lerp(float3(.873,.906,.958),float3(.698,.457,.221),dust);
                colour=lerp(colour,_Mist.rgb,saturate(a*_Mist.w));
                float depth=path*stride*abs(i.axis.w)*lerp(.191,.427,dust);
                depth*=smoothstep(.19,1.24,b)*(1.-smoothstep(99.,184.,a));
                return half4(colour,1.-exp2(-depth));
            }
            ENDCG
        }
    }
}
