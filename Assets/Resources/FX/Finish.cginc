#ifndef SIMGT_FINISH
#define SIMGT_FINISH

sampler2D _FinishMap;
float _Textile;
struct SurfaceRelief {
    float3 tilt;
    float rough,coverage,anisotropy;
};
SurfaceRelief relief(float3 p,float3 n,float frequency,float3 h){
    float3 local=mul((float3x3)unity_WorldToObject,n);
    float3 weight=local*local;
    weight*=weight;
    weight*=weight;
    weight*=rcp(max(.001,dot(weight,float3(1.,1.,1.))));
    float3 v=p*frequency;
    // Project in metres in the rotating object frame. A separate soft
    // normal frame on each axis prevents seams on bent instrument cowls.
    float4 side=tex2D(_FinishMap,v.zy);
    float4 upper=tex2D(_FinishMap,v.xz);
    float4 fore=tex2D(_FinishMap,v.xy);
    float4 s=(side-.5)*weight.x;
    float4 u=(upper-.5)*weight.y;
    float4 f=(fore-.5)*weight.z;
    float3 tangent=float3(f.r+u.r,f.g+s.g,u.g+s.r);
    float3 j=mul((float3x3)unity_ObjectToWorld,tangent);
    SurfaceRelief o;
    o.tilt=j-n*dot(j,n);
    o.rough=s.b+u.b+f.b+.5;
    o.coverage=s.a+u.a+f.a+.5;
    float3 d=mul((float3x3)unity_WorldToObject,h);
    d*=d;
    o.anisotropy=(d.y-d.z)*s.a+(d.z-d.x)*u.a+(d.y-d.x)*f.a;
    return o;
}

float4 _BodyFilm;  // load, integrated airflow, instantaneous wind, incident rainfall
float _DryBodyCheck;
// Shifts in object space, in metres. The short-lived drain layer moves
// independently from beads pinned to the finish. There is no wall clock
// multiplied by an instantaneous velocity or camera-dependent direction.
float wetCoat(float3 local,float3 panel,float3 h,float3 v,float distance,out float3 n){
    n=panel;
    float projected=2.*distance/max(.5,abs(UNITY_MATRIX_P._m11)*_ScreenParams.y);
    float resolve=1.-smoothstep(.00338,.00976,projected);
    float exposure=smoothstep(-.481,.598,panel.y+.102);
    float load=saturate(.938*_BodyFilm.x+.168*_BodyFilm.w);
    float deposition=resolve*load*exposure*(1.-_DryBodyCheck);
    if(deposition<.0007)return 0.;
    float3 objectNormal=mul((float3x3)unity_WorldToObject,panel);
    float speed=_BodyFilm.z;
    float wind=saturate(objectNormal.z+.258)*speed;
    float film=deposition*(.081+.113*speed);
    // ~0.49 m repeat distance. The deposit remains a part of the body,
    // including during a replay seek or a jump to a trackside lens.
    float3 stationary=local*float3(1.,.829,.968);
    stationary.xz+=float2(.109,.226)*local.y;
    SurfaceRelief pinned=relief(stationary,panel,2.059,h);
    float seed=pinned.coverage/max(pinned.rough,.177);
    float age=frac(seed+_RaceClock*.131+_BodyFilm.y*.671);
    float growth=smoothstep(.008,.207,age)*(1.-smoothstep(.78,.999,age));
    float vis=smoothstep(.041,.346,pinned.rough);
    growth=lerp(.774,growth,smoothstep(.25,.89,pinned.rough));
    float bunch=vis*saturate(1.153*pinned.rough)*growth;
    float3 tilt=pinned.tilt*(1.093*growth*vis);
    float moving=0.;
    if(_LensGrade>1.5&&projected<.0061){
        // Two projections preserve a common image of runoff travelling
        // from the bonnet towards the roof and downwards on the doors.
        float runoff=_BodyFilm.y;
        float3 trail=local;
        trail.y+=_RaceClock*.0138;
        trail.z+=runoff*.681;
        trail.y-=runoff*.228*saturate(objectNormal.z);
        trail.x+=.062*local.z+.031*local.y;
        trail*=float3(.922,.669,.442);
        SurfaceRelief mobile=relief(trail,panel,2.269,h);
        float presence=saturate((mobile.coverage-.192)*2.61);
        presence*=smoothstep(.092,.52,mobile.rough);
        presence*=(1.-smoothstep(.00321,.0061,projected))*(.332+.386*speed+.301*wind);
        tilt+=mobile.tilt*(presence*.941);
        moving=mobile.rough*presence;
    }
    // Keep the visible hemisphere when a bead on the silhouette is
    // magnified. Normals here redirect the clear outer reflection only.
    float horizon=smoothstep(.016,.291,dot(panel,v));
    float scatter=lerp(1.,.731,_RainState.z);
    n=normalize(panel+tilt*(deposition*horizon*scatter));
    return saturate(film+deposition*(bunch+moving));
}

#endif
