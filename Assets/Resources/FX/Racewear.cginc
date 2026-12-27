// The Blender racing textiles use lime for piping, blue-grey for
// Nomex and dark rubber for zips, vents and the visor gasket.
// These per-renderer values default to zero on stock vehicles and crew.
float4 _Uniform, _WearBase, _WearTrim, _WearAccent;
float3 racewear(float3 v,float3 p,float3 c){
    if(_Uniform.x==2.)return _WearBase.rgb;
    bool piping=v.g>.62&&v.r>.46&&v.b<.48;
    if(piping)return _WearAccent.xyz;
    if(_Uniform.x==1.){
        if(v.b<.44)return c;
        float3 base=_WearBase.rgb;
        float3 ink=_WearAccent.rgb;
        float3 edge=_WearTrim.rgb;
        float a=abs(p.x);
        float t=atan2(p.x,p.z+.009);
        float d=.2;
        if(_Uniform.y==1.) d=abs(a-.034)-.015;
        if(_Uniform.y==2.) d=abs(p.y+.057*sin(2.*t+1.36)-.02)-.024;
        if(_Uniform.y==3.) d=abs(p.y+.117*abs(abs(t)-1.55)-.061)-.027;
        if(_Uniform.y==4.){
            float chess=fmod(floor((t+3.141593)*5.093)+floor((p.y+.244)*35.),2.);
            if(abs(p.y-.055)<.074)base=lerp(base,ink,chess);
        }
        if(_Uniform.y==5.)d=abs(p.y+.023*p.z-.083)-.019;
        float w=max(.00034,fwidth(d));
        base=lerp(base,ink,1.-smoothstep(-w,w,d));
        base=lerp(base,edge,1.-smoothstep(.0016-w,.0016+w,abs(d-.0065)));
        // A contrasting roundel on the rear of the helmet stays clear
        // of the visor pivots and is visible from both chase and pit views.
        float2 badge=float2(p.x,p.y-.009);
        if(p.z<-.084&&dot(badge,badge)<.0043){
            float r=length(badge);
            float2 uv=float2(badge.x/.036+1.,.5+badge.y/.057);
            float left=floor(_Uniform.z*.1);
            float dig=uv.x<1.?left:_Uniform.z-left*10.;
            float mark=tex2Dgrad(_Numbers,float2((dig+frac(uv.x))*.1,uv.y),ddx(uv)*float2(.1,1),ddy(uv)*float2(.1,1)).a;
            mark*=rangeMask(uv.x,0.,2.)*rangeMask(uv.y,0.,1.);
            float3 card=lerp(float3(.896,.889,.868),float3(.011,.015,.021),mark);
            base=lerp(base,ink,1.-smoothstep(.052,.053,r));
            base=lerp(base,card,1.-smoothstep(.049,.05,r));
        }
        return base;
    }
    if(_Uniform.x==3.)return c;
    if(v.r>.67&&v.g>.68&&v.b>.65)return _WearTrim.xyz;
    if(v.b>.168&&v.b>v.r*1.19&&v.r<.29)
        return _WearBase.xyz*clamp(v.g/.183,.56,1.37);
    return c;
}
