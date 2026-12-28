Shader "SimGT/Water plume"
{
    SubShader {
        Tags{"Queue"="Transparent+77" "RenderType"="Transparent" "DisableBatching"="True"}
        Cull Off ZWrite Off ZTest Always Blend One OneMinusSrcAlpha
        Pass {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local __ SG_LAYERED_WAKE
            #pragma multi_compile_local __ SG_TILED_WAKE
            #include "SimLight.cginc"
            #define SG_SUSPENSION 1
            #include "Beams.cginc"
            #include "Fixtures.cginc"
            #include "RainSampling.cginc"
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            sampler3D _Vortex;
            float _WakeLighting;
            float4 _WakePixel;
            int _Samples;
            struct Section {
                float4 window,origin,delta,cutA,cutB,wheel,passage,bank;
            };
            #if defined(SG_TILED_WAKE)
            StructuredBuffer<Section> _WakeSections;
            StructuredBuffer<uint2> _WakeCells;
            float4 _WakeBins;
            struct v2f { float4 pos:SV_POSITION; };
            v2f vert(float4 p:POSITION){
                v2f o;
                o.pos=float4(p.xy,.5,1.);
                return o;
            }
            #else
            struct app {
                float4 vertex:POSITION;
                float4 origin:TEXCOORD0;
                float4 delta:TEXCOORD1;
                float4 cutA:TEXCOORD2;
                float4 cutB:TEXCOORD3;
                float4 wheel:TEXCOORD4;
                float4 passage:TEXCOORD5;
                float4 bank:TEXCOORD6;
                float4 window:TEXCOORD7;
            };
            struct v2f {
                float4 pos:SV_POSITION;
                nointerpolation float4 window:TEXCOORD0;
                nointerpolation float4 origin:TEXCOORD2;
                nointerpolation float4 delta:TEXCOORD3;
                nointerpolation float4 cutA:TEXCOORD4;
                nointerpolation float4 cutB:TEXCOORD5;
                nointerpolation float4 wheel:TEXCOORD6;
                nointerpolation float4 passage:TEXCOORD7;
                nointerpolation float4 bank:TEXCOORD8;
            };
            v2f vert(app v){
                v2f o;
                // Fit the projection inside the viewport before generating
                // the proxy. Reflect towards the roomier side. Only axes
                // that cannot fit need a canonical full-span triangle.
                float2 a=mul(UNITY_MATRIX_P,float4(v.window.xy,-1.,1.)).xy;
                float2 b=mul(UNITY_MATRIX_P,float4(v.window.zw,-1.,1.)).xy;
                float2 lo=clamp(min(a,b),-1.,1.),hi=clamp(max(a,b),-1.,1.);
                o.window=float4(lo,hi);
                float2 side=1.-2.*step(0.,lo+hi);
                float2 anchor=min(lo*side,hi*side);
                float2 end=anchor+2.*(hi-lo);
                float2 wide=step(1.,end);
                float2 xy=lerp(lerp(anchor,-1.,wide),lerp(end,3.,wide),v.vertex.xy);
                o.pos=float4(xy*side,.5,1.);
                o.origin=v.origin;o.delta=v.delta;
                o.cutA=v.cutA;o.cutB=v.cutB;o.wheel=v.wheel;
                o.passage=v.passage;o.bank=v.bank;
                return o;
            }
            #endif
            float2 limit(float2 t,float a,float b){
                float hit=-a/(abs(b)<.00001?(b<0?-.00001:.00001):b);
                return b>0?float2(max(t.x,hit),t.y):float2(t.x,min(t.y,hit));
            }
            struct AirColumn {
                half4 colour:SV_Target0;
                #ifdef SG_LAYERED_WAKE
                half4 moments:SV_Target1;
                #endif
            };
            AirColumn integrate(Section i,float3 d,float limitZ,float2 pixel){
                AirColumn empty=(AirColumn)0;
                float3 eye=_WorldSpaceCameraPos;
                float2 span=float2(.046,limitZ);
                float3 back=i.delta.xyz;
                float3 across=normalize(float3(back.z,0,-back.x));
                float3 lateral=across*i.bank.x+cross(back,across)*i.bank.y;
                float3 above=cross(back,lateral);
                float3 p=eye-i.origin.xyz;
                float3 a=i.cutA.xyz,b=i.cutB.xyz;
                float L=i.origin.w;
                span=limit(span,dot(p,a),dot(d,a));
                span=limit(span,dot(L*back-p,b),-dot(d,b));
                float3 h=float3(dot(p,lateral),dot(p,above),dot(p,back));
                float3 dir=float3(dot(d,lateral),dot(d,above),dot(d,back));
                float t1=i.cutB.w;
                float scale=i.delta.w;
                float2 radius=float2(i.wheel.x+.266+4.36*t1*scale,.249+5.34*t1*scale);
                float twist=max(abs(i.bank.z),abs(i.bank.w));
                float pad=radius.x*twist;
                radius+=radius.yx*twist;
                float2 inv=rcp(dir.xy+float2(.0000001,.0000001));
                float2 left=(float2(-radius.x,-pad)-h.xy)*inv;
                float2 right=(radius-h.xy)*inv;
                float2 nearD=min(left,right),farD=max(left,right);
                span=float2(max(span.x,max(nearD.x,nearD.y)),min(span.y,min(farD.x,farD.y)));
                // Clip rays above the expanding fan before any noise lookups.
                // The cone includes the turbulence envelope. Its origin
                // and slope are constant for each recorded section.
                float growth=(t1-i.cutA.w)*scale/L;
                float onset=i.cutA.w*scale;
                float rise=5.34*growth;
                span=limit(span,.249+pad+5.34*onset+rise*h.z-h.y,rise*dir.z-dir.y);
                float dist=span.y-span.x;
                // Reject before taking reciprocal mass or converting the span
                // to an integer sample count. Zero is neutral for both MRTs.
                if(!(dist>.001&&dist<123.&&span.x<174.))return empty;
                // Approximate the bow wave around a following car. Clear
                // the body and let some mist spill into the two shear layers.
                float split=1.;
                if(dot(i.passage.zw,i.passage.zw)>.1){
                    float3 mid=eye+.5*(span.x+span.y)*d;
                    float2 shift=mid.xz-i.passage.xy;
                    float fore=dot(shift,i.passage.zw);
                    float side=abs(dot(shift,float2(-i.passage.w,i.passage.z)));
                    float wake=saturate(-.18*fore);
                    float edge=side/(.938+.487*wake);
                    float reach=smoothstep(-8.6,-2.57,fore)*(1.-smoothstep(1.75,3.63,fore));
                    float emptied=1.-smoothstep(.54,1.42,edge);
                    float spill=smoothstep(.93,1.32,edge)*(1.-smoothstep(1.32,1.92,edge));
                    split+=reach*(.276*spill-.931*emptied);
                }
                // Twin wheel fans open into a lower-contrast, lifted wake.
                // Erosion is world-anchored so the ribbon can turn or stop
                // without resetting the noise when a new section is emitted.
                float3 sky=_SkyEnergy.rgb;
                float intensity=i.wheel.y;
                float depth=0.,height=0.,light=0.,pathMoment=0.;
                #ifdef SG_LAYERED_WAKE
                float focus=min(150.,length(_LookFocus-eye));
                float squareMoment=0.,nearMass=0.;
                float frontLimit=max(2.,.79*focus);
                #endif
                float variety=frac(52.9823*frac(dot(pixel,float2(.06711056,.00583715))));
                // A ray through the far wake can cross many cells of the
                // turbulence field per step. Filter those high frequencies
                // before integrating. Keep full detail next to the tyres.
                int steps=min(_LensGrade>1.5?5:3,2+(int)(dist*1.61));
                if(_LensGrade>2.5)steps=min(_Samples,3+(int)(dist*3.37));
                // Instrumented comparisons with the former six-point
                // integrator and a much denser reference at the same time.
                if(_Samples<0)steps=min(-_Samples,2+(int)(dist*1.61));
                if(_Samples>40)steps=clamp(6+(int)(dist*13.),6,56);
                float inc=dist/steps;
                float level=_Samples<0||_Samples>40||inc<.271?0.:1.;
                float seed=.396+.208*variety;
                float t0=i.cutA.w;
                [loop] for(int j=0;j<steps;j++){
                    float t=span.x+(j+seed)*inc;
                    float3 r=h+dir*t;
                    float u=saturate(r.z/L);
                    float age=lerp(t0,t1,u);
                    float slope=lerp(i.bank.z,i.bank.w,u);
                    r.xy=(r.xy+float2(r.y,-r.x)*slope)*rsqrt(1.+slope*slope);
                    float3 xyz=eye+t*d;
                    float3 drift=float3(.61,1.34,-.287)*age;
                    float3 coord=(xyz-drift)*float3(.323,.364,.316);
                    coord+=float3(.124,-.167,.083)*_RaceClock;
                    float4 n=tex3Dlod(_Vortex,float4(coord,level));
                    float A=age*scale;
                    float side=abs(r.x+(n.g-.5)*(.12+.981*A));
                    float dx=side-(i.wheel.x+A*1.37);
                    float y=r.y-(.026+.149*A)+(n.r-.5)*(.044+.706*A);
                    float soft=.093+1.688*A;
                    float fan=.058+1.14*A;
                    float centre=.029+1.14*A;
                    float2 xy=float2(dx/soft,(y-centre)/fan);
                    float pairs=exp2(-1.59*dot(xy,xy));
                    float2 mid=float2(side/(.46+1.75*A),(y-.804*A)/(.104+1.076*A));
                    float wake=exp2(-1.33*dot(mid,mid))*smoothstep(.032,.31,A);
                    float erosion=saturate((n.r+.72*n.a+.37*n.b)*1.14-.65);
                    // Fresh water forms a fine sheet at the tyre. Large,
                    // smoke-like turbulent eddies appear only in older mist.
                    float hetero=.436+.956*erosion+.452*n.b;
                    hetero*=.846+.543*n.g*n.g;
                    hetero=lerp(1.,hetero,smoothstep(.012,.263,A));
                    float dispersion=exp2(-age*3.836)*(1.-smoothstep(.765,1.32,age));
                    float jets=pairs*(.183+exp2(-age*10.84)*1.096);
                    float mist=jets+(.103+.091*_RainState.x)*wake;
                    // Let spray reach both contact patches without adding a
                    // brighter strip. The 24 mm core and 112 mm shoulder have
                    // the same 19 mm integrated loss as the old 1–37 mm ramp.
                    float skin=smoothstep(0.,.024,r.y)*(.875+.125*smoothstep(.024,.112,r.y));
                    float fade=skin*smoothstep(1.18,2.74,t);
                    float density=mist*dispersion*hetero*fade*(1.+.873*i.wheel.w*clamp(r.x*2.,-1.,1.));
                    depth+=density;
                    pathMoment+=t*density;
                    #ifdef SG_LAYERED_WAKE
                    float offset=clamp(t-focus,-175.,175.);
                    squareMoment+=offset*offset*density;
                    // Keep a conservative lower bound on the front part of a
                    // mixed near/far plume. Accept only complete ray steps.
                    nearMass+=density*step(span.x+(j+1.)*inc,frontLimit);
                    #endif
                    height+=density*saturate(r.y*.893);
                    light+=density*pairs*exp2(-age*17.47);
                }
                if(!(depth>=1.e-6&&depth<512.))return empty;
                float inverseMass=rcp(max(depth,1.e-6));
                float elevation=saturate(height*inverseMass);
                // Scatter once at the optical centre of mass, rather than
                // at the centre of the bounding frustum. A following car's
                // bumper can cut off most of a visible segment.
                float path=clamp(pathMoment*inverseMass,span.x,span.y);
                float3 at=eye+path*d;
                float mu=saturate(dot(d,_SunDir.xyz));
                float3 up=float3(0.,1.,0.);
                float optical=depth*inc*intensity*(1.-smoothstep(105.,174.,span.x));
                float washed=saturate(_RainState.x);
                optical*=split*(.91+.695*washed);
                float3 scatter=sky*(.256+.392*elevation);
                float3 direct=_SunEnergy.rgb*(.086+.281*pow(mu,6.));
                if(_WakeLighting>.5){
                    // The same local visibility as the pavement. A daytime
                    // patch under a stand should not turn into a white cloud.
                    OutdoorLight shelter=exterior(at,up,path,1.,1.);
                    scatter*=lerp(1.,shelter.indirect,.883);
                    direct*=shelter.shade;
                    // A tyre sheet is opaque in the long direction. Estimate the
                    // incoming column up to the centre of mass, bounding it by
                    // the width of a fan so the result stays view-stable.
                    float incidentDepth=depth*intensity/steps;
                    float transmittance=exp2(-incidentDepth*(1.827-.913*elevation));
                    float3 emitted=dropFlux(at)*(.043+.078*elevation)*transmittance;
                    if(_LightCount>.5&&_LensGrade>1.5){
                        BeamSample head=gatherLamps(at,up,-d,0.,path,0.,up);
                        emitted+=head.diffuse*transmittance*transmittance;
                    }
                    // Air and the wheel wake sample the same incident
                    // radiance. Add only the difference between the spray
                    // and an equally long column of undisturbed droplets.
                    float3 front=cellRadiance(UnityWorldToClipPos(at));
                    float3 scattered=front*(.57+.316*elevation)*transmittance;
                    scatter+=scattered/(1.+max(scattered.r,max(scattered.g,scattered.b))*6.61);
                    // Geometric centres do not always intersect the narrow
                    // reversing and stop lamps. Include the nearest fan in
                    // the brake pulse before the plume is fully atomised.
                    emitted+=float3(.078,.002,.001)*i.wheel.z*light*inverseMass;
                    float peak=max(emitted.r,max(emitted.g,emitted.b));
                    scatter+=emitted/(1.+peak*(3.41+6.073*_RainState.z));
                }
                float3 colour=fogged(scatter+direct,-d,path);
                // Reject invalid radiance before either value can propagate
                // through the linear HDR glare pyramid. Integer bit tests
                // remain defined with floating-point fast maths enabled.
                if(any((asuint(float4(colour,optical))&0x7fffffffu)>=0x7f800000u))return empty;
                float opacity=saturate(1.-exp2(-optical));
                AirColumn layer;
                layer.colour=half4(clamp(colour,0.,64.)*opacity,opacity);
                #ifdef SG_LAYERED_WAKE
                // The integrator already has the optical centre. Carry its
                // second moment too, including the width of a single step.
                // Both targets carry an explicit identical alpha. Keep
                // the largest moment below half the FP16 range.
                float second=squareMoment*inverseMass+inc*inc/12.;
                if(any((asuint(float2(path,second))&0x7fffffffu)>=0x7f800000u))return empty;
                float2 stats=float2(clamp(path-focus,-175.,175.),clamp(second,0.,32000.));
                layer.moments=half4(stats*opacity,opacity*saturate(nearMass*inverseMass),opacity);
                #endif
                return layer;
            }
            AirColumn frag(v2f i){
                AirColumn result=(AirColumn)0;
                // Build each ray at its actual pixel centre. Even at long
                // focal lengths no interpolation plane determines its angle.
                float2 st=i.pos.xy*_WakePixel.xy;
                float2 ndc=st*2.-1.;
                #if UNITY_UV_STARTS_AT_TOP
                    ndc.y=-ndc.y;
                #endif
                float2 view=(ndc+UNITY_MATRIX_P._m02_m12)/UNITY_MATRIX_P._m00_m11;
                float3 d=mul(float3(view,-1.),(float3x3)UNITY_MATRIX_V);
                float exitZ=512.;
                #if defined(SG_TILED_WAKE)
                    float2 cell=floor(view*_WakeBins.xy+.5*_WakeBins.zw);
                    uint2 slot=(uint2)clamp(cell,0.,_WakeBins.zw-1.);
                    uint2 active=_WakeCells[slot.x+slot.y*(uint)_WakeBins.z];
                    if((active.x|active.y)==0u)return result;
                #else
                    if(any(ndc<i.window.xy)||any(ndc>i.window.zw))return result;
                #endif
                float len=max(length(d),.001);
                float opaque=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture,float4(st,0.,0.)));
                float farZ=min(exitZ,opaque)*len;
                d/=len;
                #if defined(SG_TILED_WAKE)
                    // Bins contain bit sets, not truncated per-tile lists.
                    // Preserve submission order and integrate each section
                    // exactly once, including partially covered border tiles.
                    float4 sum=0.;
                    #if defined(SG_LAYERED_WAKE)
                        float4 moments=0.;
                    #endif
                    [loop]while((active.x|active.y)!=0u){
                        bool high=active.x==0u;
                        uint bits=high?active.y:active.x;
                        uint index=(high?32u:0u)+(uint)firstbitlow(bits);
                        bits&=bits-1u;
                        if(high)active.y=bits;else active.x=bits;
                        Section part=_WakeSections[index];
                        if(any(view<part.window.xy)||any(view>part.window.zw))continue;
                        AirColumn src=integrate(part,d,farZ,i.pos.xy);
                        float through=1.-src.colour.a;
                        sum=src.colour+sum*through;
                        #if defined(SG_LAYERED_WAKE)
                            moments=src.moments+moments*through;
                        #endif
                    }
                    result.colour=half4(sum);
                    #if defined(SG_LAYERED_WAKE)
                        result.moments=half4(moments);
                    #endif
                    return result;
                #else
                    Section part;
                    part.window=i.window;part.origin=i.origin;part.delta=i.delta;
                    part.cutA=i.cutA;part.cutB=i.cutB;part.wheel=i.wheel;
                    part.passage=i.passage;part.bank=i.bank;
                    return integrate(part,d,farZ,i.pos.xy);
                #endif
            }
            ENDCG
        }
    }
}
