#ifndef SG_LOWER_AERO
#define SG_LOWER_AERO
#include "BodyFields.cginc"
float _BodyOccluders;
// Fixed-camera instrumentation. Normal races use the zero vector.
float4 _AeroStudy;

// The distance volume is in axle space, at 60 mm spacing. Follow the
// ray across the apron and past the lip of the bumper. Two rays account
// for distinct blockers in the sun and reflection directions. Filtering
// grows with the incident cone instead of the camera's world distance.
float lowClearance(float3 p,float3 ray,float4 chart,float spread){
    float nearD=bodyRange(p+ray*.169,chart);
    float edgeD=bodyRange(p+ray*.349,chart);
    float farD=bodyRange(p+ray*.701,chart);
    float free=min(nearD,min(edgeD*.797,farD*.644));
    return smoothstep(-.054-spread,.054+spread,free);
}
void lowAero(float3 p,float3 n,float3 r,float3 l,float width,float lengthM,float tail,float model,
             inout float rough,inout float metal,inout float coat,inout float ao,
             inout float shadow,out float spec){
    spec=1.;
    // Factory carbon splitters and the bolt-on kit share the chassis
    // coordinate frame. Wheel centres, brake discs and painted bonnet
    // panels do not enter this material family.
    float rim=max(smoothstep(width*.316,width*.449,abs(p.x)),
                  smoothstep(lengthM*.686,lengthM*.853,p.z-tail));
    float low=(1.-smoothstep(.146,.269,p.y))*rim*(1.-_AeroStudy.x);
    [branch]if(low>.0001){
        float3 face=mul((float3x3)unity_WorldToObject,n);
        float3 reflected=mul((float3x3)unity_WorldToObject,r);
        float3 direct=mul((float3x3)unity_WorldToObject,l);
        float sun=1.,sky=1.;
        [branch]if(_BodyOccluders>.5&&_LensGrade>=2.&&_InStudio<.5){
            float4 page=bodyPage((uint)round(model),0.);
            float3 origin=p+face*.032;
            sun=lowClearance(origin,direct,page,0.);
            sky=lowClearance(origin,reflected,page,.079);
        }
        // Below a sill, a reflected ray into the road sees asphalt in
        // shade. A car-centred environment probe can see the bright sky
        // in this direction on banking. Use the local road hemisphere.
        float ground=smoothstep(-.19,.104,reflected.y);
        float visor=smoothstep(-.132,.052,direct.y);
        float blockers=low*(1.-_AeroStudy.y);
        shadow*=lerp(1.,sun*visor,blockers);
        spec=lerp(1.,(.098+.902*sky)*(.197+.803*ground),blockers);
        // Exposed weave on the leading edge is a rough dielectric.
        // Retain the continuous water film and light on its top face.
        float dry=1.-saturate(_Climate.x)*saturate(face.y);
        float fibre=low*(1.-_AeroStudy.z);
        rough=lerp(rough,max(rough,.408+.179*dry),fibre);
        metal=lerp(metal,.013,fibre);
        coat=lerp(coat,.403-.311*dry,fibre);
        ao*=lerp(1.,.432+.379*saturate(.49+.51*face.y),blockers);
    }
}
#endif
