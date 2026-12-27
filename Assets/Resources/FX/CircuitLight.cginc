#ifndef SIM_CIRCUIT_TRANSFER
#define SIM_CIRCUIT_TRANSFER
#include "SunCache.cginc"
sampler2D _Vault, _SkyAccess;
float4 _VaultUV, _VaultLevels;
float _CascadeExtent;
// Packed visibility at 0.094, 1.4 and 4.2 metres above the terrain.
// This light field is world-space so the pieces agree at chunk boundaries.
struct OutdoorLight {float shade;float3 indirect;float shelter;float3 probe;float3 service;};
float2 surfaceAddress(float3 p){
    float2 at=(p.xz-_VaultUV.xy)*_VaultUV.z;
    // A second height sample for the road under the Suzuka crossing.
    if(_VaultLevels.z>.5 && p.y<32.64){
        float2 local=p.xz+float2(301.1312,159.1025);
        if(max(abs(local.x),abs(local.y))<38.){
            at=240./4096.+local*(1./2293.76);
        }
    }
    return at;
}
OutdoorLight exterior(float3 p,float3 n,float d,float realtime,float road){
    OutdoorLight x;x.shade=realtime;x.indirect=1.;x.shelter=0.;x.probe=0.;x.service=0.;
    if(_InStudio>.5)return x;
    float2 at=surfaceAddress(p);
    float2 edge=saturate(min(at,1.-at)*25.);
    float weight=edge.x*edge.y*_VaultUV.w;
    float lod=clamp(log2(max(.01,d)*.0043),0.,4.);
    float4 cover=tex2Dlod(_Vault,float4(at,0,lod));
    float4 moment=tex2Dlod(_SkyAccess,float4(at,0,lod));
    float altitude=_VaultLevels.x+_VaultLevels.y*cover.a;
    float y=max(0.,p.y-altitude-.105);
    float block=lerp(cover.x,cover.y,saturate(y*.748));
    block=lerp(block,cover.z,saturate((y-1.34)*.36));
    float nearGround=1.-smoothstep(.42,6.85,y);
    x.probe=float3(at,weight*(1.-smoothstep(2.95,8.41,abs(p.y-altitude))));
    float2 bent=moment.xy-.5;
    // Surfaces turned away from the open side receive less skylight.
    float side=dot(n.xz,bent);
    float facing=(1.-.816*side*nearGround);
    block*=weight*(1.-smoothstep(4.36,12.,y));
    x.shelter=block;
    float scatter=1.-block;
    x.indirect=max(.216,(.143+.857*scatter*scatter)*facing);
    // Weak multiple scattering, warmer off the dry earth in California.
    x.indirect+=lerp(float3(.053,.061,.034),float3(.103,.071,.048),_Climate.z)*block;
    float baked=lerp(moment.b,moment.a,_Climate.y);
    float fade=max(max(_EnvPass,_ReflectPass),smoothstep(.72,.987,d/max(1.,_CascadeExtent)));
    if(_EnvPass>.5||_ReflectPass>.5)fade=max(fade,.75);
    // Sunset transfer was baked for the western sun. Avoid stale shadow
    // silhouettes in the east-facing early sky and under moonlight.
    float longShadow=lerp(lerp(.059,1.,baked),1.,saturate((1.-_Celestial.x)*2.+_RainState.z));
    [branch]if(_SunCoverage.z>.0005){
        // The metric atlas covers upper storeys too, irrespective of
        // the terrain projection or water left after a shower.
        [branch]if(fade>.0001){
            float visible=1.-_SunCoverage.z*solarOcclusion(p,n);
            x.shade=lerp(realtime,visible,fade);
        }
    }else{
        x.shade=lerp(realtime,longShadow,weight*fade*nearGround*saturate(road+.38)*(1.-_Climate.x));
    }
    x.shade*=cloudShade(p);
    return x;
}
#endif
