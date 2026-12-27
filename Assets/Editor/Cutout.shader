Shader "Hidden/SimGT/Vehicle Matte"{
    SubShader{
        Pass{
            Cull Off
            CGPROGRAM
            #pragma vertex v
            #pragma fragment f
            #include "UnityCG.cginc"
            float4 v(appdata_base i):SV_POSITION {return UnityObjectToClipPos(i.vertex);}
            fixed4 f():SV_Target {return 1;}
            ENDCG
        }
    }
}
