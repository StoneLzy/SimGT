#ifndef SIMGT_PRINT_LAYER
#define SIMGT_PRINT_LAYER
// Scene-linear inputs from the main camera only. The rear mirrors and
// environment probes must remain continuous radiance for the clear coat.
float4 _InkView; // monochrome, motion, time on tape, vertical lens scale
float lineGate(float x,float y,float aa){
    return smoothstep(y-aa,y+aa,x);
}
float pressLevel(float y){
    float aa=clamp(fwidth(y)*.61,.015,.068);
    return .059+.125*lineGate(y,.133,aa)+.139*lineGate(y,.248,aa)
        +.191*lineGate(y,.416,aa)+.147*lineGate(y,.583,aa)
        +.161*lineGate(y,.742,aa)+.164*lineGate(y,.899,aa);
}
float inkContrast(float2 uv){
    float3 rgb=max(0.,tex2Dlod(_MainTex,float4(uv,0.,0.)).rgb);
    return log2(.059+dot(rgb,Y709));
}
float penShade(float2 p,float duty){
    float phase=p.x*.824+p.y*.567;
    float dx=max(.061,.58*fwidth(phase));
    return 1.-smoothstep(duty-dx,duty+dx,abs(frac(phase+.5)-.5));
}
float inkContour(float2 uv,float z){
    // A second difference in reciprocal depth rejects the perspective
    // slope of a flat stretch of road, even under a very low chase camera.
    float2 stride=abs(_MainTex_TexelSize.xy)*clamp(_MainTex_TexelSize.w/965.,1.,2.42);
    float2 x=float2(stride.x,0),y=float2(0,stride.y);
    float4 inverseZ=rcp(max(.015,float4(eyeDepthAt(uv+x),eyeDepthAt(uv-x),
                                        eyeDepthAt(uv+y),eyeDepthAt(uv-y))));
    float2 bend=abs(z*(inverseZ.xz+inverseZ.yw)-2.);
    float edge=max(bend.x,bend.y);
    float lens=saturate(z*_InkView.w*.016);
    float strength=smoothstep(.014,.083,edge)*(1.-.78*lens);
    // A shorter nib picks up door seams and painted markings on coplanar
    // surfaces. Reject oscillating high frequency detail in distant leaves.
    float2 axes=float2(inkContrast(uv+x)-inkContrast(uv-x),inkContrast(uv+y)-inkContrast(uv-y));
    float detail=smoothstep(.64,2.52,length(axes));
    return saturate(max(strength,detail*(.85-.62*lens)));
}
float speedMarks(float2 pos){
    float radial=length(pos);
    float angle=atan2(pos.y,pos.x+.0001);
    float phase=angle*69.39156;
    float cell=floor(phase);
    float pick=FilmNoise(float2(cell,15.36));
    float lengthCut=lerp(.76,1.942,pick);
    float variability=sin(_InkView.z*9.7+pick*31.4);
    float taper=smoothstep(lengthCut+.087*variability,lengthCut+.446,radial);
    float ray=abs(frac(phase)-.5);
    float aa=clamp(fwidth(phase)*.514,.01,.46);
    return (1.-smoothstep(.047*taper-aa,.047*taper+aa,ray))*taper*_InkView.y;
}
float3 printInks(float3 color,float2 uv){
    float depth=eyeDepthAt(uv);
    float2 paper=uv*_MainTex_TexelSize.zw;
    float2 page=paper*(1080./_MainTex_TexelSize.w);
    float mono=_InkView.x;
    float3 p=sqrt(saturate(color));
    float lum=dot(p,Y709);
    float peak=max(p.x,max(p.y,p.z));
    // Keep saturated paint and shadow on the same set of light bands.
    float y=lerp(lum,peak,.241);
    float light=lerp(pressLevel(y),y,.224);
    float3 stock=float3(.994,.973,.922);
    float3 dark=float3(.033,.043,.079);
    float3 shade=lerp(float3(.421,.518,.706),float3(.989,.944,.867),light);
    float3 dye=p*light/max(.089,y);
    dye=lerp(light,dye,1.117)*float3(1.032,1.01,.983);
    dye=lerp(dye,shade,.058+.064*(1.-light));
    float3 pageTone=lerp(dark,stock,smoothstep(.096,.897,light));
    float3 pigment=lerp(dye,pageTone,mono);
    // Halftone anchors are in physical screen pixels. A minimum cell
    // size avoids subpixel interference when rendering below 1080p.
    float2 cellUV=paper/max(4.34,6.41*_MainTex_TexelSize.w/1080.);
    cellUV=float2(dot(cellUV,float2(.866,.5)),dot(cellUV,float2(-.5,.866)));
    float2 centre=frac(cellUV)-.5;
    float inside=smoothstep(.074,.202,lum)*(1.-smoothstep(.719,.914,lum));
    float screen=1.-smoothstep(.193,.344,length(centre)+.194*(lum-.478));
    float3 ink=lerp(dark,float3(.033,.032,.046),mono);
    float hatch=penShade(page/7.8,.092)*smoothstep(.041,.168,lum)*(1.-smoothstep(.273,.449,lum));
    float grain=(FilmNoise(floor(paper))-.5)*.017;
    pigment=lerp(pigment,ink,(.136+.372*mono)*screen*inside+.254*hatch);
    float lineWeight=inkContour(uv,depth);
    float2 radial=(uv-.5)*float2(2.*_MainTex_TexelSize.z/_MainTex_TexelSize.w,2.);
    float strokes=speedMarks(radial);
    float3 outputColor=lerp(pigment,ink,lineWeight*.958);
    outputColor=lerp(outputColor,lerp(stock,ink,smoothstep(.30,.692,y)),strokes*.69);
    outputColor=saturate(outputColor+grain);
    return outputColor*outputColor;
}
#endif

