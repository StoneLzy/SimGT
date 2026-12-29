Shader "SimGT/Photograph"
{
    Properties {
        _MainTex ("Source", 2D) = "white" {}
        // PhotoPrint supplies a linear vector. A Color property would
        // apply the texture tint's sRGB conversion a second time.
        _Ink ("Linear tint", Vector) = (1,1,1,1)
        _Card ("Pixel size and radius", Vector) = (0,0,0,0)
    }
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
            half4 _Ink;
            float4 _Card;
            struct Varying { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Varying vert(appdata_img v){
                Varying o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord; return o;
            }
            half4 frag(Varying i):SV_Target {
                half4 c=tex2D(_MainTex,i.uv);
                // The sampler has already decoded an sRGB source. Leave RGB
                // linear all the way to the SDR or HDR output pass.
                if(_Card.z>0) {
                    float2 corner=abs(i.uv-.5)*_Card.xy-.5*_Card.xy+_Card.z;
                    float sd=length(max(corner,0))+min(max(corner.x,corner.y),0)-_Card.z;
                    c.a*=saturate(.5-sd);
                }
                return c*_Ink;
            }
            ENDCG
        }
    }
}
