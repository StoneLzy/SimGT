#ifndef SG_D65
#define SG_D65
// Linear Rec.709 to CIE XYZ. Both the frame and all illumination
// references use the same working primaries, including on P3 displays.
static const float3x3 whiteXYZ=float3x3(
    .41239080,.35758434,.18048079,
    .21263901,.71516868,.07219232,
    .01933082,.11919478,.95053215);
static const float3x3 whiteRGB=float3x3(
    3.24096994,-1.53738318,-.49861076,
    -.96924364,1.87596750,.04155506,
    .05563008,-.20397696,1.05697151);
static const float2 neutralUV=float2(.19783001,.46831999);
// Local daylight axis in CIE 1976 u'v' from D65 towards D50.
// The perpendicular axis measures green/magenta bias independently.
static const float2 warmth=float2(.49805323,.86714646);
static const float2 biasUV=float2(-.86714646,.49805323);
float2 whiteOffset(float3 rgb,float virtualLight){
    float3 xyz=mul(whiteXYZ,max(0.,rgb)+virtualLight);
    float2 uv=xyz.xy*float2(4.,9.)/max(.0000001,dot(xyz,float3(1.,15.,3.)));
    float2 delta=(uv-neutralUV)*16.;
    return float2(dot(delta,warmth),dot(delta,biasUV));
}
float2 meterTint(float3 color,float virtualLight){
    float2 shift=whiteOffset(color,virtualLight);
    // Saturated paint, grass and brake lamps are unreliable grey cards.
    return shift*(1.-smoothstep(.176,.532,length(shift)));
}
float2 adaptToD65(float2 shift){
    float2 uv=neutralUV+(shift.x*warmth+shift.y*biasUV)*.0625;
    float x=2.25*uv.x/uv.y;
    float3 rgb=mul(whiteRGB,float3(x,1.,(9./uv.y-x-15.)/3.));
    return clamp(log2(max(.0001,rgb.gg)/max(.0001,rgb.rb)),-.151,.159);
}

// ICC.1:2022 Annex E, linear Bradford basis composed with Rec.709,
// each response normalised to unity for D65. Treat the measured
// chromaticity as an illumination change before highlight rendering.
static const float3x3 sensorBasis=float3x3(
    .448977469,.521954013,.029068517,
    .053526387,.924185490,.022288124,
    .019618184,.080424489,.899957327);
static const float3x3 sensorInverse=float3x3(
    2.389642071,-1.345786325,-.043855746,
    -.137441704,1.161774579,-.024332875,
    -.039809396,-.074484913,1.114294310);
float3 whiteBalance(float3 src,float3 gain){
    // inv(gain) represents the observed neutral before adaptation.
    float3 sensor=mul(sensorBasis,src);
    float3 adapted=mul(sensorInverse,sensor/ mul(sensorBasis,rcp(max(.00001,gain))));
    // At a spectral primary a cone conversion may require negative
    // values. Ease into diagonal gain only at the working-space edge.
    float lo=min(adapted.x,min(adapted.y,adapted.z));
    float hi=max(adapted.x,max(adapted.y,adapted.z));
    float f=smoothstep(0.,.051,lo/max(.000001,hi));
    return lerp(src*gain,adapted,f);
}
#endif
