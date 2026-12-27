#ifndef SIM_SKY_LOOKUP
#define SIM_SKY_LOOKUP
sampler2D _WeatherMap;
float4 _AirScales,_SkyState,_Drift;
float _RaceClock;
float4 _CloudPlane;
float cloudShade(float3 p){
    if(_InStudio>.5)return 1.;
    if(_CloudPlane.z>0.){
        float2 ray=_SunDir.xz*rsqrt(_SunDir.y*_SunDir.y+.00112);
        float2 uv=.5+(p.xz-_CloudPlane.xy-ray*(p.y-_CloudPlane.w))*_CloudPlane.z;
        float2 edge=saturate(min(uv,1.-uv)*11.);
        float opacity=tex2Dlod(_WeatherMap,float4(uv,0,0)).r;
        float cloudBase=saturate(_SkyState.x*1.38-.22);
        float atten=lerp(.563,.871,cloudBase)*(1.-.79*_SkyState.y)*(1.-_RainState.z);
        return 1.-lerp(cloudBase*.46,opacity,edge.x*edge.y)*atten;
    }
    if(_CloudPlane.z<0.)return 1.;
    float2 cast=_SunDir.xz/max(.037,_SunDir.y);
    float2 at=(p.xz+cast*(_Drift.z+.445*_Drift.w-p.y)+_Drift.xy)*(1./16800.)+.5;
    float4 front=tex2Dlod(_WeatherMap,float4(at,0,0));
    float coverage=_SkyState.x*.794+front.r*.92+front.b*.39-.602;
    float cell=.145*(front.a-.5);
    float thickness=smoothstep(.415,.803,coverage+cell);
    return 1.-thickness*(.745-.41*_SkyState.w)*(1.-.79*_SkyState.y);
}
#ifdef SG_SKY
sampler2D _AirLut, _CloudLow, _CloudHigh;
float4 _DeckA,_DeckB,_AirIndex;
float _BlendDeck;
float3 airRadiance(float3 dir){
    float alt=asin(saturate(dir.y));
    float phi=dot(normalize(dir.xz+.0000001),normalize(_SunDir.xz));
    float u=pow(saturate(acos(clamp(phi,-1.,1.))*.318309886),1./1.62);
    float v=sqrt(alt*.63661977);
    float2 p=lerp(_AirIndex.xy,1.-_AirIndex.xy,float2(u,v));
    p.y=(p.y+_AirIndex.z)*_AirIndex.w;
    float2 g=float2(0,_AirIndex.w);
    float3 a=lerp(tex2Dlod(_AirLut,float4(p,0,0)).rgb,tex2Dlod(_AirLut,float4(p+g,0,0)).rgb,_AirScales.x);
    p.y+=.5;
    float3 b=lerp(tex2Dlod(_AirLut,float4(p,0,0)).rgb,tex2Dlod(_AirLut,float4(p+g,0,0)).rgb,_AirScales.x);
    return lerp(a,b,_SkyState.z)*_AirScales.y;
}
float2 cloudCoord(float3 dir,float4 origin){
    // Reproject the rolling sky capture to the current wind and camera.
    // Both the planar mirror and the cubemap evaluate these directions.
    float2 diff=_WorldSpaceCameraPos.xz+_Drift.xy-origin.xy;
    float up=max(.0001,dir.y);
    float depth=max(600.,origin.z-_WorldSpaceCameraPos.y);
    float2 along=dir.xz*(depth/up)+diff;
    float a=atan2(along.y,along.x);
    float alt=atan2(origin.z,max(.001,length(along)));
    return float2(a*.159154943+.5,sqrt(alt*.63661977));
}
float4 vapour(float3 dir){
    float4 a=tex2Dlod(_CloudLow,float4(cloudCoord(dir,_DeckA),0,0));
    float4 b=tex2Dlod(_CloudHigh,float4(cloudCoord(dir,_DeckB),0,0));
    return lerp(a,b,_BlendDeck);
}
#endif
#endif
