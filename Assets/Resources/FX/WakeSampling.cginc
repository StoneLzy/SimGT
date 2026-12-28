#ifndef SG_WAKE_SAMPLING
#define SG_WAKE_SAMPLING

// Both paths reconstruct the same premultiplied column against the same
// opaque silhouette. Keep the moments on exactly the same footprint.
float4 _VeilGrid;
Texture2D<float4> _WheelVeil;
#if defined(SG_WAKE_GLASS) || defined(SG_LAYERED_WAKE)
Texture2D<float2> _VeilMoments;
#endif
#ifdef SG_WAKE_GLASS
Texture2D<float> _CameraDepthTexture;
#else
SamplerState sampler_LinearClamp;
UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
#endif

float wakeDepth(float2 uv){
    #ifdef SG_WAKE_GLASS
    // Reuse the window family's linear sampler for the two veil textures.
    // A point depth fetch needs no additional hardware sampler.
    int2 p=(int2)clamp(uv*_ScreenParams.xy,0.,_ScreenParams.xy-1.);
    return LinearEyeDepth(_CameraDepthTexture.Load(int3(p,0)));
    #else
    return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture,float4(uv,0,0)));
    #endif
}

float4 wakeColumn(float2 uv,out float2 moments){
    moments=0.;
    float4 coarse=_WheelVeil.SampleLevel(sampler_LinearClamp,uv,0.);
    if(coarse.a<.002)return coarse;
    float z=wakeDepth(uv);
    if(z<.84)return 0.;
    #ifdef SG_WAKE_GLASS
    moments=_VeilMoments.SampleLevel(sampler_LinearClamp,uv,0.).rg;
    #endif
    // Evaluate the actual four footprint depths. A steep road can still
    // be continuous, and cutouts narrower than a quad can be sharp.
    float2 p=uv*_VeilGrid.zw-.5;
    float2 f=frac(p);
    float2 a=(floor(p)+.5)*_VeilGrid.xy;
    float2 b=a+float2(_VeilGrid.x,0.);
    float2 c=a+float2(0.,_VeilGrid.y);
    float2 d=a+_VeilGrid.xy;
    float4 distances=float4(wakeDepth(a),wakeDepth(b),wakeDepth(c),wakeDepth(d));
    float4 dz=abs(distances-z)/max(.92,z);
    if(all(dz<.038))return coarse;
    float4 confidence=1.-smoothstep(.038,.144,dz);
    float4 weights=float4(1.-f.x,f.x,1.-f.x,f.x)*float4(1.-f.y,1.-f.y,f.y,f.y)*confidence;
    float weight=dot(weights,1.);
    float4 sum=_WheelVeil.SampleLevel(sampler_LinearClamp,a,0.)*weights.x+
               _WheelVeil.SampleLevel(sampler_LinearClamp,b,0.)*weights.y+
               _WheelVeil.SampleLevel(sampler_LinearClamp,c,0.)*weights.z+
               _WheelVeil.SampleLevel(sampler_LinearClamp,d,0.)*weights.w;
    float support=max(0.,.012-weight);
    [branch]if(support>0.&&all(distances>z)){
        // Thin trim can lie between all four low-resolution depth taps.
        // Recover only a foreground column whose centre and optical width
        // place it in front of this surface. Never borrow a rear plume.
        #if defined(SG_WAKE_GLASS) || defined(SG_LAYERED_WAKE)
            #if defined(SG_WAKE_GLASS)
                float2 raw=moments;
            #else
                float2 raw=_VeilMoments.SampleLevel(sampler_LinearClamp,uv,0.).rg;
            #endif
            float2 m=raw/max(coarse.a,.002);
            float focus=min(150.,length(_LookFocus-_WorldSpaceCameraPos));
            float width=sqrt(max(.0025,m.y-m.x*m.x));
            // Depth is axial. The integrator records radial path lengths.
            float2 ndc=uv*2.-1.;
            #if UNITY_UV_STARTS_AT_TOP
                ndc.y=-ndc.y;
            #endif
            float2 slope=(ndc+UNITY_MATRIX_P._m02_m12)/UNITY_MATRIX_P._m00_m11;
            float gap=z*sqrt(1.+dot(slope,slope))-focus-m.x;
            support*=smoothstep(width*.25,width*1.50,gap);
        #else
            support=0.;
        #endif
    }
    #ifdef SG_WAKE_GLASS
    float2 stats=_VeilMoments.SampleLevel(sampler_LinearClamp,a,0.).rg*weights.x+
                 _VeilMoments.SampleLevel(sampler_LinearClamp,b,0.).rg*weights.y+
                 _VeilMoments.SampleLevel(sampler_LinearClamp,c,0.).rg*weights.z+
                 _VeilMoments.SampleLevel(sampler_LinearClamp,d,0.).rg*weights.w;
    moments=(stats+moments*support)/max(.012,weight);
    #endif
    return (sum+coarse*support)/max(.012,weight);
}

#ifdef SG_WAKE_GLASS
float3 veilAtGlass(float3 glass,float2 pixel,float distanceToGlass){
    [branch]if(_VeilGrid.w>0.&&_InStudio<.5&&_ReflectPass<.5&&_EnvPass<.5){
        float2 moments;
        float4 air=wakeColumn(pixel/_ScreenParams.xy,moments);
        if(air.a>.002){
            // The two raw moments include the same transmittance as the
            // colour. Their origin follows the subject, retaining precision
            // through long lenses in the half-float target.
            float focus=min(150.,length(_LookFocus-_WorldSpaceCameraPos));
            float2 m=moments/air.a;
            float width=sqrt(max(.0025,m.y-m.x*m.x));
            float front=smoothstep(-1.68*width,1.68*width,distanceToGlass-focus-m.x);
            // The veil is already composited. Reapply only its foreground
            // fraction to the pane itself. Full front coverage gives exactly
            // air.rgb + (1-air.a)*glass. Rear coverage leaves the pane intact.
            glass+=front*(air.rgb-air.a*glass);
        }
    }
    return glass;
}
#endif
#endif
