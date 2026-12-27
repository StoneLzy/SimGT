#ifndef SG_MOVING_LIGHT
#define SG_MOVING_LIGHT
// One emitter list and photometric distribution for both the atmosphere
// and the receiving road. Only their angular response differs.
Texture2D<float> _LightCells;
Texture2D<float2> _BeamPhotometry;
int _Emitters;
float4 _LightGrid;
float3 _LightEye;
float4 _LightAxis[8],_LightAcross[8],_RoadLights[8],_RoadStops[8],_BeamColour[8],_BeamObstacles[16];

// A finite shoulder models a spread of droplet sizes. The backward lobe
// remains visible on chase cameras, a forward view through lamps is stronger.
float phaseWater(float mu){
    float k=rsqrt(max(.119,1.416-1.29*mu));
    return .094+.090*k*k*k;
}
float2 shield(float4 block,float z,float x,float2 lamps){
    float f=z*block.w;
    float2 mid=lamps+(block.y-lamps)*f;
    float penumbra=.198+.049*max(0.,z-block.x);
    float2 shade=smoothstep(block.z*f-penumbra,block.z*f+penumbra,abs(mid-x));
    return lerp(1.,shade,.883*step(.00001,block.w)*smoothstep(-.53,1.63,z-block.x));
}
float3 mobile(float3 p,float3 dir){
    uint mask=_Emitters>0?(uint)_LightGrid.w:0u;
    float3 offset=p-_LightEye;
    if(_Emitters>0&&_LightGrid.z>.5&&abs(offset.y)<_LightGrid.y&&max(abs(offset.x),abs(offset.z))<79.92){
        int2 cell=(int2)((.5+offset.xz*_LightGrid.x)*64.);
        mask=(uint)(_LightCells.Load(int3(cell,0))*255.+.5);
    }
    float3 sum=0.;
    [loop]while(mask!=0u){
        int j=firstbitlow(mask);
        mask&=mask-1u;
        float4 lamp=_RoadLights[j],axis=_LightAxis[j],across=_LightAcross[j];
        float3 d=p-lamp.xyz;
        float z=dot(d,axis.xyz);
        bool front=z>0.;
        if(!front){
            lamp=_RoadStops[j];d=p-lamp.xyz;z=-dot(d,axis.xyz);
            if(z<0.||z>6.95||lamp.w+_BeamColour[j].w<=0.)continue;
        }else if(z>33.+73.*_RainState.z||lamp.w<=0.)continue;
        float x=dot(d,across.xyz);
        float span=front?axis.w:across.w;
        if(abs(x)>span+.39+z*(front?.47:1.21))continue;
        float2 led=float2(-span,span);
        float down=-dot(d,cross(axis.xyz,across.xyz));
        float4 tint=_BeamColour[j];
        float3 colour;
        float2 weights;
        if(front){
            float slope=down/(z+.204);
            if(slope<-.084||slope>.486)continue;
            float2 u=.5+sign(tint.x)*(x-led)/(.94*(z+.41));
            float y=.5+.5*slope/(.043+abs(slope));
            float2 a=_BeamPhotometry.SampleLevel(sampler_LinearClamp,float2(u.x,y),0);
            float2 b=_BeamPhotometry.SampleLevel(sampler_LinearClamp,float2(u.y,y),0);
            weights=lerp(float2(a.x,b.x),float2(a.y,b.y),tint.y);
            weights*=weights;
            #ifndef SG_GROUND_RETURN
            // A trace of scattered light extends a little above the optical
            // cutoff. No second main lobe above the low beams.
            weights+=.009*exp2(-390.*slope*slope)*saturate(1.-abs(x-led)/(.23+z*.39));
            #endif
            weights*=shield(_BeamObstacles[j*2],z,x,led)*shield(_BeamObstacles[j*2+1],z,x,led);
            float range=1.-smoothstep(17.+43.*_RainState.z,33.+73.*_RainState.z,z);
            colour=float3(abs(tint.x),1.,tint.z)*lamp.w*range*lerp(634.,996.,_RainState.z);
        }else{
            float spanStop=.22+z*1.21;
            float2 delta=x-led;
            weights=exp2(-3.*(delta*delta+down*down*2.5)/(spanStop*spanStop));
            colour=(float3(1.,.014,.0029)*lamp.w*2.94+float3(1.,.887,.694)*tint.w)*
                smoothstep(.015,.33,z)*(1.-smoothstep(1.31,5.37,z));
        }
        float2 l2=max(.0001,dot(d,d)+span*span-2.*x*led);
        float2 mu=(dot(across.xyz,dir)*led-dot(d,dir))*rsqrt(l2);
        #ifdef SG_GROUND_RETURN
        // Here dir is the actual surface normal. Integrate incident energy
        // on diffuse bitumen. The narrow retroreflective and wet mirror
        // lobes seen by the primary camera do not feed a diffuse bounce.
        float energy=dot(weights*saturate(mu),rcp(l2+(front?3.91:.56)));
        sum+=colour*energy;
        #else
        float2 phase=float2(phaseWater(mu.x),phaseWater(mu.y));
        float energy=dot(weights*phase,rcp(l2+(front?4.4:.634)));
        float incidence=front?lerp(.31,.953,smoothstep(-.926,.22,dot(-dir,axis.xyz))):.61;
        sum+=incidence*colour*(energy/(1.+energy*(front?126.:1.11)));
        #endif
    }
    return sum;
}
#endif
