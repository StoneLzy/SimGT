#ifndef SIMGT_BAY_OCCLUSION
#define SIMGT_BAY_OCCLUSION
// Both inspection stages are built around the vehicle datum (0,0,0).
// Only remove set pieces on the camera side of the turntable. Probes,
// shadow maps, the entire floor and anything behind the car are retained.
inline void sgCutSet(float3 p,float kind){
    if(kind!=1. && _EnvPass<.5 && _ReflectPass<.5){
        float3 fromBay=_WorldSpaceCameraPos-float3(0.,.74,0.);
        float range=length(fromBay);
        float foreground=dot(fromBay,p-float3(0.,.74,0.));
        clip(3.28*range-foreground);
    }
}
#endif
