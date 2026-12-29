Shader "SimGT/Precipitation"
{
    SubShader {
        Tags{"Queue"="Transparent+88" "RenderType"="Transparent" "DisableBatching"="True"}
        // The camera HDR target has a spare, signed alpha channel. Ordinary
        // over for RGB, negative opacity in A to identify an exposed droplet.
        // The geometry behind it has unrelated motion and history.
        Blend SrcAlpha OneMinusSrcAlpha, One Zero
        BlendOp Add, RevSub
        ZWrite Off ZTest LEqual Cull Off
        Pass {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #include "SimLight.cginc"
            #include "Fixtures.cginc"
            #include "RainSampling.cginc"
            float _LensShelter,_OmitFalling;
            float4 _Hub[32],_Ahead[8],_Side[8],_Flow;
            float4 _RainWind;  // integrated horizontal travel and instantaneous velocity
            int _Hubs;
            float4 random4(float i){
                float4 p=frac((i+247.62)*float4(.1031,.11369,.13787,.09987));
                p+=dot(p,p.wzxy+33.33);
                return frac((p.xxyz+p.yzzw)*p.zywx);
            }
            struct v2f {
                float4 pos:SV_POSITION;
                float2 q:TEXCOORD0;
                half4 light:TEXCOORD1;
            };
            v2f hide(){
                v2f o;
                o.pos=float4(-3.,-3.,0.,1.);
                o.q=0;o.light=0;
                return o;
            }
            v2f vert(float4 v:POSITION){
                v2f o;
                bool splash=v.z<0.;
                float4 a=random4(v.z);
                float4 b=random4(47.-v.z*.97);
                float3 p=0.,speed=0.;
                float heavy=_RainState.x;
                float scatter=0.;
                float radius=.00068+.00146*b.y*b.y;
                float telephoto=_LensPath.z*smoothstep(.18,.84,_RainState.z);
                float follow=smoothstep(9.,31.,distance(_WorldSpaceCameraPos,_LookFocus))*telephoto;
                if(splash){
                    int id=(int)(-v.z-1.)>>7;
                    if(id>=_Hubs)return hide();
                    float4 axle=_Hub[id];
                    if(axle.w<.011)return hide();
                    float metres=length(axle.xyz-_WorldSpaceCameraPos);
                    float resolved=metres-min(_LensPath.x,metres)*(.925*follow);
                    if(resolved>78.)return hide();
                    float4 forward=_Ahead[id>>2];
                    float4 right=_Side[id>>2];
                    float dir=(id&1)==0?-1.:1.;
                    float speedFactor=saturate(forward.w/47.);
                    float life=.081+.126*a.z;
                    float age=frac(_RaceClock/life+b.w);
                    float t=age*life;
                    // Water leaves both shoulders of the contact patch.
                    // Retain a few larger drops close to the travelling tyre.
                    float shoulder=a.y<.328?-1.:1.;
                    float3 ejection=right.xyz*dir*shoulder*(.26+5.61*b.x*b.x)-
                        forward.xyz*(3.59+forward.w*(.51+.592*a.w));
                    ejection.y=(.146+3.65*b.y*b.y)*(.746+.591*speedFactor);
                    float drag=exp(-3.57*t);
                    p=axle.xyz+right.xyz*dir*(.236*a.y-.103)+ejection*((1.-drag)/3.57);
                    p.y-=4.9033*t*t;
                    if(p.y<axle.y-.016)return hide();
                    speed=ejection*drag+forward.xyz*forward.w;
                    speed.y-=9.80665*t;
                    float mass=(1.-age*age)*smoothstep(0.,.106,age);
                    scatter=axle.w*mass*(.079+.23*b.z)*((id&2)==0?.67:1.);
                    scatter*=1.-follow*smoothstep(60.,78.,resolved);
                    radius=.00082+.00241*b.x;
                }else{
                    float coverage=_SkyState.y*(1.-_LensShelter);
                    if(_OmitFalling>.5||v.z>=14848.&&b.x>_RainState.x)return hide();
                    if(coverage<.015||a.w>coverage||(_LensGrade<1.5&&b.z>.54))return hide();
                    // Tile a world-locked cloud of drops around the eye.
                    // A new camera position does not move the drops with it.
                    float3 volume=float3(33.,15.3,33.);
                    speed=float3(1.35+b.x*1.29,-6.62-b.y*4.31,-.482-b.z*1.327);
                    // Stable world trajectories. Multiplying a changing
                    // wind velocity by total elapsed time made long races
                    // accelerate or even reverse every raindrop at once.
                    speed+=smoothstep(.74,1.,b.y)*float3(1.57,-.85,-.285);
                    radius*=1.+.257*_RainState.x;
                    // A long shot contains almost none of the drops in the
                    // first 16 m. Move a subset of the periodic sampling
                    // volume to the plane in focus. Each real drop remains
                    // fixed in world space until its support fades to zero.
                    float seed=frac(b.x*37.01+a.y*6.53);
                    float3 eye=_WorldSpaceCameraPos;
                    float3 centre=lerp(eye,_LookFocus,follow*step(seed,.761));
                    float3 travel=speed*_RaceClock;
                    travel.xz+=_RainWind.xy;
                    speed.xz+=_RainWind.zw;
                    float3 drift=a.xyz+(travel-centre)/volume;
                    float3 relative=(frac(drift)-.5)*volume;
                    float d=length(relative);
                    if(d>16.36||relative.y< -6.)return hide();
                    p=relative+centre;
                    // Inside the near focus limit individual drops are far
                    // out of focus. Far droplets belong to the air integral.
                    float angle=saturate((15.13-d)/4.07)*smoothstep(1.37,3.42,length(p-eye));
                    angle*=1.-follow*smoothstep(4.1,7.43,abs(relative.y));
                    float alive=smoothstep(0.,.053,coverage-a.w);
                    if(v.z>=14848.)alive*=smoothstep(0.,.075,_RainState.x-b.x);
                    scatter=(.136+.225*b.w)*alive*angle*lerp(1.,.877,_Flow.w)*(1.+.264*heavy);
                }
                float3 drift=speed-_Flow.xyz;
                float3 view=UnityWorldToViewPos(p);
                if(view.z>-.32)return hide();
                float4 clip=mul(UNITY_MATRIX_P,float4(view,1.));
                if(any(abs(clip.xy)>clip.w*1.07))return hide();
                float3 delta=mul((float3x3)UNITY_MATRIX_V,drift);
                // Match a short exposure used for moving subjects. Faster
                // relative motion spreads the same flux over a longer trail.
                float shutter=splash?.00175+.0011*b.y:lerp(.00438,.00818,b.z);
                float2 projection=float2(UNITY_MATRIX_P._m00,UNITY_MATRIX_P._m11);
                float2 pixels=(delta.xy-delta.z*view.xy/view.z)*projection*shutter*_ScreenParams.xy*.5/clip.w;
                float size=max(.001,length(pixels));
                float2 tangent=pixels/size;
                if(size<.0011)tangent=float2(0.,1.);
                float display=clamp(_ScreenParams.y/1080.,.66,2.46);
                float halfLength=clamp(size*.5,.733,splash?12.4:display*lerp(10.6,18.3,b.z));
                float opticalWidth=radius*abs(projection.y)*_ScreenParams.y*.5/clip.w;
                float footprint=splash?.744:max(.884,1.06*display)+.491*(1.-smoothstep(1.6,6.3,clip.w));
                float halfWidth=clamp(opticalWidth,footprint,splash?1.116:1.376);
                float2 perp=float2(tangent.y,-tangent.x);
                float3 airborne=cellRadiance(clip);
                clip.xy+=(tangent*halfLength*v.y+perp*halfWidth*v.x)*2.*clip.w/_ScreenParams.xy;
                // When a drop is smaller than a pixel, the line spread
                // function carries the missing cross-section. Retain fine,
                // low-contrast bands at speed without filling the screen.
                if(splash){
                    scatter*=saturate((opticalWidth+.162)/halfWidth)*saturate(26./size+.402);
                    scatter*=lerp(.934,1.279,heavy);
                }else{
                    // Integrate a soft line into its neighbours. When a tiny
                    // image moves through the temporal filter a second box
                    // filter here can otherwise erase it altogether.
                    float footprintArea=saturate((1.36*opticalWidth+.209*display)/halfWidth);
                    // The stronger the screen velocity, the smaller the
                    // fraction of the shutter interval occupied by a drop.
                    float residence=rsqrt(1.+.053*size/display);
                    scatter*=footprintArea*residence*lerp(.993,1.104,heavy);
                }
                float3 dir=normalize(p-_WorldSpaceCameraPos);
                float light=pow(saturate(dot(_SunDir.xyz,dir)),9.);
                float3 colour=_SkyEnergy.rgb*(.833+.614*b.w)+_SunEnergy.rgb*(.145+.718*light);
                // Lamp spectra tint visible streaks, before metering and grading.
                // Give ejected water less incident light near the axle.
                float3 incident=dropFlux(p);
                float droplet=.208+.332*b.y+.176*abs(dir.y);
                colour+=incident*(splash?droplet*.631:droplet);
                float glint=pow(saturate(a.y),5.);
                float energy=max(airborne.r,max(airborne.g,airborne.b));
                float3 source=airborne/(1.+energy*.618);
                if(!splash){
                    // Refraction and total internal reflection give just a
                    // fraction of the drops a bright specular flash.
                    // Dark air does not have a white rain floor. A small
                    // minority of droplets can pick up a lamp glint.
                    float peak=max(colour.r,max(colour.g,colour.b));
                    float dusk=_RainState.z;
                    colour/=1.+dusk*peak*1.045;
                    colour+=source*(.527+1.074*glint);
                    colour*=.936+.677*glint;
                    // A wet windscreen focuses on the road, not the falling
                    // drops. Glare is supplied later by the physical glass.
                    scatter*=1.-.106*_Flow.w;
                    // A few lamp glints remain, but no saturated pinstripes.
                    scatter*=rcp(1.+.67*scatter+.57*energy/(1.+energy));
                }else{
                    colour+=source*(.377+.672*glint);
                }
                o.pos=clip;o.q=v.xy;
                o.light=half4(colour,min(.67,scatter));
                return o;
            }
            half4 frag(v2f i):SV_Target {
                float x=saturate(1.-i.q.x*i.q.x);x*=x;
                float y=saturate((1.-i.q.y*i.q.y)*1.331)*(.896+.33*i.q.y);
                half cover=i.light.a*x*y;
                clip(cover-.001);
                return half4(i.light.rgb,cover);
            }
            ENDCG
        }
    }
}
