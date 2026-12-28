Shader "SimGT/Panel transfers"
{
    Properties{_MainTex("Letterforms",2D)="white"{}}
    SubShader{
        Pass{
            Blend One OneMinusSrcAlpha
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Vertex{float4 p:POSITION;float4 c:COLOR;float4 shape:TEXCOORD0;float2 uv:TEXCOORD1;};
            struct Pixel{float4 p:SV_POSITION;float4 c:COLOR;float4 shape:TEXCOORD0;float2 uv:TEXCOORD1;};
            Pixel vert(Vertex v){
                Pixel i;
                i.p=float4(v.p.xy*2.-1.,.5,1.);
                #if UNITY_UV_STARTS_AT_TOP
                    i.p.y=-i.p.y;
                #endif
                i.shape=v.shape;i.c=v.c;i.uv=v.uv;
                return i;
            }
            float soften(float v){return saturate(.5-v/max(.0001,fwidth(v)));}
            float4 frag(Pixel i):SV_Target{
                float2 p=i.shape.xy,b=abs(p);
                float x=p.x,y=p.y,s=i.shape.z;
                float d=max(b.x,b.y)-1.;
                float a=1.;
                if(s==1.)d=length(p)-.99;
                else if(s==2.)d=b.y+.5*x-.5;
                else if(s==3.)d=abs(y-.58*x-sign(x)*-.2)-.205;
                else if(s==4.)d=abs(.6+x-1.18*b.y)-.39;
                else if(s==5.)a=step(.5,frac(floor(5.*x)*.5+floor(2.*y)*.5));
                else if(s==6.)d=abs(length(p)-.862)-.129;
                else if(s==7.){
                    float q=atan2(x,y);
                    float f=abs(frac(q*.7957747+.5)-.5)*6.2831853;
                    d=length(p)*(cos(f*.2)+2.12*sin(f*.2))-.98;
                }
                else if(s==8.)d=abs(frac((x-y*.25)*2.)-.5)-.245;
                else if(s==9.)d=b.x+b.y-1.;
                else if(s==10.)d=max(.88*b.x-y-.97,b.x+.12*y*y-.95);
                else if(s==11.)d=max(.12-y,abs(length(p)-.86)-.128);
                else if(s==12.)d=min(b.x,b.y)-.293;
                else if(s==13.)a=.5-.5*x;
                else if(s==14.){
                    float id=i.shape.w;
                    float2 cell=float2(fmod(id,8.),5.-floor(id/8.));
                    a=tex2D(_MainTex,(cell+.5+.48*p)/float2(8.,6.)).a;
                }
                float2 edge=min(i.uv,1.-i.uv);
                // A narrow gutter prevents adjacent projections bleeding.
                clip(min(edge.x,edge.y)-.004);
                float opacity=soften(d)*i.c.a*a;
                return float4(i.c.rgb*opacity,opacity);
            }
            ENDCG
        }
    }
}
