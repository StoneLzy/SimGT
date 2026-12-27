#ifndef SG_EXPOSURE
#define SG_EXPOSURE
float4 _SunDir,_SunEnergy,_SkyEnergy,_VaultUV;
float3 _LookFocus;
float _LensShelter,_MeterMip;
sampler2D _Vault;
samplerCUBE _Environment;

float3 broadProbe(float3 axis){
    return clamp(texCUBElod(_Environment,float4(axis,7.)).rgb,.0001,3.5);
}
float3 localLight(){
    // The lower hemisphere includes the tarmac. The zenith can contain
    // the sun. Keep it from dominating the reference just below a bridge.
    float3 x=broadProbe(float3(1,0,0))+broadProbe(float3(-1,0,0));
    float3 z=broadProbe(float3(0,0,1))+broadProbe(float3(0,0,-1));
    float3 up=broadProbe(float3(0,1,0));
    float3 ground=broadProbe(float3(0,-1,0));
    return .171*(x+z)+.101*up+.215*ground;
}
float visibilityAbove(){
    float2 uv=(_LookFocus.xz-_VaultUV.xy)*_VaultUV.z;
    float2 edge=saturate(min(uv,1.-uv)*25.);
    float block=tex2Dlod(_Vault,float4(uv,0,2.)).g*_VaultUV.w*edge.x*edge.y;
    return saturate(1.-max(_LensShelter,.92*block));
}
float stepGain(float rate){
    return _MeterTime<0.?1.:1.-exp2(-rate*_MeterTime);
}
float4 adaptEye(float coord){
    float4 data=tex2Dlod(_LightMeter,float4(.5,.5,0,_MeterMip));
    float invWeight=rcp(max(.0001,data.g));
    float logGrey=data.r*invWeight;
    float3 field=localLight();
    float3 daylight=max(.0001,_SkyEnergy.rgb+_SunEnergy.rgb*max(.04,_SunDir.y)*.56);
    float open=visibilityAbove();
    float night=_RainState.z;
    float skyEV=log2(max(.0001,dot(daylight,Y709)));
    float probeEV=log2(max(.0001,dot(field,Y709)));
    float reference=lerp(-2.838,-5.97,night);
    float refSky=lerp(.35,-6.98,night);
    float refWorld=lerp(-1.423,-6.68,night);
    float sceneEV=lerp(probeEV+reference-refWorld,logGrey,smoothstep(.014,.079,data.g));
    float3 climate=lerp(float3(.28,.29,.31),float3(.006,.007,.009),night);
    float2 windowBalance=clamp(data.ba*invWeight,-.26,.26);
    float2 worldBalance=whiteOffset(field,climate.g);
    float2 sunBalance=whiteOffset(daylight,climate.g*2.);
    // Temporal state is two RGBA texels per camera. Read both, updating
    // colour temperature on a slower time scale than pupil response.
    float4 last=tex2Dlod(_MainTex,float4(.25,.5,0,0));
    float4 slow=tex2Dlod(_MainTex,float4(.75,.5,0,0));
    float skyOffset=clamp((refSky-skyEV)*.127,-.19,.34);
    float probeOffset=clamp((refWorld-probeEV)*.139,-.238,.461);
    float baseline=lerp(probeOffset,skyOffset,.60+.19*open);
    float2 limit=float2(.356,.197);
    float2 referenceWB=clamp(lerp(worldBalance,sunBalance,.29*open),-limit,limit)*lerp(.285,.164,night);
    if(_MeterTime<0.){last.a=baseline;slow.rg=referenceWB;}
    float history=lerp(last.a,baseline,stepGain(last.a<baseline?.031:.059));
    float2 wb=lerp(slow.rg,referenceWB,stepGain(.13));
    // Upper and lower limits move only with the slow, omnidirectional
    // reading. This keeps an unlit street dark as the camera swings.
    float fast=(reference-sceneEV)*lerp(.361,.291,night)+probeOffset*.26;
    float tunnel=(1.-open)*(1.-night);
    // The pupil cannot adapt all the way to photopic middle grey on
    // an unlit lap. Retain rapid tunnel recovery on a bright afternoon.
    float ev=history+clamp(fast,-.696,lerp(.557,.275,night)+.537*tunnel);
    float2 tint=adaptToD65(wb+windowBalance*lerp(.258,.175,night));
    if(coord>.5)return float4(wb,sceneEV,probeEV);
    if(_MeterTime>=0.){
        float old=log2(max(.001,last.g));
        float2 oldWB=log2(max(.001,last.rb)/max(.001,last.g));
        float delta=ev-old;
        float speed=delta>0.?2.55:6.79;
        speed*=lerp(.204,1.,smoothstep(.009,.178,abs(delta)));
        ev=old+sign(delta)*min(abs(delta)*stepGain(speed),_MeterTime*(delta>0.?1.33:2.39));
        tint=lerp(oldWB,tint,stepGain(1.183));
    }
    return float4(exp2(ev+float3(tint.x,0.,tint.y)),history);
}
#endif
