Shader "SimGT/Promenade"
{
    Properties{_Paint("Paint",Color)=(.9,.91,.96,1)}
    SubShader{
        Pass{
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct io {float4 p:SV_POSITION;float3 rgb:COLOR0;};
            float4 _Paint;
            io vert(appdata_full v) {
                io o;
                o.p=UnityObjectToClipPos(v.vertex);
                float3 n=UnityObjectToWorldNormal(v.normal);
                float3 rgb=lerp(v.color.rgb*v.color.rgb,_Paint.rgb,v.color.a);
                float3 l=normalize(float3(-1.,.83,.34));
                float3 h=normalize(l+normalize(WorldSpaceViewDir(v.vertex)));
                float shine=pow(saturate(dot(n,h)),22.)*.96;
                float3 day=rgb*(float3(.265,.323,.379)+saturate(dot(l,n))*float3(1.19,.997,.894));
                o.rgb=day+shine+float3(.097,.158,.19)*saturate(n.y)*(.42+.58*(1.-v.color.a));
                return o;
            }
            half4 frag(io i):SV_Target{return half4(i.rgb,1.);}
            ENDCG
        }
    }
}
