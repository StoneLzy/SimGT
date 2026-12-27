Shader "SimGT/Secondary radiance"
{
    Properties { _MainTex("Surface origins",2D)="black"{} }
    SubShader
    {
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert_img
            #pragma fragment frag
            #define SGTRACE 1
            #include "SimLight.cginc"
            #include "Fixtures.cginc"
            #include "NearbyLight.cginc"
            #include "VehicleRays.cginc"
            sampler2D _MainTex;
            float3 _OpticFrom;
            // The numerical triangle index and ray length must stay point
            // sampled. Only the resulting linear radiance can be filtered.
            half4 frag(v2f_img i):SV_Target {
                float2 hit=opticHit(i.uv);
                if(hit.x<=.047)return 0.;
                float4 s=tex2Dlod(_MainTex,float4(i.uv,0.,0.));
                if(s.w<1.)return 0.;
                uint bits=uint(s.w)-1u;
                float2 p=float2(bits&4095u,bits>>12u)*(2./4095.)-1.;
                float3 n=float3(p,1.-abs(p.x)-abs(p.y));
                if(n.z<0.)n.xy=(1.-abs(n.yx))*float2(n.x<0.?-1.:1.,n.y<0.?-1.:1.);
                n=normalize(n);
                float3 v=normalize(s.xyz-_OpticFrom);
                if(dot(n,v)>0.)n=-n;
                float3 ray=reflect(v,n);
                float3 o=s.xyz+n*.009+ray*.004;
                int tag=int(hit.y);
                float4 q=shadeIntersection(tag>>3,tag&7,o,ray,hit.x);
                // Premultiplication keeps the contribution of a very small
                // reflected car continuous at the edge of its silhouette.
                return half4(q.rgb*q.a,q.a);
            }
            ENDCG
        }
    }
}
