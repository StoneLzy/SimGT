Shader "SimGT/Passing traffic"
{
    SubShader
    {
        CGINCLUDE
        #include "UnityCG.cginc"
        Texture2D<float4> _TransitColour;
        Texture2D<float> _TransitDepth;
        float _TransitWeight,_TransitCabin;

        float4 Full(uint id:SV_VertexID):SV_POSITION{
            return float4(id==1?3.:-1.,id==2?3.:-1.,0.,1.);
        }
        float4 Combine(float4 pixel:SV_POSITION,out float z:SV_Depth):SV_Target{
            int3 uv=int3(pixel.xy,0);
            z=_TransitDepth.Load(uv);
            #if UNITY_REVERSED_Z
                clip(z-1.e-7);
            #else
                clip(.99999994-z);
            #endif
            float4 body=_TransitColour.Load(uv);
            // A transparent pane over clear black accumulates a squared
            // alpha in the normal coachwork blend. Restore its coverage.
            float coverage=sqrt(saturate(body.a));
            clip(coverage-.002);
            float3 rgb=body.rgb/max(.09,coverage);
            // Slightly soften small internal details. No dilation into the
            // background, no enclosing quad in depth or motion history.
            float4 blur=_TransitColour.Load(uv+int3(-1,0,0))+_TransitColour.Load(uv+int3(1,0,0))
                       +_TransitColour.Load(uv+int3(0,-1,0))+_TransitColour.Load(uv+int3(0,1,0));
            float k=saturate((blur.a-2.)*.5)*_TransitWeight;
            rgb=lerp(rgb,.25*blur.rgb,.47*k);
            // Preserve a legible contour when a dark car crosses shaded
            // asphalt. Compress only the transient layer's high lights:
            // a brake emitter must not turn into an opaque red silhouette.
            float rim=saturate(1.-.25*blur.a);
            float fade=_TransitWeight;
            float peak=max(rgb.r,max(rgb.g,rgb.b));
            rgb*=1.-fade*(.46*smoothstep(.15,1.03,peak)+.16*smoothstep(1.03,4.35,peak));
            coverage*=1.-fade+fade*fade*(.094+.094*rim);
            // A passing door may actually be closer to the driver's eye
            // than the gauge cluster. Fade it out in eye metres, independently
            // of FOV. The separate rear view must still show that door.
            float nearEye=smoothstep(.66,1.67,LinearEyeDepth(z));
            coverage*=lerp(1.,nearEye,_TransitCabin*smoothstep(.08,.63,fade));
            clip(coverage-.002);
            return float4(rgb,coverage);
        }
        ENDCG
        Pass
        {
            ZTest LEqual ZWrite Off Cull Off
            // Same zero-alpha history flag as the separate lap reference.
            Blend SrcAlpha OneMinusSrcAlpha, Zero Zero
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex Full
            #pragma fragment Combine
            ENDCG
        }
        Pass
        {
            ZTest LEqual ZWrite On Cull Off ColorMask 0
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex Pane
            #pragma fragment Empty
            float4 Pane(float4 v:POSITION):SV_POSITION{return UnityObjectToClipPos(v);}
            half4 Empty():SV_Target{return 0;}
            ENDCG
        }
        Pass
        {
            ZTest LEqual ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex Full
            #pragma fragment Combine
            ENDCG
        }
    }
    Fallback Off
}
