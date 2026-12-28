#ifndef SIM_GT_LIGHT_INCLUDED
#define SIM_GT_LIGHT_INCLUDED
#include "UnityCG.cginc"
#include "Lighting.cginc"
#include "AutoLight.cginc"
float4 _SunDir, _SunEnergy, _SkyEnergy, _BounceEnergy, _Mist, _Climate;
float _InStudio, _EnvPass, _ReflectPass, _GuideOn, _PhotoExposure;
float _StudioDark;
float3 _ProbeOrigin, _LookFocus;
float4 _FaceCentres[6];
float3 _ProbeRoad;
float _ProbeWidth;
float _GuideWet;
samplerCUBE _Environment;
sampler2D _FloorMirror;
sampler2D _Horizon,_CloudyHorizon,_GGXLookup;
float4 _ShiftSky;
float _DualSky,_CloudCover,_RainAir,_SkyTown;
#ifdef SG_STARS
#include "NightSky.cginc"
#endif
float4 _RainState;   // intensity above saturation, excess, night, moving front
float4 _Celestial;   // sky yaw cos/sin, dawn, wiper speed
float4 _LightSH[9],_SkyMultiplier;
float _LensGrade;
float4 _LensPath,_WetClipPlane;
void wetClip(float3 p) {
    #if defined(SG_PLANE_VIEW)
    clip(dot(_WetClipPlane,float4(p,1.)));
    #endif
}
// Magnification, not distance alone, sets the detail visible through a
// broadcast lens. The path length is common to every surface in a shot.
float lensRange(float metres){
    return metres-min(metres,_LensPath.x)*(.925*_LensPath.z);
}
#include "Air.cginc"
#include "CircuitLight.cginc"
float3 _IncomingFill;
float4x4 _PlaneVP;
float2 planeUV(float3 p){
    float4 at=mul(_PlaneVP,float4(p,1.));
    return at.xy*(.5/max(.0001,at.w))+.5;
}
float3 diffuseSky(float3 n){
    n.xz=float2(n.x*_Celestial.x+n.z*_Celestial.y,n.z*_Celestial.x-n.x*_Celestial.y);
    float3 low=_LightSH[0].rgb+_LightSH[1].rgb*n.x+_LightSH[2].rgb*n.y+_LightSH[3].rgb*n.z;
    float3 even=_LightSH[4].rgb*n.x*n.y+_LightSH[5].rgb*n.y*n.z+_LightSH[6].rgb*(3*n.y*n.y-1)
        +_LightSH[7].rgb*n.x*n.z+_LightSH[8].rgb*(n.x*n.x-n.z*n.z);
    return max(.026,low+even)*_IncomingFill;
}
float3 directionalAlbedo(float3 f0,float nv,float rough){
    float2 lut=tex2Dlod(_GGXLookup,float4(saturate(nv),rough,0,0)).rg;
    float3 f=f0*lut.x+lut.y;
    return f*(1.+f0*(rcp(max(.234,lut.x+lut.y))-1.));
}

float hash21(float2 p){
    float3 p3=frac(float3(p.xyx)*.1031);
    p3+=dot(p3,p3.yzx+33.33);
    return frac((p3.x+p3.y)*p3.z);
}
float hash31(float3 p){
    p=frac(p*.1031);
    p+=dot(p,p.yzx+33.33);
    return frac((p.x+p.y)*p.z);
}
float sgFieldNoise(float2 p){
    float2 f=frac(p);
    float2 i=floor(p);f=f*f*(3-2*f);
    return lerp(lerp(hash21(i),hash21(i+float2(1,0)),f.x),
                lerp(hash21(i+float2(0,1)),hash21(i+1),f.x),f.y);
}
// Approximate the irradiance of a finite diffuse emitter from its solid
// angle. Reflected emitters are separately sampled in the room capture.
float3 ceilingBand(float3 p,float3 n,float3 centre,float3 axis,float3 tint,float area){
    float3 w=centre-p;
    float len2=dot(w,w);
    w*=rsqrt(len2+.001);
    float c=max(.0,dot(-w,axis));
    float a=area*c;
    float form=a/(3.14159*len2+a);
    return tint*form*max(0.,(dot(w,n)+form*.65)/(1.+form*.65));
}
float3 atelierIrradiance(float3 p,float3 n){
    float3 y=float3(0,-1,0);
    float3 irradiance=0.;
    // The inspection bay keeps two flagged overhead strips and the
    // return from the side curtains. The taller pavilion needs more
    // flux to preserve the same roof and shoulder contours.
    if(_StudioDark>.5){
        float gallery=step(1.5,_InStudio);
        float height=lerp(5.02,7.561,gallery);
        float3 soft=ceilingBand(p,n,float3(lerp(-1.72,-2.45,gallery),height,-.18),y,float3(1.35,1.59,1.97),6.7);
        float3 rim=ceilingBand(p,n,float3(lerp(1.38,2.85,gallery),height,.19),y,float3(1.99,1.86,1.68),4.52);
        float3 left=ceilingBand(p,n,float3(-7.9,2.31,-3),float3(1,0,0),float3(.59,.68,.88),24.);
        float3 right=ceilingBand(p,n,float3(9.4,3.468,1.8),float3(-1,0,0),float3(.69,.73,.81),35.);
        irradiance=(soft+rim)*lerp(1.,2.04,gallery)+left+right;
    }else if(_InStudio>1.5){
        float3 dome=ceilingBand(p,n,float3(0,7.89,0),y,float3(1.33,1.405,1.589),72.);
        float3 boxes=ceilingBand(p,n,float3(-2.45,7.561,-.14),y,float3(13.87,13.21,12.19),10.61)
                    +ceilingBand(p,n,float3(2.85,7.561,.31),y,float3(10.45,11.37,12.68),5.34)
                    +ceilingBand(p,n,float3(.14,7.561,3.96),y,float3(14.43,14.41,13.68),2.98);
        float3 voile=ceilingBand(p,n,float3(3.65,3.52,-11.83),float3(-.269,0,.953),float3(1.78,1.694,1.601),104.);
        irradiance=dome+voile+boxes;
    }else{
    float3 cool=float3(4.19,5.41,7.06);
    float3 neutral=float3(5.11,5.06,4.95);
    float3 warm=float3(5.781,4.734,3.677);
    float3 a=ceilingBand(p,n,float3(-1.36,5.02,0),y,neutral,11.1);
    float3 b=ceilingBand(p,n,float3(1.38,5.02,.06),y,cool,9.6);
    float3 c=ceilingBand(p,n,float3(-.54,4.898,-5.94),y,warm,8.7);
    float3 d=ceilingBand(p,n,float3(.6,4.898,5.94),y,neutral,9.1);
    float3 e=ceilingBand(p,n,float3(10.9,3.468,1.8),float3(-1,0,0),cool,42.31);
    float3 f=ceilingBand(p,n,float3(-7.9,2.31,-3),float3(1,0,0),neutral,13.29);
    irradiance=a+b+c+d+e+f;
    }
    return irradiance;
}
// Depth-assisted local projection for every car in the main image. Reflections of
// rails and painted road lines slide with the actual position on the panel.
// A planar intersection is more accurate than the radial approximation for
// the tarmac; feather the transition near walls and discontinuities.
float3 panelRay(float3 world,float3 r){
    if(_InStudio>.5||_ReflectPass>.5||_EnvPass>.5)return r;
    float rho=saturate(1.-texCUBElod(_Environment,float4(r,2.34)).a);
    float3 a=abs(r);
    int face=a.x>max(a.y,a.z)?(r.x<0?1:0):a.y>a.z?(r.y<0?3:2):(r.z<0?5:4);
    float3 delta=world-_FaceCentres[face].xyz;
    // The probe cannot see around the corner behind a second car. Limit
    // translation of its distant environment, but preserve the panel's
    // own height above the local ground and full within-car parallax.
    float3 site=unity_ObjectToWorld._m03_m13_m23-_LookFocus.xyz;
    float tag=dot(site,site);
    float outer=smoothstep(3.24,35.,tag);
    float3 bounded=site*(2.18*rsqrt(max(4.76,tag)));
    delta+=outer*(bounded-site);
    float3 plane=normalize(lerp(_ProbeRoad,unity_ObjectToWorld._m01_m11_m21,outer));
    float down=max(.0,-dot(plane,r));
    float h=max(.12,1.25*plane.y+dot(delta,plane)-outer*dot(bounded,plane));
    float ground=smoothstep(.01,.075,down)*(1.-smoothstep(.028,.127,abs(rho*1.25*_ProbeRoad.y-down)));
    float3 roadDir=normalize(r*h+delta*down);
    float3 lateral=delta-r*dot(r,delta);
    float3 radial=normalize(r+lateral*min(.238,rho)*.868);
    return normalize(lerp(radial,roadDir,ground*(1.-.72*outer)));
}
float3 simReflect(float3 world,float3 r,float lod){
    // A local box projection keeps nearby strips and wall lights correctly
    // positioned on the clear coat as the showroom camera moves.
    if(_InStudio>1.5){
        // Intersect the cylindrical curtain wall and the two horizontal planes.
        float b=dot(world.xz,r.xz),a=max(.000001,dot(r.xz,r.xz));
        float wall=(-b+sqrt(max(0.,b*b+a*(159.51-dot(world.xz,world.xz)))))/a;
        float cap=r.y>0.?(7.89-world.y)/max(.00001,r.y):world.y/max(.00001,-r.y);
        // Parallax-correct the suspended lighting plane under the dome.
        float2 onRoof=world.xz+r.xz*min(cap,wall);
        cap-=.329*(1.-smoothstep(4.72,5.49,length(onRoof)))*step(.06,r.y)/max(.06,r.y);
        r=world+r*max(0.,min(wall,cap))-_ProbeOrigin;
    }else if(_InStudio>.5){
        float3 span=float3(10.53,2.51,8.48);
        float3 at=world-float3(-.823,2.51,0);
        float3 ir=1.0/(r+0.00001);
        float3 d=max((span-at)*ir,(-span-at)*ir);
        float t=min(d.x,min(d.y,d.z));
        r=world+r*max(t,0)-_ProbeOrigin;
    }
    return texCUBElod(_Environment,float4(r,lod)).rgb;
}
float2 skyCoord(float3 dir){
    return float2(.5+atan2(dir.z,dir.x)*.15915494+_Climate.w,.5+asin(clamp(dir.y,-1.,1.))*.31830989);
}
float3 airLight(float3 dir){
    float alignment=saturate(dot(dir,_SunDir.xyz));
    float forward=pow(alignment,5.)+.67*pow(alignment,21.);
    // The base of the overcast is darker than the forward-scattering
    // horizon. Use the same elevation response for sky and opaque geometry.
    float dome=1.-_RainAir*smoothstep(.007,.276,dir.y)*(.289+.136*_RainState.x);
    return _Mist.rgb*dome+forward*_SunEnergy.rgb*lerp(.165,.519,_SkyState.w)*(1.-.79*_RainAir);
}
float3 skyColour(float3 dir){
    float3 d=normalize(float3(dir.x,max(.00015,dir.y),dir.z));
    float3 raw=tex2Dlod(_Horizon,float4(skyCoord(d),0,0)).rgb;
    float3 measured=min(raw*_SkyMultiplier.rgb,6.13);
    if(_DualSky>.001){
        float3 rain=tex2Dlod(_CloudyHorizon,float4(skyCoord(d),0,0)).rgb;
        measured=lerp(measured,min(rain*_ShiftSky.rgb,6.13),_DualSky);
    }
    float heavy=_RainState.x;
    float darkness=_RainState.z;
    float3 blocked=lerp(float3(1.,1.,1.),float3(.233,.278,.338),heavy);
    float3 predawn=lerp(1.,float3(.619,.729,1.071),_Celestial.z*(1.-_CloudCover));
    measured*=blocked*predawn;
    // Upward lamp flux is absorbed on the long path near the horizon.
    // Airglow falls with elevation. It is not a lift applied to asphalt.
    float3 midnight=lerp(float3(.00273,.00402,.00745),float3(.00039,.00073,.00163),sqrt(saturate(d.y)));
    midnight+=float3(.00316,.00262,.00264)*_SkyTown*exp2(-d.y*3.86);
    float clouded=dot(measured,float3(.281,.555,.164));
    measured=lerp(measured,midnight*(.639+.334*saturate(clouded))*(1.-heavy*.35),darkness);
    float3 veil=airLight(dir);
    float3 result=measured;
    #ifdef SG_SKY
    float3 air=lerp(airRadiance(d)*blocked*predawn,midnight,darkness);
    float4 clouds=vapour(d);
    float n=saturate(dot(dir,_SunDir.xyz));
    float shape=smoothstep(.001,.103+.151*_RainAir,d.y);
    float3 dry=lerp(air,measured,.25+.19*saturate(_SkyState.x));
    float3 overcast=measured*(.862+.258*d.y);
    float3 base=lerp(dry,overcast,_CloudCover);
    float3 visible=clouds.rgb+base*(1.-saturate(clouds.a));
    visible=lerp(visible,measured,.16*_SkyState.y);
    float diameter=length(dir-_SunDir.xyz);
    float disk=1.-smoothstep(.0037,.00513,diameter);
    float3 solar=_SunEnergy.rgb*(disk*37.+.89*pow(n,270.)+.192*pow(n,34.));
    #ifdef SG_STARS
    float footprint=sqrt(max(dot(ddx(d),ddx(d)),dot(ddy(d),ddy(d))));
    #endif
    if(darkness>.001){
        // The angular diameter is constant with camera focal length. Let
        // foreground vapour attenuate both the limb and the soft aureole.
        float moon=1.-smoothstep(.00406,.00537,diameter);
        float halo=exp2(-diameter*21.)*.132+exp2(-diameter*81.)*.265;
        float3 lunar=float3(.748,.847,1.)*(moon*4.83+halo*.489+.024*exp2(-diameter*5.6));
        // Lunar disc and stars are behind the same moving water column.
        #ifdef SG_STARS
        [branch]if(d.y>.025&&_EnvPass<.5&&_ReflectPass<.5&&_CloudCover<.988&&darkness>.48)
            lunar+=starLight(d,footprint,_SkyTown)*smoothstep(.48,.998,darkness)*(1.-saturate(.338*halo+moon));
        #endif
        solar=lerp(solar,lunar*(1.-_CloudCover),darkness);
    }
    result=visible+solar*(1.-clouds.a)*(1.-_SkyState.y);
    result=lerp(veil,result,shape);
    #else
    result=lerp(veil,measured,smoothstep(.001,.127+.127*_RainAir,d.y));
    #endif
    // Bright scattered skylight should leave room for the actual sun.
    float domeGain=1.-(1.-darkness)*(.184+.098*_SkyState.w)*(1.-.47*_RainAir);
    result*=lerp(domeGain,1.,smoothstep(.992,.999,dot(dir,_SunDir.xyz)));
    return min(result,(_EnvPass>.5)?float3(38.,34.,29.):float3(110.,86.,62.));
}
float3 bounce(float3 n){
    if(_InStudio>.5)return lerp(_BounceEnergy.rgb,_SkyEnergy.rgb,saturate(.5+.5*n.y));
    return diffuseSky(n);
}
float mistDensity(float distance){
    return 1-exp2(-max(0,distance-3.)*_Mist.w);
}
// One optical path per eye. The scenery, painted cars and the outside
// range shell share this calculation. A rear view or planar reflection
// evaluates its own ray from its actual camera, never the previous frame.
float3 airThrough(float3 dir,float distance){
    float h=clamp(.00154*dir.y*distance,-.39,1.35);
    float profile=1.-.462*h+.118*h*h;
    profile=lerp(profile,1.-.14*h,_RainAir);
    float range=max(0.,distance-3.);
    range=(range-min(range,_LensPath.x)*_LensPath.y)*profile;
    float3 extinction=lerp(float3(.881,.994,1.191),float3(.987,.999,1.019),_RainAir);
    return exp2(-range*_Mist.w*extinction);
}
float3 fogged(float3 col,float3 v,float distance){
    if(_InStudio>.5)return col;
    return lerp(airLight(-v),col,airThrough(-v,distance));
}
float3 curveF(float3 f0,float nv){
    return f0+(1-f0)*pow(1-saturate(nv),5.);
}
// GGX / height-correlated Smith visibility. Direct-light colours refer
// to incident irradiance divided by pi. Disk width is folded into alpha.
float3 sunLobe(float3 f0,float rough,float nv,float nl,float nh,float vh){
    float a=max(.0021,rough*rough);
    float a2=a*a+.000009;
    float d=1.+(a2-1.)*nh*nh;
    float Gv=nl*sqrt(nv*nv*(1.-a2)+a2);
    float Gl=nv*sqrt(nl*nl*(1.-a2)+a2);
    float numer=.5*a2*nl;
    // A broad night fill keeps silhouettes visible. Only a small
    // fraction of it arrives from the solid angle of the lunar disc.
    float pointEnergy=lerp(1.,.018+.251*smoothstep(.16,.69,rough),_RainState.z);
    return pointEnergy*min(32.,curveF(f0,vh)*numer/max(.00000012,d*d*(Gv+Gl)));
}
float ggx(float nh,float rough){
    float a=max(.0015,rough*rough);
    float b=nh*nh*(a-1)+1;
    return min(38.,a/(3.14159*b*b+.000011));
}
float3 screenMirror(float4 sp,float2 offset,float lod){
    float2 uv=sp.xy/sp.w;
    if(_ReflectPass>.5||_EnvPass>.5)return 0;
    return tex2Dlod(_FloorMirror,float4(uv+offset,0,lod)).rgb;
}
#endif
