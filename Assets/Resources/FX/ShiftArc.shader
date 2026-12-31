Shader "SimGT/Shift Arc" {
    Properties { _MainTex("Blank",2D)="white"{} }
    SubShader {
        Cull Off ZWrite Off ZTest Always
        Pass {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Electric;
            float4 _Motor; // rpm fraction, limiter fraction, thousands on dial, flash
            float4 _Pedal; // brake, throttle, steering, enabled
            #include "ShiftDial.cginc"
            half4 frag(v2f_img i):SV_Target{
                return shiftArc(float2(i.uv.x,1.-i.uv.y));
            }
            ENDCG
        }
    }
}
