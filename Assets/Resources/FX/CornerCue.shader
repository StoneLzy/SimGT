Shader "SimGT/Corner Cue" {
    SubShader {
        Tags { "Queue"="Transparent-15" "RenderType"="Transparent" "IgnoreProjector"="True" }
        // Render after opaque cars and track furniture. Never enter depth,
        // mirrors or wet asphalt, and leave the post-process alpha untouched.
        Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
        ColorMask RGB
        Pass {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _RainState;
            struct input {float4 vertex:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};
            struct vary {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half2 tone:TEXCOORD1;};
            vary vert(input v){
                vary o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.uv;
                o.tone=v.color.ra;
                return o;
            }
            half4 frag(vary i):SV_Target {
                // An open gold eye and tapered foot. The open centre keeps
                // the edge of a distant kerb and a lead car visible.
                float2 p=float2(i.uv.x-.5,i.uv.y*1.74-.99);
                float width=clamp(fwidth(p.x)*.58,.009,.14);
                float r=length(p);
                float tail=max(abs(p.x)-.39*(p.y+.925),p.y+.104);
                float d=max(min(r-.344,tail),.165-r);
                float body=1.-smoothstep(-width,width,d);
                float key=1.-smoothstep(.044-width,.044+width,d);
                half3 gold=lerp(half3(.88,.491,.065),half3(1.,.647,.083),i.tone.x);
                // Match the line's night adaptation. No additive bloom.
                gold*=lerp(1.,.22,saturate(_RainState.z));
                return half4(lerp(half3(.021,.015,.008),gold,body),i.tone.y*(.58*key+.42*body));
            }
            ENDCG
        }
    }
}
