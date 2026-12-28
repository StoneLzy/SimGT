Shader "SimGT/Brake Guide" {
    SubShader {
        Tags { "Queue"="AlphaTest-38" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest LEqual
        // Modulate the road's lit colour in linear light. The marks cannot
        // emit light in darkness, paint over a car, or erase wet highlights.
        Blend DstColor OneMinusSrcAlpha, Zero One
        ColorMask RGB
        Pass {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _RainState;
            struct input {float4 vertex:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};
            struct vary {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half strength:TEXCOORD1;};
            vary vert(input v){
                vary o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.strength=v.color.a;
                o.uv=v.uv;
                return o;
            }
            // Closed-form coverage of repeated transverse paint marks. At
            // distance, average subpixel stripes instead of alternating them
            // between frames when the driver is approaching at high speed.
            float integral(float t,float duty){
                return floor(t)*duty+min(frac(t),duty);
            }
            half4 frag(vary i):SV_Target {
                float u=abs(2.*i.uv.x-1.);
                float side=1.-smoothstep(.79,.996,u);
                float p=i.uv.y;
                float w=clamp(fwidth(p),.008,5.);
                const float duty=.336;
                float band=saturate((integral(p+w*.5,duty)-integral(p-w*.5,duty))/w);
                // Broad bars and clean gaps read as individual cues up close.
                // Beyond the resolving distance retain a soft red wash.
                float f=lerp(.065,1.,band);
                float a=saturate(i.strength*f*side);
                // The road gets much darker beyond the headlamps. Increase
                // red contrast there without projecting additive light.
                float red=2.54+2.14*saturate(_RainState.z)+.27*saturate(_RainState.x);
                return half4(a*half3(red,.128,.079),a);
            }
            ENDCG
        }
    }
}
