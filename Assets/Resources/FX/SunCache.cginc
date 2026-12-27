#ifndef SIM_SUN_CACHE
#define SIM_SUN_CACHE
Texture2DArray<float> _SunCast;
float4x4 _SunFrameA,_SunFrameB;
float4 _CastStepA,_CastStepB;
float4 _SunCoverage;

// Accumulate transmittance after the depth comparisons. Interpolating
// metric depth before the comparisons pulls shadows across empty space.
float solarBlock(float3 p,float3 n,float4x4 frame,float2 scale,int layer){
    float3 q=mul(frame,float4(p,1.)).xyz;
    float2 dim=_SunCoverage.xy;
    float2 at=q.xy*dim-.5;
    float2 edge=saturate(min(at,dim-at-1.)*.0625);
    int2 cell=(int2)clamp(floor(at),0.,dim-2.);
    float2 f=frac(at);
    float4 z=float4(_SunCast.Load(int4(cell,layer,0)),
                    _SunCast.Load(int4(cell+int2(1,0),layer,0)),
                    _SunCast.Load(int4(cell+int2(0,1),layer,0)),
                    _SunCast.Load(int4(cell+int2(1,1),layer,0)));
    float d=dot(n,frame[2].xyz);
    float inv=rcp(max(.026,abs(d)));
    float2 plane=float2(dot(n,frame[0].xyz),dot(n,frame[1].xyz))*scale*(d<0.?inv:-inv);
    plane=clamp(plane,-28.,28.);
    float4 projected=q.z-dot(f,plane)+float4(0.,plane.x,plane.y,plane.x+plane.y);
    float4 shadow=smoothstep(.205+.066*inv,.493+.142*inv,z-projected);
    return lerp(lerp(shadow.x,shadow.y,f.x),lerp(shadow.z,shadow.w,f.x),f.y)*edge.x*edge.y;
}
float solarOcclusion(float3 p,float3 n){
    float a=solarBlock(p,n,_SunFrameA,_CastStepA.xy,0);
    float b=solarBlock(p,n,_SunFrameB,_CastStepB.xy,1);
    return lerp(a,b,_SunCoverage.w);
}
#endif
