Shader "SimGT/InsideGlass"
{
    // Only bound to the driver's own glazing in the interior camera. Grab
    // after the other vehicles, spray and streaks. The dashboard and hands
    // depth-test in front of the pane and are never distorted by its drops.
    SubShader
    {
        Tags{"Queue"="Transparent+161" "RenderType"="Transparent" "DisableBatching"="True"}
        Cull Off ZWrite Off
        GrabPass {"_Outside"}
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "SimLight.cginc"
            #include "Wiper.cginc"
            #include "RainSampling.cginc"
            float _LensShelter;
            sampler2D _Outside,_Drops;
            struct app{float4 vertex:POSITION;float3 normal:NORMAL;};
            struct vs{float4 pos:SV_POSITION;float4 grab:TEXCOORD0;float3 p:TEXCOORD1;float3 n:TEXCOORD2;float3 world:TEXCOORD3;float4 optic:TEXCOORD4;};
            vs vert(app v){
                vs o;o.pos=UnityObjectToClipPos(v.vertex);
                o.optic=ComputeScreenPos(o.pos);
                o.grab=ComputeGrabScreenPos(o.pos);o.p=v.vertex.xyz;
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.n=UnityObjectToWorldNormal(v.normal);
                return o;
            }
            float3 outside(float2 p){return tex2D(_Outside,p).rgb;}
            float4 bead(float2 uv,float clock,float rate,float growth){
                float4 drop=tex2D(_Drops,uv);
                float phase=frac(drop.a+clock*rate);
                float present=saturate((growth-phase)*19.)*smoothstep(0.,.097,phase);
                return float4((drop.rg-.5)*2.*present,present*drop.b,phase);
            }
            half4 frag(vs i):SV_Target{
                float3 view=normalize(i.world-_WorldSpaceCameraPos);
                float3 n=normalize(i.n);
                float2 screen=i.grab.xy/i.grab.w;
                float3 p=localGlass(i.p);
                bool front=abs(p.z)<.034&&p.y>-.075&&p.y<1.082;
                float2 q=front?p.xy:float2(i.p.z,i.p.y);
                float wet=_WipeState.z;
                float a=0.,b=0.,left=0.,right=0.;
                float age=1.;
                if(front&&wet>.013){
                    age=min(wiped(q,_ArmA,_Throw.xy,a,left),wiped(q,_ArmB,_Throw.zw,b,right));
                }
                float time=_RaceClock+_SplineB.w;
                float2 loc=q;
                loc.x*=_SplineB.z;
                float ridge=max(left,right)*wet;
                float feed=saturate(_WipeFeed.y*.589);
                float shelter=1.-.88*_LensShelter;
                float growth=saturate(.012+age*(.83+feed*.36))*wet*(front?shelter:.79);
                float4 main=bead(loc*2.652+1.621,time,.279,growth);
                float4 micro=bead(loc*5.418+.46,time,.507,growth);
                // Keep the runoff coordinates well conditioned after several
                // minutes. Multiplying the lateral axis by the accumulated
                // flow used to turn the whole pane into one vertical stripe.
                float flow=_WipeState.w;
                float2 run=loc;
                run.y-=front?flow:-time*.037;
                run.x-=front?.127*loc.x*loc.y+flow*.017:flow*1.42;
                run.y+=.0029*sin(run.x*28.+loc.y*5.);
                run.x+=.00341*sin(run.y*34.+17.*sin(17.*run.x));
                float4 slide=bead(run*float2(2.44,1.368),time,.39,age*(.24+.22*feed)*wet*shelter);
                // Larger coalesced drops travel more slowly than fine spray.
                // The last blade crossing limits their lifetime as well.
                float2 rivulet=front?float2(loc.x*(1.-loc.y*.104),loc.y-.571*flow):
                    float2(loc.x-.87*flow,loc.y+time*.023);
                rivulet.x+=.0027*sin(19.*rivulet.y+13.*rivulet.x);
                float held=wet*shelter*age*age*(.062+.276*feed);
                float4 heavy=bead(rivulet*float2(1.637,1.016)+.715,time,.239,held);
                float coverage=saturate(main.z+micro.z*.72+slide.z+heavy.z+.79*ridge);
                float2 slope=(main.xy+.545*micro.xy+slide.xy+1.17*heavy.xy)*coverage;
                slope+=ridge*float2(.453,cos(q.x*13.+q.y*9.)*.449);
                float2 d=slope*float2(-.0068,.0117);
                #if UNITY_UV_STARTS_AT_TOP
                d.y*=-1;
                #endif
                float4 viewSample=tex2D(_Outside,screen);
                float3 base=viewSample.rgb;
                float3 distorted=outside(screen+d);
                float3 reflected=simReflect(i.world,reflect(view,normalize(n+float3(slope.x,slope.y,.03))),1.371);
                float angle=1.-abs(dot(n,view));
                float fresnel=.0027+.058*pow(saturate(angle),4.);
                float3 film=lerp(base,distorted,coverage*.93);
                float sparkle=saturate(-slope.y+.376*abs(slope.x));
                film*=1.-coverage*.194;
                film+=ridge*min(reflected,1.86)*.135;
                film+=coverage*lerp(reflected,_SkyEnergy.rgb,.62)*(.112+sparkle*.523);
                // A close drop gathers light from a patch of the view
                // above the incident ray. Read the unintegrated cells, so
                // there is no second haze across the clear part of a wipe.
                [branch]if(_RainFar>0.&&coverage>.014){
                    float2 uv=i.optic.xy/i.optic.w;
                    float2 probe=saturate(uv+float2(.038,-.071)*slope);
                    float3 lamp=tex3Dlod(_RainCell,float4(probe,sqrt(6.7*_RainFar),0.)).rgb;
                    lamp+=tex3Dlod(_RainCell,float4(probe,sqrt(18.6*_RainFar),0.)).rgb*.847;
                    float peak=max(lamp.r,max(lamp.g,lamp.b));
                    float rim=saturate(sparkle*sparkle+.116*dot(slope,slope));
                    film+=lamp/(1.+2.61*peak)*rim*coverage*(.162+.139*_RainState.z);
                }
                float3 reflection=min(reflected,2.1)*fresnel;
                float smear=max(a,b)*wet;
                float3 trail=outside(screen+float2(.0012,-.00031)*(1.+.56*feed));
                film=lerp(film,(film+trail)*.465+min(reflected,.96)*.086,smear*.447);
                film=film*float3(.971,.985,.991)+reflection;
                // Forward the signed coverage through the grab pass. A
                // strongly refracting bead also moves independently of the
                // track, even if the visible object behind it is stationary.
                float dropTag=min(viewSample.a,-coverage*.054);
                return half4(film,dropTag<-.002?dropTag:1.);
            }
            ENDCG
        }
    }
}
