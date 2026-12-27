Shader "SimGT/Water plume"
{
    SubShader {
        Tags{"Queue"="Transparent+77" "RenderType"="Transparent" "DisableBatching"="True"}
        // One fragment on exit. The camera may be within the trailing plume.
        Cull Front ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "SimLight.cginc"
            #define SG_SUSPENSION 1
            #include "Beams.cginc"
            #include "Fixtures.cginc"
            #include "RainSampling.cginc"
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            sampler3D _Vortex;
            float _WakeLighting;
            int _Samples;
            struct app {
                float4 vertex:POSITION;
                float4 origin:TEXCOORD0;
                float4 delta:TEXCOORD1;
                float4 cutA:TEXCOORD2;
                float4 cutB:TEXCOORD3;
                float4 wheel:TEXCOORD4;
                float4 passage:TEXCOORD5;
            };
            struct v2f {
                float4 pos:SV_POSITION;
                float4 world:TEXCOORD0;
                float4 screen:TEXCOORD1;
                nointerpolation float4 origin:TEXCOORD2;
                nointerpolation float4 delta:TEXCOORD3;
                nointerpolation float4 cutA:TEXCOORD4;
                nointerpolation float4 cutB:TEXCOORD5;
                nointerpolation float4 wheel:TEXCOORD6;
                nointerpolation float4 passage:TEXCOORD7;
            };
            v2f vert(app v){
                v2f o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.world=float4(v.vertex.xyz,-UnityObjectToViewPos(v.vertex).z);
                o.screen=ComputeScreenPos(o.pos);
                o.origin=v.origin;o.delta=v.delta;
                o.cutA=v.cutA;o.cutB=v.cutB;o.wheel=v.wheel;
                o.passage=v.passage;
                return o;
            }
            float2 limit(float2 t,float a,float b){
                float hit=-a/(abs(b)<.00001?(b<0?-.00001:.00001):b);
                return b>0?float2(max(t.x,hit),t.y):float2(t.x,min(t.y,hit));
            }
            half4 frag(v2f i):SV_Target{
                float3 eye=_WorldSpaceCameraPos;
                float3 d=i.world.xyz-eye;
                float len=max(length(d),.001);
                float2 st=i.screen.xy/i.screen.w;
                #if UNITY_UV_STARTS_AT_TOP
                    if(_ProjectionParams.x>0.)st.y=1.-st.y;
                #endif
                float opaque=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,st));
                float2 span=float2(.046,min(len,opaque*len/max(.01,i.world.w)));
                d/=len;
                float3 back=i.delta.xyz;
                float3 lateral=normalize(float3(back.z,0,-back.x));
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
                float2 inv=rcp(dir.xy+float2(.0000001,.0000001));
                float2 left=(float2(-radius.x,.002)-h.xy)*inv;
                float2 right=(radius-h.xy)*inv;
                float2 nearD=min(left,right),farD=max(left,right);
                span=float2(max(span.x,max(nearD.x,nearD.y)),min(span.y,min(farD.x,farD.y)));
                // Clip rays above the expanding fan before any noise lookups.
                // The cone includes the turbulence envelope. Its origin
                // and slope are constant for each recorded section.
                float growth=(t1-i.cutA.w)*scale/L;
                float onset=i.cutA.w*scale;
                float rise=5.34*growth;
                span=limit(span,.249+5.34*onset+rise*h.z-h.y,rise*dir.z-dir.y);
                float dist=span.y-span.x;
                if(dist<=.001||span.x>174.)discard;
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
                float variety=frac(52.9823*frac(dot(i.pos.xy,float2(.06711056,.00583715))));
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
                    float age=lerp(t0,t1,saturate(r.z/L));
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
                    float fade=smoothstep(.001,.037,r.y)*smoothstep(1.18,2.74,t);
                    float density=mist*dispersion*hetero*fade*(1.+.873*i.wheel.w*clamp(r.x*2.,-1.,1.));
                    depth+=density;
                    pathMoment+=t*density;
                    height+=density*saturate(r.y*.893);
                    light+=density*pairs*exp2(-age*17.47);
                }
                if(depth<1.e-6)discard;
                float inverseMass=rcp(depth);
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
                return half4(colour,saturate(1.-exp2(-optical)));
            }
            ENDCG
        }
    }
}
