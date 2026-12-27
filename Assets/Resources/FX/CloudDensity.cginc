#ifndef SG_CLOUD_FIELD
#define SG_CLOUD_FIELD
sampler3D _Vapour;
sampler2D _WeatherMap;
float4 _SunDir,_SunEnergy,_SkyEnergy,_AirScales;
float4 _SkyState;    // amount, precipitation, haze, sunset
float4 _Drift;       // horizontal wind in m, base, depth
float4 _Origin;      // world position plus advection
float4 _Slice;       // offset, span, steps, rows per original latitude band
float4 _MainTex_TexelSize;

float4 chart(float2 p){return tex2Dlod(_WeatherMap,float4(p*(1./16800.)+.5,0.,0.));}
float4 noise3(float3 p){return tex3Dlod(_Vapour,float4(p.xzy*float3(.000208,.000208,.000236),0));}
float density(float3 p, float h, bool fine, out float cap){
    // Normalised texture channels bound the cloud base and top. Solar
    // samples often continue above the deck; those intervals are empty.
    float fill=0.;
    cap=0.;
    [branch]if(h>=.0519 && h<=1.0151-_SkyState.y*.104){
        float4 front=chart(p.xz);
        float coverage=_SkyState.x*.88+front.r*.92+front.b*.39-.681;
        float extent=.466+front.g*.496-_SkyState.y*.104;
        float lo=.052+.159*front.a;
        [branch]if(h>lo && h<=extent+.0531){
            float4 cell=noise3(p+float3(h*h*216.,0,h*84.));
            float top=extent+.106*(cell.g-.5);
            float profile=smoothstep(lo,lo+.129,h)*(1.-smoothstep(top-.296,top,h));
            coverage+=.235*(front.g-.5);
            cap=saturate((h-lo)/max(.18,top-lo));
            float body=cell.r+.27*cell.g+.74*coverage-1.012;
            fill=saturate(body*2.6)*profile;
            if(fine&&fill>.005){
                float4 eddies=noise3(p*3.913+193.);
                float erosion=.136*(1.-eddies.b)+.093*(1.-eddies.a)+.106*(1.-cell.b);
                fill=saturate((fill-erosion*(.681-.6*fill))*1.32);
            }
        }
    }
    return fill;
}
float opticalDepth(float thickness){return thickness*(.0068+.0035*_SkyState.y);}
float sunElevation(float3 direction){return sqrt(direction.y*direction.y+.00112);}
float horizonFade(float3 direction){return smoothstep(.017,.193,direction.y);}
#endif
