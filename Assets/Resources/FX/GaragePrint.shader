Shader "Hidden/SimGT/GaragePrint"
{
    Properties { _MainTex("Linear source",2D)="black"{} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _PrintExposure;
            static const float _Headroom=1.;
            #include "FilmResponse.cginc"

            // The portrait remains an SDR photograph when the game enters HDR.
            // Resolve the four samples before the GUI blends them with its card.
            float3 develop(float3 source){
                float3 c=max(0.,source)*_PrintExposure;
                float grey=dot(c,float3(.2126,.7152,.0722));
                float high=max(max(c.r,c.g),c.b);
                float narrow=smoothstep(.352,.826,(high-grey)/max(.00001,high));
                float weighted=lerp(grey,high,.424*narrow*smoothstep(.16,1.12,high));
                float gain=paper(weighted)/max(.0000001,weighted);
                float light=grey*gain;
                float3 chroma=(c-grey)*gain*lerp(1.021,.892,smoothstep(.49,3.52,grey));
                float peak=max(chroma.r,max(chroma.g,chroma.b));
                float room=max(.000001,1.-light);
                float knee=.786*room, over=max(0.,peak-knee);
                float roll=min(1.,(knee+over*(room-knee)/(room-knee+over))/max(.000001,peak));
                roll=min(roll,light/max(.000001,-min(chroma.r,min(chroma.g,chroma.b))));
                return lerp(light+.959*roll*chroma,paper(grey),smoothstep(2.98,13.83,grey));
            }
            float4 frag(v2f_img i):SV_Target{
                float3 sum=0.;
                float weight=0.,coverage=0.;
                [unroll]for(int n=0;n<4;n++){
                    float2 uv=i.uv+float2((n%2)-.5,(n/2)-.5)*abs(_MainTex_TexelSize.xy);
                    float4 c=tex2Dlod(_MainTex,float4(uv,0.,0.));
                    // A pane is already composited against the studio backing.
                    // Treat it as coverage to avoid tinting glass a second time
                    // against the selected card. Only the clear pixels are empty.
                    float a=smoothstep(.0001,.016,c.a);
                    sum+=develop(c.rgb)*(a*a);weight+=a*a;coverage+=a;
                }
                return float4(sum/max(1.e-6,weight),.25*coverage);
            }
            ENDCG
        }
    }
}
