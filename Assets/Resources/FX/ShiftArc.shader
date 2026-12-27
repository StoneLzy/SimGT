Shader "SimGT/Shift Arc" {
    Properties { _MainTex("Blank",2D)="white"{} }
    SubShader {
        Cull Off ZWrite Off ZTest Always
        Pass {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Electric;
            float4 _Motor; // rpm fraction, limiter fraction, thousands on dial, flash
            float4 _Pedal; // brake, throttle, steering, enabled
            float stripeAA(float x,float halfWidth,float edge){return 1.-smoothstep(halfWidth-edge,halfWidth+edge,abs(x));}
            float grain(float2 p){return frac(52.982*frac(dot(p,float2(.06711056,.00583715))));}
            half4 frag(v2f_img i):SV_Target{
                float2 p=float2((i.uv.x-.5)*812.,(1.-i.uv.y)*243.);
                float2 d=float2(p.x,642.-p.y);
                float a=atan2(d.x,d.y);
                float r=length(d);
                float e=clamp(fwidth(r)*.59,.34,1.03);
                float t=.5+a/1.13;
                float s=t*_Motor.z;
                float display=_Motor.x;
                float left=smoothstep(-.001,.001,t)*(1.-smoothstep(.999,1.001,t));
                float active=(1.-smoothstep(display-.0011,display+.0011,t));
                float over=smoothstep(_Motor.y-.002,_Motor.y+.002,t);
                float band=stripeAA(r-584.,5.4,e);
                float cuts=smoothstep(.015,.116,abs(frac(s*6.)-.5));
                float outer=stripeAA(r-595.,.83,e);
                float longTick=(1.-smoothstep(.008,.026,abs(frac(s+.5)-.5)))*stripeAA(r-601.,7.04,e);
                float shortTick=(1.-smoothstep(.036,.086,abs(frac(s*5.+.5)-.5)))*stripeAA(r-597.,2.56,e);
                float ticks=max(longTick,shortTick);
                float needle=stripeAA((t-display)*661.,2.13,e)*stripeAA(r-586.,18.46,e);
                float3 ink=float3(.915,.953,.987);
                float3 red=float3(1.,.079,.031);
                float flash=_Motor.w;
                float hot=display/max(_Motor.y,.01);
                float3 live=lerp(float3(.291,.74,1.),float3(.977,.982,1.),smoothstep(.05,.67,hot));
                live=lerp(live,float3(1.,.408,.098),smoothstep(.785,.888,hot));
                live=lerp(live,float3(1.,.029,.016),smoothstep(.89,.96,hot));
                live=lerp(live,float3(.755,.292,1.),flash);
                if(abs(_Electric)>.5)live=_Electric<0.?float3(.159,.984,.59):float3(.331,.749,1.);
                float3 accent=lerp(ink,red,over);
                float3 glass=lerp(float3(.117,.142,.175),red*.493,over);
                float3 fill=lerp(glass,live,active);
                float3 col=lerp(fill,accent,max(ticks,outer));
                col=lerp(col,1.,needle);
                float mask=max(max(ticks,outer*.89),band*(.45+.55*cuts)*(.63+.37*active));
                float alpha=max(left*mask,needle);
                float glow=exp2(-abs(r-584.)*.21)*active*left*.305;
                float tail=exp2(-abs(t-display)*79.-abs(r-583.)*.122);
                float energy=max(glow,tail*.787);
                col=lerp(live,col,saturate(alpha*3.77));
                alpha=max(alpha,energy);
                float x=abs(p.x);
                bool brake=p.x<0.;
                float pedal=brake?_Pedal.x:_Pedal.y;
                float feed=smoothstep(.02,.94,_Pedal.w);
                // At the outer edge of the pedals (x=241), the innermost
                // tip of the sweeping needle reaches y=128.2. Keep the
                // whole bar below its travel, even at reduced resolution.
                float y=saturate((198.-p.y)/60.);
                float g=stripeAA(x-234.,6.8,e)*stripeAA(p.y-168.,30.,e)*feed;
                float bar=pedal<=.001?0.:pedal>=.999?1.:1.-smoothstep(pedal-.008,pedal+.008,y);
                float cut=smoothstep(.028,.194,abs(frac(8.*y+.5)-.5));
                if(g>.001){
                    float3 color=brake?float3(1.,.083,.047):float3(.337,1.,.741);
                    col=lerp(float3(.19,.21,.25),color,bar);
                    alpha=max(alpha,g*(.43+.57*bar)*(.571+.429*cut));
                }
                float axle=stripeAA(p.y-218.,.85,e)*stripeAA(p.x,111.,e)*feed;
                float centre=stripeAA(p.x,.91,e)*stripeAA(p.y-218.,4.21,e)*feed;
                float cursor=1.-smoothstep(4.03-e,4.03+e,length(float2(p.x-110.*_Pedal.z,p.y-218.)));
                col=lerp(col,ink,max(axle,max(cursor,centre)));
                alpha=max(alpha,max(axle*.451,max(centre,cursor*feed)));
                return half4(max(.0,col),alpha);
            }
            ENDCG
        }
    }
}
