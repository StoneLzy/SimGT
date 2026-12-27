#ifndef SG_RAIN_DEPTH
#define SG_RAIN_DEPTH
// A uniform camera-space depth grid cannot resolve dipped beams with a
// thickness of centimetres at the far end of a zoom lens. Two quadratics
// meet at the depth in focus, with the same positive slope on either side.
// x = focus cell, y = focus depth (both normalised), z = dz/ds at focus,
// w = degree of focus. The ordinary perspective path remains z = s*s.
float4 _RainAxis;
float rainBend(float side){
    float span=abs(side-_RainAxis.x);
    return (abs(side-_RainAxis.y)-_RainAxis.z*span)/(span*span);
}
float2 rainDepth(float s,float stepSize){
    // Return centre and thickness together. Keep both lanes defined on
    // the ordinary-lens path, also when Metal inlines this in LightRain.
    float2 cell=float2(s*s,2.*s*stepSize);
    if(_RainAxis.w>0.){
        float k=s-_RainAxis.x;
        float change=rainBend(step(0.,k))*abs(k);
        cell.x=_RainAxis.y+k*(_RainAxis.z+change);
        cell.y=(_RainAxis.z+2.*change)*stepSize;
        // The midpoint derivative integrates each quadratic exactly except
        // in the single cell straddling their join. Include its far half too.
        float crossWidth=.5*stepSize-abs(k);
        if(crossWidth>0.)cell.y+=crossWidth*crossWidth*(rainBend(0.)+rainBend(1.));
    }
    return cell;
}
float rainSlice(float z){
    if(_RainAxis.w<=0.)return sqrt(z);
    float d=z-_RainAxis.y;
    float slope=_RainAxis.z;
    float quad=rainBend(step(0.,d));
    // Rationalise the root to avoid cancellation at the subject plane.
    return _RainAxis.x+2.*d/(slope+sqrt(max(0.,slope*slope+4.*quad*abs(d))));
}
#endif
