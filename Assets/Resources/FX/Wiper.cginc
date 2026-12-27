#ifndef SIM_WIPE
#define SIM_WIPE
float4 _Pane,_SplineA,_SplineB,_ArmA,_ArmB,_Throw;
float paneHeight(float2 p){
    float t=p.x*p.x;
    return _SplineA.x+p.y*(_SplineA.y+_SplineA.z*p.y)+t*(_SplineA.w+_SplineB.x*p.y+_SplineB.y*t);
}
float3 localGlass(float3 p){
    float2 q=p.yz-_Pane.xy;
    float2 uv=float2(_SplineB.z*p.x,q.x*_Pane.z-q.y*_Pane.w);
    return float3(uv,q.x*_Pane.w+q.y*_Pane.z-paneHeight(uv));
}
float3 toPane(float3 uvh){
    float h=uvh.z+paneHeight(uvh.xy);
    return float3(uvh.x*_SplineB.z,_Pane.xy+float2(_Pane.z,-_Pane.w)*uvh.y+_Pane.wz*h);
}
// X is the unwrapped motor phase, Y the delay at the last park, Z the
// retained water film, W the gravity/airflow integral, all recorded per car.
float4 _WipeState,_WipeFeed;
float cycle(){return frac(_WipeState.x);}
float3 rotateBlade(float3 p,float passenger){
    float4 anchor=lerp(_ArmA,_ArmB,passenger);
    float2 arc=lerp(_Throw.xy,_Throw.zw,passenger);
    float3 uvh=localGlass(p);
    float2 q=uvh.xy-anchor.xy;
    float travel=.5-.5*cos(6.283185*cycle());
    float delta=(arc.y-arc.x)*travel;
    float cs=cos(delta),sn=sin(delta);
    uvh.xy=anchor.xy+float2(cs*q.x+sn*q.y,cs*q.y-sn*q.x);
    return toPane(uvh);
}
// The same endpoints and cosine stroke drive the two meshes, their shadow
// casters and the two arcs on the curved glass. Seconds since the last blade
// crossing, not a faded sweep angle, governs refilling the wiped patch.
float wiped(float2 uv,float4 arm,float2 limits,out float residue,out float ridge){
    // Open prototypes and individual windscreens with no second arm
    // leave an empty fit slot. Zero travel has no inverse crossing time.
    if(abs(limits.y-limits.x)<.00001||arm.w<=arm.z){residue=0.;ridge=0.;return 1.;}
    float2 v=uv-arm.xy;
    float r=length(v);
    float a=atan2(v.y,-v.x);
    float s=(a-limits.x)/(limits.y-limits.x);
    float t=acos(clamp(1.-2.*s,-1.,1.))*.159154943;
    float phase=cycle();
    float period=rcp(max(.8,_WipeFeed.x));
    float lapse=min(frac(phase-t+1.),frac(phase+t))*period;
    if(phase<t||phase<.00001)lapse+=_WipeState.y;
    float border=min(min(r-arm.z,arm.w-r),min(s,1.-s));
    float swing=smoothstep(.001,.025,_WipeState.x);
    float mask=smoothstep(-.003,.002,border)*swing*step(t,_WipeState.x);
    float travel=.5-.5*cos(6.283185*phase);
    float lead=(s-travel)*r*abs(limits.y-limits.x)*(phase<.5?1.:-1.);
    float flick=sin(431.*r)+.63*sin(771.*r);
    float bead=abs(lead-.0082-.00094*flick);
    float moving=saturate(8.*min(travel,1.-travel));
    ridge=(1.-smoothstep(.0006,.0044,bead))*moving*mask*(.7+.127*flick);
    // Steepness is bounded to keep the film from turning into a white fan.
    float grooves=.41+.19*cos(1137.*r)+.14*cos(847.*r)+.084*sin(477.*r);
    residue=mask*grooves*exp2(-lapse*13.);
    residue+=.197*(1.-smoothstep(.0006,.0043,abs(border)))*swing;
    return lerp(1.,saturate(lapse*(.79+.61*saturate(_WipeFeed.y*.625))),mask);
}
#endif
