Shader "SimGT/Reference car"
{
    Properties
    {
        _Mat("Coachwork family",Vector)=(1,0,0,0)
        _Alpha("Visibility",Float)=.28
        _Brake("Stop lamps",Float)=0
        _Head("Headlamps",Float)=0
        _Reverse("Reversing lamps",Float)=0
        [HideInInspector]_Fender("Arch extensions",Vector)=(0,0,1,1)
        [HideInInspector]_Tub("Tyre clearances",Vector)=(.32,.32,0,0)
        [HideInInspector]_Socket("Lamp pivot",Float)=0
        [HideInInspector]_CabinView("Cockpit",Float)=0
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" "IgnoreProjector"="True"}
        Pass
        {
            // A drawn coach pixel is translucent and has no Z of its
            // own. Zero the spare scene alpha *only* where geometry
            // contributes. Sky and road use positive coverage, rain uses
            // negative coverage. Do not draw an enclosing proxy quad.
            Blend SrcAlpha OneMinusSrcAlpha, Zero Zero
            ZWrite Off ZTest LEqual Cull Back
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "CoachPanel.cginc"

            float4 _Mat,_RainState,_Mist,_SunDir,_SunEnergy;
            float _Alpha,_Head,_Brake,_Reverse,_EnvPass,_ReflectPass;
            struct Surface {
                float4 clipPos:SV_POSITION;
                float3 normal:TEXCOORD0;
                float3 toEye:TEXCOORD1;
                float localZ:TEXCOORD2;
            };
            Surface vert(float4 position:POSITION,float3 normal:NORMAL){
                Surface o;
                sgWings(position,normal);
                o.clipPos=UnityObjectToClipPos(position);
                // Zero-length normals on thin trim must not poison HDR,
                // the glare pyramid or the following frames of history.
                float3 wn=mul(normal,(float3x3)unity_WorldToObject);
                o.normal=wn*rsqrt(max(1e-12,dot(wn,wn)));
                o.toEye=_WorldSpaceCameraPos-mul(unity_ObjectToWorld,position).xyz;
                o.localZ=position.z;
                return o;
            }

            half4 frag(Surface i):SV_Target{
                // One translucent pass. Never contribute to the player's
                // probes, wet-track reflections or depth/motion buffers.
                if(_EnvPass>.5||_ReflectPass>.5)discard;
                float range=length(i.toEye);
                float3 eye=i.toEye/max(.001,range);
                float len2=dot(i.normal,i.normal);
                float3 n=len2>1.e-8?i.normal*rsqrt(max(1.e-8,len2)):float3(0,1,0);
                float night=saturate(_RainState.z);
                float farFade=smoothstep(58.,155.,range);
                float grazing=1.-saturate(abs(dot(eye,n)));
                float edge=grazing*grazing*(1.-.51*farFade);
                float key=dot(n,_SunDir.xyz)*.5+.5;
                float sun=saturate(_SunEnergy.g*.83)*key;
                float sky=saturate(.46+.54*n.y);
                // A soft silver-blue edge models the shape without an opaque
                // contour. Reduce the light floor as exposure climbs at night.
                float3 tint=lerp(float3(.126,.368,.55),float3(.031,.092,.142),night);
                float3 rim=lerp(float3(.65,.83,.94),float3(.134,.175,.215),night);
                float3 c=tint*(.62+.48*sky+.32*sun)+rim*edge;
                float a=.81+.31*edge;
                float k=_Mat.x;
                if(k==3.){
                    c=c*.62+rim*(.22+.17*sky);
                    a=1.+edge;
                }else if(k==1.||k==2.){
                    c+=tint*(.14*sky+.068);
                }else if(k==13.||k==14.){
                    c*=k==13. ? .19 : .69;
                    a*=k==13. ? .89 : .56;
                }else if(k==5.||k==16.||k==19.||k==20.||k==35.||k==37.||
                        ((k==6.||k==34.)&&i.localZ<0.)){
                    float stop=saturate(_Brake);
                    c=lerp(float3(.54,.059,.024),float3(3.35,.147,.066),stop)*(1.-.58*night);
                    a=(1.02+.71*stop)*(k==19. ? .45 : 1.);
                }else if(k==27.||k==33.||k==7.){
                    c+=float3(.37,.429,.47)*_Head*(1.-.62*night);
                    a=.54;
                }else if(k==23.||k==36.){
                    c+=.35*_Reverse;
                    a=.35;
                }else{
                    // Avoid opacity buildup from the badge quads, glass
                    // covers, brake hardware and layered trim behind the skin.
                    c*=.64;
                    a*=k==10. ? 0. : k==8. ? .24 : .47;
                }
                // Fade if the chase camera enters the car. Apply atmospheric
                // transmission once: the road behind already carries airlight.
                float coverage=smoothstep(.67,3.45,range)*(1.-.32*farFade);
                float air=exp2(-1.25*range*max(.0,_Mist.w));
                float alpha=saturate(_Alpha*a*coverage*air);
                clip(alpha-.00098);
                return half4(clamp(c,0.,4.),alpha);
            }
            ENDCG
        }
    }
}
