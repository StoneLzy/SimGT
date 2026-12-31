#pragma once
namespace shader {
static const char *screen = R"glsl(
out vec2 uv;
void main(){
    vec2 p=vec2((gl_VertexID<<1)&2,gl_VertexID&2);
    uv=p;
    gl_Position=vec4(p*2.-1.,1.,1.);
})glsl";

static const char *common = R"glsl(
uniform sampler2D skyMap;
uniform vec3 eye;
uniform vec3 sun;
vec3 environment(vec3 dir, float lod){
    vec2 t=vec2(atan(dir.x,dir.z)*.15915494+.5,acos(clamp(dir.y,-1.,1.))*.31830989);
    vec4 data=textureLod(skyMap,t,lod);
    return data.rgb*(data.a*12.);
}
vec3 film(vec3 c){
    c=max(c,vec3(0.));
    vec3 color=(c*(2.51*c+.03))/(c*(2.43*c+.59)+.14);
    return sqrt(clamp(color,0.,1.));
}
)glsl";

static const char *sky = R"glsl(
uniform mat4 invVP;
in vec2 uv;
out vec4 color;
void main(){
    vec4 p=invVP*vec4(uv*2.-1.,1.,1.);
    vec3 dir=normalize(p.xyz/p.w-eye);
#ifdef WEATHER_VIEW
    color=vec4(film(skyAt(dir)),1.);
#else
    float h=clamp(dir.y,0.,1.);
    vec3 sky=environment(dir,0.)*mix(vec3(1.07,1.05,1.),vec3(.61,.85,1.18),sqrt(h));
    float d=max(0.,dot(dir,sun));
    sky+=vec3(1.,.77,.54)*(.3*pow(d,10.)+3.4*pow(d,450.));
    color=vec4(film(mix(vec3(.65,.71,.75),sky,smoothstep(-.06,.16,h))),1.);
#endif
})glsl";

static const char *geometry = R"glsl(
layout(location=0) in vec3 pos;
layout(location=1) in vec3 normal;
layout(location=2) in vec4 tint;
layout(location=3) in vec2 uv;
layout(location=4) in float id;
uniform mat4 VP,model,sunVP;
uniform vec3 eye;
out vec3 world,N,vcolor;
out vec2 tex;
out vec3 projected;
flat out int material;
void main(){
#ifdef STATIC_TRACK
    vec4 p=vec4(pos,1.);
    N=normal;
#else
    vec4 p=model*vec4(pos,1.);
    N=mat3(model)*normal;
#endif
    world=p.xyz;
    tex=uv;
    material=int(id+.5);
    vcolor=tint.rgb*tint.rgb;
    projected=(sunVP*p).xyz*.5+.5;
    gl_Position=VP*p;
})glsl";

static const char *depth = R"glsl(
layout(location=0) in vec3 pos;
uniform mat4 sunVP;
void main(){ gl_Position=sunVP*vec4(pos,1.); }
)glsl";
static const char *depthFrag = R"glsl(void main(){})glsl";

static const char *varyings = R"glsl(
in vec3 world,N,vcolor;
in vec2 tex;
in vec3 projected;
flat in int material;
out vec4 color;
uniform sampler2DShadow shadows;
float visibility(){
    if(any(lessThan(projected.xy,vec2(0.)))||any(greaterThan(projected.xy,vec2(1.))))return 1.;
    float lit=texture(shadows,vec3(projected.xy,projected.z-.00022));
#ifdef WEATHER_VIEW
    float factor=(1.-smoothstep(.62,.976,cloudDeck))*(1.-.41*night);
    return mix(1.,lit,mix(.977,.46,cloudDeck)*factor);
#else
    return lit;
#endif
}
)glsl";

// Pack groups 11 (vegetation and spectators) and 12 (unfiltered wire)
// have no asphalt, vehicle contact or surface-gradient calculations.
static const char *cutout = R"glsl(
uniform sampler2DArray surfaces;
void main(){
    vec3 c=vcolor;
    if(material==8){
        vec2 gap=abs(fract(tex*vec2(11.,12.))-.5);
        if(min(gap.x,gap.y)>.041 || length(world-eye)>52.)discard;
        c*=.56;
    } else {
        vec4 leaf=texture(surfaces,vec3(tex,float(material-1)));
        if(leaf.a<.42)discard;
        c*=leaf.rgb*leaf.rgb;
    }
    vec3 n=normalize(N);
    float light=material==8 ? max(0.,dot(n,sun)) : .54+.16*abs(dot(n,sun));
    float indirect=material==8 ? .24+.15*n.y : .29;
    float shade=visibility();
#ifdef WEATHER_VIEW
    vec3 lit=c*(indirect*skyLight+light*shade*directLight);
#else
    vec3 lit=c*(indirect*vec3(.84,.97,1.2)+light*shade*vec3(1.02,.95,.81));
#endif
    float dist=length(world-eye);
#ifdef WEATHER_VIEW
    color=vec4(film(mix(lit,horizon,rainFog(dist))),1.);
#else
    float fog=1.-exp(-.000007*dist*dist);
    color=vec4(film(mix(lit,vec3(.59,.67,.76),fog)),1.);
#endif
})glsl";

static const char *ground = R"glsl(
uniform sampler2DArray surfaces;
uniform vec3 car;
uniform vec2 forward;
uniform int rivals;
uniform vec4 footprint[7];
uniform vec3 pixelX,pixelY;
// Match World.shader's world-metre rotation and pitch for asphalt aggregate.
// tex.y is the packed longitudinal station. After 2 km successive metres
// can round to the same half float and must not set the grain's pitch.
vec2 roadGrain(vec2 p){return (p.x*vec2(.69,.724)+p.y*vec2(-.724,.69))*.236;}
void main(){
    vec3 n=normalize(N);
    float light=max(0.,dot(n,sun));
    float shade=visibility();
    vec3 c=vcolor;
    float indirect=.24+.15*n.y;
    vec3 delta=world-eye;
    float dist=length(delta);
    if(material>=1 && material<=4){
        vec2 st=world.xz*.19;
#ifdef NX_GRAIN_REFERENCE
        if(material==1)st=tex*vec2(.18,.15);
#else
        if(material==1)st=roadGrain(world.xz);
#endif
        // Project one pixel in each direction onto the tangent plane.
        // Implicit quad gradients at thin triangle edges can depend on which
        // helper fragments survive early depth testing. Both culling paths
        // use the same footprint, even for small distant strips of grass.
        float incidence=dot(n,delta);
        vec3 ray=delta*(sign(incidence)/max(abs(incidence),.001));
        vec2 dx=(pixelX-ray*dot(pixelX,n)).xz/gl_FragCoord.w;
        vec2 dy=(pixelY-ray*dot(pixelY,n)).xz/gl_FragCoord.w;
#ifdef NX_GRAIN_REFERENCE
        vec2 sx=dx*(material==1?.165:.19),sy=dy*(material==1?.165:.19);
#else
        vec2 sx=material==1?roadGrain(dx):dx*.19,sy=material==1?roadGrain(dy):dy*.19;
#endif
        vec3 sampleColor=textureGrad(surfaces,vec3(st,float(material-1)),sx,sy).rgb;
        if(material==1){
            float center=abs(tex.x);
            float track=1.-.13*exp(-pow(abs(center-1.5)*.32,2.));
            float asphalt=dot(sampleColor,vec3(.29,.52,.19));
            c=(.022+asphalt*.54)*track*vec3(.93,.98,1.06);
            float line=exp(-abs(center-1.15)*1.12);
            c*=1.-line*.14;
            c+=.053*pow(max(0.,1.-abs(dot(n,delta/dist))),5.);
        } else if(material==2){
            c*=sampleColor*sampleColor*vec3(1.2,1.18,.95);
        } else if(material==3)c*=sampleColor*sampleColor*1.45;
        else c*=.22+sampleColor*sampleColor;
    } else if(material==9)c=mix(c,vec3(.13,.19,.24),.63);
    else if(material==10)c=vec3(.13,.25,.29);
    else if(material==13)c+=.32;
#ifdef WEATHER_VIEW
    vec3 lit=c*(indirect*skyLight+light*shade*directLight);
#else
    vec3 lit=c*(indirect*vec3(.84,.97,1.2)+light*shade*vec3(1.02,.95,.81));
#endif
#ifdef WEATHER_VIEW
    vec3 floodLight=fixtures(world);
    lit+=floodLight*c*(.42+.68*max(0.,n.y));
    if(material==13)lit+=vec3(1.,.78,.54)*(2.4*night+.46*dusk);
    if(lamps>.5)lit+=headlight(world)*(c+vec3(.052))*max(.08,n.y);
    if(water>.001 && (material==1 || material==11 || material==12)){
        vec3 view=delta/max(dist,.0001);
        vec3 r=reflect(view,n);
        float grazing=pow(1.-clamp(-dot(n,view),.0,1.),4.);
        float amount=clamp(water*(.77+.23*weather[7].y),.0,1.);
        // Filter the original environment in linear light on the wet surface.
        vec3 reflection=environment(r,3.6-2.*amount)*skyLight*.62;
        reflection=mix(horizon,reflection,smoothstep(.0,.28,r.y));
        reflection+=directLight*pow(max(0.,dot(sun,r)),47.)*shade*1.14;
        reflection+=floodLight*(.15+.38*grazing);
        lit=lit*(1.-.35*amount)+reflection*amount*(.055+.48*grazing);
    }
#endif
    // Both shadow footprints fit within 4 m, including the solar offset.
    vec2 rel=world.xz-car.xz;
    if(((material>=1 && material<=4) || material==11 || material==12) && dot(rel,rel)<16.){
        vec2 local=vec2(dot(rel,vec2(forward.y,-forward.x)),dot(rel,forward));
        vec2 offset=local+vec2(dot(sun.xz,vec2(forward.y,-forward.x)),dot(sun.xz,forward))*.48;
        float groundShadow=1.-smoothstep(.0,.39,length(max(abs(offset)-vec2(.86,2.12),vec2(0.))));
        float contact=1.-smoothstep(.0,.54,length(max(abs(local)-vec2(.76,1.84),vec2(0.))));
        lit*=1.-.73*contact;
        lit*=1.-.54*groundShadow*shade;
    }
    if(rivals>0 && (material==1 || material==2 || material==3 || material==4 || material==11 || material==12)){
        for(int i=0;i<rivals;++i){
            vec2 offset=world.xz-footprint[i].xy;
            if(dot(offset,offset)<16.){
                vec2 facing=footprint[i].zw;
                vec2 local=vec2(dot(offset,vec2(facing.y,-facing.x)),dot(offset,facing));
                lit*=.30+.70*smoothstep(0.,.57,length(max(abs(local)-vec2(.78,1.94),vec2(0.))));
            }
        }
    }
#ifdef WEATHER_VIEW
    color=vec4(film(mix(lit,horizon,rainFog(dist))),1.);
#else
    float fog=1.-exp(-.000007*dist*dist);
    color=vec4(film(mix(lit,vec3(.59,.67,.76),fog)),1.);
#endif
})glsl";

static const char *body = R"glsl(
uniform vec3 paint;
uniform vec3 car;
uniform float braking;
uniform float showroom;
void main(){
    vec3 n=normalize(N), v=normalize(eye-world);
    float f=pow(1.-clamp(dot(n,v),0.,1.),4.);
    vec3 r=reflect(-v,n);
    float l=max(0.,dot(n,sun));
    float shade=mix(visibility(),1.,showroom);
    float h=max(0.,dot(normalize(sun+v),n));
    float y=world.y-car.y;
    float ao=smoothstep(-.06,.74,y);
    vec3 c=vcolor, highlight=vec3(1.,.95,.86);
    float reflectance=.024, gloss=48., rough=4.6;
    if(material==20){
        c=paint*(.28+vcolor.b*1.46)*(.79+.22*n.y);
        reflectance=.14+.46*f; gloss=390.;rough=1.55;
    } else if(material==21){
        c=vec3(.009,.014,.022);reflectance=.25+.54*f;gloss=470.;rough=1.1;
    } else if(material==22){
        c*=.66;reflectance=.34;gloss=82.;rough=3.;
    } else if(material==23){
        c=vec3(.29,.001,.002);reflectance=.08;gloss=194.;rough=2.5;
    } else if(material==24){
        c=vec3(.18,.21,.24);reflectance=.40;gloss=130.;rough=2.;
    } else if(material==25){
        c*=1.1;reflectance=.009;gloss=18.;
    } else if(material==26)reflectance=.046+.06*f;
    vec3 spec=environment(r,rough);

    vec3 ground=vec3(.063,.069,.075)+max(0.,1.+r.y)*.045;
    float trees=.073+.033*sin(16.*r.x+12.*r.z)+.016*cos(38.*r.z);
    spec=mix(ground,spec,smoothstep(trees-.015,trees+.005,r.y));
    spec*=.55+.45*shade;
#ifdef WEATHER_VIEW
    float wet=weather[6].y*weather[7].z;
    spec*=skyLight*(.72+.23*wet);
    highlight=directLight;
    if(material==20)reflectance*=1.+.22*wet;
    vec3 col=c*(skyLight*(.31+.114*n.y)+highlight*(1.36*l*shade));
    col+=fixtures(car)*(.52+.36*n.y)*(c+vec3(.043));
    if(lamps>.5 && dot(car.xz-driverPos.xz,car.xz-driverPos.xz)>2.)col+=c*headlight(world)*.58;
#else
    vec3 col=c*(vec3(.29,.34,.44)*(.76+.35*n.y)+highlight*(1.36*l*shade));
#endif
    col+=spec*reflectance;
    col+=highlight*pow(h,gloss)*reflectance*shade*9.;
    col*=mix(.43,1.,ao);
    if(material==23)col+=vec3(1.8,.029,.006)*(.066+braking);
#ifdef WEATHER_VIEW
    if(material==23)col+=vec3(.6,.011,.002)*lamps;
    if(material==24)col+=vec3(.82,.91,1.)*(.12+lamps*1.5);
    color=vec4(film(mix(col,horizon,rainFog(length(eye-world)))),1.);
#else
    if(material==24)col+=vec3(.17,.19,.21);
    color=vec4(film(col),1.);
#endif
})glsl";

// Integrate each periodic wire over the projected pixel. Drawing this group
// after opaque geometry lets a subpixel wire transmit the actual background.
static const char *wire = R"glsl(
vec2 integral(vec2 x) {
    x-=.459;
    return floor(x)*.082 + min(fract(x),vec2(.082));
}
void main(){
    vec2 grid=tex*vec2(11.,12.);
    vec2 extent=max(fwidth(grid),vec2(.0001));
    vec2 fill=clamp((integral(grid+extent*.5)-integral(grid-extent*.5))/extent,0.,1.);
    float dist=length(world-eye);
    float coverage=(fill.x+fill.y-fill.x*fill.y)*(1.-smoothstep(43.,52.,dist));
    vec3 n=normalize(N);
    float light=max(0.,dot(n,sun))*visibility();
#ifdef WEATHER_VIEW
    vec3 lit=vcolor*.56*((.24+.15*n.y)*skyLight+light*directLight);
    color=vec4(film(mix(lit,horizon,rainFog(dist))),coverage);
#else
    vec3 lit=vcolor*.56*((.24+.15*n.y)*vec3(.84,.97,1.2)+light*vec3(1.02,.95,.81));
    color=vec4(film(mix(lit,vec3(.59,.67,.76),1.-exp(-.000007*dist*dist))),coverage);
#endif
}
)glsl";

static const char *resolve = R"glsl(
in vec2 uv;
uniform sampler2D scene;
uniform vec2 pixel;
uniform float fade;
uniform int filterMode;
out vec4 color;
float luma(vec3 a){return dot(a,vec3(.299,.587,.114));}
vec3 readScene(vec2 pos){return textureLod(scene,pos,0.).rgb;}
float intensity(vec2 pos){return luma(readScene(pos));}

// Short edge search based on Lottes' FXAA white paper. Work in display
// space after tone mapping and before HUD. No history or extra framebuffers.
vec3 resolveEdge(vec3 center){
    vec2 dx=vec2(pixel.x,0.),dy=vec2(0.,pixel.y);
    vec3 up=readScene(uv+dy),down=readScene(uv-dy);
    vec3 left=readScene(uv-dx),right=readScene(uv+dx);
    vec3 avg=(up+down+left+right)*.25;
    if(filterMode==0) return mix(center,avg,.46*smoothstep(.095,.47,length(center-avg)));
    float c=luma(center),n=luma(up),s=luma(down),w=luma(left),e=luma(right);
    float hi=max(c,max(max(n,s),max(w,e))),lo=min(c,min(min(n,s),min(w,e)));
    float contrast=hi-lo;
    // Linear upsampling already blends edges at 540p. Limit the second
    // filter there to isolated, high-contrast features using the five taps.
    if(filterMode==4) {
        // Keep the MSAA coverage ramp and soften only high-frequency changes
        // across opposing neighbors, including isolated subpixel wires.
        float isolated=abs(c-luma(avg))/max(contrast,.03);
        float steep=smoothstep(.035,.30,contrast);
        return mix(center,avg,steep*min(.55,.12+.53*isolated));
    }
    if(filterMode==3) {
        float steep=smoothstep(.045,.38,contrast);
        float isolated=clamp(abs(c-luma(avg))/max(contrast,.01),0.,1.);
        return mix(center,avg,.48*steep*sqrt(isolated));
    }
    if(contrast<max(.045,hi*.135)) return center;

    float nw=intensity(uv-dx+dy),ne=intensity(uv+dx+dy);
    float sw=intensity(uv-dx-dy),se=intensity(uv+dx-dy);
    float h=2.*abs(n+s-2.*c)+abs(nw+sw-2.*w)+abs(ne+se-2.*e);
    float v=2.*abs(w+e-2.*c)+abs(nw+ne-2.*n)+abs(sw+se-2.*s);
    vec2 along=h>=v?dx:dy;
    vec2 across=h>=v?dy:dx;
    float above=h>=v?n:e,below=h>=v?s:w;
    bool negative=abs(below-c)>abs(above-c);
    if(negative) across=-across;
    float delta=(negative?below:above)-c;
    float middle=c+.5*delta;
    vec2 origin=uv+.5*across;
    float threshold=.25*abs(delta);
    float a=intensity(origin-along)-middle,b=intensity(origin+along)-middle;
    float da=1.,db=1.;
    if(abs(a)<threshold){da=2.5;a=intensity(origin-2.5*along)-middle;}
    if(abs(b)<threshold){db=2.5;b=intensity(origin+2.5*along)-middle;}
    if(abs(a)<threshold){da=5.;a=intensity(origin-5.*along)-middle;}
    if(abs(b)<threshold){db=5.;b=intensity(origin+5.*along)-middle;}
    if(abs(a)<threshold) da=8.;
    if(abs(b)<threshold) db=8.;
    float offset=(da<db?a:b)*delta>0. ? .5-min(da,db)/(da+db) : 0.;
    float thin=smoothstep(.22,.92,abs(luma(avg)-c)/contrast);
    return mix(readScene(uv+across*offset),avg,.29+.4118*thin);
}
void main(){
    vec3 c=readScene(uv);
    if(filterMode!=2) c=resolveEdge(c);
    vec2 p=(uv-.5)*vec2(1.22,1.);
    c*=1.-.28*dot(p,p);
    c*=mix(1.,(.19+.81*smoothstep(.0,.46,uv.y))*(1.-.43*smoothstep(.81,1.,uv.y)),fade);
    color=vec4(c,1.);
})glsl";

static const char *ui = R"glsl(
layout(location=0) in vec2 pos;
layout(location=1) in vec2 uv;
layout(location=2) in vec4 tint;
layout(location=3) in float fontRange;
out vec2 st;
out vec4 paint;
flat out float field;
void main(){
    gl_Position=vec4(pos.x/640.-1.,1.-pos.y/360.,0.,1.);
    st=uv;paint=tint;field=fontRange;
})glsl";
static const char *uiFrag = R"glsl(
in vec2 st;
in vec4 paint;
out vec4 color;
uniform sampler2D font;
uniform sampler2D letters;
flat in float field;
// Shared ShiftDial.cginc uses HLSL spelling and top-down coordinates.
#define float2 vec2
#define float3 vec3
#define float4 vec4
#define lerp mix
#define frac fract
#define atan2 atan
float saturate(float v){return clamp(v,0.,1.);}
uniform float _Electric;
uniform vec4 _Motor;
uniform vec4 _Pedal;
)glsl";
static const char *uiMain = R"glsl(
void main(){
    if(field==999.){
        vec4 band=shiftArc(st);
        color=vec4(sqrt(max(band.rgb,vec3(0.)))*paint.rgb,band.a*paint.a);
        return;
    }
    if(field==998.){
        float d=length(st*2.-1.);
        color=vec4(paint.rgb,paint.a*(1.-smoothstep(1.-fwidth(d),1.,d)));
        return;
    }
    if(st.x<0.){color=paint;return;}
    if(field==0.){color=vec4(paint.rgb,paint.a*texture(font,st).r);return;}
    float d=texture(letters,st).r;
    float shape=clamp((d-.5)*abs(field)+(field<0.?.59:.5),0.,1.);
    if(field>0.){color=vec4(paint.rgb,paint.a*shape);return;}
    // Adapt the original MenuGlyphs contour to the handheld pixel grid.
    // Sample only inside the padded cell. The atlas is bottom-up.
    vec2 stepUV=vec2(min(.69*6./abs(field),2.15)/4096.);
    vec2 e=vec2(-stepUV.x,stepUV.y);
    float a=texture(letters,st+stepUV).r,b=texture(letters,st+e).r;
    float crest=max(d,max(max(a,b),max(texture(letters,st-stepUV).r,texture(letters,st-e).r)));
    float rim=clamp((crest-.5)*abs(field)+.91,0.,1.)*clamp(crest*9.,0.,1.);
    float back=.95*rim+(1.-.95*rim)*.58*smoothstep(.02,.7,max(a,b));
    float cover=shape+(1.-shape)*back;
    color=vec4(mix(vec3(.024,.035,.053),paint.rgb,shape/max(.001,cover)),paint.a*cover);
})glsl";
}
