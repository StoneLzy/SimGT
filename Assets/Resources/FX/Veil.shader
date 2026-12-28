Shader "SimGT/Overlay"
{
    Properties
    {
        _Mode("Drawing",Float)=0
        _Strength("Amount",Float)=1
        _GuideProfile("Driving line",Float)=0
        _MainTex("Sprite",2D)="white"{}
    }
    SubShader
    {
        Tags{"Queue"="Transparent-50" "RenderType"="Transparent"}
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #include "SimLight.cginc"
            #include "Fixtures.cginc"
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            sampler2D _MainTex;
            float _Mode,_Strength,_GuideProfile;
            struct app {float4 vertex:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};
            struct vf {float4 pos:SV_POSITION;float4 color:TEXCOORD0;float2 uv:TEXCOORD1;float3 world:TEXCOORD2;};
            vf vert(app v){
                vf o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.uv=v.uv;
                o.color=float4(GammaToLinearSpace(v.color.rgb),v.color.a);
                return o;
            }
            // Analytic coverage for both the paint and its narrow keyline.
            float stroke(float phase,float footprint,float halfSpan){
                float lo=phase-.5*footprint+.5+halfSpan,hi=lo+footprint;
                return saturate((2.*halfSpan*(floor(hi)-floor(lo))
                    +min(frac(hi),2.*halfSpan)-min(frac(lo),2.*halfSpan))/footprint);
            }
            half4 frag(vf i):SV_Target{
                float2 st=i.uv*2.-1.;
                float3 v=_WorldSpaceCameraPos-i.world;
                float dis=length(v);
                if(_Mode==0){
                    float r=dot(st,st);
                    // A contact patch can only remove incident light. A coloured
                    // alpha decal turns into a lamp on very dark tarmac.
                    return half4(0,0,0,(1.-smoothstep(.024,1.,r))*_Strength);
                }else if(_Mode==1){
                    float2 uv=i.uv;
                    float2 coords=float2(uv.x+uv.y,uv.x-uv.y)*6.;
                    float2 a=abs(frac(coords+.5)-.5);
                    float2 f=max(.001,fwidth(coords));
                    float2 lines=1.-smoothstep(float2(.026,.026),.026+.747*f,a);
                    float fade=saturate(length(f)*.917);
                    float m=lerp(max(lines.x,lines.y),.097,fade);
                    float3 steel=float3(.182,.209,.227)*min(1.,_SkyEnergy.rgb*1.74+.061);
                    if(_VenuePower>.001)steel+=_VenuePower*float3(.161,.174,.203)*circuitFlux(i.world).x;
                    return half4(fogged(steel,v/dis,dis),m*.689*saturate((172.-dis)/63.));
                }else if(_Mode==2){
                    // Soft occlusion under the floor, fading at the open
                    // bumper ends. Local contact at each tyre is separate.
                    float2 q=abs(st);
                    float sill=q.x+.38*q.y*q.y*q.y;
                    float edge=smoothstep(.39,.968,sill);
                    float floor=(1.-edge)*(1.-smoothstep(.483,.986,q.y));
                    float diffuse=exp2(-3.82*dot(q,q))*(1.-smoothstep(.776,1.,max(q.x,q.y)));
                    if(_InStudio>.5){
                        // In the diffuse gallery the rocker panels block
                        // most of the skylight. Preserve reflected details
                        // at the outer side of the contact patch.
                        float width=q.x+.317*q.y*q.y*q.y;
                        float block=(1.-smoothstep(.469,.886,width))*(1.-smoothstep(.638,.943,q.y));
                        floor=lerp(floor,block,.87);
                        diffuse=max(diffuse,.858*block);
                    }
                    return half4(0,0,0,(floor*.64+diffuse*.36)*_Strength);
                }else if(_Mode==6){
                    float2 q=abs(st);
                    if(_InStudio>.5)q*=float2(.853,.89);
                    float core=length(max(0.,q-float2(.282,.123))*float2(1.01,1.27));
                    float pin=1.-smoothstep(.03,.323,core);
                    float fade=1.-smoothstep(.65,1.,length(q));
                    float penumbra=exp2(-5.5*dot(q,q))*fade;
                    return half4(0,0,0,(pin*.491+penumbra*.509)*_Strength);
                }else if(_Mode==3){
                    float a=1.-smoothstep(.55,1.,abs(st.x));
                    float grooves=smoothstep(.078,.188,abs(frac(i.uv.x*4.)-.5));
                    float fade=1.-smoothstep(.019,.052,fwidth(i.uv.x));
                    float2 chip=floor(i.world.xz*91.);
                    float rough=frac(52.9823*frac(dot(chip,float2(.06711056,.00583715))));
                    float rubber=lerp(.816,(.48+.52*grooves)*(.691+.503*rough),fade);
                    return half4(fogged(i.color.rgb,v/dis,dis),a*i.color.a*rubber);
                }else if(_Mode==4){
                    // Measure the footprint before wrapping. The distant part of a
                    // dashed stroke tends to its mean coverage, without sparkling.
                    float x=abs(st.x),dx=clamp(.59*fwidth(st.x),.023,.55);
                    float wing=_GuideProfile<.5?0.:_GuideProfile<1.5?.184:.139;
                    float phase=i.uv.y+x*wing;
                    float footprint=clamp(fwidth(phase),.004,1.);
                    float halfSpan=_GuideProfile<.5?.207:_GuideProfile<1.5?.054:.205;
                    if(_GuideProfile<.5)halfSpan-=.019*smoothstep(.41,.72,x);
                    float cover=stroke(phase,footprint,halfSpan);
                    float side=_GuideProfile<.5?.71:.91;
                    float inner=1.-smoothstep(side-dx,side+dx,x);
                    float rim=1.-smoothstep(.98-dx,.98+dx,x);
                    float shape,outline;
                    if(_GuideProfile<1.5){
                        shape=inner*cover;
                        outline=rim*stroke(phase,footprint,halfSpan+.014);
                    }else{
                        shape=inner*(.34+.46*cover+.12*smoothstep(.68,.86,x));
                        outline=shape+max(0.,rim-inner);
                    }
                    // Isolate the line from bright reflections and the red
                    // bars. Composite both coverages in a single draw.
                    float edge=.50*saturate(outline-shape);
                    float alpha=saturate(shape+edge);
                    float gain=lerp(1.37,.435,saturate(_RainState.z));
                    return half4(i.color.rgb*(gain*shape/max(.001,alpha)),i.color.a*alpha);
                }
                return tex2D(_MainTex,i.uv)*i.color;
            }
            ENDCG
        }
    }
}
