#ifndef SG_FIXTURES
#define SG_FIXTURES
float _VenuePower,_EnclosedLamps;
Texture2D<float4> _VenueFlux;
SamplerState sampler_LinearClamp;
#define sampler_VenueFlux sampler_LinearClamp
Texture2D<float4> _MastIndices;
Texture2D<float4> _Fittings;
float4 _LightLayout,_Ballast;
// SGN5 is a light-weighted directional field. Average the flux vectors
// before dividing by energy. Opposed banks then give a broad fill rather
// than forcing all diffuse response to follow whichever pole is closest.
float _BankProfile;
float aimTransfer(float4 field,float3 n) {
    float2 mean=field.ba*2.-1.;
    float along=dot(n.xz,mean);
    float horizontal=dot(mean,mean);
    float vertical=rsqrt(max(.411,1.-horizontal));
    // Clip the cosine lobe softly where a large source crosses the horizon.
    float side=n.y+along*vertical;
    float spread=.138+.204*saturate(1.-horizontal);
    return min(1.48,(side+sqrt(side*side+spread*spread))*.5);
}
bool nearService(float3 p) {
    return _BankProfile>1.5 && p.y<1.04 && p.y> -7.4 &&
        all(abs(p.xz-float2(472.,-154.))<float2(47.7,47.7));
}
// The lower service exit and the main circuit occupy the same horizontal
// position. Test height against the local slab, including for an observer
// on the other deck. Both 30 cm-scale tiles share the outdoor sampler.
float serviceTile(float3 p,out float2 uv) {
    uv=(p.xz-float2(424.,-202.))*(320./(1536.*96.));
    float2 cell=_VenueFlux.SampleLevel(sampler_VenueFlux,uv,0.).ba;
    float altitude=p.y+8.-8.*cell.x;
    return cell.y*(1.-smoothstep(4.13,4.32,altitude));
}
float serviceCover(float3 p){
    float2 uv=0.;
    float roof=0.;
    [branch]if(nearService(p))roof=serviceTile(p,uv);
    return roof;
}
float2 serviceLamp(float3 p) {
    float2 lamp=0.;
    [branch]if(nearService(p)){
        float2 uv=0.;
        lamp.x=serviceTile(p,uv);
        if(lamp.x>.0001){
            float a=_VenueFlux.SampleLevel(sampler_VenueFlux,uv+float2(0.,320./1536.),0.).b;
            lamp.y=a*a*1.82;
        }
    }
    return lamp;
}
float3 ceilingLight(float power,float3 n) {
    // Narrow warm-white battens above the exit, plus the first return from
    // the pale concrete walls. They remain lit while the grandstands dim.
    return float3(1.096,.985,.829)*power*(.305+.539*saturate(n.y)-.148*saturate(-n.y));
}
uint4 fixtureIDs(float2 at){
    int2 cell=(int2)clamp(at*_LightLayout.w,0.,_LightLayout.w-1.);
    uint4 id=(uint4)(_MastIndices.Load(int3(cell,0))*255.+.5);
    id.xy|=(id.zw>>7u)<<8u;
    id.zw&=127u;
    return id;
}
// Do not interpolate numeric lamp IDs. The four neighbouring centres
// instead vote on each unique bank, then we evaluate its optical shape
// at the exact surface position. A shared light retains unit weight.
Texture2D<float4> _MastBlends;
float _ContinuousMasts;
struct BankSet{
    uint4 first,extra;
    float4 corners;
    uint count;
};
BankSet lampsAt(float2 at){
    BankSet h=(BankSet)0;
    [branch]if(_ContinuousMasts<.5){
        uint2 ids=fixtureIDs(at).xy;
        h.first=uint4(ids|7680u,0u,0u);
        h.corners=float4(1.,0.,0.,0.);h.count=2u;
    }else{
        float2 p=clamp(at*_LightLayout.w-.5,0.,_LightLayout.w-1.);
        int2 cell=(int2)floor(p);
        h.first=(uint4)(_MastBlends.Load(int3(cell,0))*65535.+.5);
        h.count=(h.first.x>>13u)+1u;
        [branch]if(h.count>4u)
            h.extra=(uint4)(_MastBlends.Load(int3(cell.x,cell.y+(int)_LightLayout.w,0))*65535.+.5);
        float2 f=frac(p);f=f*f*(3.-2.*f);
        h.corners=float4(1.-f.x,f.x,1.-f.x,f.x)*float4(1.-f.y,1.-f.y,f.y,f.y);
    }
    return h;
}
int bankAt(BankSet h,uint i,out float weight){
    uint word=i<4u?h.first[i&3u]:h.extra[i&3u];
    uint4 bits=(word.xxxx>>uint4(9u,10u,11u,12u))&1u;
    weight=dot(h.corners,float4(bits));
    return int(word&511u);
}
float3 fixtureTone(float4 field){
    float amber=field.b>.001?.29:field.a;
    return _EnclosedLamps<.5?_Ballast.rgb:
        lerp(float3(.836,.973,1.161),float3(1.516,.782,.255),amber);
}
// Same local azimuth and vertical cutoff as afterdark.distribution.
// q goes from the receiver towards the luminous face, not the post.
float poleMask(float3 q,float4 shape){
    float vertical=smoothstep(-.02,.24,q.y);
    float intensity=vertical;
    [branch]if(_EnclosedLamps>=.5){
    float2 angles=float2(-dot(q.xz,shape.xy),dot(q.xz,float2(shape.y,-shape.x)))/max(.81,q.y);
    bool tube=shape.w>.54;
    float u=angles.x-(tube?0.:.437);
    float k=angles.y*angles.y;
    float fall=exp2(-u*u*(tube?.642:1.236));
    float throwAlong=1.+1.68*k/(1.294+k);
    intensity=vertical*(.032+fall*throwAlong/(1.+.021*k*k*k))*(tube?.86:1.073);
    }
    return intensity;
}
float4 poleSource(int id){return _Fittings.Load(int3(id,0,0));}
float3 poleColour(int id){return _Fittings.Load(int3(id,2,0)).rgb;}
// SGN3/4 store the projection of the roof and the floor's elevation.
// Outdoor lights still use the sky clock. Decks above the tunnel do not
// inherit the lamps below and a replay camera need not be in the tube.
bool beyondFixtures(float3 p){
    if(_VenuePower>.0001||nearService(p))return false;
    return _EnclosedLamps<.5||p.y>26.||any(abs(p.xz-float2(-720.,182.))>float2(156.,351.));
}
float fixtureGain(float3 p,float4 field){
    if(_EnclosedLamps<.5)return _VenuePower*_Ballast.w;
    if(field.b<.001)return _VenuePower;
    float above=p.y+12.-field.a*(255./7.9);
    float roof=field.b*(1.-smoothstep(7.3,9.2,above));
    return lerp(_VenuePower,lerp(.572,.248,_VenuePower),roof);
}
#if defined(SGROAD) || defined(SGFIELD) || defined(SGLINE)
float4 _CasterArea;
Texture2D<float2> _CasterCells;
float castShade(float3 p){
    if(_CasterArea.w<.5||_EnvPass>.5)return 1.;
    float2 uv=(p.xz-_CasterArea.xy)*_CasterArea.z;
    float edge=max(abs(uv.x-.5),abs(uv.y-.5));
    if(edge>=.5)return 1.;
    float2 coverage=_CasterCells.SampleLevel(sampler_VenueFlux,uv,0);
    float height=abs(coverage.x*p.y-coverage.y);
    float mask=1.-smoothstep(.812,1.66,height/max(.0001,coverage.x));
    return 1.-.823*saturate(coverage.x)*mask*(1.-smoothstep(.402,.499,edge));
}
#endif
// Incident light only. The phase and cross section are different for
// intact rain droplets and for the atomised wake of a wheel.
float3 dropFlux(float3 p){
    if(beyondFixtures(p)) return 0.;
    float4 field=_VenueFlux.SampleLevel(sampler_VenueFlux,(p.xz-_LightLayout.xy)*_LightLayout.z,0.);
    float2 photons=field.rg*field.rg*1.82;
    float3 light=fixtureTone(field)*photons.x+float3(1.192,.857,.554)*photons.y;
    return light*fixtureGain(p,field)*(1.-serviceCover(p));
}
float2 circuitFlux(float3 p){
    float2 at=(p.xz-_LightLayout.xy)*_LightLayout.z;
    float2 energy=_VenueFlux.SampleLevel(sampler_VenueFlux,at,0).rg;
    return energy*energy*1.82*(1.-serviceCover(p));
}
#ifdef SGROAD
// A finite rectangular source viewed in a film of water. Evaluate GGX in
// the half-vector domain. Its footprint stretches longitudinally as the
// incident and reflected directions approach grazing, without a screen-space
// streak or a highlight tied to the camera.
float filmBank(float3 l,float3 v,float3 n,float4 bank,float dist2,float pores){
    float3 sum=l+v;
    float len2=max(.0002,dot(sum,sum));
    float3 h=sum*rsqrt(len2);
    float nv=max(.008,dot(n,v)),nl=saturate(dot(n,l));
    float nh=saturate(dot(n,h));
    float vh=saturate(.5*sqrt(len2));
    float fresnel=.02037+.97963*pow(1.-vh,5.);
    float rough=lerp(.064,.201,pores);
    // Approximate aperture variance at the half-vector. This also bounds
    // the width when a reflecting patch is smaller than a pixel.
    float variance=dot(bank.zw,bank.zw)/max(1.,3.*dist2*len2);
    float a2=min(.32,rough*rough+variance);
    float denom=1.-nh*nh*(1.-a2);
    float D=.318309886*a2/max(.000001,denom*denom);
    float g=nl*sqrt(a2+(1.-a2)*nv*nv)+nv*sqrt(a2+(1.-a2)*nl*nl);
    float spec=D*(.5*nl/max(.0001,g))*fresnel;
    return spec*lerp(.928,.646,pores);
}
#endif
float3 fixtureTransfer(float3 p,float3 n,float3 v,float3 albedo,float polish,float distance,float surface,
                       float3 filmN,float retained,float pores){
    distance=lensRange(distance);
    if(distance>562.||beyondFixtures(p))return 0.;
    float2 at=(p.xz-_LightLayout.xy)*_LightLayout.z;
    float4 field=_VenueFlux.SampleLevel(sampler_VenueFlux,at,0);
    float2 service=serviceLamp(p);
    float3 lower=ceilingLight(service.y,n)*albedo*lerp(.76,1.,surface)*service.x;
    float gain=fixtureGain(p,field)*(1.-service.x);
    if(gain<.0001)return lower;
    float2 energy=field.rg*field.rg*1.82;
    float3 white=fixtureTone(field);
    float3 warm=float3(1.192,.857,.554);
    float3 flux=white*energy.x+warm*energy.y;
    float up=saturate(n.y);
    // A lamp bank has finite spill. Especially on dry pavement, the
    // diffuse tail between poles must not read as a luminous surface.
    float3 result=albedo*flux*lerp(.095+.166*up,.421+.367*up,surface);
    [branch]if(_BankProfile>.5&&surface<.5){
        float angle=aimTransfer(field,n);
        result+=white*albedo*energy.x*(.229*angle-.041-.14*up);
    }
    #if defined(SGROAD) || defined(SGFIELD) || defined(SGLINE)
    float direct=max(energy.x,energy.y);
    float isolated=lerp(.338,.862,smoothstep(.019,.319,direct));
    float covered=_EnclosedLamps>.5?saturate(field.b):0.;
    result*=lerp(1.,lerp(isolated,.98,covered),_RainState.z*(1.-.611*_Climate.x));
    #endif
    if(distance<158.&&_EnvPass<.5){
        BankSet banks=lampsAt(at);
        float3 r=reflect(-v,n);
        float fade=1.-smoothstep(115.,158.,distance);
        float width=lerp(.123,.00135,polish*(2.-polish));
        [loop]for(uint a=0u;a<banks.count;a++){
            float factor;
            int bankID=bankAt(banks,a,factor);
            float4 light=poleSource(bankID);
            float3 q=light.xyz-p;
            float dist2=max(.001,dot(q,q));
            float3 l=q*rsqrt(dist2);
            float reach=saturate(1.-dist2*(1./3660.));
            float4 bank=_Fittings.Load(int3(bankID,1,0));
            float intensity=light.w*reach*reach*poleMask(q,bank)/(dist2+9.);
            float nl=saturate(dot(l,n));
            #if defined(SGROAD)
            float visible=lerp(.024,1.,saturate(energy.x*28.));
            float returned=pavementBank(n,v,l,nl,polish)*visible;
            #else
            float glint=1.-saturate(dot(l,r));
            float2 u=r.xz-l.xz;
            // Ripple slopes broaden the image along the line of sight.
            float lateral=dot(u,float2(-r.z,r.x));
            glint=lerp(glint,.36*glint+1.76*lateral*lateral,surface*_Climate.x);
            float extent=min(1.63,bank.z*bank.w*1.61);
            float slope=width+extent/(dist2+32.);
            float lobe=slope/(slope+glint);
            float specular=lobe*lobe/(slope+.016);
            float visible=lerp(.024,1.,saturate(energy.x*28.));
            // A polished water film stretches the angular footprint.
            float returned=(.0177+.11*polish)*specular*nl*visible;
            returned*=1.-.71*saturate(-n.y);
            #endif
            #if defined(SGROAD) && !defined(SG_PLANE_VIEW)
            [branch]if(retained>.007){
                float film=filmBank(l,v,filmN,bank,dist2,pores)*visible;
                returned=lerp(returned,film,retained);
            }
            #endif
            float3 contact=albedo*(1.-surface)*nl*(.041+.47*visible);
            float3 tint=poleColour(bankID)*factor;
            result+=tint*intensity*fade*(contact+returned);
        }
    }
    #if defined(SGROAD) || defined(SGFIELD) || defined(SGLINE)
    if(energy.x>.002)result*=lerp(1.,castShade(p),energy.x/(energy.x+.005+energy.y));
    #endif
    return result*gain+lower;
}
float3 fixtureLight(float3 p,float3 n,float3 v,float3 albedo,float polish,float distance,float surface){
    return fixtureTransfer(p,n,v,albedo,polish,distance,surface,n,0.,1.);
}
#endif
