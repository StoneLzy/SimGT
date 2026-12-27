Shader "SimGT/Near verge" {
    Properties {
        _Grass("Turf",2D)="white"{}
        _Gravel("Shingle",2D)="white"{}
    }
    SubShader {
        Tags { "RenderType"="Opaque" }
        Pass {
            Cull Off ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "SimLight.cginc"
            #include "Fixtures.cginc"
            #include "Beams.cginc"
            struct Row { float4 centre,tangent,left,right,edge; };
            StructuredBuffer<Row> _Verge;
            int _Rows,_Density,_Contiguous;
            float4 _VisibleRows[64];
            float _Reach,_VergeShadows;
            float4 _FieldColour,_StoneColour,_Fall;
            sampler2D _Grass,_Gravel;
            UNITY_DECLARE_SCREENSPACE_SHADOWMAP(_VergeMask);
            struct outputData {float4 pos:SV_POSITION;float3 p:TEXCOORD0;half4 tone:TEXCOORD1;half3 normal:TEXCOORD2;float4 screen:TEXCOORD3;};
            uint remix(uint v) {
                v^=v>>16;v*=0x7feb352du;v^=v>>15;v*=0x846ca68bu;return v^(v>>16);
            }
            float4 jitter(uint u){
                return float4(u&255u,(u>>8)&255u,(u>>16)&255u,u>>24)*(1./255.);
            }
            outputData vert(uint id:SV_VertexID,uint instance:SV_InstanceID) {
                outputData o=(outputData)0;
                uint block=instance/(uint)_Density;
                uint group=block/12u;
                int section=_Contiguous!=0?(int)(block>>1):
                    (int)_VisibleRows[(group>>2)&63u][group&3u]+(int)((block>>1)%6u);
                if(section>=_Rows){o.pos=float4(2.,2.,2.,1.);return o;}
                int next=section+1==_Rows?0:section+1;
                bool rhs=(block&1u)>0;
                Row a=_Verge[section],b=_Verge[next];
                float4 span=rhs?a.right:a.left;
                if(span.y<=span.x){o.pos=float4(2.,2.,2.,1.);return o;}
                uint seed=remix((uint)section*20783u+(block&1u)*521u+(instance%(uint)_Density)*17u);
                float4 j=jitter(seed);
                float4 basis=lerp(a.tangent,b.tangent,j.x);
                float4 row=lerp(a.centre,b.centre,j.x);
                float along=j.y*(.236+.764*j.y);
                float width=lerp(span.x,span.y,along);
                bool stone=width>=span.z && width<span.w;
                float d=(rhs?1.:-1.)*(width+basis.z);
                // Invert the projection used by Road.Ground, including
                // the small length loss of an interpolated tangent.
                float2 lateral=float2(basis.y,-basis.x)*rcp(max(.001,dot(basis.xy,basis.xy)));
                float3 root=row.xyz+float3(lateral.x,-row.w,lateral.y)*d;
                float3 delta=root-_WorldSpaceCameraPos;
                float range=length(delta);
                float fade=1.-smoothstep(.38,1.,range/_Reach);
                if(fade<=.0001){o.pos=float4(2.,2.,2.,1.);return o;}
                // Match the graded base of each Blender strip, including
                // the separate inner grass margin ahead of a gravel trap.
                float outer=rhs?lerp(a.edge.y,b.edge.y,j.x):lerp(a.edge.x,b.edge.x,j.x);
                float start=span.x-.168;
                float strip=stone?max(start,span.z):start;
                float fall=_Fall.x+_Fall.y*saturate((width-strip)/max(.01,outer+_Fall.z-strip));
                if(!stone && span.z>span.x && span.z<999.)
                    fall=lerp(_Fall.w,_Fall.x,saturate((width-start)/max(.01,span.z-start)));
                float2 t=basis.xy;
                float3 surface=float3(-t.x*basis.w+t.y*row.w,1.,-t.y*basis.w-t.x*row.w);
                uint corner=id%3u,blade=id/3u;
                bool tip=corner==2u;
                float4 r=jitter(remix(seed+blade*3467u));
                float p=6.283185*j.z+(float)blade*1.5707963;
                float2 axis=float2(cos(p),sin(p));
                float2 across=axis.yx*float2(-1.,1.);
                float3 pos=root;
                float2 local;
                float height,gain;
                float2 slope=surface.xz;
                if(stone){
                    float radius=(.018+.033*j.w*j.w)*fade;
                    local=tip?(j.xy-.5)*radius*.82:radius*(corner==0u?axis:across);
                    local.y*=.767;
                    height=tip?radius*(.363+.32*j.x):-.008;
                    gain=(.65+.756*j.z)*(.798+r.y*.41)*(tip?1.194:.704);
                    surface.xz+=.441*(axis+across);
                } else {
                    float size=(.029+.049*j.w)*(.751+.53*along)*(.84+.34*r.w)*fade*(1.-.17*_Climate.x);
                    float bend=sin(root.x*.773+root.z*.471+_RaceClock*2.09)*.075;
                    float spread=(.004+.092*r.y)*fade;
                    local=axis*spread+(tip?(axis*(.065+.617*r.z)+float2(.061+bend,-.154))*size:across*(corner==0u?-.0085:.0085)*fade);
                    height=tip?size*(.714+.467*r.x):-.009;
                    gain=(.788+.392*j.z)*(tip?1.339:.778);
                    surface.xz+=.368*axis;
                }
                pos.xz+=local;
                pos.y+=height-dot(slope,local)-fall;
                o.pos=UnityWorldToClipPos(pos);o.screen=ComputeScreenPos(o.pos);
                o.p=pos;o.normal=normalize(surface);
                float3 bladeColor=lerp(_FieldColour.rgb,float3(1.18,.987,.732),saturate(_FieldColour.w+j.w*.187));
                o.tone=half4((stone?_StoneColour.rgb:bladeColor)*gain,stone?1.:0.);
                return o;
            }
            half4 frag(outputData i):SV_Target {
                float3 p=i.p;
                float3 v=_WorldSpaceCameraPos-p;float d=length(v);v/=max(d,.001);
                float3 n=normalize(i.normal);
                float3 surface=i.tone.a>.5?tex2Dlod(_Gravel,float4(p.xz*.316,0,2.6)).rgb:
                    tex2Dlod(_Grass,float4(p.xz*.237,0,2.6)).rgb;
                float3 albedo=surface*i.tone.rgb*(.764-.28*_Climate.x);
                float mask=1.;
                if(_VergeShadows>.5)mask=UNITY_SAMPLE_SCREEN_SHADOW(_VergeMask,i.screen);
                OutdoorLight env=exterior(p,n,d,mask,1.);
                float3 c=albedo*(bounce(n)*env.indirect+_SunEnergy.rgb*env.shade*saturate(dot(n,_SunDir.xyz)));
                c+=fixtureLight(p,n,v,albedo,.123,d,1.);
                if(_LightCount>.5)c+=roadLamps(p,n,v,albedo,.072,d,_Climate.x,float3(0,1,0));
                return half4(fogged(c,v,d),1);
            }
            ENDCG
        }
    }
}
