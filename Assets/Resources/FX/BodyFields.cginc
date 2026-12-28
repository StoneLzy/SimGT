#ifndef SG_BODY_FIELDS
#define SG_BODY_FIELDS
Texture3D<float> _BodyFields;
#if !defined(SG_FIXTURES)
SamplerState sampler_BodyFields;
#endif
float4 bodyPage(uint model,float option){
    uint3 offset=uint3(model%7u,(model/7u)%4u,model/28u);
    return float4(offset*uint3(48,36,168),option);
}
float bodyRange(float3 p,float4 page){
    float3 q=p*(1./.06)+float3(24,3,48);
    float3 u=clamp(q,.5,float3(47.5,35.5,95.5));
    float3 d=q-u;
    // Both aero variants extend into the factory page by a margin,
    // leaving a continuous surface where the tail meets the roof.
    u.z+=(u.z<32.&&page.w>.5?60.+36.*page.w:0.);
    float3 coord=(u+page.xyz)/float3(336,144,336);
    #if defined(SG_FIXTURES)
    float distance=_BodyFields.SampleLevel(sampler_LinearClamp,coord,0)-.16;
    #else
    float distance=_BodyFields.SampleLevel(sampler_BodyFields,coord,0)-.16;
    #endif
    return max(distance,length(d)*.06-.16*step(dot(d,d),.0001));
}
float lampSilhouette(float3 floorP,float3 lamp,float4 page,float3 lens){
    float3 r=lamp-floorP;
    float len=max(.001,length(r));
    float3 ray=r/len;
    // Clip the receiver-to-emitter segment in the sprung body frame.
    // A small change of pitch also affects the projected wing.
    float3 inv=rcp(lerp(ray,float3(.00001,.00001,.00001),step(abs(ray),.00001)));
    float3 a=(float3(-1.52,-.18,-2.89)-floorP)*inv;
    float3 b=(float3( 1.52,1.96,2.89)-floorP)*inv;
    float3 low=min(a,b),high=max(a,b);
    float start=max(0.,max(low.x,max(low.y,low.z)));
    float end=min(min(high.x,min(high.y,high.z)),len*min(.87,lens.z/lens.y));
    float best=1.;
    // Each step is bounded by the measured distance to the car. The
    // angular size of the fixture sets the penumbra at the blocker.
    [loop]for(int j=0;j<22&&start<=end;j++){
        float d=bodyRange(floorP+ray*start,page);
        float cone=.061+lens.x*start/max(.5,len-start);
        best=min(best,d/cone);
        if(best<=-1.)break;
        start+=max(.041,d*.93);
    }
    return 1.-smoothstep(-1.,1.,best);
}
#endif
