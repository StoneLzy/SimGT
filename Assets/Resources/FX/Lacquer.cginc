#ifndef SIMGT_LACQUER
#define SIMGT_LACQUER

sampler2D _PaintLight,_Resin;
float _FlakesReady,_Aluminium;
float4 _CoatTuning;
// A 284.16 mm tile in object space. The two slopes perturb only the film
// surface, not the base colour or the normals used for casting shadows.
float3 sprayFilm(float3 p,float3 n,float3 h,float pitch,out float energy){
    energy=0.;
    if(pitch>.011)return n;
    float3 w=mul((float3x3)unity_WorldToObject,n);
    w*=w;
    w*=w;
    w/=max(.001,w.x+w.y+w.z);
    float lod=max(.0,log2(max(.1,pitch/.00037)));
    p*=3.51914414;
    float4 x=(tex2Dlod(_Resin,float4(p.zy,0,lod))-.5)*w.x;
    float4 y=(tex2Dlod(_Resin,float4(p.xz,0,lod))-.5)*w.y;
    float4 z=(tex2Dlod(_Resin,float4(p.xy,0,lod))-.5)*w.z;
    float3 wave=float3(z.r+y.r,z.g+x.g,x.r+y.g);
    wave=mul((float3x3)unity_ObjectToWorld,wave);
    float3 localH=mul((float3x3)unity_WorldToObject,h);
    float2 flake=x.ba+y.ba+z.ba;
    float2 angle=localH.xy+localH.z*float2(.577,-.866);
    float fade=1.-smoothstep(.0038,.011,pitch);
    energy=clamp(dot(flake,angle)*2.9,-.79,1.42)*fade;
    return normalize(n+wave*(.018*fade));
}

// Low-frequency incident radiance for the two distributions of particles
// under the resin. These are different integrals from the surface reflection.
void pigmentLight(float3 r,out float3 wide,out float3 narrow){
    if(_FlakesReady>.5){
        float u=.5+atan2(r.z,r.x)*.159154943;
        float v=clamp(.25*r.y+.25,1./256.,.5-1./256.);
        wide=tex2Dlod(_PaintLight,float4(u,v,0,0)).rgb;
        narrow=tex2Dlod(_PaintLight,float4(u,v+.5,0,0)).rgb;
    }else{
        float m=log2(_ProbeWidth);
        wide=texCUBElod(_Environment,float4(r,m-1.55)).rgb;
        narrow=texCUBElod(_Environment,float4(r,m-2.83)).rgb;
    }
}

// A mirror finish is an explicit wrap option. It never supplies the
// metallic base response of an ordinary painted panel.
float3 plated(float3 colour,float3 pos,float3 r,float4 hit,float3 key,
              float nv,float nl,float nh,float vh,float ao,float minLod){
    float3 f=lerp(.19,colour,.62);
    float3 env=simReflect(pos,r,max(minLod,log2(max(1.,_ProbeWidth*.0076))));
    return ao*(lerp(env,hit.rgb,hit.a)*directionalAlbedo(f,nv,.092)+sunLobe(f,.092,nv,nl,nh,vh)*key);
}

float filmRoughness(float mode,float wet){
    float dry=mode==2.?.445:mode==4.?.085:mode==1.?.106:mode==3.?.101:lerp(.086,.104,_Aluminium);
    return lerp(clamp(dry+_CoatTuning.x,.048,.62),.084,wet);
}

float3 lacquer(float3 pigment,float3 pearl,float3 pos,float3 local,float3 panel,float3 n,float3 v,float3 r,
               float4 hit,float3 ambient,float3 key,float nl,float nv,float nh,float vh,
               float ao,float wet,float minLod,float mode,float pixel){
    bool matte=mode==2.;
    bool iridescent=mode==3.;
    float metal=_CoatTuning.y>.5?_Aluminium:mode==1.?.927:matte?.014:iridescent?.831:_Aluminium;
    float baseNv=saturate(dot(panel,v));
    float off=1.-baseNv;
    float flop=off*off;
    // Thin-film colour travel in the particulate layer. A broad scatter
    // sees a different mix of pigments than the narrow reflected lobe.
    float3 base=iridescent?lerp(pigment,pearl,.72*pow(off,1.22)):pigment;
    float3 orient=iridescent?lerp(pigment,pearl,smoothstep(.12,.79,off)):pigment;
    float3 under=reflect(-v,panel);
    float energy=0;
    float3 h=normalize(_SunDir.xyz+v);
    float3 coatNormal=sprayFilm(local,n,h,pixel,energy);
    r=normalize(r+reflect(-v,coatNormal)-reflect(-v,n));
    // The diffuse substrate and the suspended material share the light
    // entering the film. Neutral silver has very little diffuse pigment.
    // A low surface sees a greater fraction of the vehicle's shadow on
    // the floor. Occlude that bounce without darkening the direct beam.
    float terrainCone=1.-smoothstep(.16,1.06,local.y);
    float exterior=terrainCone*saturate(.93-panel.y);
    float bounced=1.-.252*exterior;
    float3 diffuse=base*lerp(.764,.126,metal);
    float3 body=diffuse*(ambient*bounced+nl*key);
    if(metal>.001){
        float3 broad=0.,centre=0.;
        pigmentLight(normalize(lerp(under,panel,.047+.151*flop)),broad,centre);
        // Light reflected from deeper flakes crosses more tinted binder.
        // Near the specular axis a fine flake contributes a less saturated
        // highlight. The clear dielectric reflection below stays neutral.
        float3 a=lerp(base,base*sqrt(base),.158)*(.362*metal);
        float3 b=lerp(orient,sqrt(orient),.29)*((mode==1.?.581:.474)*metal);
        // A broad flake distribution darkens away from its specular angle.
        // Refraction limits the angle inside the film. It must not add a
        // second white Fresnel rim at the outer edge of every panel.
        float faceTint=smoothstep(.12,.47,min(base.x,min(base.y,base.z)));
        // Neutral high-flake silvers have strong lightness travel. The
        // broad body return recedes towards the edge, before the clear
        // coat takes over. Do not darken solid whites this way.
        float flank=lerp(.42+.58*sqrt(baseNv),.214+.547*baseNv,faceTint*metal);
        float3 direct=(a*sunLobe(1.,.603,baseNv,nl,nh,vh)+b*sunLobe(1.,.325,baseNv,nl,nh,vh))*key;
        float3 scattered=(a*broad+b*centre)*flank*lerp(bounced,1.,smoothstep(-.12,.37,under.y));
        // Below one sub-millimetre footprint the flake texture is locked
        // to the body. Integrate to its mean as each pixel covers more.
        body+=direct*(1.+.962*energy)+scattered*(1.+.237*energy);
    }
    // A single nonconductive air/resin boundary. Attenuate light on the
    // way in and out. The same interface supplies the gloss in shadow.
    float surf=filmRoughness(mode,wet);
    // Integrate a finite patch of the body in tight highlights. This
    // prevents a sharp sun reflection from appearing in a single pixel.
    float curvature=min(.14,max(length(ddx(coatNormal)),length(ddy(coatNormal))));
    float specWidth=sqrt(surf*surf+.29*curvature);
    float f0=lerp(.0421,.0204,wet);
    float3 F=directionalAlbedo(f0,nv,surf);
    if(!matte){
        // An air / resin boundary with n ~= 1.516. Unpolarised Fresnel
        // gives the mid-angle transition that controls the shoulder line.
        float eta=lerp(1.516,1.333,wet);
        float t=sqrt(eta*eta-1.+nv*nv);
        float rs=(nv-t)/(nv+t);
        float rp=(eta*eta*nv-t)/(eta*eta*nv+t);
        F=lerp(F,.5*(rs*rs+rp*rp),.89*smoothstep(.018,.14,nv));
    }
    float lod=log2(max(1.,_ProbeWidth*(surf*surf*.76+.001)));
    float3 clear=simReflect(pos,r,max(lod,minLod));
    clear=lerp(clear,hit.rgb,hit.a*(matte?.052:.916));
    // The studio key is the diffuse component of a large window.
    // Only the window geometry contributes a sharp reflection indoors.
    float3 shine=sunLobe(f0,_InStudio>.5?max(.34,specWidth):specWidth,nv,saturate(dot(n,_SunDir.xyz)),saturate(dot(coatNormal,h)),vh)*key;
    if(_InStudio>.5&&!matte){
        // Use the same integrated lobe for the low energy haze next
        // to the polished image. No additional ray or camera pass.
        float3 tail=simReflect(pos,r,max(minLod,log2(_ProbeWidth)-4.12));
        clear=lerp(clear,tail,(.051+.032*metal)*(1.-hit.a));
    }
    float3 transmission=(1.-F)*(1.-f0);
    float3 finalC=body*transmission*ao*(1.-.064*wet);
    finalC+=(clear*F+shine)*(ao*lerp(ao,1.,nv));
    return finalC;
}
#endif

