Shader "SimGT/PanelOutput"
{
    Properties { _MainTex("Linear colour",2D)="black"{} }
    SubShader {
        Cull Off ZWrite Off ZTest Always Blend Off
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        float _Paper, _SceneGain;
        float4 _Calibration, _Viewport, _SdrRange;

        float4 EncodeNits(float3 nits){
            float3 c=mul(float3x3(.6274039,.3292830,.0433131,.0690973,.9195404,.0113623,
                    .0163914,.0880133,.8955953),nits);
            float3 p=pow(saturate(c/10000.),2610./16384.);
            float3 pq=pow((3424./4096.+(2413./128.)*p)/(1.+(2392./128.)*p),2523./32.);
            return float4(pq,1);
        }
        float4 Present(v2f_img i):SV_Target{
            return EncodeNits(tex2D(_MainTex,i.uv).rgb*_Paper);
        }
        // Bounded display-light adjustment. Use the largest primary to
        // preserve RGB ratios, exact black and separation at the shoulder.
        float4 PresentSDR(v2f_img i):SV_Target{
            float3 c=saturate(tex2D(_MainTex,i.uv).rgb);
            float peak=max(c.r,max(c.g,c.b));
            return float4(c*(_SdrRange.x/(1.+_SdrRange.y*peak)),1.);
        }
        // Express the exposed track in units of one HUD white before
        // IMGUI alpha blending. Never saturate an extended linear primary.
        float4 Prepare(v2f_img i):SV_Target{
            float4 c=tex2D(_MainTex,i.uv);
            return float4(c.rgb*_SceneGain,c.a);
        }
        // Only used on the calibration page. The test patches have absolute
        // luminance; neither the interface white nor a bright panel obscures
        // the difference between the last two specular steps.
        float4 Calibrate(v2f_img i):SV_Target{
            float2 pixel=i.pos.xy;
            #if !UNITY_UV_STARTS_AT_TOP
            pixel.y=_Viewport.w-pixel.y;
            #endif
            float2 xy=(pixel-_Viewport.xy)/_Viewport.z;
            float3 paper=tex2D(_MainTex,i.uv).rgb;
            float3 nits=paper*_Paper;
            if (xy.x>=1032. && xy.x<1782.) {
                float u=(xy.x-1032.)/750.;
                if (xy.y>=307. && xy.y<397.) {
                    // Equal diffuse steps for the paper-white judgement.
                    float t=floor(u*6.);
                    float level=t<1.?.02:t<2.?.09:t<3.?.18:t<4.?.40:t<5.?.75:1.;
                    nits=(_Paper*level).xxx;
                } else if (xy.y>=482. && xy.y<606.) {
                    // Real game fonts applied at independently set HUD white.
                    nits=paper*_Calibration.x;
                } else if (xy.y>=703. && xy.y<774.) {
                    float t=floor(u*5.);
                    float level=t<1.?.25:t<2.?.50:t<3.?.75:t<4.?.90:1.;
                    if(abs(frac(u*5.)-.5)<.325)nits=(_Calibration.y*level).xxx;
                }
            }
            return EncodeNits(nits);
        }
        ENDCG
        Pass {
        CGPROGRAM
        #pragma target 3.5
        #pragma vertex vert_img
        #pragma fragment Present
        ENDCG
        }
        Pass {
        CGPROGRAM
        #pragma target 3.5
        #pragma vertex vert_img
        #pragma fragment Prepare
        ENDCG
        }
        Pass {
        CGPROGRAM
        #pragma target 3.5
        #pragma vertex vert_img
        #pragma fragment Calibrate
        ENDCG
        }
        Pass {
        CGPROGRAM
        #pragma target 3.5
        #pragma vertex vert_img
        #pragma fragment PresentSDR
        ENDCG
        }
    }
}

