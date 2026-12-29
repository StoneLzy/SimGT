Shader "SimGT/MenuGlyphs"
{
    Properties { _MainTex("Letter outlines",2D)="black" {} }
    SubShader {
        Tags { "Queue"="Overlay" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass {
        CGPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #pragma target 3.0
        #include "UnityCG.cginc"

        sampler2D _MainTex;
        float4 _Ink, _MainTex_TexelSize, _LetterCell;
        float _Range, _RaceStroke, _GlyphLayer;
        struct App {
            float4 vertex:POSITION;
            float2 uv:TEXCOORD0;
            float2 lower:TEXCOORD1;
            float3 upper:TEXCOORD2;
        };
        struct Varying {
            float4 pos:SV_POSITION;
            float2 uv:TEXCOORD0;
            float4 cell:TEXCOORD1;
            float cast:TEXCOORD2;
        };
        Varying vert(App input){
            Varying o;o.pos=UnityObjectToClipPos(input.vertex);o.uv=input.uv;
            o.cell=_GlyphLayer>1.5?float4(input.lower,input.upper.xy):_LetterCell;
            o.cast=_GlyphLayer>1.5?input.upper.z:_GlyphLayer;
            return o;
        }
        float sampleLetter(float2 p,float4 cell){
            return tex2Dlod(_MainTex,float4(clamp(p,cell.xy,cell.zw),0.,0.)).r;
        }
        // Native distance data only. No screen sample or dark rectangle.
        #define glyph(p) sampleLetter(p,cell)
        float silhouette(float2 uv,float2 stepUV,float4 cell){
            float2 x=float2(stepUV.x,0.),y=float2(0.,stepUV.y);
            float v=.18*glyph(uv);
            v+=.105*(glyph(uv+x)+glyph(uv-x)+glyph(uv+y)+glyph(uv-y));
            v+=.065*(glyph(uv+x+y)+glyph(uv+x-y)+glyph(uv-x+y)+glyph(uv-x-y));
            v+=.035*(glyph(uv+2.*x)+glyph(uv-2.*x)+glyph(uv+2.*y)+glyph(uv-2.*y));
            return saturate(1.73*v);
        }
        #undef glyph
        #define glyph(p) sampleLetter(p,i.cell)
        half4 frag(Varying i):SV_Target {
            // Signed distance is in atlas texels. The derivative keeps
            // antialiasing at one display pixel during camera/UI motion.
            float texels=max(.08,length(ddx(i.uv)*_MainTex_TexelSize.zw));
            if(_RaceStroke>0.){
                float2 pixel=texels*_MainTex_TexelSize.xy;
                [branch]if(i.cast>.5){
                    bool halo=_GlyphLayer>1.5;
                    float2 spread=pixel*_RaceStroke*(halo?1.62:1.);
                    return half4(.001,.002,.004,_Ink.a*(halo?.93:1.)*silhouette(i.uv,spread,i.cell));
                }
                float field=glyph(i.uv);
                float scale=_Range/texels;
                float2 d=pixel*_RaceStroke*.69;
                float2 e=float2(d.x,-d.y);
                float a=glyph(i.uv+d),b=glyph(i.uv-e);
                float crest=max(field,max(max(a,b),max(glyph(i.uv-d),glyph(i.uv+e))));
                float shape=saturate((field-.5)*scale+.616);
                float rim=saturate((crest-.5)*scale+.56+.39*_RaceStroke);
                rim*=saturate(crest*9.);
                // Underprint and a short penumbra in the same glyph draw.
                // The atlas is bottom up. Positive V places the shadow below.
                float2 centre=i.uv+float2(0.,pixel.y*_RaceStroke*1.62);
                float2 wing=pixel*_RaceStroke*float2(.84,.42);
                float shade=(glyph(centre+wing)+glyph(centre+float2(-wing.x,wing.y))
                    +2.*glyph(centre)+a+b)/6.;
                float back=.955*rim+(1.-.955*rim)*.60*smoothstep(.02,.71,shade);
                float coverage=shape+(1.-shape)*back;
                float3 rgb=lerp(float3(.0016,.0024,.0045),_Ink.rgb,shape/max(coverage,.001));
                return half4(rgb,_Ink.a*coverage);
            }
            float edge=(tex2D(_MainTex,i.uv).r-.5)*_Range/texels;
            float a=saturate(edge+.5);
            return half4(_Ink.rgb,_Ink.a*a);
        }
        ENDCG
        }
    }
}
