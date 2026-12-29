Shader "SimGT/Clouds"
{
    SubShader
    {
        Cull Off ZTest Always ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert_img
            #pragma fragment render
            #include "UnityCG.cginc"

            #include "CloudDensity.cginc"
            sampler2D _LuminousEarth;
            float4 _RainState,_CloudReturn;
            float _SkyTown;
            float3 urbanFlux(float2 at,float height){
                float2 uv=at/25088.+.5;
                float outside=saturate((.506-max(abs(uv.x-.5),abs(uv.y-.5)))*12.);
                float4 power=tex2Dlod(_LuminousEarth,float4(uv,0.,0.));
                float4 q=power*power;
                float2 field=lerp(q.xy*1.92,q.zw,saturate((height-1100.)/2200.));
                float3 bank=field.x*float3(.82,.931,1.07)+field.y*float3(1.473,.765,.318);
                float3 local=bank*(outside*.0141);
                float3 remote=float3(.00847,.00667,.00547)*_SkyTown;
                return local+remote;
            }
            float transmission(float3 p,float h,float depth){
                // Increasing intervals along the solar ray. Short intervals
                // retain a crisp silver edge on the illuminated cloud.
                float optical=0.,cap;
                float stepLength=64.;
                float3 dir=_SunDir.xyz;
                [unroll]for(int k=0;k<4;k++){
                    p+=dir*stepLength;
                    h+=dir.y*stepLength/depth;
                    optical+=density(p,h,false,cap)*stepLength;
                    stepLength*=2.11;
                }
                float t=optical*(.0124+_SkyState.y*.006);
                return .77*exp2(-t)+.23*exp2(-t*.259);
            }
            half4 render(v2f_img i):SV_Target{
                float2 uv=float2(i.uv.x,i.uv.y*_Slice.y+_Slice.x);
                float2 grain=i.pos.xy;
                // In the vertical sweep, recover the original strip's
                // pixel, UV precision and stochastic integration phase.
                // For a full refresh the original full-frame UVs apply.
                float direction=ddy(i.uv.y);
                [branch]if(_Slice.w>0.){
                    float height=_Slice.w/_Slice.y;
                    float width=height*4.;
                    float row=floor(grain.y/_Slice.w);
                    grain.y-=row*_Slice.w;
                    grain.x+=width*_Slice.x;
                    float localY=grain.y/_Slice.w;
                    if(direction<0.){
                        localY=1.-localY;
                        row=1./_Slice.y-1.-row;
                    }
                    half2 local=half2(grain.x/width,localY);
                    uv=float2(local.x,(row+local.y)*_Slice.y);
                }
                float phi=6.283185*(uv.x-.5);
                float alt=1.5707963*uv.y*uv.y;
                float3 dir=float3(cos(alt)*cos(phi),sin(alt),cos(alt)*sin(phi));
                float mu=dot(dir,_SunDir.xyz);
                float cloudBase=_Drift.z,depth=_Drift.w;
                float up=sunElevation(dir);
                float a=cloudBase/up;
                float fade=horizonFade(dir);
                float3 org=float3(_Origin.x,0,_Origin.y);
                float3 view=float3(dir.x,up,dir.z);
                // Shallow paths cross more cells than a vertical one. Adaptive
                // stratification prevents layers of samples appearing as rings.
                float steps=floor(_Slice.z*clamp(.72/up,1.,2.61)+.5);
                float dt=depth/(steps*up);
                float glow=.742+.146/pow(max(.043,1.77-1.704*mu),1.38);
                float cloudy=_SkyState.x;
                float dim=_SkyState.y;
                float3 light=_SunEnergy.rgb*(.763+.36*_SkyState.w);
                float3 fill=_SkyEnergy.rgb;
                float3 c=0.;
                float tr=1.;
                float h=0.;
                float dark=_RainState.z;
                float3 reflected=0.;
                float3 moon=float3(.0101,.0148,.0251);
                if(dark>.001){
                    // The small angular horizon uses a long optical path.
                    // Sample two incident footprints along the ray. The
                    // cloud and the wind move independently of the town.
                    float2 ground=org.xz-_Drift.xy;
                    float2 incline=dir.xz/up;
                    float low=cloudBase+depth*.178,high=cloudBase+depth*.489;
                    float3 upward=urbanFlux(ground+incline*low,low);
                    reflected=lerp(upward,urbanFlux(ground+incline*high,high),.34);
                    // A lower rain ceiling catches a larger solid angle of
                    // the city. Keep the visible pattern anchored to ground
                    // lights rather than scrolling it with the cloud texture.
                    reflected*=_CloudReturn.rgb;
                    reflected+=float3(.0024,.0032,.00564)*(.491+.509*up);
                }
                if(fade<.0001)return 0.;
                float seed=frac(52.9823*frac(dot(grain,float2(.06711056,.00583715))));
                float phase=.09+.82*seed;
                [loop]for(int k=0;k<steps;k++){
                    h=(k+phase)/steps;
                    float3 p=org+view*(a+depth*h/up);
                    float cap;
                    float f=density(p,h,true,cap);
                    if(f<.004)continue;
                    float direct=transmission(p,h,depth);
                    float3 sun=light*(direct*glow*(.36+.64*cap)+.052)*(.795-.51*dim);
                    float3 env=fill*lerp(float3(.354,.386,.434),float3(1.56,1.53,1.46),cap);
                    float3 scatter=(sun+env)*(1.-.273*dim);
                    if(dark>.001){
                        // Direct moonlight illuminates the crest. Earthshine
                        // and the shorter diffuse path illuminate the base.
                        float rim=direct*(.241+.759*cap)*(.46+.84*glow);
                        float powder=1.-.63*exp2(-f*13.9);
                        float through=exp2(-h*1.65);
                        float3 dusk=moon*(.084+.26*cap+rim)*(1.-.822*dim);
                        dusk+=reflected*through*(.68+.42*powder);
                        float3 nightScatter=dusk*(.796+.24*powder);
                        scatter=lerp(scatter,nightScatter,dark*dark);
                    }
                    float atten=exp2(-min(24.,opticalDepth(f*dt)));
                    c+=scatter*(1.-atten)*tr;
                    tr*=atten;
                    if(tr<.009)break;
                }
                return half4(c*fade,(1.-tr)*fade);
            }
            ENDCG
        }
        // Parallel solar rays. World positions are first projected onto
        // a common plane along the light vector. Altitude is therefore
        // accounted for on both the bank of an oval and a vertical facade.
        Pass
        {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert_img
            #pragma fragment cloudDepth
            #pragma multi_compile_local __ SG_FINE
            #include "UnityCG.cginc"
            #include "CloudDensity.cginc"
            float4 _ShadowFootprint;
            float cloudDepth(v2f_img i):SV_Target{
                float3 d=_SunDir.xyz;
                float up=sunElevation(d);
                float2 ray=d.xz/up;
                float2 start=_ShadowFootprint.xy+(i.uv-.5)*_ShadowFootprint.z+_Drift.xy;
                start+=ray*(_Drift.z-_ShadowFootprint.w);
                #if defined(SG_FINE)
                float samples=32.*clamp(.51/up,1.,3.56);
                #else
                float samples=20.*clamp(.51/up,1.,3.8);
                #endif
                // At sunset a ray can cross tens of kilometres. Shorten
                // the vertical step continuously, without rescaling the
                // entire integration lattice when an extra step is needed.
                float spacing=rcp(samples);
                float dt=_Drift.w*spacing/up;
                float total=0.;
                [loop]for(int k=0;k<(int)ceil(samples);k++){
                    float h=(k+.5)*spacing,cap;
                    if(h>=1.)break;
                    float2 xz=start+ray*(h*_Drift.w);
                    float3 world=float3(xz.x,_Drift.z+h*_Drift.w,xz.y);
                    float f=density(world,h,true,cap);
                    if(f>.004)total+=f;
                }
                return (1.-exp2(-min(24.,opticalDepth(total*dt))))*horizonFade(d);
            }
            ENDCG
        }
    }
}
