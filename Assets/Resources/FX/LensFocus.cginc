#ifndef SIMGT_LENS_FOCUS
#define SIMGT_LENS_FOCUS
// All radii are signed and measured in full-size output pixels. The
// focused surface stays in the full-resolution source, including subpixel
// tramlines, lamp lenses and glass. Defocused light is gathered separately.
float2 _SignedRadii;
sampler2D _LensDisc;

half4 exposeNegative(FrameUV i):SV_Target{
    float2 uv=i.uv;
    float z=eyeDepthAt(uv);
    float3 c=read(uv);
    if(_SpeedRay.x>.001)c=motionResolve(uv,c);
    float light=saturate(.49*max(c.r,max(c.g,c.b)));
    c*=lerp(occlusion(uv),1.,light*light);
    float circle=_SignedRadii.x*(1.-_FilmControls.w/max(.01,z));
    return half4(c,clamp(circle,-_SignedRadii.y,_SignedRadii.y));
}

half4 reduceFocus(FrameUV i):SV_Target{
    // Compact four full-resolution samples without letting a sharply
    // focused bonnet pollute a bright patch of sky directly behind it.
    float2 off=_MainTex_TexelSize.xy*.5;
    float4 a=tex2D(_MainTex,i.uv+off);
    float4 b=tex2D(_MainTex,i.uv-off);
    float4 c=tex2D(_MainTex,i.uv+float2(-off.x,off.y));
    float4 d=tex2D(_MainTex,i.uv+float2(off.x,-off.y));
    float4 radii=float4(a.w,b.w,c.w,d.w);
    float side=dot(radii,float4(.25,.25,.25,.25))>=0.?1.:-1.;
    float front=max(max(side*a.w,side*b.w),max(side*c.w,side*d.w));
    float4 w=saturate(1.-abs(front-side*radii)*.513);
    return (a*w.x+b*w.y+c*w.z+d*w.w)*rcp(max(.001,w.x+w.y+w.z+w.w));
}

// Roots on three annuli, with the outer samples inscribed in a rounded
// nine-leaf aperture. Fixed pupil in sensor coordinates, so a stationary
// replay frame never sparkles when the render clock advances.
static const float2 pupilSamples[35]={
    float2(0.315040,0.061569),
    float2(0.104200,0.303617),
    float2(-0.210840,0.242048),
    float2(-0.315040,-0.061569),
    float2(-0.104200,-0.303617),
    float2(0.210840,-0.242048),
    float2(0.551225,0.285993),
    float2(0.309100,0.538607),
    float2(-0.031161,0.620218),
    float2(-0.361530,0.504913),
    float2(-0.577115,0.229302),
    float2(-0.609470,-0.119110),
    float2(-0.448323,-0.429706),
    float2(-0.144836,-0.603874),
    float2(0.204635,-0.586315),
    float2(0.489136,-0.382606),
    float2(0.618339,-0.057422),
    float2(0.766139,0.461401),
    float2(0.558478,0.691094),
    float2(0.290314,0.845918),
    float2(-0.016408,0.888391),
    float2(-0.321352,0.834622),
    float2(-0.583616,0.670001),
    float2(-0.782655,0.432796),
    float2(-0.877744,0.138109),
    float2(-0.877744,-0.171540),
    float2(-0.761166,-0.458405),
    float2(-0.562127,-0.695610),
    float2(-0.288429,-0.840427),
    float2(0.016515,-0.894197),
    float2(0.319266,-0.829203),
    float2(0.587430,-0.674379),
    float2(0.777574,-0.429986),
    float2(0.883480,-0.139011),
    float2(0.872046,0.170426)
};

half4 developDisc(FrameUV i):SV_Target{
    float4 centre=tex2D(_MainTex,i.uv);
    float rad=abs(centre.w);
    if(rad<1.14)return centre;
    float scale=rad*.5;
    float2 axis=(i.uv-.5)*float2(1.52,1.);
    float signCoc=centre.w>=0.?1.:-1.;
    // Overlap the bilinear footprints on small discs. The spacing and
    // acceptance vary continuously as focus racks through the background.
    float3 sum=centre.rgb;
    float weight=1.;
    float2 delta=_MainTex_TexelSize.xy*scale;
    int taps=rad<2.41?6:rad<4.23?17:35;
    [loop]for(int j=0;j<taps;j++){
        float2 rayPos=pupilSamples[j];
        float projected=dot(rayPos,axis);
        rayPos-=axis*projected*.263;
        float2 p=i.uv+rayPos*delta;
        float4 value=tex2Dlod(_MainTex,float4(p,0,0));
        float margin=signCoc*value.w-rad*length(rayPos);
        float gate=saturate(.538+margin*.57);
        float density=j<6?1.:j<17?smoothstep(2.41,3.21,rad):smoothstep(4.23,5.17,rad);
        // Keep the far background out of a foreground disc. A specular
        // emitter spreads with its radiance intact before colour mapping.
        float w=gate*density*saturate(.16+signCoc*value.w);
        sum+=value.rgb*w;weight+=w;
    }
    return half4(sum/weight,centre.w);
}

float3 receiveFocus(float2 uv,float4 c){
    float radius=abs(c.w);
    if(radius<.39)return c.rgb;
    float4 bloom=tex2D(_LensDisc,uv);
    float match=saturate(1.-abs(c.w-bloom.w)/max(1.35,radius));
    float layer=smoothstep(1.48,3.23,radius)*match;
    float3 base=c.rgb;
    if(layer<.968){
        float2 stepUV=_MainTex_TexelSize.xy*min(1.34,.49*radius);
        float3 v=c.rgb;
        float weight=1.;
        [unroll]for(int j=0;j<4;j++){
            float2 dir=float2((j&1)!=0?1.:-1.,(j&2)!=0?1.:-1.);
            float4 other=tex2Dlod(_MainTex,float4(uv+dir*stepUV,0,0));
            float w=saturate(1.-abs(c.w-other.w)*.573);
            v+=other.rgb*w;weight+=w;
        }
        base=lerp(c.rgb,v/weight,smoothstep(.39,1.35,radius));
    }
    return lerp(base,bloom.rgb,layer);
}
#endif
