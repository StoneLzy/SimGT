Shader "SimGT/Wiper"
{
    Properties { _Kind("Index",Float)=0 }
    SubShader
    {
        Tags{"RenderType"="Opaque" "DisableBatching"="True"}
        Cull Off
        Pass
        {
            Tags{"LightMode"="ForwardBase"}
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "SimLight.cginc"
            #include "Wiper.cginc"
            float _Kind;
            struct app{float4 vertex:POSITION;float3 normal:NORMAL;float4 color:COLOR;};
            struct vs{float4 pos:SV_POSITION;float3 p:TEXCOORD0;float3 c:TEXCOORD1; SHADOW_COORDS(2)};
            vs vert(app v){
                vs o;
                v.vertex.xyz=rotateBlade(v.vertex.xyz,_Kind);
                o.pos=UnityObjectToClipPos(v.vertex);
                o.p=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.c=GammaToLinearSpace(v.color.rgb);
                TRANSFER_SHADOW(o)
                return o;
            }
            half4 frag(vs i):SV_Target{
                float3 n=normalize(cross(ddy(i.p),ddx(i.p)));
                float3 eye=_WorldSpaceCameraPos-i.p;
                float3 v=normalize(eye);
                n*=dot(n,v)<0?-1.:1.;
                float l=saturate(dot(n,_SunDir.xyz));
                float3 c=i.c*(.23+bounce(n)+_SunEnergy.rgb*l*SHADOW_ATTENUATION(i));
                float3 r=simReflect(i.p,reflect(-v,n),4.22);
                c+=r*(.008+.032*pow(1.-saturate(dot(n,v)),4.));
                return half4(fogged(c,v,length(eye)),1.);
            }
            ENDCG
        }
        // Use the animated pose for scene depth as well as the colour pass.
        // Otherwise a distant tyre wake leaks over the windscreen wipers.
        Pass {
            Tags{"LightMode"="ShadowCaster"}
            ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex bladeDepth
            #pragma fragment writeDepth
            #include "UnityCG.cginc"
            float _Kind,_RaceClock;
            float4 _SkyState,_Celestial;
            #include "Wiper.cginc"
            float4 bladeDepth(float4 v:POSITION):SV_POSITION {
                return UnityObjectToClipPos(float4(rotateBlade(v.xyz,_Kind),1));
            }
            float4 writeDepth():SV_Target {return 0;}
            ENDCG
        }
    }
}
