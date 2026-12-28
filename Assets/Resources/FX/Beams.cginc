#ifndef SG_BEAMS
#define SG_BEAMS
float4 _RoadLights[8],_RoadStops[8],_LightAcross[8],_LightAxis[8],_BeamColour[8];
float _LightCount;
float4 _BeamObstacles[16];
float2 openBeam(float4 block,float z,float x,float2 source){
    float depth=z-block.x;
    if(block.w<=0.||depth<=-.42)return 1.;
    float expand=z*block.w;
    float2 mid=source+(block.y-source)*expand;
    float radius=block.z*expand;
    float edge=.147+.044*max(0.,depth);
    float2 penumbra=smoothstep(radius-edge,radius+edge,abs(mid-x));
    return lerp(1.,penumbra,.895*smoothstep(-.42,1.87,depth));
}
sampler2D _LightCells,_BeamPhotometry;
float4 _LightGrid;
float3 _LightEye;
float _ProjectorReach;

// Evaluate two independently attenuated finite light sources as a pair.
// Only frames with actual head, reverse or stop lights upload emitters.
struct BeamSample {float3 diffuse,specular,flakes,coat;};
BeamSample gatherLamps(float3 p,float3 n,float3 v,float polish,float d,float film,float3 micro) {
    BeamSample value=(BeamSample)0;
    float viewDistance=lensRange(d);
    float reachLimit=75.+78.*_ProjectorReach;
    if(_LightCount<.5 || viewDistance>reachLimit || _EnvPass>.5 || _ReflectPass>.5)return value;
    uint mask=(uint)_LightGrid.w;
    float3 delta=p-_LightEye;
    if(_LightGrid.z>.5 && abs(delta.y)<=_LightGrid.y && max(abs(delta.x),abs(delta.z))<79.95)
        mask=(uint)(tex2Dlod(_LightCells,float4(.5+delta.xz*_LightGrid.x,0,0)).r*255.+.5);
    if(mask==0u)return value;
    float3 r=reflect(-v,micro);
    float finish=saturate(polish);
    float spread=.0026+.066*(1.-finish)*(1.-finish);
    float ground=smoothstep(.63,.95,n.y);
    float water=ground*film;
    float active=lerp(.069,.334,film);
    spread=lerp(spread,.000462+.0038*(1.-water),water);
    float strength=(.016+finish*.131)*lerp(.73,active,ground);
    #ifdef AUTO_SURFACE
        // The same light reaches car and road. The scattering layers
        // differ: a neutral external film, a coloured flake distribution
        // and a small diffuse component under the suspended metal.
        float nv=saturate(dot(n,v));
        float grazing=1.-nv;
        float fresnel=.04+.79*grazing*grazing*grazing*grazing*grazing;
        // Resolve pigment after the light list so that the many trim
        // materials and transparent covers share a single light loop.
    #endif
    [loop] while(mask!=0u){
        #if defined(SHADER_API_METAL) || SHADER_TARGET >= 45
        int i=firstbitlow(mask);
        #else
        int i=(int)(log2((float)(mask & (0u-mask)))+.5);
        #endif
        mask&=mask-1u;
        float4 beam=_RoadLights[i];
        float4 lamp=_RoadStops[i];
        float4 along=_LightAxis[i];
        float3 pos=p-beam.xyz;
        float f=dot(pos,along.xyz);
        bool facing=f>0.;
        float z=facing?f:dot(lamp.xyz-p,along.xyz);
        if(z<.036 || z>(facing?33.+73.*_ProjectorReach:6.95))continue;
        float4 across=_LightAcross[i];
        float3 to=facing?pos:p-lamp.xyz;
        float horizontal=dot(to,across.xyz);
        float width=facing?along.w:across.w;
        float radius=facing?.33+z*.47:.218+z*1.34;
        float reach=facing?radius:min(radius,z*1.2+.52);
        if(abs(horizontal)>width+reach)continue;
        float2 dx=float2(-width,width);
        #ifndef SG_SUSPENSION
        // The original inverse distances are strictly positive. If neither
        // source is above the receiver, diffuse, flakes, coat and specular
        // all multiply zero. There is no such cutoff for suspended water.
        [branch]if(_LightGrid.z>1.5){
            float2 incidence=dot(n,across.xyz)*dx-dot(n,to);
            if(max(incidence.x,incidence.y)<=0.)continue;
        }
        #endif
        float3 lampRGB;
        float2 pattern;
        if(facing){
            float down=-dot(to,cross(along.xyz,across.xyz))/(z+.204);
            if(down<-.033||down>.486||beam.w<=0.)continue;
            // Each unit has a separate optical axis and dipped cutoff.
            // Keep the broad foreground pool when the distance spot is
            // out of view. The two near-field cones merge on the road.
            float4 type=_BeamColour[i];
            float2 x=.5+sign(type.x)*(horizontal-dx)/(.94*(z+.41));
            float y=.5+.5*down/(.043+abs(down));
            float2 left=tex2Dlod(_BeamPhotometry,float4(x.x,y,0,0)).rg;
            float2 right=tex2Dlod(_BeamPhotometry,float4(x.y,y,0,0)).rg;
            pattern=lerp(float2(left.x,right.x),float2(left.y,right.y),type.y);
            pattern*=pattern;
            float rolloff=1.-smoothstep(17.+43.*_ProjectorReach,33.+73.*_ProjectorReach,z);
            float3 white=float3(abs(type.x),1.,type.z);
            lampRGB=white*(beam.w*rolloff*lerp(634.,996.,_ProjectorReach));
        }else{
            float cover=smoothstep(.024,.478,z)*(1.-smoothstep(1.31,5.03,z));
            lampRGB=(float3(1,.009,.0017)*lamp.w*1.51+float3(1,.91,.68)*_BeamColour[i].w)*cover;
            float2 field=saturate(1.-abs(horizontal-dx)/radius);
            pattern=field*field*(3.-2.*field);
        }
        #ifndef SG_SUSPENSION
        // The cookie is sampled at explicit LOD. Only exact black can
        // bypass obstacle projection, including at the dipped cutoff.
        [branch]if(_LightGrid.z>2.5 && max(pattern.x,pattern.y)==0.)continue;
        #endif
        float2 len2=max(.00001,(dot(to,to)+width*width+.00001)-2.*horizontal*dx);
        float2 inv=rsqrt(len2);
        float2 falloff=rcp(len2+(facing?3.91:.56));
        float2 factor=pattern*falloff;
        if(facing){
            factor*=openBeam(_BeamObstacles[2*i],z,horizontal,dx);
            factor*=openBeam(_BeamObstacles[2*i+1],z,horizontal,dx);
        }
        #ifdef SG_SUSPENSION
        // Mie-like forward scattering, g=.58. Use each lamp position
        // (and the normal dipped-beam masks) before summing RGB. Here v
        // points from the droplets to the eye and to from lens to spray.
        float2 mu=clamp((dot(to,v)-dot(across.xyz,v)*dx)*inv,-1.,1.);
        float2 invR=rsqrt(1.3364-1.16*mu);
        float2 phase=.6636*invR*invR*invR;
        float2 scatter=lerp(.225,phase,.619);
        float range=1.-smoothstep(reachLimit-13.,reachLimit,viewDistance);
        float scale=facing?.00216:.077;
        value.diffuse+=lampRGB*dot(factor,scatter)*(range*scale);
        #else
        float2 nl=saturate((dot(n,across.xyz)*dx-dot(n,to))*inv);
        float tangent=dot(r,across.xyz);
        float2 q=1.-saturate((tangent*dx-dot(r,to))*inv);
        // Elongate the moving specular streaks only on wet horizontal surfaces.
        float2 lateral=tangent-(dx-horizontal)*inv;
        q=lerp(q,q*.496+6.06*lateral*lateral,water);
        float2 region=spread+(.0082-.0051*water)*falloff;
        float2 spec=region/(region+q);
        float2 lobe=spec*spec/(region+.01);
        // A shallow incident angle only sees the upper microfacets.
        // Integrate their return before adding the two beams together.
        float reflection=dot(factor,lobe*saturate(2.22*nl))*strength;
        float lit=dot(factor,nl);
        if(facing){
            #ifdef AUTO_SURFACE
                // The same calibrated light curve drives vertical surfaces
                // and the road. Avoid washing out the bumper directly ahead.
                float response=.183+.64*smoothstep(8.,44.,z);
                lit*=response;
                reflection*=.139;
            #else
                // Backscatter rises at grazing incidence over rough aggregate.
                // The low beam and eye are near-coaxial when driving, unlike
                // a spectator viewing across the road. Keep the wet specular
                // image independent of this broad return.
                float aim=saturate(-dot(to,v)*rsqrt(max(.01,dot(to,to))));
                #if defined(SGROAD)
                float rough=pavementBeam(aim,saturate(dot(n,v)),.5*(nl.x+nl.y),water);
                #else
                float scatter=aim*aim;
                float retro=scatter*scatter;
                float gain=lerp(3.29,22.76,smoothstep(6.,52.,z));
                float rough=.793+gain*(.314+.686*retro)*(1.-.37*water);
                #if defined(SGLINE)
                    // Raised paint partially loses its directional return
                    // when a sheet of water covers the reflecting beads.
                    rough*=1.+1.08*retro*retro*(1.-.805*water);
                #elif defined(SGFIELD)
                    rough*=.70;
                #endif
                #endif
                lit*=lerp(.418,rough,ground);
                reflection*=lerp(.077,.118,water);
            #endif
        }
        #ifdef AUTO_SURFACE
            float2 broad=.152/(.152+q);
            float2 narrow=.039/(.039+q);
            float flakes=dot(factor,nl*(.487*broad*broad+1.344*narrow*narrow));
            float passing=facing?.118+.193*smoothstep(12.,43.,z):.618;
            float2 source=.000093+.0147*falloff;
            float2 variance=source+.0096*(1.-finish)*(1.-finish);
            float2 kernel=variance/(variance+q);
            float shape=dot(factor,saturate(nl*3.4)*kernel*kernel/(variance+.00043));
            float white=.00184*shape*fresnel*finish*finish;
            value.flakes+=lampRGB*passing*flakes;
            value.coat+=lampRGB*passing*white;
        #endif
        value.diffuse+=lampRGB*lit;
        value.specular+=lampRGB*reflection;
        #endif
    }
    return value;
}
float3 reflectLamps(BeamSample value,float3 albedo,float metallic,float d,float water){
    float reachLimit=75.+78.*_ProjectorReach;
    float viewDistance=lensRange(d);
    #ifdef AUTO_SURFACE
        float3 particulate=metallic*lerp(albedo,sqrt(max(0.,albedo)),.274);
        albedo*=lerp(1.,.192,metallic);
        float3 coatLight=particulate*value.flakes+value.coat;
    #endif
    float3 energy=albedo*value.diffuse+value.specular;
    // Noon and a clear night both have zero sunset and water. A dry
    // night must not select the daylight suppression for moving lights.
    float outside=lerp(.092,1.,max(_Climate.y,_Climate.x));
    #if defined(AUTO_SURFACE)
    outside=lerp(outside,.718+.237*_Climate.x,_RainState.z);
    #else
    outside=lerp(outside,.919+.093*_Climate.x,_RainState.z);
    #endif
    // Bound the sum in scene-linear light. The road keeps a long and
    // relatively bright footprint, coachwork keeps its material colour.
    #ifdef AUTO_SURFACE
        energy*=.293;
        float shoulder=4.72;
        coatLight*=.259*outside;
        coatLight/=1.+.673*max(coatLight.x,max(coatLight.y,coatLight.z));
    #else
        float shoulder=3.93*(1.-water*.389);
    #endif
    #if defined(SGROAD)
    energy=pavementTraffic(albedo*value.diffuse,value.specular,water);
    #else
    energy*=outside;
    #endif
    energy/=1.+shoulder*max(energy.x,max(energy.y,energy.z));
    #ifdef AUTO_SURFACE
        energy+=coatLight;
    #endif
    return energy*saturate((reachLimit-viewDistance)*.093);
}
#ifndef AUTO_SURFACE
float3 roadLamps(float3 p,float3 n,float3 v,float3 albedo,float polish,float d,float film,float3 micro){
    return reflectLamps(gatherLamps(p,n,v,polish,d,film,micro),albedo,0.,d,smoothstep(.63,.95,n.y)*film);
}
#ifdef SG_INSPECTION
// The road cookie is clipped at 26 degrees below the projector. Close
// to the bumper the floor also catches diffuse light from each lens.
// Evaluate this wider, much weaker distribution at the surveyed lamps.
float3 inspectionLamps(float3 p,float3 n,float3 v,float3 albedo,float rough){
    if(_LightCount<.5||_EnvPass>.5||_ReflectPass>.5)return 0.;
    float3 direct=roadLamps(p,n,v,albedo,1.-rough,length(p-_WorldSpaceCameraPos),0.,n);
    float4 axis=_LightAxis[0],side=_LightAcross[0],head=_RoadLights[0],stop=_RoadStops[0];
    bool front=dot(p-head.xyz,axis.xyz)>0.;
    float3 offset=p-(front?head.xyz:stop.xyz);
    float z=dot(offset,axis.xyz)*(front?1.:-1.);
    if(z<=0.||z>3.9)return direct;
    float h=max(.23,-dot(offset,cross(axis.xyz,side.xyz)));
    float2 across=dot(offset,side.xyz)-float2(-1,1)*(front?axis.w:side.w);
    float2 inv=rsqrt(h*h+z*z+across*across);
    float2 spread=across/((front?.31:.43)*h+(front?.37:.68)*z);
    float2 distribution=exp2(-spread*spread)*inv*inv*inv*h;
    float skirt=smoothstep(.05,.44,z/h)*(1.-smoothstep(1.9,3.9,z));
    float4 bulb=_BeamColour[0];
    float3 source=front?float3(abs(bulb.x),1.,bulb.z)*head.w:float3(1.,.015,.002)*stop.w*2.65;
    float3 spill=source*skirt*(distribution.x+distribution.y);
    return direct+spill*(albedo*.62+.017)*(1.-.44*rough);
}
#endif
#endif
#endif
