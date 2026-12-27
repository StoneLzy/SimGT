Shader "SimGT/Distant ranges"
{
    Properties {
        _Kind("Location",Float)=2
        _Relief("Topography",2D)="gray"{}
        _SlopeField("Local elevation gradients",2D)="gray"{}
    }
    SubShader
    {
        Tags {"Queue"="Geometry+399" "RenderType"="Opaque"}
        Pass
        {
            Cull Back ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #define SG_SKY 1
            #include "SimLight.cginc"
            float _Kind;
            sampler2D _Relief,_SlopeField;
            struct app {float4 vertex:POSITION; float3 normal:NORMAL;};
            struct v2f {float4 pos:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;};
            v2f vert(app v){
                v2f o;
                float3 p=mul(unity_ObjectToWorld,v.vertex).xyz;
                float3 ray=p-_WorldSpaceCameraPos;
                float dist=max(length(ray),1.);
                // Preserve the angular silhouette from the actual eye.
                // Only compress clip depth beyond the local far field.
                float farZ=_ProjectionParams.z*.976;
                float nearZ=min(2240.,farZ*.77);
                float reach=farZ-nearZ;
                float depth=dist<=nearZ?dist:nearZ+reach*(1.-rcp(1.+(dist-nearZ)/reach));
                o.pos=UnityWorldToClipPos(_WorldSpaceCameraPos+ray*(depth/dist));
                o.p=p;o.n=UnityObjectToWorldNormal(v.normal);
                return o;
            }
            half4 frag(v2f i):SV_Target {
                float3 p=i.p;
                float3 dir=p-_WorldSpaceCameraPos;
                float d=length(dir);
                dir/=max(1.,d);
                float3 n=normalize(i.n);
                bool fuji=abs(_Kind-3.)<.5;
                float h=p.y+(fuji?543.:_Kind>5.5?365.:_Kind>4.5?178.:_Kind>3.5?111.:16.);
                float2 v=p.xz;
                float2 coord=(v+float2(18139,1173))*(1./17920.)+.5;
                float relief=fuji?saturate((.493-max(abs(coord.x-.5),abs(coord.y-.5)))*16.):0.;
                float4 geom=tex2D(_Relief,saturate(coord));
                float2 g=(geom.rg-.5)*(1./.49);
                float3 face=float3(g.x,sqrt(saturate(1.-dot(g,g))),g.y);
                n=normalize(lerp(n,face,relief*.918));
                float hills=1.-smoothstep(3920.,5180.,max(abs(v.x),abs(v.y)));
                float4 lower=tex2D(_SlopeField,v/(_Kind>3.5?10112.:10420.)+.5);
                float2 flanks=(lower.rg-.5)*(1./.491);
                float3 hillNormal=float3(flanks.x,sqrt(saturate(1.-dot(flanks,flanks))),flanks.y);
                n=normalize(lerp(n,hillNormal,hills*.937));
                float detail=sgFieldNoise(v*.0023)*.632+sgFieldNoise(v*.00679)*.24+sgFieldNoise(v*.031)*.128;
                float alpine=smoothstep(1740.,2580.,h+detail*380.);
                float3 woods=lerp(float3(.026,.052,.029),float3(.063,.084,.041),detail);
                float cover=.61*sgFieldNoise(v*.066)+.39*sgFieldNoise(v*.127);
                woods*=lerp(1.,(.72+.83*cover)*(.49+lower.b)*(.531+.517*lower.a),hills);
                float3 rock=lerp(float3(.073,.064,.067),float3(.183,.158,.156),detail);
                float3 col=lerp(woods,rock,alpine);
                float wav=(detail-.5)*452.+n.z*93.-abs(n.x)*110.+relief*(geom.a-.5)*1334.;
                float snowline=2376.+128.*_SkyState.y;
                float snow=smoothstep(snowline-97.,snowline+136.,h+wav);
                float ravine=smoothstep(.816,.972,n.y+detail*.15-.054);
                snow*=lerp(ravine,1.,saturate((h-2720.)*.00061));
                col=lerp(col,float3(.753,.777,.794),snow);
                col*=1.+(geom.b-.5)*1.41*relief;
                float3 direct=_SunEnergy.rgb*saturate(dot(n,_SunDir.xyz))*cloudShade(p);
                float3 color=(diffuseSky(n)*.836+direct)*col;
                // A distant opaque hillside takes one atmospheric path.
                // The clear-air table is a daylight model, so it cannot
                // supply radiance at night or below a solid rain deck.
                float up=smoothstep(130.,2970.,p.y);
                float dryD=1850.*(1.-exp2(-d*.000566))+.116*d;
                dryD=lerp(dryD,min(d*.763,1785.),hills*.608);
                float reliefD=lerp(dryD*lerp(1.,.679,up),d,_RainAir);
                float3 through=airThrough(dir,reliefD);
                float3 horizon=airLight(dir);
                float damp=max(_RainAir,_RainState.z);
                float3 clearHaze=lerp(horizon,airRadiance(dir),.34*up*(1.-damp)*(1.-_CloudCover));
                float4 cloud=vapour(normalize(float3(dir.x,max(.001,dir.y),dir.z)));
                float share=smoothstep(_Drift.z-185.,_Drift.z+_Drift.w*.94,p.y);
                // Rain hides the highest peaks behind the very same sky
                // sampled by the background. No second additive cloud pass.
                float merge=smoothstep(920.,lerp(4900.,2820.,_RainState.x),d)*damp;
                float3 scatter=lerp(clearHaze,skyColour(dir),merge);
                float cloudPath=share*(1.-damp);
                float3 farColor=lerp(scatter,color,through)*(1.-cloudPath*cloud.a)+cloudPath*cloud.rgb;
                return half4(max(0.,farColor),1.);
            }
            ENDCG
        }
    }
}
