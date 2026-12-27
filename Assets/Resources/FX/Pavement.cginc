#ifndef SIMGT_PAVEMENT
#define SIMGT_PAVEMENT
#ifdef SGROAD
// Independent contribution controls for a paired diagnostic capture.
// The default zero vector leaves all terms in the rendered radiance.
float3 _PavementStudy;
// These functions only describe the black, open-textured racing surface.
// White paint, concrete, metal and automotive clear coat use other BRDFs.
// Inputs are scene-linear. Neither display exposure nor time of day enters.
float3 pavementBinder(float3 aggregate){
    // The mineral chips have a thin coating of bitumen. Keep the existing
    // texel contrast in the toes; compress only the lightest aggregate.
    float y=dot(aggregate,float3(.25,.5,.25));
    return aggregate*(.839/(1.+2.87*max(.0,y-.023)));
}

float pavementRoughness(float rough,float water){
    // Microcavities are dominant until liquid starts to fill the pores.
    // Drainage, rubber and loose stones still vary the local roughness.
    float grain=1.-saturate(2.36*water);
    float granular=.681+.222*saturate(rough);
    return lerp(rough,max(rough,granular),grain*grain);
}

float pavementBeam(float alignment,float nv,float nl,float water){
    // Rough diffuse backscatter. sin(alpha) * tan(beta) rises rapidly at
    // grazing incidence and only when the source is near the viewer's axis.
    // Approximate through the projected upper facets of a rough aggregate.
    // The .021 regulariser prevents a horizon singularity. The source
    // falloff, nl and the photometric cutoff remain in the two-lamp loop.
    float upper=max(nv,nl);
    float lower=min(nv,nl);
    float angle=1.-alignment;
    float projected=.021+.618*upper+.382*lower+3.89*angle;
    float retro=(1.-upper*upper)*alignment/projected;
    return .747+.394*retro*(1.-.343*water);
}

float pavementBank(float3 n,float3 v,float3 l,float nl,float polish){
    // Broad isotropic GGX on the visible aggregate, distinct from the
    // dielectric film. Irradiance is already divided by pi. Evaluate
    // N.H squared, avoiding a square root for the half vector.
    float nv=saturate(dot(n,v));
    float vh2=max(.0001,.5+.5*dot(l,v));
    float nh2=saturate(.25*(nl+nv)*(nl+nv)/vh2);
    float a=max(.575,(1.-polish)*(1.-polish));
    float a2=a*a;
    float denom=1.+(a2-1.)*nh2;
    float masking=nl*lerp(nv,1.,a)+nv*lerp(nl,1.,a);
    float q=(1.-vh2)*(1.-vh2);
    // Rough-grain occlusion weakens the dielectric grazing rise. The
    // much higher, sharper dry-road lobe used for paint does not apply.
    float f=.029+.042*q*q;
    return f*a2*(.5*nl)/max(.0001,denom*denom*masking);
}

// Direct dielectric response of a porous aggregate. The Fresnel return of
// exposed stone is limited by other grains along the ray. A continuous film
// fills the gaps, recovers a water interface and covers the dark binder.
// nl is already in the numerator of the height-correlated Smith visibility.
float pavementSun(float rough,float nv,float nl,float nh,float vh,
                  float water,float exposed,float polish){
    float slope=max(.009,rough*rough);
    float area=slope*slope+.000009;
    float d=1.+(area-1.)*nh*nh;
    float gv=nl*sqrt(nv*nv*(1.-area)+area);
    float gl=nv*sqrt(nl*nl*(1.-area)+area);
    float spec=.5*area*nl/max(.00000012,d*d*(gv+gl));

    float edge=1.-vh;
    float edge2=edge*edge;
    float edge5=edge*edge2*edge2;
    float normal=lerp(.023,.034,polish);
    float grazing=lerp(.074,.166,polish);
    float visible=lerp(.54,.83,polish)*(.697+.303*saturate(3.75*min(nv,nl)));
    float dry=visible*lerp(normal,grazing,edge5);
    float layer=smoothstep(.09,.83,water)*lerp(1.,.52,exposed);
    float film=.02037+.97963*edge5;
    float fresnel=lerp(dry,film,layer);
    float pointEnergy=lerp(1.,.018+.251*smoothstep(.16,.69,rough),_RainState.z);
    return pointEnergy*min(32.,spec*fresnel);
}

// Convert a fixed-output lamp into the scene's weather-normalised units.
// The projected irradiance changes continuously with the ambient dome.
// Keep sharp specular streaks over standing water when it is overcast.
float3 pavementTraffic(float3 diffuse,float3 specular,float film){
    float illuminance=_SkyEnergy.g+.205*saturate(_SunDir.y)*_SunEnergy.g;
    float sky=max(0.,illuminance-.016);
    float adapted=rcp(1.+sky*(13.5+97.2*sky));
    float scale=lerp(.089,.919+.093*_Climate.x,adapted);
    float wetScale=lerp(scale,.833+.179*adapted,film*film);
    return diffuse*scale+specular*wetScale;
}
#endif
#endif
