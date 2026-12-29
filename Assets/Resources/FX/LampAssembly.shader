Shader "SimGT/Headlamp glass and optics"
{
    Properties
    {
        _MainTex("Lamp atlas",2D)="white"{}
        _Model("Vehicle",Float)=0
        _Mat("Surface",Vector)=(33,0,0,0)
        _Head("Beam",Float)=0
        _Alpha("Opacity",Float)=1
        _Src("Blend source",Float)=1
        _Dst("Blend destination",Float)=0
        _Depth("Write depth",Float)=1
        _Cull("Sides",Float)=0
    }
    SubShader
    {
        Tags{"Queue"="Geometry" "RenderType"="Opaque" "DisableBatching"="True"}
        Pass
        {
            Tags{"LightMode"="ForwardBase"}
            Blend [_Src] [_Dst]
            ZWrite [_Depth] Cull [_Cull]
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma multi_compile __ SG_PLANE_VIEW
            #include "SimLight.cginc"
            #include "CoachPanel.cginc"
            sampler2D _MainTex;
            float _Head,_Model,_Alpha,_Socket;
            float4 _Mat,_Blades,_Reflector;
            struct app{
                float4 vertex:POSITION;
                float3 normal:NORMAL;
                float2 uv:TEXCOORD0;
            };
            struct data{
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                float3 n:TEXCOORD1;
                float3 local:TEXCOORD2;
                SHADOW_COORDS(3)
                float2 uv:TEXCOORD4;
            };
            data vert(app v){
                data o;
                float3 reference=v.vertex.xyz;
                sgWings(v.vertex,v.normal);
                o.pos=UnityObjectToClipPos(v.vertex);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.n=UnityObjectToWorldNormal(v.normal);
                o.local=reference;o.uv=v.uv;
                TRANSFER_SHADOW(o)
                return o;
            }
            float mould(float phase){
                return cos(phase*6.2831853)*(1.-smoothstep(.25,.66,fwidth(phase)));
            }
            #include "SealedBeam.cginc"
            #include "Projector.cginc"
            half4 frag(data i):SV_Target{
                float3 V=_WorldSpaceCameraPos-i.world;
                float dis=max(length(V),.001);
                V/=dis;
                float3 N=normalize(i.n);
                if(dot(N,V)<0.)N=-N;
                float3 R=reflect(-V,N);
                float width=max(length(ddx(R)),length(ddy(R)));
                float lod=clamp(log2(max(.001,width*_ProbeWidth*.368)),.034,6.21);
                OutdoorLight field=exterior(i.world,N,dis,SHADOW_ATTENUATION(i),.67);
                float3 light=bounce(N)*field.indirect;
                if(_InStudio>.5){
                    light+=atelierIrradiance(i.world,N)*(.537+.463*field.shade);
                    light*=.46+.54*saturate(i.world.y*2.88+.132);
                }
                float3 key=_SunEnergy.rgb*field.shade;
                float id=_Model;
                bool glass=_Mat.x==27.||_Blades.w>.1||id==9.||id==10.||
                           (id>=12.&&id<=16.)||id==19.||id==20.||id==24.||id==26.||id==27.||id==37.||
                           id==60.||id==63.||id==64.||id==65.;
                float3 colour;
                UNITY_BRANCH if(glass)colour=sealedBeam(i.local,i.world,V,_SunDir.xyz,light,key,lod,_Mat.x==27.);
                else colour=projectorUnit(i.local,i.world,N,V,_SunDir.xyz,light,key,lod,i.uv);
                UNITY_BRANCH if(id==63.||id==64.){
                    // Retain the S30 donors' different embossed lens patterns
                    // over the depth-aware reflector and bulb.
                    float rib=sqrt(saturate(tex2D(_MainTex,i.uv).g));
                    colour*=lerp(1.,.683+.617*rib,1.-smoothstep(5.,12.,dis));
                }
                return half4(fogged(max(0.,colour),V,dis),_Alpha);
            }
            ENDCG
        }
        Pass
        {
            Tags{"LightMode"="ShadowCaster"}
            ZWrite On ZTest LEqual Cull Back
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex sgShadow
            #pragma fragment sgDepth
            #pragma multi_compile_shadowcaster
            #include "CoachShadow.cginc"
            ENDCG
        }
    }
}
