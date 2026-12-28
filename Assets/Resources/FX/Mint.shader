Shader "SimGT/Mint" {
    Properties { _MainTex ("Die", 2D) = "white" {} }
    SubShader {
        Pass {
            Cull Off ZWrite On ZTest LEqual Blend Off
            CGPROGRAM
            #pragma vertex vs
            #pragma fragment ps
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            // x = medal, y = grade 1-3, z = travelling key, w = strength
            float4 _Finish;
            float4x4 _Spin;
            struct Input { float4 p:POSITION; float3 n:NORMAL; float2 type:TEXCOORD0; };
            struct Fragment {
                float4 p:SV_POSITION;
                float3 n:TEXCOORD0;
                float4 original:TEXCOORD1;
                float3 viewPos:TEXCOORD2;
            };
            Fragment vs(Input v) {
                Fragment o;
                o.viewPos=mul((float3x3)_Spin,v.p.xyz);
                o.n=mul((float3x3)_Spin,v.n);
                o.original=float4(v.p.xyz,v.type.x);
                float2 q=o.viewPos.xy*(.93+.035*o.viewPos.z);
                // Local RT coordinates. Centre of gravity stays low on the cup.
                q.y+=.041*(1.-_Finish.x);
                #if UNITY_UV_STARTS_AT_TOP
                q.y=-q.y;
                #endif
                float depth=.5+.39*o.viewPos.z;
                #if !defined(UNITY_REVERSED_Z)
                depth=1.-depth;
                #endif
                o.p=float4(q,depth,1);
                return o;
            }
            float softbox(float u,float v,float width,float feather){
                return 1.-smoothstep(width,width+feather,abs(u-v));
            }
            half4 ps(Fragment f):SV_Target {
                float material=round(f.original.w);
                float3 local=f.original.xyz;
                float3 view=normalize(float3(-f.viewPos.xy*.058,1));
                float3 n=normalize(f.n);
                float3 ray=reflect(-view,n);
                float3 metal=_Finish.y>2.5 ? float3(1.,.566,.136):
                             _Finish.y>1.5 ? float3(.732,.807,.959):float3(.92,.336,.143);
                // Four photographic softboxes and two negative fill boards.
                // Mirrored edges see distinct sources. Satin faces integrate them.
                float matte=(material==3.||material==4.)?1.:material==1. ? .46 : .0;
                float spread=.037+.197*matte;
                float dx=ray.x+.19*ray.y+.077*ray.z+.12*f.viewPos.x;
                float dy=ray.y-.15*ray.x;
                float top=softbox(dy,.65,.176,spread+.112);
                float longKey=softbox(dx,-.442,.105,spread+.04)*smoothstep(-.78,-.42,dy);
                float rim=softbox(dx,.802,.062,spread)*smoothstep(-1.,-.61,dy);
                float white=softbox(dx,.028,.089,.335+spread)*softbox(dy,.068,.237,.515);
                float bottom=softbox(dy,-.762,.048,spread+.031);
                float studio=.038+.128*saturate(.46+dy*.75)+.048*matte;
                float light=studio+.76*white+.973*top+1.24*longKey+2.08*rim+.58*bottom;
                light*=1.-.735*softbox(dx,.453,.048,spread+.045);
                light*=1.-.777*softbox(dy,-.248,.056,spread+.132);
                float3 tint=metal;
                if(material==3.)light*=.61;
                if(material==4.)light*=.39+.43*smoothstep(.22,.835,local.y);
                if(material==5.)light=light*.95+.478;
                if(material==6.)light*=.122;
                if(material==2.)tint=float3(.038,.068,.123);
                // Hard-stamped original lettering on the medallion and cup fascia.
                float2 uv=_Finish.x>.5?(local.xy-float2(0,-.034))/float2(.841,.212):
                                         (local.xy-float2(0,.506))/float2(.573,.145);
                float4 die=tex2D(_MainTex,saturate(uv+.5));
                float plate=step(max(abs(uv.x),abs(uv.y)),.5)*step(.03,local.z)*die.a;
                float ridge=saturate((length(local.xy)-.15)*2.3);
                if(_Finish.x>.5&&material==3.)light*=1.05-.46*ridge;
                light=lerp(light,.104+.052*light,plate);
                tint=lerp(tint,float3(1,.121,.047),saturate(1.-die.g)*plate);
                float fres=pow(1.-saturate(abs(dot(n,view))),4.);
                float3 rgb=light*tint;
                rgb+=fres*(.109+.21*top)*float3(.87,.917,1.);
                float beam=softbox(f.viewPos.x-.35*f.viewPos.y,_Finish.z,.009,.223);
                rgb+=(.5*metal+.5)*beam*_Finish.w*(.222+.815*light)*saturate(tint.r*1.7);
                // Shoulder only trims reflected softboxes. Preserve black lacquer and mid-tones.
                rgb=rgb/(1.+.34*rgb);
                return half4(saturate(rgb),1.);
            }
            ENDCG
        }
    }
}
