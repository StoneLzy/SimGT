#ifndef SG_LAMP_AIR
#define SG_LAMP_AIR

#include "UnityCG.cginc"
#include "RainDepth.cginc"

UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
sampler3D _RainCell;
float4 _Slices,_LensPath;
float _ApertureAir;
float4 _Mist;
float _DryAerosol,_ClearFraction;
float4 _RoadLights[8],_LightAxis[8],_LightAcross[8],_BeamColour[8],_BeamObstacles[16],_BeamPort[10];
float _LightCount;

// One draw for the whole field. Render only the exits of the 16 bounded
// frusta. The triangles neither contain an image nor define the fog depth.
struct PortSample {
    float4 pos:SV_POSITION;
    nointerpolation float4 from:TEXCOORD0;
    nointerpolation float4 lamp:TEXCOORD1;
    nointerpolation float4 frame:TEXCOORD2;
    nointerpolation float4 side:TEXCOORD3;
    nointerpolation float4 stop0:TEXCOORD4;
    nointerpolation float4 stop1:TEXCOORD5;
    nointerpolation float4 vertical:TEXCOORD6;
};
static const uint portFaces[36]={
    0,2,3,0,3,1,4,5,7,4,7,6,1,3,7,1,7,5,
    0,4,6,0,6,2,2,6,7,2,7,3,0,1,5,0,5,4
};
#define PORT_END 9.25
PortSample portVertex(uint id:SV_VertexID){
    PortSample o=(PortSample)0;
    o.pos=float4(0.,0.,-1.,1.);
    uint j=id/72;
    if(_ApertureAir<=0.||j>=(uint)_LightCount)return o;
    float4 head=_RoadLights[j];
    if(head.w<.001)return o;
    float4 axis=_LightAxis[j];
    float3 side=_LightAcross[j].xyz;
    float3 up=cross(axis.xyz,side);
    float offset=(id%72<36?-1.:1.)*axis.w;
    float exitShift=_BeamPort[8+(j>>2)][j&3u];
    float3 lens=head.xyz+side*offset+axis.xyz*(sign(offset)*exitShift);
    float3 rel=_WorldSpaceCameraPos-lens;
    float3 eye=float3(dot(rel,side),dot(rel,up),dot(rel,axis.xyz));
    // No additive veil in the rear, cockpit or chase view of the source car.
    float incidence=eye.z*rsqrt(max(.001,dot(eye,eye)));
    float strength=smoothstep(-.22,.16,incidence);
    if(strength<=0.)return o;
    float4 port=_BeamPort[j],colour=_BeamColour[j];
    // From the side the eye traverses a much thinner column and sees
    // mostly the broad shoulder from the fluted glass.
    float oblique=1.-smoothstep(.78,.977,incidence);
    // Close to the optical axis the camera is inside the beam. Dry air
    // should reveal its shoulder without a full-frame wash over the car.
    float intoLens=smoothstep(.82,.974,incidence)*(1.-smoothstep(6.,16.,length(eye)));
    float shoulder=lerp(1.,lerp(1.28,.196,intoLens),_ClearFraction);
    // Older fluted covers distribute some flux beyond the projector axis.
    // Preserve the warm filament's lower road power and soften only its
    // lateral presentation, where the driver is seeing the edge of the beam.
    shoulder*=1.+.36*oblique*colour.y*_ClearFraction;
    o.lamp=float4(abs(colour.x),1.,colour.z,head.w*strength*(1.+1.18*oblique)*shoulder);
    o.from=float4(eye,port.x);
    // Transform the frame once per frustum, not once per covered sample.
    o.frame=float4(mul((float3x3)UNITY_MATRIX_V,axis.xyz),port.y);
    o.side=float4(mul((float3x3)UNITY_MATRIX_V,side),offset);
    o.vertical=float4(mul((float3x3)UNITY_MATRIX_V,up),1.-smoothstep(5.,12.,length(eye)));
    o.stop0=_BeamObstacles[j*2];o.stop1=_BeamObstacles[j*2+1];
    // Preserve the silhouette's near face for the near-field integral.
    o.stop0.w=port.z;o.stop1.w=port.w;
    uint k=portFaces[id%36];
    float z=k>=4?PORT_END:0.;
    float x=((k&1u)!=0u?1.:-1.)*(.339*(port.x+z));
    float y=((k&2u)!=0u?1.:-1.)*(.195*port.x+.267*z);
    float3 q=lens+z*axis.xyz+side*x+up*(y-z*(.091+port.y));
    o.pos=UnityWorldToClipPos(q);
    return o;
}

// A ray crossing an expanding elliptical light field. Parameterising it in
// the aperture's tangent plane absorbs inverse-square falloff exactly:
// d(t/(z0+t*dz)) = z0 dt / (z0+t*dz)^2. In this plane the footprint is a
// straight segment. Clip it to the ellipse, then integrate (1-r^2)^2 by a
// three-point Gauss rule. No depth slicing, stochastic steps or temporal lag.
float portIntegral(float2 a,float2 b,out float centre){
    float2 d=b-a;
    float dd=max(1.e-10,dot(d,d));
    float t=-dot(a,d)/dd;
    float2 foot=a+d*t;
    float arc=sqrt(saturate(1.-dot(foot,foot))/dd);
    float2 ends=saturate(t+float2(-arc,arc));
    centre=.5*(ends.x+ends.y);
    float span=ends.y-ends.x;
    float2 c=a+centre*d;
    float2 k=d*(span*.38729833462);
    float3 w=saturate(1.-float3(dot(c-k,c-k),dot(c,c),dot(c+k,c+k)));
    return span*dot(w*w,float3(.27777778,.44444444,.27777778));
}
float portBaffle(float4 wall,float shift,float2 at){
    if(wall.w<=0.||wall.w>=PORT_END+.32)return 1.;
    float forward=max(.01,at.y);
    float across=shift+at.x*wall.w/forward;
    float gap=abs(across-wall.y)-wall.z;
    return lerp(1.,smoothstep(-.13,.14,gap),smoothstep(wall.w-.32,wall.w+.25,forward));
}
half4 portPixel(PortSample i):SV_Target {
    float2 st=i.pos.xy/_ScreenParams.xy;
    float2 ndc=st*2.-1.;
    #if UNITY_UV_STARTS_AT_TOP
        ndc.y=-ndc.y;
    #endif
    float2 xy=(ndc+UNITY_MATRIX_P._m02_m12)/UNITY_MATRIX_P._m00_m11;
    float3 view=float3(xy,-1.);
    float scale=length(view);
    float3 dir=float3(dot(view,i.side.xyz),dot(view,i.vertical.xyz),dot(view,i.frame.xyz))/scale;
    float3 eye=i.from.xyz;
    float v=i.from.w;
    float depth=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,st));
    // Clip the entire integration range before evaluating density. A nearer
    // opaque car can hide half a shaft, not just the lamp at its far end.
    float3 inv=lerp(-1.,1.,step(0.,dir))/max(abs(dir),1.e-6);
    float3 a=(float3(-3.5,-3.5-PORT_END*i.frame.w,0.)-eye)*inv;
    float3 b=(float3( 3.5, 1.9,PORT_END)-eye)*inv;
    float3 lo=min(a,b),hi=max(a,b);
    float begin=max(max(lo.x,lo.y),max(.32,lo.z));
    float end=min(min(hi.x,hi.y),min(depth*scale,hi.z));
    if(!(end>begin))return 0.;
    float3 p=eye+begin*dir,q=eye+end*dir;
    float2 r=rcp(max(.07,float2(p.z,q.z)+v));
    float2 u0=float2(p.x,p.y+(.022+i.frame.w)*p.z)*r.x;
    float2 u1=float2(q.x,q.y+(.022+i.frame.w)*q.z)*r.y;
    // An opaque object may have cut off the entire illuminated part. In
    // tangent space both lobes project to straight segments. Test their
    // conservative supports before doing either quadrature.
    float2 lower=min(u0,u1),upper=max(u0,u1);
    [branch]if(lower.x>.338||upper.x<-.338||lower.y>.187||upper.y<-.312)return 0.;
    float c0,c1;
    // With the eye inside the near shaft, the coarse rain grid already
    // resolves much of its skirt. Only restore the tighter missing core.
    float nearEye=i.vertical.w;
    float2 focus=lerp(float2(4.25,6.04),float2(4.78,6.67),nearEye);
    // One ellipse at the lens, widening in 3D. The visible core in dry air
    // is tighter than the broad lobe lifted by spray. Limit the angle, not
    // the length, to retain an unbroken path from the cover to the asphalt.
    focus*=lerp(float2(1.,1.),float2(1.35,1.47),_ClearFraction);
    float core=portIntegral(u0*focus,u1*focus,c0);
    // The volume opens a little above the optical axis. Keep the
    // road pool at its old elevation and the surface cutoff unchanged.
    u0.y+=.121*p.z*r.x;u1.y+=.121*q.z*r.y;
    float pool=(.219-.076*nearEye)*lerp(1.,.17,_ClearFraction)
              *portIntegral(u0*float2(2.96,5.76),u1*float2(2.96,5.76),c1);
    float area=core+pool;
    if(!(area>1.e-6))return 0.;
    float t=(core*c0+pool*c1)/area;
    float sampleT=lerp(begin,end,t*r.y/lerp(r.x,r.y,t));
    float3 samplePos=eye+dir*sampleT;
    float occlusion=portBaffle(i.stop0,i.side.w,samplePos.xz)*portBaffle(i.stop1,i.side.w,samplePos.xz);
    float gain=occlusion*(1.-smoothstep(4.4,PORT_END,samplePos.z));
    // Reuse the existing air grid for precipitation, tunnels, cover and
    // extinction. Undo only cell thickness, not the attenuation to the eye.
    float opticalDepth=sampleT/scale*_Slices.z;
    if(opticalDepth>=1.||gain<=0.)return 0.;
    // On a clear circuit a short path through dry air needs only the
    // circuit's existing extinction, with no volumetric grid or haze pass.
    float path=max(0.,sampleT-3.);
    path-=min(path,_LensPath.x)*_LensPath.y;
    float rho=_DryAerosol*exp2(-_Mist.w*path);
    #ifndef SG_DRY_PORT
    float slice=rainSlice(saturate(opticalDepth));
    float2 cell=rainDepth(slice,rcp(_Slices.w));
    float ds=max(.01,cell.y*scale/_Slices.z);
    float2 uv=.5+.5*float2(ndc.x,ndc.y*_ProjectionParams.x);
    float density=tex3Dlod(_RainCell,float4(uv,slice,0.)).a;
    float span=max(.25,ds*.5);
    float nearPath=1.-smoothstep(_LensPath.x-span,_LensPath.x+span,max(0.,sampleT-3.));
    float thick=ds*(1.-_RainAxis.w*_LensPath.y*nearPath);
    // Cross-fade through rain onset without combining two fog layers.
    rho=max(rho,density/max(.01,thick));
    #endif
    // Water favours light travelling towards the eye. The wider term
    // describes multiple scattering in sheets of rain at oblique angles.
    float k=rsqrt(max(.13,1.452+1.34*dir.z));
    float phase=.267+.089*k*k*k;
    // Looking down a following car's beam, the weather volume already
    // accounts for its broad backscatter. Fade the extra optical core
    // along the ray, leaving oncoming and profile views unchanged.
    phase*=1.-.86*smoothstep(.57,.96,dir.z);
    float strength=(end-begin)*r.x*r.y*area*gain;
    // A short bright throat helps the eye follow the beam back to the
    // luminous cover even against a sunlit body panel.
    float exitWeight=1.+.46*_ClearFraction*(1.-smoothstep(.06,.8,samplePos.z));
    float energy=strength*phase*rho*i.lamp.w*_ApertureAir*exitWeight;
    float roll=1.-smoothstep(.87,1.,opticalDepth);
    return half4(i.lamp.rgb*(roll*energy/(1.+energy*1.93)),0.);
}
#endif
