#ifndef SG_NIGHT_PAINT
#define SG_NIGHT_PAINT
// Rectangles and service-bay strips taken from the same Blender surfaces
// that supplied the venue irradiance. Only the two nearest of each kind
// can contribute. No dependence on the player car or replay subject.
float4 _ServiceBars[96];
float bankImage(float3 q,float3 r,float4 rect,float inv2,float footprint,float slope) {
    if(r.y<.015||q.y<=0.||dot(q,r)<=0.)return 0.;
    float2 u=rect.xy,v=float2(-u.y,u.x);
    float2 d=r.xz*(q.y/max(.025,r.y))-q.xz;
    float2 delta=float2(dot(d,u),dot(d,v));
    float2 edge=clamp(delta,-rect.zw,rect.zw);
    float3 nearest=q;
    nearest.xz+=edge.x*u+edge.y*v;
    float3 miss=cross(nearest,r);
    float distance2=dot(miss,miss)*inv2;
    // Integrate to a wider, dimmer highlight as the image of the bank
    // shrinks below the pixel footprint. Keep the reflected lens gaps.
    float variance=slope*slope+.182*footprint*footprint;
    float width2=variance+.022*inv2;
    float blur=width2/(width2+distance2);
    float projected=rsqrt(inv2*max(.0625,r.y));
    float span=clamp(sqrt(variance)*projected,.04,1.48);
    float count=_EnclosedLamps>.5?(rect.w>.54?2.:rect.z>.548?3.:1.):(rect.z>1.?3.:rect.z>.64?2.:1.);
    float row=abs(frac(.5*delta.x*count/rect.z+.5*count)-.5);
    float cells=1.-(1.-smoothstep(.086,.622,span))*.496*smoothstep(.36,.493,row);
    float height=saturate(r.y*4.82);
    float source=rect.z*rect.w*inv2;
    float weight=source/(source+.872*variance+.00008);
    return cells*height*blur*blur*weight;
}
float3 lineImage(int index,float3 p,float3 r,float cone) {
    if(index==0||r.y<.014)return 0.;
    float4 start=_ServiceBars[index*2],bar=_ServiceBars[index*2+1];
    float3 q=start.xyz-p;
    float3 axis=bar.xyz;
    float span=abs(bar.w);
    float along=dot(axis,r);
    float at=clamp((dot(r,q)*along-dot(q,axis))/max(1.-along*along,.00006),0.,span);
    float3 nearest=q+axis*at;
    float ray=dot(nearest,r);
    float d2=max(1.,dot(nearest,nearest));
    if(ray<=0.||d2>58.*58.||nearest.y<.018)return 0.;
    float3 miss=cross(r,nearest);
    float sigma=cone*cone*d2;
    float width=.0043+sigma;
    float lobe=width/(width+dot(miss,miss));
    float fade=1.-smoothstep(1225.,3364.,d2);
    float phase=abs(frac(at/start.w)-.5);
    float fill=1.-smoothstep(.284,.4,phase);
    float net=bar.w>0.?1.:lerp(fill,.69,saturate(sigma*.37));
    return (bar.w>0.?float3(1.,.887,.726):float3(.818,.964,1.114))*
        (lobe*lobe*net*fade*.084*rsqrt(width));
}

float3 illuminatedFinish(float3 p,float3 n,float3 v,float3 pigment,float metal,
                         float rough,float footprint,float d,float ao,float glass) {
    if(_InStudio>.5||_EnvPass>.5||lensRange(d)>244.||beyondFixtures(p))return 0.;
    float2 lightAt=(p.xz-_LightLayout.xy)*_LightLayout.z;
    float4 field=_VenueFlux.SampleLevel(sampler_VenueFlux,lightAt,0);
    float2 service=serviceLamp(p);
    float3 lower=ceilingLight(service.y,n)*pigment*lerp(.816,.32,metal)*ao*service.x;
    float gain=fixtureGain(p,field)*(1.-service.x);
    if(gain<.001)return lower;
    #ifdef SG_PLANE_VIEW
    // The wet asphalt pass uses the irradiance integral. The mirror
    // itself supplies the resolved virtual image of the actual fixtures.
    float2 f=field.rg*field.rg*1.82;
    return pigment*(fixtureTone(field)*f.x+float3(1.168,.882,.654)*f.y)*
        (.111+.293*saturate(n.y))*gain*ao+lower;
    #endif
    float2 at=(p.xz-_LightLayout.xy)*_LightLayout.z;
    uint4 id=fixtureIDs(at);
    BankSet banks=lampsAt(at);
    float2 power=field.rg*field.rg*1.82;
    float3 cold=fixtureTone(field);
    float3 warm=float3(1.168,.882,.654);
    float3 r=reflect(-v,n);
    float nv=saturate(dot(n,v));
    float3 diffuse=pigment*lerp(.671,.198,metal);
    float3 tint=lerp(pigment,.535*sqrt(max(pigment,0.)),.214)*metal;
    float3 skyValue=cold*power.x+warm*power.y;
    float3 result=skyValue*diffuse*(.073+.063*saturate(n.y));
    [branch]if(_BankProfile>.5){
        // Retain form from the neighbouring heads even half way between
        // two towers. Only the existing lens images carry sharp highlights.
        float aim=aimTransfer(field,n);
        result+=cold*power.x*diffuse*(.312*aim-.037-.033*saturate(n.y));
    }
    float slope=rough*rough*.821+.0032;
    float aa=min(.26,footprint);
    float fade=1.-smoothstep(141.,244.,lensRange(d));
    [loop]for(uint j=0u;j<banks.count;j++){
        float weight;
        int idx=bankAt(banks,j,weight);
        float4 light=poleSource(idx);
        float3 q=light.xyz-p;
        float inv2=rcp(max(1.,dot(q,q)));
        float3 l=q*sqrt(inv2);
        float nl=saturate(dot(n,l));
        float distance2=dot(q,q);
        float reach=saturate(1.-distance2/3721.);
        float incident=light.w*(reach*reach)/(distance2+6.);
        float occluded=lerp(.057,1.,saturate(38.*power.x));
        float visible=fade*occluded;
        float vh=sqrt(saturate(.5+.5*dot(v,l)));
        float glare=.039+.735*pow(1.-vh,5.);
        float4 fixture=_Fittings.Load(int3(idx,1,0));
        float distribution=poleMask(q,fixture);
        incident*=distribution;
        float disc=bankImage(q,r,fixture,inv2,aa,slope);
        float cosine=1.-saturate(dot(l,r));
        float broad=.218/(.218+cosine);
        float narrow=.049/(.049+cosine);
        float3 flake=tint*(.634*broad*broad+1.643*narrow*narrow)*(.455+.545*sqrt(nv));
        // The wide flake return is coloured. The dielectric lobe
        // has the lamp spectrum, even on strongly tinted metallics.
        float flank=lerp(.776,1.,smoothstep(.09,.79,nv));
        float3 base=(diffuse*.624+flake*flank)*nl*incident;
        float width=.00246+slope*slope;
        float skirt=width/(width+cosine);
        float radiance=clamp(light.w/max(.1,fixture.z*fixture.w)*.541,61.,143.);
        float glint=disc*radiance*sqrt(distribution)*smoothstep(.021,.34,nl);
        glint+=incident*skirt*skirt*(.011/(width+.0014))*nl;
        result+=poleColour(idx)*(base+glare*glint)*(weight*visible);
    }
    if(id.z!=0||id.w!=0){
        float cone=sqrt(slope*slope+.121*aa*aa);
        float3 rows=lineImage(id.z,p,r,cone)+lineImage(id.w,p,r,cone);
        result+=rows*fade*(.817+.683*pow(1.-nv,3.));
    }
    return result*gain*ao*lerp(1.,.841,glass)+lower;
}
#endif

