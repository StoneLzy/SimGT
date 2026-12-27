Shader "SimGT/Track mast"
{
    SubShader {
        Tags{"Queue"="Transparent+64" "RenderType"="Transparent" "DisableBatching"="True"}
        Blend One One ZWrite Off Cull Off ZTest LEqual
        Pass {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex VS
            #pragma fragment PS
            #include "UnityCG.cginc"
            float4 _Mist,_RainState,_SkyState;
            float _VenuePower,_EnclosedLamps,_LensGrade;
            sampler2D _Star;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            struct Vary{
                float4 p:SV_POSITION;
                float2 q:TEXCOORD0;
                float3 power:TEXCOORD1;
                float2 hint:TEXCOORD2;
            };
            float visible(float2 uv,float z){
                float distance=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture,float4(uv,0,0)));
                float tolerance=.093+.0057*z;
                return smoothstep(z-tolerance*2.,z-tolerance*.12,distance);
            }
            Vary VS(float4 p:POSITION,float2 uv:TEXCOORD0,float4 tint:COLOR,float4 rect:TEXCOORD1){
                Vary o;
                float3 view=UnityObjectToViewPos(p);
                float d=max(.1,-view.z);
                bool inCity=_EnclosedLamps>.5;
                bool underCover=inCity&&rect.w>.54;
                float power=underCover?lerp(.572,.248,_VenuePower):_VenuePower;
                float3 ray=_WorldSpaceCameraPos.xyz-mul(unity_ObjectToWorld,p).xyz;
                float height=-ray.y;
                float length2=max(1.,dot(ray,ray));
                float incidence=saturate(height*rsqrt(length2));
                float face=smoothstep(.009,.091,incidence);
                float spill=1.;
                if(inCity&&!underCover){
                    float u=dot(ray.xz,rect.xy)/max(.2,height);
                    spill=lerp(.081,1.,smoothstep(-1.37,-.066,u));
                }
                float4 centre=mul(UNITY_MATRIX_P,float4(view,1.));
                float4 screen=ComputeScreenPos(centre);
                float2 q=screen.xy/max(.001,screen.w);
                float edge=1.-smoothstep(.489,.524,max(abs(q.x-.5),abs(q.y-.5)));
                float range=(1.-smoothstep(169.,461.,d))*edge;
                float source=face*spill*range*power;
                if(source>.0001&&d>1.&&_LensGrade>.5){
                    // Test several points across the source so a fence
                    // does not turn a whole light into an on/off switch.
                    float3 along=mul((float3x3)UNITY_MATRIX_V,float3(rect.x,0.,rect.y));
                    float2 offset=.289*rect.z*along.xy*float2(UNITY_MATRIX_P._m00,UNITY_MATRIX_P._m11)/d;
                    offset.y*=_ProjectionParams.x;
                    float2 up=float2(0.,.77/_ScreenParams.y);
                    float centreValue=visible(q,d);
                    float side=visible(q+offset,d-along.z*.58*rect.z)+visible(q-offset,d+along.z*.58*rect.z);
                    float top=visible(q+up,d)+visible(q-up,d);
                    source*=centreValue*.32+side*.22+top*.12;
                }
                float water=underCover?0.:saturate(.55*_SkyState.y+.45*_RainState.x);
                float strength=tint.a*(inCity?1.41:1.16)*source*exp2(-d*_Mist.w);
                float small=rcp(1.+length2*(inCity?.000157:.000069));
                o.power=tint.rgb*strength*(.143+.857*small);
                o.hint=float2(water,small);
                o.q=uv;
                float projected=(.029+.009*water)*d/max(.25,abs(UNITY_MATRIX_P._m11));
                float halfSpan=.42+rect.z*.52+projected*(1.+.62*water);
                view.xy+=uv*(source>.00001?halfSpan:0.);
                o.p=mul(UNITY_MATRIX_P,float4(view,1.));
                return o;
            }
            half4 PS(Vary i):SV_Target{
                float r2=dot(i.q,i.q);
                float r=sqrt(r2);
                float wet=i.hint.x;
                float air=rcp(1.+r2*(138.-72.*wet));
                float halo=(.132+.134*wet)*air+.21*air*air;
                float3 pattern=tex2D(_Star,i.q*.5+.5).rgb;
                float3 streak=pattern*pattern*(.25+.16*i.hint.y);
                // The geometry supplies the sharp image of the bulb. This
                // layer carries only light scattered outside the aperture.
                float3 value=(halo+streak)*(1.-smoothstep(.62,1.,r));
                return half4(i.power*value,0.);
            }
            ENDCG
        }
    }
}
