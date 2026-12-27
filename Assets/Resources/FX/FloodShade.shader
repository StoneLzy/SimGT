Shader "SimGT/Projection under floodlights"
{
    SubShader
    {
        Pass
        {
            ZWrite Off ZTest Always Cull Off Blend One One
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "BodyFields.cginc"
            float4 _RoadPoint[8],_RoadRight[8],_RoadAlong[8],_CasterArea;
            float4 _LocalRoad[8],_LocalRight[8],_LocalAlong[8];
            float4 _ActiveHead[40],_Penumbra[40],_Stamp[40];
            struct vertOut {
                float4 pos:SV_POSITION;
                float4 ground:TEXCOORD0;
                nointerpolation float4 lamp:TEXCOORD1;
                nointerpolation float4 block:TEXCOORD2;
                nointerpolation float3 lens:TEXCOORD3;
            };
            vertOut vert(uint index:SV_VertexID){
                vertOut o;
                uint i=index/6;
                uint k=index%6;
                float2 corner=float2(k==1||k==2||k==4?1.:0.,k==2||k==4||k==5?1.:0.);
                float4 info=_Stamp[i],size=_Penumbra[i];
                uint c=(uint)info.x;
                float4 p=_RoadPoint[c],side=_RoadRight[c],along=_RoadAlong[c];
                float2 q=lerp(size.xy,size.zw,corner);
                float3 world=p.xyz+q.x*side.xyz+q.y*along.xyz;
                float3 local=_LocalRoad[c].xyz+q.x*_LocalRight[c].xyz+q.y*_LocalAlong[c].xyz;
                o.ground=float4(local,world.y);
                o.lamp=_ActiveHead[i];
                o.block=bodyPage((uint)p.w,side.w);
                o.lens=info.yzw;
                float2 uv=(world.xz-_CasterArea.xy)*_CasterArea.z;
                o.pos=float4(2.*uv-1.,.1,1.);
                #if UNITY_UV_STARTS_AT_TOP
                    o.pos.y=-o.pos.y;
                #endif
                return o;
            }
            float2 frag(vertOut i):SV_Target {
                float shade=lampSilhouette(i.ground.xyz,i.lamp.xyz,i.block,i.lens);
                // Premultiplied receiver altitude prevents cross-deck
                // shadows at circuits crossing over their own roads.
                return float2(1.,i.ground.w)*(shade*i.lamp.w);
            }
            ENDCG
        }
    }
}
