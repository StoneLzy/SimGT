// Axle-local coordinates keep the mould and the two opposed compound
// markings attached through camber, steering, spin and wheel changes.
float4 _TyreFit, _TreadType, _TyreInk;
float treadCut(float d,float width,float aa){
    return 1.-smoothstep(width-aa,width+aa,d);
}
float3 tyreMould(float3 p, float dis, inout float3 N) {
    float family=_TreadType.x;
    float fade=1.-smoothstep(4.8,13.,dis);
    float radial=length(p.yz)/max(.01,_TyreFit.x);
    float ax=(p.x-_TyreFit.z)/max(.01,_TyreFit.y);
    float a=abs(ax);
    float phi=atan2(p.z,p.y)*.1591549431;
    float band=smoothstep(.942,.992,radial)*(1.-smoothstep(.85,1.,a));
    float channel=0.;
    float3 outward=normalize(mul((float3x3)unity_ObjectToWorld,float3(0.,p.yz)));
    if(family!=2.){
        float rain=family==3.?1.:0.;
        float width=.017+.026*_TreadType.y;
        float ribs=family==0.?min(abs(a-.195),abs(a-.58)):
            family==1.?min(a,abs(a-.506)):
            family==3.?min(abs(a-.295),abs(a-.69)+.012):abs(a-.27);
        float pitch=family==0.?68.:family==1.?46.:family==3.?36.:54.;
        float phase=pitch*phi+(family==3.?-1.32*a*a-.36*a:-a*.407+.23*step(0.,ax));
        float transition=max(.004,fwidth(ax)*.56);
        float crossWidth=max(.016,min(.5,fwidth(phase)*.55));
        float cuts=treadCut(ribs,width,transition);
        float slit=abs(frac(phase)-.5);
        float blocks=treadCut(slit,.055+rain*(.081-.043*_TreadType.z),crossWidth);
        float shoulder=family==3.?smoothstep(.035,.11,a):smoothstep(.41,.56,a);
        float centre=family==0.?.6*treadCut(abs(frac(phase*1.5+.5*ax)-.5),.048,crossWidth*1.5):0.;
        channel=max(cuts,max(blocks*shoulder,centre))*band*fade;
        // Convert the screen gradient to the surface frame, with a bounded
        // bevel even at silhouettes. This perturbs the highlight as well as AO.
        float3 w=mul((float3x3)unity_ObjectToWorld,p);
        float3 dx=ddx(w),dy=ddy(w);
        float3 u=cross(dy,N),v=cross(N,dx);
        float det=dot(dx,u);
        float3 slope=ddx(channel)*u+ddy(channel)*v;
        N=normalize(N+sign(det)*slope*(.0017/max(abs(det),.0039*length(slope)+1e-9)));
    }else{
        N=normalize(lerp(N,outward,.78*band*fade));
    }
    float wall=smoothstep(.72,.95,a)*(1.-smoothstep(.939,.987,radial))*fade;
    float angle=phi*_TyreFit.w;
    float along=frac(.5-2.*angle)-.5;
    float2 uv=float2(.5+along*4.67,.5+(radial-.898)*9.8);
    float ink=tex2Dgrad(_FinishMap,saturate(uv),ddx(uv),ddy(uv)).r;
    float dash=treadCut(abs(radial-.931),.0065,max(.002,.61*fwidth(radial)))*
        smoothstep(.106,.134,abs(along))*(1.-smoothstep(.306,.319,abs(along)));
    float intensity=family<2.?.44:.91;
    return float3(channel,wall*ink*intensity,wall*dash*intensity);
}
