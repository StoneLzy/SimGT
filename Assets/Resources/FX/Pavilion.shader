Shader "SimGT/Pavilion"
{
    Properties
    {
        _SurfaceTex("Floor",2D)="white"{}
        _FineNormal("Grain",2D)="bump"{}
        _Properties("Porosity",2D)="white"{}
        _Marina("Small Harbour",2D)="white"{}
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
            sampler2D _SurfaceTex,_FineNormal,_Properties,_Marina;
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
                if(_Kind==7){
                    float3 d=normalize(p-float3(0,1.84,0));
                    float2 uv=float2(.5+atan2(d.z,d.x)*.15915494+.287,.5+asin(d.y)*.31830989);
                    float3 lum=tex2Dlod(_Marina,float4(uv,0,.46)).rgb;
                    if(_StudioDark>.5){
                        // The closed solar shade transmits a trace of harbour
                        // light. Keep sky detail out of the clear-coat lobe.
                        float through=saturate(dot(lum,float3(.22,.66,.12)));
                        return half4(float3(.015,.023,.037)*(.38+through),1.);
                    }
                    return half4(min(lum*3.23,9.68)+float3(.052,.079,.094),1.);
                }
                float radial=length(p.xz);
                if(_Kind==8){
                    // The emitter and its flag occupy actual positions on
                    // the skylight. The fade is keyed to each diffuser.
                    float across=p.z>3.6?(p.z-3.96)*3.28:p.x<0.?(p.x+2.45)*1.342:(2.85-p.x)*2.53;
                    float strip=1.-smoothstep(-.83,1.,across);
                    float endFall=1.-.265*smoothstep(1.73,3.68,p.z>3.6?abs(p.x):abs(p.z));
                    float bank=_StudioDark>.5?(p.z>3.6?.002:.152):1.;
                    return half4(c*(4.36+19.82*strip)*endFall*bank,1.);
                }
                if(_Kind==4){
                    float fall=1.-smoothstep(4.31,5.57,radial);
                    return half4(c*(radial>6.?7.91:.77+fall*(.74+.58*saturate(p.x*.112+.5)))*lerp(1.,.007,_StudioDark),1.);
                }
                if(_Kind==5)return half4(c*lerp(2.97,.051,_StudioDark),1.);
                float shadow=SHADOW_ATTENUATION(i);
                float3 H=normalize(v+_SunDir.xyz);
                n*=dot(n,v)<0.?-1.:1.;
                float3 indirect=lerp(_BounceEnergy.rgb,_SkyEnergy.rgb,n.y*.46+.5);
                if(_Kind==1){
                    float2 st=p.xz*.237;
                    float3 concrete=tex2D(_SurfaceTex,st).rgb;
                    float2 scratch=tex2D(_FineNormal,st).xy*2.-1.;
                    float3 pore=tex2D(_Properties,st).rgb;
                    float g=dot(concrete,float3(.24,.61,.15));
                    float2 slab=abs(frac((p.xz+float2(.08,.04))*float2(.44,.51)+.5)-.5);
                    float dist=min(slab.x,slab.y);
                    float seam=(1.-smoothstep(.0004,.00186+fwidth(dist)*.56,dist))*smoothstep(3.55,3.57,radial);
                    float3 stone=lerp(float3(.82,.854,.922),float3(.933,.883,.81),smoothstep(3.547,3.55,radial));
                    stone*=pore.r*(.304+.258*g+.016*sgFieldNoise(st));
                    float3 face=normalize(float3(.063*scratch.x,1,.063*scratch.y));
                    float3 bounce=atelierIrradiance(p,face);
                    float3 lighting=_SunEnergy.rgb*shadow*saturate(dot(face,_SunDir.xyz));
                    lighting+=indirect*.642+bounce*(.428+.572*shadow);
                    float3 col=stone*lighting;
                    float rough=clamp(.061+.248*pore.g+.115*seam,.09,.42);
                    // At contact the mirrored wheel is very close to the stone.
                    // The wider footprint of room lights blurs them sooner.
                    float grazing=1.-saturate(dot(v,face));
                    float bloom=.63+rough*6.88+grazing*.58;
                    float3 env=screenMirror(i.screen,scratch*.00132,bloom);
                    float fres=.057+.512*pow(1.-saturate(dot(v,face)),4.75);
                    col=lerp(col,env,fres*(.96-rough*.448));
                    col*=1.-.278*seam;
                    col+=float3(.109,.091,.063)*exp2(-36.*abs(radial-3.594))*lerp(1.,.121,_StudioDark);
                    if(_StudioDark>.5)col+=inspectionLamps(p,face,v,stone,rough);
                    return half4(col,1.);
                }
                float nl=saturate(dot(n,_SunDir.xyz));
                float3 wrap=_SunEnergy.rgb*shadow*nl;
                float rim=pow(1.-saturate(dot(v,n)),3.);
                float z=p.y+.37;
                if(_Kind==2){
                    float grain=sgFieldNoise(p.xz*113.+p.y*.36);
                    c*=.864+.22*grain+.28*sgFieldNoise(p.xz*31.+p.y*.063);
                }
                if(_Kind==6){
                    float fleck=sgFieldNoise(p.xz*31.37+p.y*43.);
                    c*=.734+.52*fleck;
                }
                float3 col=c*(wrap+indirect*(.693+.38*shadow)+.39*atelierIrradiance(p,n));
                col*=.48+.52*smoothstep(.23,1.26,z);
                if(_Kind==3){
                    col+=lerp(.103,.005,_StudioDark)*rim;
                    col+=shadow*_SunEnergy.rgb*sunLobe(c*.425+.042,.337,saturate(dot(n,v)),nl,
                                                    saturate(dot(n,H)),saturate(dot(v,H)));
                }
                if(_StudioDark>.5)col+=roadLamps(p,n,v,c,.19,length(p-_WorldSpaceCameraPos),0.,n);
                return half4(col,1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
