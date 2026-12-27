#ifndef SG_NEARBY_LIGHT
#define SG_NEARBY_LIGHT
// Radiance field (local diffuse illumination, linear RGB). The coefficients
// are already cosine integrated for each of six axis-aligned receivers.
// Squared normal weights conserve light and remain smooth at the sign plane.
Texture2DArray<float4> _DiffuseField;
// Share the static linear sampler with the venue light field.
float _TransferActive;
float4 receivedAt(float2 uv,float side){
    return _DiffuseField.SampleLevel(sampler_LinearClamp,float3(uv,side),0.);
}
// The terrain exposure atlas sees the upper track where two decks cross.
// Cap the ambient term at the value of a sheltered alcove, without
// darkening a wall that is already in shade.
void serviceOcclusion(inout OutdoorLight area,float cover,float3 p){
    // A separate six-sided transfer map lives in a vacant corner of the
    // Marina atlas. Mix radiance at the two portals, never the addresses.
    area.service=float3((p.xz-float2(424.,-202.))*(160./(576.*96.)),cover);
    area.shade*=1.-cover;
    area.probe.z*=1.-cover;
    area.shelter=max(area.shelter,.974*cover);
    area.indirect=lerp(area.indirect,min(area.indirect,float3(.246,.248,.241)),cover);
}
#ifdef SG_FIXTURES
Texture2DArray<float4> _RoadBounceField;
float4 _RoadBounceArea;
float3 groundReturn(float3 p,float3 n){
    // A layer of diffuse ground cannot directly illuminate itself.
    #if defined(SGROAD) || defined(SGLINE) || defined(SGFIELD)
    return 0.;
    #else
    if(_RoadBounceArea.w<.5||n.y>.974)return 0.;
    float2 uv=(p.xz-_RoadBounceArea.xy)*_RoadBounceArea.z;
    float border=max(abs(uv.x-.5),abs(uv.y-.5));
    if(border>=.473)return 0.;
    float4 a=_RoadBounceField.SampleLevel(sampler_LinearClamp,float3(uv,n.x>0.?0.:1.),0.);
    float h=p.y-a.w;
    if(h<-.61||h>4.6)return 0.;
    float fall=smoothstep(-.61,.21,h)*(1.-smoothstep(1.13,4.6,h));
    float3 b=_RoadBounceField.SampleLevel(sampler_LinearClamp,float3(uv,n.z>0.?2.:3.),0.).rgb;
    float3 fill=a.rgb*n.x*n.x+b*n.z*n.z;
    if(n.y<0.)fill+=_RoadBounceField.SampleLevel(sampler_LinearClamp,float3(uv,4.),0.).rgb*n.y*n.y;
    return fill*fall*(1.-smoothstep(.314,.473,border));
    #endif
}
#endif
float4 diffuseLobes(float2 uv,float3 n){
    float4 field=receivedAt(uv,n.y>0.?2.:3.);
    if(abs(n.y)<.995){
        float3 w=n*n;
        field=field*w.y+receivedAt(uv,n.x>0.?0.:1.)*w.x+receivedAt(uv,n.z>0.?4.:5.)*w.z;
    }
    return field;
}
float3 nearbyLight(OutdoorLight area,float3 n,float distance){
    float3 base=bounce(n)*area.indirect;
    if(_TransferActive<.001||_InStudio>.5)return base;
    float upper=area.probe.z,lower=area.service.z;
    if(upper+lower<.003)return base;
    float4 field=0.;
    [branch]if(upper>.001)field=diffuseLobes(area.probe.xy,n)*upper;
    [branch]if(lower>.001)field+=diffuseLobes(area.service.xy,n)*lower;
    float t=1.;
    // Confidence has its own ramp around the edge of a road, interpolated
    // together with premultiplied radiance. Retain the sub-metre occlusion
    // signal at barriers and the base of retaining walls.
    float micro=1.-.219*saturate(area.shelter)*(1.-saturate(n.y)*.59);
    #ifdef AUTO_SURFACE
    t*=.826;
    #else
    t*=.723;
    #endif
    return base*(1.-t*field.a)+field.rgb*(micro*t);
}
#endif
