#ifndef SIMGT_CAR_RAY
#define SIMGT_CAR_RAY
// One-bounce local triangle reflections. Depth-first skip links avoid a
// dynamic per-pixel stack. Only selected visible vehicles bind this material variant.
#if defined(SGTRACE) || defined(SG_HIT_MAP)
struct RayBound { float4 lower; float4 upper; };
struct RayFace { float4 a; float4 b; float4 c; };
StructuredBuffer<RayBound> _RayNodes;
StructuredBuffer<RayFace> _RayFacets;
float4x4 _RayLocal[8];
float4 _RayBase[8],_RayOptions[8],_RayDecal[8],_RayLamps[8];
float _RayCount,_NativeTrace,_TrialFlatReturn;
float4x4 _OpticVP;
// Integer loads retain the bit-exact primitive index. A filtered sampler
// must never blend two neighbouring triangle identifiers.
Texture2D<float4> _OpticHits,_OriginSkin;
float2 _HitSize;
float2 opticHit(float2 uv){
    int2 at=(int2)clamp(floor(uv*_HitSize),0.,_HitSize-1.);
    return _OpticHits.Load(int3(at,0)).rg;
}
bool rayVolume(float3 org,float3 inv,float3 lo,float3 hi,float nearest){
    float3 u=(lo-org)*inv;
    float3 v=(hi-org)*inv;
    float3 nearT=min(u,v);
    float3 farT=max(u,v);
    float a=max(0.,max(nearT.x,max(nearT.y,nearT.z)));
    float b=min(nearest,min(farT.x,min(farT.y,farT.z)));
    return b>=a;
}
float rayTriangle(float3 org,float3 dir,RayFace t){
    float3 q=cross(dir,t.c.xyz);
    float d=dot(t.b.xyz,q);
    if(abs(d)<.00000016)return 1e4;
    float3 s=org-t.a.xyz;
    float u=dot(s,q)/d;
    if(u<0.||u>1.)return 1e4;
    float3 p=cross(s,t.b.xyz);
    float v=dot(dir,p)/d;
    if(v<0.||u+v>1.)return 1e4;
    return dot(t.c.xyz,p)/d;
}
float3 litHit(float3 lp,float3 n,float3 incoming,int id,int tag,float3 hitPoint){
    n=dot(n,incoming)>0.?-n:n;
    float3 sky=simReflect(_LookFocus,reflect(incoming,n),3.62);
    float nl=saturate(dot(n,_SunDir.xyz));
    float3 ambient=bounce(n);
    float visibleSun=1.;
    // A reflected car may be under a roof even when the observer is in
    // direct sun. Resolve light at the second intersection. Screen shadow
    // coordinates of the reflecting coat do not describe this position.
    #ifdef SG_FIXTURES
    float2 service=serviceLamp(hitPoint);
    #endif
    #if defined(SG_NEARBY_LIGHT) && defined(SG_FIXTURES)
    // cloudShade already handles indoor receivers. Keep it outside
    // the second studio branch to avoid recursive FXC constant folding.
    float cloudsAtHit=cloudShade(hitPoint);
    [branch]if(_InStudio<.5&&_TrialFlatReturn<.5){
        float2 uv=surfaceAddress(hitPoint);
        float roof=service.x;
        if(_TransferActive>.001){
            float4 field=diffuseLobes(uv,n);
            if(roof>.001){
                float2 below=(hitPoint.xz-float2(424.,-202.))*(160./(576.*96.));
                field=lerp(field,diffuseLobes(below,n),roof);
            }
            ambient=ambient*(1.-.826*field.a)+field.rgb*.826;
        }
        ambient+=groundReturn(hitPoint,n);
        visibleSun=(1.-roof)*cloudsAtHit;
        if(_SunCoverage.z>.0005&&nl>0.)
            visibleSun*=1.-_SunCoverage.z*solarOcclusion(hitPoint,n);
    }
    #endif
    float3 energy=ambient+nl*_SunEnergy.rgb*(.713*visibleSun);
    #ifdef SG_FIXTURES
    if((_VenuePower>.001||nearService(hitPoint))&&_InStudio<.5){
        float4 field=_VenueFlux.SampleLevel(sampler_VenueFlux,(hitPoint.xz-_LightLayout.xy)*_LightLayout.z,0);
        float2 flux=field.rg*field.rg*1.82;
        energy+=ceilingLight(service.y,n)*service.x*.63;
        energy+=(1.-service.x)*fixtureGain(hitPoint,field)*(.081+.302*saturate(n.y))*
            (fixtureTone(field)*flux.x+float3(1.165,.896,.662)*flux.y);
    }
    #endif
    if(_InStudio>.5)energy+=(saturate(n.y+.39)*.75+.183)*lerp(1.,.047,_StudioDark);
    float ao=smoothstep(.082,.81,lp.y)*.42+.58;
    float3 paint=_RayBase[id].rgb;
    float3 colour=.026;
    float metal=.045;
    float3 lightColour=0;
    if(tag==1){
        float4 badge=_RayDecal[id];
        float x=lp.x,z=lp.z;
        float d=abs(x);
        if(badge.w==1&&d<.135||badge.w==2&&abs(d-.733)<.05||badge.w==3&&abs(x+.283)<.134||
           badge.w==4&&abs(lp.y-.541-z*.159)<.09||badge.w==5&&abs(z+2.98*d-1.93)<.175||
           badge.w==6&&abs(abs(z)-1.353)<.176)paint=badge.rgb;
        colour=paint*.783;
        metal=.073;
    }else if(tag==2){
        colour=float3(.008,.017,.022);metal=.214;
    }else if(tag==3){colour=.01;metal=.018;}
    else if(tag==4||tag==5){colour=.174;metal=.282;}
    else if(tag==7||tag==8){
        float4 lamps=_RayLamps[id];
        if(lp.z>0.){
            float3 localRay=mul((float3x3)_RayLocal[id],-incoming);
            float strength=pow(saturate(localRay.z),24.);
            float3 tint=lamps.z<=1.||lamps.z==4.?float3(1.21,.974,.666):float3(.973,1.,1.097);
            float centre=lamps.z==2.?.581:lamps.z==5.?.682:lamps.z==3.?.677:.586;
            float distance=abs(lp.x)-centre;
            float falloff=exp2(-distance*distance*84.);
            lightColour=tint*falloff*lamps.x*(.118+1.792*strength)+min(.136,sky*.094);
        }else{
            bool bar=abs(lp.x)<.236;
            float strength=(bar?0.:.142*lamps.x)+1.741*lamps.w;
            if(lamps.z==2.&&lp.y<.65)strength*=.021*_RainState.x;
            lightColour=float3(1.,.007,.0018)*(strength+.106*energy)+min(.047,sky*.032);
        }
    }
    else if(tag==9)colour=float3(.653,.184,.021);
    else if(tag==10)colour=float3(.712,.031,.017);
    else if(tag==12)colour=.566;
    return (tag==7||tag==8)?lightColour:ao*(colour*energy+min(5.,sky)*metal);
}
sampler2D _ReflectedLight;
float4 shadeIntersection(int part,int target,float3 o,float3 ray,float close){
    RayFace hit=_RayFacets[part];
    float3 n=normalize(cross(hit.b.xyz,hit.c.xyz));
    n=mul(n,(float3x3)_RayLocal[target]);
    float3 p=mul(_RayLocal[target],float4(o+ray*close,1)).xyz;
    float3 lit=litHit(p,n,ray,target,(int)hit.a.w,o+ray*close);
    float opacity=(1.-smoothstep(13.,26.,close))*smoothstep(.048,.082,close);
    return float4(lit,opacity);
}
float4 traceFleet(float3 world,float3 normal,float3 ray,float roughness){
    float4 result=0;
    if(_RayCount<.5||_ReflectPass>.5||_EnvPass>.5)return result;
    // Metal has already intersected and shaded the selected fleet.
    // Keep the portable BVH traversal out of those fragment programs.
    #ifdef SG_HIT_MAP
    {
        float4 clip=mul(_OpticVP,float4(world,1.));
        float2 uv=.5+float2(.5,-.5)*clip.xy/clip.w;
        float2 h=opticHit(uv);
        // Convert the reflected cone angle to a footprint on the
        // reflecting surface. Short hits are limited by parallax, while on
        // a tight crease the reflection direction already varies rapidly.
        float d=h.x>.047?h.x:5.;
        float3 dx=ddx(ray)+ddx(world)/d;
        float3 dy=ddy(ray)+ddy(world)/d;
        float slope=sqrt(max(dot(dx,dx),dot(dy,dy)));
        float cone=roughness*roughness;
        float lod=clamp(log2(max(1.,1.021*cone/max(.00042,slope))),.0,3.05);
        float4 light=tex2Dlod(_ReflectedLight,float4(uv,0,lod));
        float open=saturate(1.-cone*1.37);
        if(_InStudio<.5){
            // A car seen through a windscreen must not borrow the front
            // surface's reflection. Reject that layer using real metre
            // coordinates. Allow for the footprint at reduced resolution.
            int2 at=(int2)clamp(floor(uv*_HitSize),0.,_HitSize-1.);
            float4 skin=_OriginSkin.Load(int3(at,0));
            float3 diff=world-skin.xyz;
            float span=clamp(.038+1.35*max(length(ddx(world)),length(ddy(world))),.045,.175);
            open*=step(.5,skin.w)*(1.-smoothstep(.32,1.,dot(diff,diff)/(span*span)));
            open*=step(max(abs(uv.x-.5),abs(uv.y-.5)),.5);
        }
        return float4(light.rgb/max(.001,light.a),light.a*open);
    }
    #else
    float3 o=world+normal*.009+ray*.004;
    float close=26.;
    int part=-1;
    int target=0;
    // The source vehicle is always first. Intersections behind the origin
    // and very close hits on its decimated skin are rejected.
    [loop] for(int m=0;m<(int)_RayCount;m++){
        if(m==0&&_LensGrade<2.5&&_InStudio<.5)continue;
        float3 local=mul(_RayLocal[m],float4(o,1)).xyz;
        float3 d=mul((float3x3)_RayLocal[m],ray);
        float3 inv=sign(d+1e-8)/max(abs(d),.0000002);
        int index=(int)_RayBase[m].w;
        // The model root encloses every selectable kit, including long
        // nose splitters. A generic car box can miss a grazing side ray.
        RayBound rootBox=_RayNodes[index];
        if(!rayVolume(local,inv,rootBox.lower.xyz,rootBox.upper.xyz,close))continue;
        float4 set=_RayOptions[m];
        // Shared with SimOptics.mm. Legacy lip and hardtop occupy bits
        // 0 and 1, then three pairs encode nose, sill and rear trim.
        uint hardware=(uint)set.y;
        int endId=asint(rootBox.lower.w);
        int budget=asint(rootBox.upper.w)<0?1:0;
        index+=budget;
        [loop] while(index<endId&&budget<384){
            RayBound node=_RayNodes[index];
            budget++;
            if(!rayVolume(local,inv,node.lower.xyz,node.upper.xyz,close)){
                index=asint(node.lower.w);
                continue;
            }
            index++;
            int flags=asint(node.upper.w);
            if(flags<0)continue;
            int start=flags>>3;
            int stop=start+(flags&7);
            [loop] for(int k=start;k<stop;k++){
                RayFace f=_RayFacets[k];
                float slot=f.b.w;
                if(slot>=6.){
                    uint panel=(uint)slot-6u;
                    if(((hardware>>(2u+(panel&~1u)))&3u)!=(panel&1u)+1u)continue;
                }else if(slot!=0.&&(slot<4.?slot!=set.x+1.:(slot==4.?(hardware&1u)==0u:set.w<.5)))continue;
                float t=rayTriangle(local,d,f);
                if(t>(m==0?.047:.008)&&t<close){close=t;part=k;target=m;}
            }
        }
    }
    if(part>=0)return shadeIntersection(part,target,o,ray,close);
    return result;
    #endif
}
#else
float4 traceFleet(float3 world,float3 normal,float3 ray,float roughness){return 0.;}
#endif
#endif
