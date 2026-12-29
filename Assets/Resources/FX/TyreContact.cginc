#ifndef SG_TYRE_CONTACT
#define SG_TYRE_CONTACT
float4 _GripTiles[86];
float4 _GripShapes[64];
float4 _BellyPlane[8];
float4 _GripFade[2];
float _GripEnabled;
// QA only. The production value is always zero.
float _NominalContact;
float _TrialRawContact; // 1 restores the single transmission used before the wet-film split.
float forecourtDistance(float2 local,float2 halfSize,float fillet){
    float2 r=abs(local)-halfSize+fillet;
    return min(0.,max(r.x,r.y))+length(max(0.,r))-fillet;
}
float wheelBlock(float2 rel,float2 normal,float2 halfSize,float height,float lift){
    float2 along=normal*rsqrt(max(.01,dot(normal,normal)));
    float2 tyre=float2(dot(rel,float2(along.y,-along.x)),dot(rel,along));
    float2 scale=rsqrt(1.+float2(height*height,0.));
    float d=forecourtDistance(tyre,halfSize*scale,min(.039,.74*halfSize.y));
    float core=1.-smoothstep(-.021,.036+.06*lift,d);
    float skirt=max(0.,d)*rcp(halfSize.y+.063+.079*lift);
    float feather=exp2(-2.91*skirt*skirt);
    return (.712*core+.272*feather)*(1.-.84*lift);
}
// Visibility at the same receiver differs for the rough substrate,
// reflected sky/vehicles and the finite solid angle of nearby lamps.
// The fourth channel is the tyre core only. The directional shadow map
// owns sunlight on the rest of the receiver. Combine overlapping cars by
// maximum occlusion, never by multiplying two copies of the same loss.
float4 vehicleOcclusion(float3 p,uint id,float wet,float film){
    uint j=id*8u;
    float4 body=_GripShapes[j];
    float2 diff=p.xz-body.xy;
    float2 q=float2(dot(diff,float2(body.w,-body.z)),dot(diff,body.zw));
    float4 dimensions=_GripShapes[j+1u];
    float4 result=0.;
    [branch]if(all(abs(q)<=dimensions.xy+1.)){
        float4 slope=_GripShapes[j+2u],geometry=_GripShapes[j+3u];
        float altitude=abs(p.y-dimensions.z-dot(slope.xy,q));
        // An upper deck must never stencil the lower one. Allow the lip of
        // a kerb and displacement relative to the best-fit suspension plane.
        float ground=1.-smoothstep(.197,.566,altitude);
        ground*=1.-_GripFade[id>>2u][id&3u];
        float lift=dimensions.w;
        // Resolve XZ onto the orthogonal frame of the contact plane.
        // The off-diagonal term matters when crossing a bank obliquely.
        float2 scale=sqrt(1.+slope.xy*slope.xy);
        float2 local=q*scale;
        float skew=slope.x*slope.y/scale.y;
        local=lerp(float2(q.x*sqrt(max(1.,scale.x*scale.x-skew*skew)),local.y+skew*q.x),
                   local,_NominalContact);
        float clearance=clamp(geometry.w,-.06,.12)+.157*lift;
        // Undertrays and side skirts shadow more of the local dome
        // when the suspension is low. Extend the diffuse penumbra only,
        // leaving the compact tyre core and the deck gate unchanged.
        float seal=(1.-_NominalContact)*(1.-lift)*saturate(1.-6.8*clearance);
        float distance=forecourtDistance(local,dimensions.xy,.276-.056*seal);
        float inner=1.-smoothstep(-.223-clearance+.067*seal,.166+clearance+.047*seal,distance);
        float outer=1.-smoothstep(-.393+.136*seal,.538+clearance*1.82+.112*seal,distance);
        float floor=(.679*inner+.274*outer)*(1.-.877*clearance);
        float rim=smoothstep(-.378,.042,distance);
        floor*=1.-.35*wet*rim;
        // The existing mirror lookup already contains the car itself.
        // A water film can see low reflected rays at the perimeter even
        // where little of the diffuse hemisphere is visible. Keep direct
        // illumination tightly blocked in the middle of a lowered car.
        float opening=saturate((clearance+.06)*(1./.18));
        float3 relief=float3(.059,.267,.087)+opening*float3(.093,.153,.120)
                    +rim*float3(.075,.253,.176);
        float3 tray=floor*(1.-film*relief);
        // Project the visible part of the sky dome onto the road. Integrate
        // two cosine-weighted half spaces over the open sides of the chassis.
        // Wheel overhangs admit more light than the middle of the floor.
        float4 belly=_BellyPlane[id];
        float gap=clamp(belly.w+belly.x+dot(q,belly.yz),.048,.47);
        float ends=smoothstep(.47,1.,abs(local.y)/dimensions.y);
        float2 inset=float2(.087+.133*ends,.161)+gap*float2(.25,.57);
        float2 edge=dimensions.xy-inset-abs(local);
        float radius=.136+1.49*gap+.062*ends;
        float2 shelter=.5+.5*edge*rsqrt(edge*edge+radius*radius);
        float dome=shelter.x*shelter.y*(.735-.59*gap-.094*ends);
        dome*=1.-smoothstep(.53,.96,distance);
        dome*=1.-.76*lift;
        float skyWeight=(1.-saturate(_TrialRawContact))*(1.-smoothstep(.06,.87,wet));
        tray.xy=lerp(tray.xy,dome*float2(1.,.78),skyWeight);
        tray.z=lerp(tray.z,.59*dome+.37*floor,skyWeight);
        bool front=q.y+geometry.z>=0.;
        uint slot=j+4u+(front?0u:2u)+(q.x>0.?1u:0u);
        float4 t=_GripShapes[slot];
        float2 footprint=float2(front?slope.z:slope.w,(front?geometry.x:geometry.y)*.287);
        float tyre=wheelBlock(p.xz-t.xy,t.zw,footprint,slope.x,lift);
        // No light gets a shortcut through the four rubber patches.
        result=float4(min(.992,1.-(1.-tray)*(1.-tyre)),tyre)*ground;
    }
    return result;
}
float contactFilm(float wet){
    return (1.-saturate(_TrialRawContact))*smoothstep(.05,.86,wet);
}
float4 groundTransmission(float3 p,float d,float wet){
    float4 block=0.;
    [branch]if(_GripEnabled>.5&&d<=173.){
        int2 cell=(int2)floor(p.xz*.5)&31;
        uint tile=(uint)(cell.y*32+cell.x);
        uint bank=tile/3u;
        uint pack=(uint)(_GripTiles[bank>>2u][bank&3u]+.001);
        uint mask=(pack>>(8u*(tile%3u)))&255u;
        float film=contactFilm(wet);
        // For an 8-bit power of two, log2 is exactly the car index.
        [loop]while(mask>0u){
            uint bit=mask&(~mask+1u);
            uint id=(uint)round(log2((float)bit));
            block=max(block,vehicleOcclusion(p,id,wet,film));
            mask-=bit;
        }
    }
    return 1.-block*(1.-smoothstep(118.,172.,d));
}
// Keep the compute probe's binned and reference paths on the identical
// diffuse component. The graphics path only visits the candidate list once.
float vehicleBlock(float3 p,uint id,float wet){
    return vehicleOcclusion(p,id,wet,contactFilm(wet)).x;
}
float groundContact(float3 p,float d,float wet){
    return groundTransmission(p,d,wet).x;
}
#endif
