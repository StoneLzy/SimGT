#ifndef SIMGT_PAINT_ZONES
#define SIMGT_PAINT_ZONES
// All vinyl and masks are under the original clear coat. Never touch
// glazing, tyres, number plates, mesh grilles or lamp emissions.
Texture2D<float4> _Transfers;
float4 _Bonnet,_Canopy,_CaliperInk;
float4 _PanelFlags; // atlas enabled, any mask, rear overhang, roof element

float3 sgPanels(float3 p,float3 n,float3 colour){
    UNITY_BRANCH if(_PanelFlags.y>.5){
        float3 face=normalize(mul((float3x3)unity_WorldToObject,n));
        float2 xz=float2(p.x/_Kit.z,(p.z-_PanelFlags.z)/_CarLength-.5);
        float height=p.y/_Kit.w;
        float bonnet=smoothstep(.12,.128,xz.y)*(1.-smoothstep(.437,.447,xz.y))*
            (1.-smoothstep(.349,.361,abs(xz.x)))*smoothstep(.414,.596,face.y)*
            (1.-smoothstep(.706,.726,height));
        float canopy=max(_PanelFlags.w,smoothstep(.838,.859,height)*smoothstep(.16,.456,face.y));
        colour=lerp(colour,_Bonnet.rgb,_Bonnet.a*bonnet);
        colour=lerp(colour,_Canopy.rgb,_Canopy.a*canopy);
    }
    return colour;
}
float3 sgTransfers(float3 p,float3 n,float3 colour){
    UNITY_BRANCH if(_PanelFlags.x>.5){
        // Dominant local plane, not camera projection. Use gradients in the
        // chosen plane to avoid a blurry stripe on panel transitions.
        float3 face=abs(normalize(mul((float3x3)unity_WorldToObject,n)));
        float3 u=float3(p.x/_Kit.z,p.y/_Kit.w-.5,(p.z-_PanelFlags.z)/_CarLength-.5);
        float3 du=ddx(u),dv=ddy(u);
        float2 uv,dx,dy;
        float4 tile;
        if(face.y>face.x && face.y>face.z){
            tile=float4(0,.5,.5,.5);
            uv=u.xz;dx=du.xz;dy=dv.xz;
        }else if(face.x>=face.z){
            float2 mirror=float2(p.x<0.?-1.:1.,1.);
            tile=float4(0,p.x<0.?0.:.25,1.,.25);
            uv=u.zy*mirror;dx=du.zy*mirror;dy=dv.zy*mirror;
        }else{
            float2 mirror=float2(u.z>=0.?-1.:1.,1.);
            tile=float4(.5,u.z>=0.?.5:.75,.5,.25);
            uv=u.xy*mirror;dx=du.xy*mirror;dy=dv.xy*mirror;
        }
        float2 st=tile.xy+clamp(uv+.5,.003,.997)*tile.zw;
        float4 coat=_Transfers.SampleGrad(sampler_LinearClamp,st,dx*tile.zw,dy*tile.zw);
        float coverage=(1.-smoothstep(.492,.5,max(abs(uv.x),abs(uv.y))))*
                (1.-smoothstep(.016,.052,max(length(dx),length(dy))));
        colour=colour*(1.-coat.a*coverage)+coat.rgb*coverage;
    }
    return colour;
}
#endif
