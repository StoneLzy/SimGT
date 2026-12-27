#ifndef SIMGT_CELL_LIGHT
#define SIMGT_CELL_LIGHT
#include "RainDepth.cginc"
sampler3D _RainCell;
float _RainFar;
// Lighting is evaluated at cell centres. The accumulated camera buffer
// uses cell exits instead and is deliberately not sampled here.
float3 cellRadiance(float4 p) {
    if(_RainFar<=0.||p.w<.01||p.w*_RainFar>=1.||_EnvPass>.5||_ReflectPass>.5)return 0.;
    float2 uv=.5+.5*float2(p.x,p.y*_ProjectionParams.x)/p.w;
    float z=rainSlice(max(0.,p.w*_RainFar));
    return max(0.,tex3Dlod(_RainCell,float4(uv,z,0.)).rgb);
}
#endif
