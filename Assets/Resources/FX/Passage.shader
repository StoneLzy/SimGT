Shader "SimGT/Passage"
{
    Properties { _MainTex("Course photograph",2D)="gray" {} }
    SubShader {
        Tags { "Queue"="Overlay" }
        Cull Off ZWrite Off ZTest Always
        Pass {
        CGPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #pragma target 3.0
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        float4 _Canvas; // layout extent, photograph aspect, UI scale
        float4 _Elapsed; // time, reveal, actual progress, return
        struct Varying {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
        Varying vert(appdata_img v){
            Varying o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord;return o;
        }
        float3 photo(float2 uv){
            return tex2D(_MainTex,saturate(uv)).rgb;
        }
        half4 frag(Varying i):SV_Target {
            float t=_Elapsed.x,appear=_Elapsed.y,progress=_Elapsed.z;
            float2 screenPos=(i.uv-.5)*_Canvas.xy*float2(1.,-1.)+float2(960,540);
            float aspect=_Canvas.x/_Canvas.y;
            float2 crop=min(1.,float2(aspect/_Canvas.z,_Canvas.z/aspect));
            float2 shift=(i.uv-.5)*crop;
            float ease=exp2(-.64*t);
            float2 uv=.5+shift*(.963-.046*ease)+float2(-.022*ease,.006*sin(t*.34));
            float3 c=photo(uv);
            float2 v=screenPos-float2(1485.,507.);
            float radius=285.+24.*(1.-appear);
            float r=length(v);
            float feather=max(.56,.92/_Canvas.w);
            float inner=1.-smoothstep(radius-2.-feather,radius-2.+feather,r);
            if(inner>0.){
                float2 x=float2(8.,0.)*crop/_Canvas.xy,y=float2(0.,8.)*crop/_Canvas.xy;
                float3 blur=(photo(uv-x-y)+photo(uv+x-y)+photo(uv+x+y)+photo(uv-x+y)
                   +2.*(photo(uv+x)+photo(uv-x)+photo(uv+y)+photo(uv-y))+4.*c)/16.;
                c=lerp(c,.093*blur+.017*float3(.47,.69,1.),inner*appear);
            }
            float bottom=smoothstep(205.,1007.,screenPos.y);
            float left=1.-smoothstep(-118.,1283.,screenPos.x-.41*(screenPos.y-530.));
            float top=1.-smoothstep(-72.,230.,screenPos.y);
            float3 ink=float3(.0035,.0074,.016);
            c=lerp(c,dot(c,float3(.2126,.7152,.0722))*.86,.154);
            c*=float3(.904,.942,1.);
            c=lerp(ink,c,(1.-.958*bottom*bottom)*(1.-.879*left)*(1.-.785*top));
            float circle=abs(r-radius);
            float angle=frac(atan2(v.x,-v.y)*.15915494+1.);
            float caught=1.-smoothstep(progress,progress+.0011,angle);
            float3 gold=float3(.96,.693,.31);
            float edge=1.-smoothstep(.33,.33+feather,circle);
            float rim=1.-smoothstep(.88,.88+feather,circle);
            float notch=abs(frac(angle*96.+.5)-.5)*radius*.06545;
            float major=step(.95,frac(angle*12.+.0625)+.808);
            float ticks=(1.-smoothstep(.25,.25+feather,notch))
                *smoothstep(6.,7.,r-radius)*(1.-smoothstep(18.-major*5.,19.-major*5.,r-radius));
            float2 target=float2(sin(progress*6.283185),-cos(progress*6.283185))*radius;
            float dist=length(v-target);
            c+=appear*(.14*edge+(.43-.3*major)*ticks+rim*gold*caught
                       +gold*(.34*exp2(-dist*.092)+1.-smoothstep(4.,4.+feather,dist)));
            // Hairline outside the bezel, with a travelling highlight.
            float glint=pow(max(0.,cos(angle*6.283185-1.6*t)),11.);
            c+=appear*(.034+.21*glint)*(1.-smoothstep(.04,.04+feather,abs(r-radius-31.)));
            return half4(c*(.72+.28*appear),1.);
        }
        ENDCG
        }
    }
}

