#ifndef SG_FILM_RESPONSE
#define SG_FILM_RESPONSE
// The two joins have matching slope and value. Scene highlights
// roll towards display white without cutting off abruptly.
float paper(float x){
    const float slope=1.52,low=.123,high=.309,floorSlope=.483;
    float toe=x*(floorSlope+(.5*(slope-floorSlope)/low)*x);
    float y=.5*(slope+floorSlope)*low;
    float mid=y+slope*(x-low);
    float room=_Headroom-(y+slope*(high-low));
    float roll=rcp(1.+.5*slope/room*max(0.,x-high));
    return x<low?toe:x<high?mid:_Headroom-room*roll*roll;
}

// Bias the lattice towards shadows while retaining headroom for direct
// light. Moving exposure and chromatic adaptation act before this remap.
float3 responseIndex(float3 x){
    return log2(1.+4.*sqrt(min(x,64.)))*(1./5.044394119);
}
float3 responseSample(float3 u){
    float3 v=.25*(exp2(u*5.044394119)-1.);
    return v*v;
}
#endif
