#ifndef SIMGT_FIELD_PALETTE
#define SIMGT_FIELD_PALETTE
// The same soil and dry-leaf ratios drive individual tufts (Verge.shader)
// and the section underneath them. Nothing here changes the tyre surface.
float4 _FieldColour,_StoneColour,_Swath;
float _VergeUV;

float turfRoll(float phase){
    // A roll reverses the lay of the grass. Filter the repeating signal
    // before it becomes narrower than one sample at grazing angles.
    float resolved=1.-smoothstep(.49,2.94,fwidth(phase));
    return clamp(1.48*sin(phase),-1.,1.)*resolved;
}
float3 meadow(float3 p,float2 route,float3 n,float3 v,float mottling,float variation,float wet){
    // Only the race strip uses arc length UVs. Irregular ground outside
    // the fence follows field orientation in metres, including on the oval.
    float2 xy=p.xz;
    float slope=1.-saturate(abs(n.y));
    float bank=smoothstep(.028,.184,slope);
    float broad=sgFieldNoise(xy*.0117+variation*.093);
    float roll=lerp(dot(xy,_Swath.xy),route.x,_VergeUV);
    float phase=roll*_Swath.z+.293*(broad-.5)+.136*(variation-.5);
    float cut=turfRoll(phase)*_Swath.w;
    float intensity=lerp(1.-bank,1.,_VergeUV);
    float facing=saturate(.42+.46*abs(dot(v.xz,_Swath.xy))+.19*abs(v.y));
    float compaction=1.+cut*intensity*facing*(1.-.26*wet);
    float mosaic=(broad-.5)*.72+(mottling-.5)*.41+(variation-.5)*.22;
    float exposed=saturate(.5+n.z*.72-n.x*.29);
    float cured=saturate(_FieldColour.w+mosaic*lerp(.82,.36,_VergeUV)+bank*exposed*.31-.065*wet);
    float3 shade=lerp(_FieldColour.rgb,float3(1.193,1.016,.757),cured);
    // Dry folds and soil, kept off the maintained grass. Visible over
    // steep slopes at Spa, Laguna and the Styria valley.
    float cutFace=smoothstep(.13,.437,slope+.079*mosaic)*(1.-_VergeUV);
    float3 earth=lerp(float3(.663,.686,.656),float3(1.018,.887,.734),saturate(cured+exposed*.34));
    shade=lerp(shade,earth,cutFace*.765);
    return shade*compaction*(.952+.294*mosaic+.087*variation-.139*bank);
}
// The grazing GGX response of a continuous sheet greatly overstates
// the sunlit area of a clipped sward. Upright leaves screen one another.
// Keep a small clear glint at their tips and tint the forward lobe by the
// existing turf reflectance. No extra coverage samples or screen-space UV.
float3 turfSunWeight(float3 albedo,float3 v,float nv,float nl,float vh,float wet){
    float exposed=nv*nv*(2.-nv);
    float tip=.059+.868*exposed;
    // -dot(V,L) from the half vector. Follow the direction of the mower.
    float backlight=saturate(1.-2.*vh*vh);
    float lay=.814+.273*abs(dot(v.xz,_Swath.xy));
    float fibre=backlight*backlight*(1.-exposed)*lay*(.71+.29*nl);
    float3 scatter=min(albedo*.488,.173)*fibre;
    // Mix the complete dry and wet responses. A second wet multiplier
    // here would brighten intermediate moisture beyond the wet endpoint.
    return lerp(tip+scatter,float3(.238,.238,.238),wet);
}
float3 aggregate(float2 xy,float2 route,float varied,float nearView,float wet){
    // Catch gravel is raked along the corner. The sandy California beds
    // retain broader, less regular ridges where the fine fraction collects.
    float2 axis=lerp(float2(dot(xy,_Swath.xy),dot(xy,_Swath.yx*float2(-1,1))),route,_VergeUV);
    float drift=sgFieldNoise(axis*float2(.178,.081));
    float sweep=axis.x*18.2+drift*4.31+sin(axis.y*.096)*1.48;
    float ridge=sin(sweep)*(1.-smoothstep(.54,2.87,fwidth(sweep)));
    float rake=_StoneColour.w*nearView*(.061+.026*wet);
    float sand=lerp(1.+(drift-.5)*.204,1.,_StoneColour.w);
    return _StoneColour.rgb*sand*(.887+.109*varied-rake*ridge);
}
#endif
