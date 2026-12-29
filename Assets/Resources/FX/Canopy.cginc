#ifndef SIM_CANOPY_INCLUDED
#define SIM_CANOPY_INCLUDED
float4 _GroveA,_GroveB,_LeafTints,_Twig;

// The old square quadrants encode a deterministic variety and the
// vertex tint is constant across every plane of each tree. Recover
// that seed without evaluating object positions or view direction.
float3 canopyAddress(float2 uv,float3 colour){
    uint3 t=(uint3)round(saturate(colour)*255.);
    uint old=(uint)floor(uv.x*4.);
    uint key=t.x|(t.y<<8)|(t.z<<16)|(old<<24);
    key^=key>>16;key*=0x7feb352du;key^=key>>15;
    uint choice=key&3u;
    float group=(key&4u)==0u?_GroveA[choice]:_GroveB[choice];
    float id=group<8.?group*4.+(float)((key>>3)&3u):group-8.;
    float2 cell=float2(id-8.*floor(id*.125),floor(id*.125));
    float2 st=(uv-float2(old*.25+.0004,.502))*float2(1./.2492,1./.497);
    float flip=(key&64u)==0u?1.:-1.;
    st.x=.5+flip*(st.x-.5);
    // Preserve the stem at the planting point. The inset also keeps
    // frac() stable on the outermost covered texels of a distant crown.
    float2 address=(cell+.002+.996*st)*float2(.125,.25);
    float slim=(id>=4.&&id<12.)||(id>=24.&&id<26.)?1.78:1.;
    return float3(address,slim*flip);
}

// The curved 3x3 branch grids carry their longitudinal coordinate in
// alpha (0, 127, 255). This avoids ambiguity at the old half-atlas seam.
float2 twigAddress(float2 uv,float longitudinal){
    float id=_Twig[(uint)floor(uv.x*4.)];
    float2 cell=float2(id-8.*floor(id*.125),floor(id*.125));
    float2 st=float2(frac(uv.x*4.),.002+.498*round(longitudinal*2.));
    return (cell+st)*float2(.125,.25);
}

float leafCoverage(float a,float green,float2 uv,float projected,float cutoff,float depthOnly){
    // Visibility and alpha reconstruction are different filters. Applying
    // the cutoff *after* foreshortening made every interior texel disappear
    // together on a grazing turn. Integrate the two coverages separately.
    float span=clamp(fwidth(a)*.943,.143,.806);
    float alpha=saturate((a-cutoff)/span+.5);
    // Each 512-pixel tile is part of the 8 by 4 atlas. Once a pixel
    // spans several source texels the mip already integrates small gaps.
    // Preserve that coverage rather than sharpening it again according
    // to a different 2 by 2 group of screen samples on every frame.
    float2 grid=uv*float2(4096.,2048.);
    float2 dx=ddx(grid),dy=ddy(grid);
    float minified=smoothstep(.6,4.,max(dot(dx,dx),dot(dy,dy)));
    float halfBand=a<cutoff?cutoff:1.-cutoff;
    float integrated=saturate(.5+(a-cutoff)/max(.001,halfBand*1.64));
    alpha=lerp(alpha,integrated,minified);
    float offset=.129*(frac(uv.x*8.)-.5)+.133*(frac(uv.y*4.)-.5)+.26*(green-.13);
    float openness=smoothstep(.092+offset,.552+offset,projected);
    // In shadow/depth captures there is no sample mask. Thin branches
    // still need to disappear progressively in the light's own direction.
    float threshold=depthOnly>.5||_LensGrade<.5||_ReflectPass>.5||_EnvPass>.5?.48:.074;
    alpha*=openness;
    clip(alpha-threshold);
    return alpha;
}

float3 canopyLight(float3 tex,float3 colour,float3 n,float3 v,float2 uv,float sway,float kind,OutdoorLight site){
    float3 light=_SunDir.xyz;
    float facing=dot(n,v);
    float edge=abs(facing);
    float top,wrap,gloss;
    if(kind<.5){
        // The projected crown has a curved diffuse normal, with the
        // eye-side coordinate consistent even in a reflected view.
        float2 q=frac(uv*float2(8.,4.));
        float x=(q.x-.5)*2.72*sway*facing;
        float uplift=(q.y-.517)*2.86;
        float3 shell=normalize(float3(v.x-x*v.z,uplift,v.z+x*v.x)+float3(0,.00001,0));
        top=saturate((q.y-.121)*1.148);
        wrap=saturate(dot(shell,light)*.634+.369);
        gloss=.14*wrap*wrap;
    }else{
        // A spray has only one canopy normal even when its blades are
        // seen through the back. Fold the rough lobe instead of showing
        // the flat specular reflection of the underlying alpha quad.
        top=saturate(sway*.824+.073);
        wrap=saturate(.344+.39*abs(dot(n,light))+.15*top);
        float shine=abs(dot(n,normalize(v+light+1.e-5)));
        gloss=shine*shine*shine*shine*.22*edge;
    }
    float back=saturate(dot(-v,light));
    float tissue=back*back*(.145+.16*top)*(.54+.46*edge);
    float3 sky=_SkyEnergy.rgb*site.indirect*(.718+.369*top);
    float3 scatter=float3(.741,1.,.505)*tissue;
    float3 sun=_SunEnergy.rgb*(.087+site.shade*(.154+.439*wrap+scatter));
    float3 base=colour*tex;
    float grey=dot(base,float3(.2126,.7152,.0722));
    // Preserve natural variations in chroma without fluorescent greens
    // when warm afternoon sunlight hits yellow new growth.
    base=lerp(base,grey,.109);
    float3 sheen=_SunEnergy.rgb*site.shade*gloss*(.013+.023*_Climate.x)*saturate(grey*13.);
    return base*(sky+sun)+sheen;
}
#endif
