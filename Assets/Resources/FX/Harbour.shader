Shader "SimGT/Harbour panorama"
{
    Properties{
        _MainTex("Cycles",2D)="white"{}
        _FirstHit("Axial distances",2D)="black"{}
    }
    SubShader{
        Tags { "Queue"="Background" "RenderType"="Opaque" }
        Pass {
            ZWrite On ZTest Always Cull Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex,_FirstHit;
            float4 _Window;
            float _Clock;
            struct io {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;};
            io vert(appdata_base i) {
                io o;
                o.vertex=float4(i.vertex.x*2.,i.vertex.z*(2.*_ProjectionParams.x),.5,1.);
                o.uv=_Window.zw+(i.texcoord.xy-.5)*_Window.xy;
                return o;
            }
            float hash(float2 p){
                float3 t=frac(float3(p.xyx)*.1031);
                t+=dot(t,t.yzx+33.33);
                return frac((t.x+t.y)*t.z);
            }
            float field(float2 p){
                float2 q=floor(p),f=frac(p);
                f=f*f*(3.-2.*f);
                return lerp(lerp(hash(q),hash(q+float2(1,0)),f.x),
                    lerp(hash(q+float2(0,1)),hash(q+1),f.x),f.y);
            }
            struct Result {float4 color:SV_Target;float depth:SV_Depth;};
            Result frag(io i) {
                Result o;
                float2 uv=i.uv;
                float2 d=abs(uv-.5);
                float letterbox=smoothstep(.49,.621,max(d.x,d.y));
                uv=.5+sign(uv-.5)*(.5-abs(frac(.5+.5*d)*2.-1.5));
                float z=tex2Dlod(_FirstHit,float4(uv,0,0)).r;
                float depth=abs(z);
                float4 clip=mul(UNITY_MATRIX_P,float4(0,0,-min(32900.,max(2.,depth+.166)),1));
                o.depth=clip.z/clip.w;
                float t=_Clock;
                float2 ray=(uv-.5)*float2(1.624,.9135);
                float2 plane=depth*float2(ray.x,.94693+.321439*ray.y);
                float3 c=tex2D(_MainTex,uv).rgb;
                // The skyline is a cached Cycles render. Water highlights and
                // large cloud shadows move in metres, in the plane of the bay.
                if(z<0.){
                    float2 p=plane*float2(.226,.816);
                    float w=field(p+float2(.49*t,-.373*t));
                    float r=field(p*1.984-float2(.331*t,.629*t));
                    float k=saturate(.52+.38*sin(p.y+.65*p.x+3.*r+t*2.2)+.21*w);
                    float sheen=exp(-11.*abs(ray.x+.21+.05*sin(ray.y*3.1)));
                    c*=.912+.105*w+.071*k;
                    float sparkle=smoothstep(.705,.924,.57*w+.43*r);
                    sparkle*=1.-.89*smoothstep(890.,1560.,depth);
                    c+=(.017+.386*sheen)*float3(1,.958,.875)*sparkle*(.21+.79*k);
                }
                float shadow=field(plane*.0029+float2(.022*t,.007*t));
                shadow=.69*shadow+.31*field(plane*.0067+float2(.046*t,.018*t));
                c*=1.-.205*smoothstep(.49,.901,shadow)*(1.-smoothstep(1000,1880,depth));
                float l=dot(c,float3(.2126,.7152,.0722));
                c=lerp(l.xxx,c,1.068)*float3(1.04,1.035,1.05);
                c+=float3(.006,.01,.019)*(1.-smoothstep(0.,.202,l));
                c*=1.-.226*dot(ray,ray);
                o.color=float4(lerp(c,float3(.013,.025,.045),letterbox),1);
                return o;
            }
            ENDCG
        }
    }
}
