#ifndef SIMGT_RACE_SURFACE
#define SIMGT_RACE_SURFACE
sampler2D _Wear,_Displaced;
float _PathBias;
float4 _TrackScale;
// Metres relative to the line, metres along the course. Supply derivatives
// before wrapping the longitudinal axis, keeping neighbouring stripes out
// of the mip footprint at a strip boundary.
float4 surfaceHistory(float2 location){
    float v=location.y*_TrackScale.z*_TrackScale.x;
    float u=location.x/32.+.5;
    float2 uv=float2((fmod(floor(v)+_TrackScale.x,_TrackScale.x)+clamp(u,.02,.98))*_TrackScale.y,
        .0078125+.984375*frac(v));
    float2 continuous=float2(u*_TrackScale.y,v*.984375);
    return tex2Dgrad(_Wear,uv,ddx(continuous),ddy(continuous));
}
float2 stoneNormal(float2 n){
    return float2(dot(n,float2(.69,.724)),dot(n,float2(-.724,.69)));
}
float waterBand(float q,float start,float attack,float stop,float release){
    return smoothstep(start,start+attack,q)*(1.-smoothstep(stop,stop+release,q));
}
float2 localWater(float2 p){
    float u=dot(p,float2(.0111,-.00586)),v=dot(p,float2(.00119,.00216));
    float phase=u+2.36*sin(v)+.947*sin(v*2.97)+.528*sin(v*5.13);
    float q=frac((max(0.,_RaceClock)-phase)*(1./354.))*354.;
    return float2(waterBand(q,18.,34.,67.,87.)+.968*waterBand(q,172.,58.,262.,82.),
                  .938*waterBand(q,37.,17.,56.,42.)+.562*waterBand(q,224.,17.,243.,45.));
}
float2 splashRings(float2 world,float activity){
    float2 uv=world*4.79;
    float2 cell=floor(uv);
    float2 p=frac(uv)-.5;
    float rnd=hash21(cell);
    float phase=frac(rnd+_RaceClock*(1.431+.947*rnd));
    float r=length(p);
    float dr=r-phase*.431;
    float ring=cos(dr*71.)*(1.-phase)*(1.-smoothstep(.014,.127,abs(dr)));
    return p*ring*activity;
}
float3 roughPlane(float3 n,float3 bump){
    float3 side=abs(n.y)<.76?normalize(cross(float3(0,1,0),n)):float3(1.,0,0);
    return normalize(n+side*bump.x+cross(n,side)*bump.y);
}
#endif
