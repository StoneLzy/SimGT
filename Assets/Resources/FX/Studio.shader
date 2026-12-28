Shader "SimGT/Atelier"
{
    Properties
    {
        _SurfaceTex("Floor",2D)="white"{}
        _FineNormal("Grain",2D)="bump"{}
        _Properties("Porosity",2D)="white"{}
        _Kind("Material",Float)=0
    }
    SubShader
    {
        Tags{"Queue"="Geometry" "RenderType"="Opaque"}
        Cull Off
        Pass
        {
            Tags {"LightMode"="ForwardBase"}
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "SimLight.cginc"
            #include "BayOcclusion.cginc"
            #define SG_INSPECTION
            #include "Beams.cginc"
            sampler2D _SurfaceTex,_FineNormal,_Properties;
            float _Kind;
            struct app {float4 vertex:POSITION;float3 normal:NORMAL;float4 color:COLOR;};
            struct outputV {
                float4 pos:SV_POSITION;
                float3 color:TEXCOORD0;
                float3 world:TEXCOORD1;
                float3 n:TEXCOORD2;
                float4 screen:TEXCOORD3;
                SHADOW_COORDS(4)
            };
            outputV vert(app v){
                outputV o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.color=GammaToLinearSpace(v.color.rgb);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.n=UnityObjectToWorldNormal(v.normal);
                o.screen=ComputeScreenPos(o.pos);
                TRANSFER_SHADOW(o)
                return o;
            }
            half4 frag(outputV i):SV_Target{
                float3 p=i.world;
                sgCutSet(p,_Kind);
                float3 v=normalize(_WorldSpaceCameraPos-p);
                float3 c=i.color;
                float3 n=normalize(i.n);
                float shadow=SHADOW_ATTENUATION(i);
                float d=length(p.xz);
                if(_Kind==1){
                    float2 st=p.xz;
                    float3 concrete=tex2D(_SurfaceTex,st*.184).rgb;
                    float g=dot(concrete,float3(.32,.52,.16));
                    float2 fine=tex2D(_FineNormal,st*.184).xy*2-1.;
                    float3 pore=tex2D(_Properties,st*.184).rgb;
                    float fl=.024+g*.139+.012*sgFieldNoise(st*1.25);
                    float2 slab=abs(frac((st+float2(.08,.04))*float2(.4,.34)+.5)-.5);
                    float gap=1.-smoothstep(.0004,.00237,min(slab.x,slab.y));
                    float3 base=float3(.942,.997,1.043)*fl*(1.-gap*.781)*pore.r;
                    float3 face=normalize(float3(fine.x*.093,1,fine.y*.093));
                    float3 irradiance=atelierIrradiance(p,face)+lerp(.112,.082,_StudioDark);
                    float3 col=base*irradiance*(.32+.68*shadow);
                    float2 varR=fine*.0067;
                    float rough=clamp(.113+.36*pore.g+.083*(sgFieldNoise(st*2)-.5),.09,.68);
                    float3 env=screenMirror(i.screen,varR,.65+rough*5.61);
                    float fres=.052+.421*pow(1.-saturate(dot(v,face)),4.75);
                    col=lerp(col,env,fres*(1.-.763*gap)*(.985-rough*.56));
                    if(_StudioDark>.5)col+=inspectionLamps(p,face,v,base,rough);
                    return half4(col,1);
                }
                if(_Kind==2){
                    float cv=(.573+.353*smoothstep(1.24,4.42,p.y))*(1.+.029*sin(p.y*39.));
                    return half4(c*float3(.967,1.08,1.268)*cv*lerp(1.,.18,_StudioDark),1);
                }
                if(_Kind==4){
                    float warm=smoothstep(3.3,5.8,abs(p.z));
                    float3 lightTint=lerp(float3(.871,.946,1.164),float3(1.213,1.014,.823),warm);
                    // Finite diffuser boxes. The outer cloth receives less
                    // light near its frame, where the return flange sits.
                    float diffuse=1.;
                    if(p.y>4.84&&p.y<5.19&&abs(p.z)<4.31&&abs(p.x)<2.35){
                        float u=min(min(abs(p.x+1.72)/.545,abs(p.x+.47)/.276),abs(p.x-1.384)/.6455);
                        float w=abs(abs(p.z)-2.09)/2.036;
                        float fall=exp2(-1.63*u*u-.219*w*w);
                        float rim=(1.-smoothstep(.731,1.015,u))*(1.-smoothstep(.754,1.,w));
                        diffuse=.072+.905*fall*rim;
                    }else if(p.y>4.83&&p.y<4.98){
                        float m=min(abs(abs(p.z)-5.941),abs(abs(p.z)-8.79));
                        diffuse=.14+.763*exp2(-m*m*17.);
                    }
                    float incidence=saturate(abs(dot(n,v)));
                    float attenuation=lerp(.394,1.,incidence);
                    if(_StudioDark>.5)attenuation*=abs(p.z)<4.31&&abs(p.x)>.83?.398:.016;
                    return half4(c*lightTint*(3.78+.167*p.y)*diffuse*attenuation,1);
                }
                if(_Kind==5)return half4(c*lerp(2.43,.091,_StudioDark),1);
                if(_Kind==6)return half4(c*lerp(.83,.086,_StudioDark),1);
                float bright=.611+.221*saturate(n.y)+.27*saturate(dot(n,normalize(float3(.458,.765,.614))));
                float stepped=saturate((p.y+.241)*.73)*.48+.52;
                float bandMask=.413+.587*shadow;
                float rim=(_Kind==3?.024:.006)*pow(1.-saturate(dot(n,v)),2.);
                float3 indirect=atelierIrradiance(p,n)*.571;
                float3 finish=c*bright*stepped*bandMask*(float3(.581,.699,.849)+indirect)+rim;
                if(_StudioDark>.5){
                    finish*=float3(.149,.171,.205);
                    finish+=roadLamps(p,n,v,c,.19,length(p-_WorldSpaceCameraPos),0.,n);
                }
                return half4(finish,1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
