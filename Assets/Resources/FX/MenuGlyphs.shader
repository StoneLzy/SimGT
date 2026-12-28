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
        float4 _Ink, _MainTex_TexelSize;
        float _Range;
        struct Varying { float4 pos:SV_POSITION;float2 uv:TEXCOORD0; };
        Varying vert(appdata_img input){
            Varying o;o.pos=UnityObjectToClipPos(input.vertex);o.uv=input.texcoord;return o;
        }
        half4 frag(Varying i):SV_Target {
            // Signed distance is in atlas texels. The derivative keeps
            // antialiasing at one display pixel during camera/UI motion.
            float texels=max(.08,length(ddx(i.uv)*_MainTex_TexelSize.zw));
            float edge=(tex2D(_MainTex,i.uv).r-.5)*_Range/texels;
            float a=saturate(edge+.5);
            return half4(_Ink.rgb,_Ink.a*a);
        }
        ENDCG
        }
    }
}
