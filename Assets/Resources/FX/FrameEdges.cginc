#ifndef SIMGT_FRAME_EDGES
#define SIMGT_FRAME_EDGES

// All colour operations occur after film response and before the HUD.
// These can be signed 709 coordinates on a P3 monitor. Retain negative
// components until the conversion back to the panel boundary.
sampler2D _EdgePrevious;
float4 _EdgeSample;
float _EdgeCabin;

float3 outputGamut(float3 c){
    if(_Headroom<=1.)return saturate(c);
    float3 p=mul(float3x3(.82246197,.17753803,0.,
        .03319420,.96680580,0.,.01708263,.07239744,.91051993),c);
    p=clamp(p,0.,_Headroom);
    p.b=max(p.b,.001231*p.r-.017895*p.g);
    return mul(float3x3(1.22494018,-.22494018,0.,
        -.04205696,1.04205696,0.,-.01963756,-.07863605,1.09827361),p);
}
float3 displayTap(float2 uv){return tex2Dlod(_MainTex,float4(uv,0,0)).rgb;}
float intensity(float3 c){return dot(c,float3(.25,.5,.25));}
float edgeSignal(float2 uv){return sqrt(max(0.,intensity(displayTap(uv))));}

// Determine the sign of a stair along a contrast edge. Only the side
// with the missing coverage borrows from the adjacent scanline.
float3 smoothStair(float2 uv){
    float2 dx=float2(abs(_MainTex_TexelSize.x),0),dy=float2(0,abs(_MainTex_TexelSize.y));
    float3 current=displayTap(uv);
    float c=sqrt(max(0.,intensity(current)));
    float l=edgeSignal(uv-dx),r=edgeSignal(uv+dx),t=edgeSignal(uv+dy),b=edgeSignal(uv-dy);
    float upper=max(c,max(max(l,r),max(t,b)));
    float lower=min(c,min(min(l,r),min(t,b)));
    float contrast=upper-lower;
    float3 filtered=current;
    [branch]if(contrast>=max(.027,.071*upper)){
        float tl=edgeSignal(uv+dy-dx),tr=edgeSignal(uv+dy+dx);
        float bl=edgeSignal(uv-dy-dx),br=edgeSignal(uv-dy+dx);
        float horiz=abs(t+b-2.*c)*2.+abs(tl+bl-2.*l)+abs(tr+br-2.*r);
        float vert=abs(l+r-2.*c)*2.+abs(tl+tr-2.*t)+abs(bl+br-2.*b);
        bool row=horiz>vert;
        float2 stride=row?dx:dy,across=row?dy:dx;
        float pos=row?t:r,neg=row?b:l;
        bool swap=abs(neg-c)>abs(pos-c);
        if(swap)across=-across;
        float delta=(swap?neg:pos)-c;
        float threshold=abs(delta)*.245;
        float halfway=c+.5*delta;
        float2 scanLine=uv+.5*across;
        float2 distancePair=1.;
        float2 signal=float2(edgeSignal(scanLine-stride),edgeSignal(scanLine+stride))-halfway;
        [unroll]for(int j=0;j<4;j++){
            float reach=j==0?2.:j==1?3.5:j==2?5.5:9.;
            [branch]if(abs(signal.x)<threshold){
                distancePair.x=reach;
                signal.x=edgeSignal(scanLine-stride*reach)-halfway;
            }
            [branch]if(abs(signal.y)<threshold){
                distancePair.y=reach;
                signal.y=edgeSignal(scanLine+stride*reach)-halfway;
            }
        }
        float nearest=distancePair.x<distancePair.y?signal.x:signal.y;
        float ratio=min(distancePair.x,distancePair.y)/(distancePair.x+distancePair.y);
        float coverage=nearest*delta>0.&&abs(nearest)>=threshold?.5-ratio:0.;
        // Single-pixel specular highlights do not have a reliable endpoint.
        // A much smaller amount of symmetric coverage suffices in that case.
        float average=(2.*(l+r+t+b)+tl+tr+bl+br)*(1./12.);
        float isolated=saturate(abs(c-average)/contrast);
        float thin=.318*smoothstep(.19,1.,isolated)*isolated;
        filtered=displayTap(uv+across*max(coverage,thin));
    }
    return filtered;
}
half4 resolveSpatial(FrameUV i):SV_Target{
    return half4(outputGamut(smoothStair(i.uv)),1);
}

// Luma-indexed companding protects small dark details and tail lamps
// without allowing a clipped channel to shift the colour of the history.
float3 edgeEncode(float3 c){
    float y=max(0.,intensity(c));
    return float3(y,(c.r-c.b)*.5,c.g-y)*rsqrt(max(.000001,y));
}
float3 edgeDecode(float3 q){
    float3 c=q.x+float3(q.y-q.z,q.z,-q.y-q.z);
    return c*max(0.,q.x);
}
float3 compressedTap(float2 uv){return edgeEncode(displayTap(uv));}

float4 lastTap(float2 uv){return tex2Dlod(_EdgePrevious,float4(uv,0,0));}
// Five bilinear samples approximate a separable Catmull-Rom filter.
// Drop the four corners, then restore unity gain. Depth validation uses
// the closest integer pixel so interpolating an edge cannot invent a plane.
float3 historyColour(float2 uv,float2 stepUV,out float priorZ){
    float2 grid=uv*_MainTex_TexelSize.zw-.5;
    float2 f=frac(grid),base=(grid-f+.5)*stepUV;
    float2 first=-.5*f*(1.-f)*(1.-f),last=-.5*f*f*(1.-f);
    float2 middle=1.-first-last;
    float2 mid=base+stepUV*f*(.5+f*(2.-1.5*f))/middle;
    float centre=middle.x*middle.y;
    float4 main=lastTap(mid);
    priorZ=lastTap(base+stepUV*step(.5,f)).a;
    float3 horizontal=lastTap(float2(base.x-stepUV.x,mid.y)).rgb*first.x+
        lastTap(float2(base.x+2.*stepUV.x,mid.y)).rgb*last.x;
    float3 vertical=lastTap(float2(mid.x,base.y-stepUV.y)).rgb*first.y+
        lastTap(float2(mid.x,base.y+2.*stepUV.y)).rgb*last.y;
    return (centre*main.rgb+horizontal*middle.y+vertical*middle.x)/(middle.x+middle.y-centre);
}

// Reuse the shutter's conservative column, row and depth intersections.
// The depth at a contour can be background even when an MSAA colour is
// partly covered by a car. Carry the foreground motion one pixel outward.
float4 previousPixel(float2 uv,float z,out float movingWheel){
    float3 p=float3((2.*uv-1.+_ClipTransform.zw)*_ClipTransform.xy,1.)*z;
    float3 radial,axle;
    float turn;
    float4 proj=previousFilmPoint(uv,p,radial,axle,turn);
    movingWheel=smoothstep(.018,.23,abs(turn));
    return proj;
}

// A quadratic through the current 3 x 3 samples returns the exposure
// to the unshifted lens centre. Do this before temporal blending so a
// disoccluded pixel remains stationary even with zero history weight.
float3 sampleWeights(float offset){
    return float3(.5*offset*(offset+1.),1.-offset*offset,.5*offset*(offset-1.));
}
half4 resolveHistory(FrameUV i):SV_Target{
    float2 uv=i.uv,stepUV=abs(_MainTex_TexelSize.xy);
    float4 centreTap=tex2Dlod(_MainTex,float4(uv,0,0));
    float z=abs(centreTap.a);
    [branch]if(_EdgeSample.z<.5)return centreTap;
    // The paused replay and photo view have an exact geometry lock.
    // Integrate all sample positions directly once the lens also stops.
    [branch]if(_EdgeSample.w< -1.5){
        float3 history=lastTap(uv).rgb;
        if(any((asuint(history)&0x7f800000u)==0x7f800000u))history=centreTap.rgb;
        float3 integrated=lerp(history,centreTap.rgb,-1./_EdgeSample.w);
        return half4(integrated,centreTap.a);
    }
    float2 dx=float2(stepUV.x,0.),dy=float2(0.,stepUV.y);
    // The same four film samples carry the depths used for dilation.
    float4 left=tex2Dlod(_MainTex,float4(uv-dx,0,0)),right=tex2Dlod(_MainTex,float4(uv+dx,0,0));
    float4 top=tex2Dlod(_MainTex,float4(uv+dy,0,0)),bottom=tex2Dlod(_MainTex,float4(uv-dy,0,0));
    float front=min(min(abs(left.a),abs(right.a)),min(abs(top.a),abs(bottom.a)));
    front=front<z*.965?front:z;
    float wheel;
    float4 last=previousPixel(uv,front,wheel);
    float2 sampleUV=last.xy*(.5/max(.01,last.w))+.5;
    float speed=length((sampleUV-uv)*_MainTex_TexelSize.zw);
    bool valid=last.w>.01&&all(abs(sampleUV-.5)<.5-.5*stepUV);
    float oldZ;
    float3 history=historyColour(saturate(sampleUV),stepUV,oldZ);
    // Invalid values can otherwise spread through the reconstruction
    // filter, even at zero history weight (0 * NaN is not zero).
    if(any((asuint(float4(history,oldZ))&0x7f800000u)==0x7f800000u))return centreTap;
    float3 old=edgeEncode(history);
    float difference=abs(abs(oldZ)-last.w)/max(.27,last.w);
    float movement=smoothstep(.12,1.95,speed);
    float depthConfidence=1.-smoothstep(.016,.066,difference);
    // Silhouette coverage may legitimately alternate between two depths
    // when the camera is at rest. Only then relax depth validation.
    float visibility=valid?max(depthConfidence,.916*(1.-smoothstep(.11,1.4,speed))):0.;
    float3 c=edgeEncode(centreTap.rgb),l=edgeEncode(left.rgb),r=edgeEncode(right.rgb);
    float3 t=edgeEncode(top.rgb),b=edgeEncode(bottom.rgb);
    float3 tl=compressedTap(uv+dy-dx),tr=compressedTap(uv+dy+dx);
    float3 bl=compressedTap(uv-dy-dx),br=compressedTap(uv-dy+dx);
    float3 lo=min(c,min(min(t,b),min(l,r)));
    float3 hi=max(c,max(max(t,b),max(l,r)));
    lo=lerp(lo,min(lo,min(min(tl,tr),min(bl,br))),.53);
    hi=lerp(hi,max(hi,max(max(tl,tr),max(bl,br))),.53);
    float3 x=sampleWeights(_EdgeSample.x),y=sampleWeights(_EdgeSample.y);
    float3 fresh=(bl*x.x+b*x.y+br*x.z)*y.x+(l*x.x+c*x.y+r*x.z)*y.y+
        (tl*x.x+t*x.y+tr*x.z)*y.z;
    fresh=clamp(fresh,lo,hi);
    float3 mean=(tl+t+tr+l+c+r+bl+b+br)*(1./9.);
    float3 moment=(tl*tl+t*t+tr*tr+l*l+c*c+r*r+bl*bl+b*b+br*br)*(1./9.);
    float3 sigma=sqrt(max(0.,moment-mean*mean));
    float3 span=sigma*lerp(1.95,1.19,movement);
    float3 low=max(lo,mean-span)-.00084;
    float3 high=min(hi,mean+span)+.00084;
    // Intersect the history ray with a local YCoCg box. A single travel
    // factor on all three axes avoids turning a red lamp trail orange.
    float3 start=clamp(fresh,low,high);
    float3 delta=old-start;
    float3 limit=lerp(start-low,high-start,step(0.,delta));
    float3 reject=abs(delta)/max(.00025,limit);
    float clipping=max(1.,max(reject.x,max(reject.y,reject.z)));
    float3 restricted=start+delta/clipping;
    float changing=smoothstep(.014,.115,abs(old.x-fresh.x)-sigma.x*.145);
    float stability=lerp(.917,.453,movement);
    float glass=_EdgeCabin*_RainState.x;
    // The wiper edge and refilled water occupy the same screen region
    // as the moving field, but do not inherit a car behind the glass.
    stability*=1.-glass*lerp(.19,.76,smoothstep(.005,.056,abs(old.x-fresh.x)));
    // Reflected markings and raindrops can move across the paint in a
    // different direction from the underlying panel. Use the fresh
    // colour for those changes, including equal-luma red lamp edges.
    float wet=_RainState.x*(1.-_EdgeCabin);
    float3 error=abs(old-fresh);
    float glint=smoothstep(.005,.065,max(error.x,max(error.y,error.z)));
    float nearFilm=1.-smoothstep(8.,17.,front);
    stability*=1.-wet*lerp(.08,.78,glint)*lerp(.31,1.,nearFilm);
    // A specular streak crosses the texture underneath it. Restore newly
    // revealed dark flecks as soon as the previous highlight has passed.
    float disappearing=smoothstep(.016,.074,old.x-fresh.x);
    stability*=1.-wet*nearFilm*.965*disappearing;
    stability*=1.-.85*wheel;
    stability*=1.-changing*lerp(.28,.92,movement);
    // A signed depth marks rain and the actual transparent guide
    // fragments. Never borrow motion from the road through a guide.
    // Retire the history where either has just uncovered the road.
    float waterNow=centreTap.a<0.?1.:0.;
    float justClear=oldZ<0.?1.:0.;
    float changingRain=max(waterNow*.845,justClear*lerp(.726,.38,smoothstep(.023,.085,sigma.x)));
    stability*=1.-max(changingRain,_GuideVisible*max(waterNow,justClear));
    float mixWeight=min(stability,_EdgeSample.z/(_EdgeSample.z+1.))*visibility;
    // A light sliding across metal does not share the velocity of
    // the panel. Average in linear light after rejecting its old position.
    float3 filtered=lerp(edgeDecode(fresh),edgeDecode(restricted),mixWeight);
    // Revealed pixels do not borrow either colour or depth from the
    // occluder. A compact spatial estimate catches hard staircase ends.
    float unresolved=1.-visibility;
    float curvature=abs(fresh.x-.25*(l.x+r.x+t.x+b.x));
    float soften=(.053*movement+.098*unresolved)*smoothstep(.026,.144,curvature);
    soften*=1.-.58*wet*nearFilm*disappearing;
    filtered=lerp(filtered,edgeDecode(mean),soften);
    return half4(outputGamut(filtered),centreTap.a);
}

half4 presentFrame(FrameUV i):SV_Target{
    float2 uv=i.uv;
    float4 exposure=tex2Dlod(_MainTex,float4(uv,0,0));
    float3 c=exposure.rgb;
    // Filter only the residual fine edges after reprojection. A moving
    // grille can expose alternating black and bright samples. Interpolate
    // their compressed luminance so a thin chrome strip cannot bloom into
    // two adjacent pixels. This estimate never feeds the next frame.
    [branch]if(_EdgeSample.z>.5&&_EdgeSample.w<0.&&_EdgeSample.w> -1.5){
        float2 dx=float2(abs(_MainTex_TexelSize.x),0),dy=float2(0,abs(_MainTex_TexelSize.y));
        float3 l=displayTap(uv-dx),r=displayTap(uv+dx);
        float3 t=displayTap(uv+dy),b=displayTap(uv-dy);
        float3 lo=min(c,min(min(l,r),min(t,b))),hi=max(c,max(max(l,r),max(t,b)));
        float3 centre=edgeEncode(c);
        float3 mean=.25*(edgeEncode(l)+edgeEncode(r)+edgeEncode(t)+edgeEncode(b));
        float spread=sqrt(max(0.,intensity(hi)))-sqrt(max(0.,intensity(lo)));
        float tip=abs(centre.x-mean.x)/max(.012,spread);
        float fine=.112*smoothstep(.052,.273,spread)+.079*smoothstep(.24,.624,spread);
        float isolated=.068*smoothstep(.18,.41,tip)*smoothstep(.016,.104,spread);
        float boost=.066*(1.-smoothstep(.034,.109,spread));
        float water=_RainState.x*(1.-_EdgeCabin)*(1.-smoothstep(8.,17.,abs(exposure.a)));
        float recess=smoothstep(.018,.108,mean.x-centre.x);
        float amount=(fine+isolated)*(1.-(.24+.33*recess)*water)-boost;
        c=clamp(edgeDecode(lerp(centre,mean,amount)),lo,hi);
    }
    return half4(outputGamut(c),1.);
}
// No history reprojection, clipping or sharpening in the reference.
// This path is selected only by the fixed-pose antialiasing checks.
half4 integrateGrid(FrameUV i):SV_Target{
    float3 now=displayTap(i.uv);
    float3 old=lastTap(i.uv).rgb;
    return half4(lerp(old,now,1./(1.+_EdgeSample.w)),1.);
}
#endif
