#pragma once
namespace shader {
// Shared numbers are supplied by WeatherView. Sky lookup follows the desktop
// Air.cginc angular mapping, with one drifting layer of the original Front map.
static const char *atmosphere=R"glsl(
#define WEATHER_VIEW
uniform vec4 weather[8];
uniform sampler2D airLut;
uniform sampler2D frontMap;
uniform sampler2D venueFlux;
uniform vec4 layoutUV,ballast;
// Simplified receiver from FX/Fixtures.cginc using the original light map.
vec3 fixtures(vec3 p){
    float power=weather[7].x;
    if(power<.001 && layoutUV.w<.5)return vec3(0.);
    vec2 uv=(p.xz-layoutUV.xy)*layoutUV.z;
    if(any(lessThan(uv,vec2(0.))) || any(greaterThan(uv,vec2(1.))))return vec3(0.);
    vec4 field=textureLod(venueFlux,uv,0.);
    vec2 flux=field.rg*field.rg*1.82;
    vec3 tone=ballast.rgb;
    if(layoutUV.w>.5){
        tone=mix(vec3(.836,.973,1.161),vec3(1.516,.782,.255),field.b>.001?.29:field.a);
        float roof=field.b*(1.-smoothstep(7.3,9.2,p.y+12.-field.a*(255./7.9)));
        power=mix(power,mix(.572,.248,power),roof);
    }else power*=ballast.a;
    return (tone*flux.x+vec3(1.192,.857,.554)*flux.y)*power;
}
uniform vec3 driverPos;
uniform vec2 travel;
uniform vec3 directLight,skyLight,horizon;
uniform float exposure;
#define night weather[1].w
#define dusk weather[2].w
#define cloudDeck weather[3].w
#define water weather[6].z
#define lamps weather[0].w
float rainFog(float dist){
    // Tokyo uses the original desktop weather extinction (linear path).
    // Other layouts retain the existing qualified weather behavior.
    if(weather[7].w<.02)return 1.-exp2(-max(0.,dist-3.)*weather[7].w);
    return 1.-exp(-(.000007+.000009*cloudDeck+.000040*weather[6].w)*dist*dist);
}
vec3 airRadiance(vec3 dir){
    float h=asin(clamp(dir.y,0.,1.));
    float phi=dot(normalize(dir.xz+vec2(.0000001)),normalize(sun.xz));
    vec2 s=vec2(pow(acos(clamp(phi,-1.,1.))*.318309886,1./1.62),sqrt(max(0.,h*.63661977)));
    vec2 uv=mix(.5/vec2(192.,96.),1.-.5/vec2(192.,96.),s);
    uv.y=(uv.y+weather[4].x)/48.;
    vec2 stepV=vec2(0,1./48.);
    vec3 a=mix(textureLod(airLut,uv,0.).rgb,textureLod(airLut,uv+stepV,0.).rgb,weather[4].y);
    uv.y+=.5;
    vec3 b=mix(textureLod(airLut,uv,0.).rgb,textureLod(airLut,uv+stepV,0.).rgb,weather[4].y);
    return mix(a,b,weather[4].z)*weather[4].w;
}
vec3 skyAt(vec3 dir){
    float h=max(dir.y,.0),beam=max(0.,dot(dir,sun));
    vec3 sky=airRadiance(dir)*exposure;
    sky=mix(sky,vec3(.008,.018,.043)*(1.+.28*beam),night);
    vec2 p=(dir.xz*(max(600.,weather[5].z-eye.y)/max(h,.04))+eye.xz+weather[5].xy)/16800.+.5;
    vec4 cell=textureLod(frontMap,p,mix(3.5,.5,smoothstep(.01,.30,h)));
    float cover=weather[6].x*.794+cell.x*.92+cell.z*.39-.602+.145*(cell.w-.5);
    float thick=smoothstep(.415,.803,cover);
    float cloud=mix(thick,.83+.17*thick,cloudDeck);
    vec3 vapour=skyLight*(.42+.3*cell.y+.21*(1.-thick))+directLight*(.12+.42*pow(beam,14.));
    sky=mix(sky,vapour,cloud);
    sky+=directLight*(.24*pow(beam,14.)+4.5*pow(beam,700.))*(1.-cloud);
    return mix(horizon,sky,smoothstep(-.04,.11,h));
}
// Twin headlamp footprints bound to the vehicle pose, independent of camera.
vec3 headlight(vec3 world){
    vec3 delta=world-driverPos;
    float z=dot(delta.xz,travel)-1.9;
    float side=abs(dot(delta.xz,vec2(travel.y,-travel.x)));
    float width=1.4+max(0.,z)*.24;
    float cone=exp(-2.2*pow(abs(side-.72)/width,2.));
    cone+=.24*exp(-.81*side*side/(width*width));
    float beam=smoothstep(.1,2.5,z)*(1.-smoothstep(33.,74.,z));
    float cutoff=1.-smoothstep(.5,1.15,delta.y-.018*z);
    return vec3(1.02,1.,.9)*cone*cutoff*beam*(.17+1.05*night)/(1.+.0017*z*z);
}
)glsl";

// Camera-relative 3D rain streaks. Wrapped world cells remain stationary
// under a moving chase camera. Depth testing rejects occluded droplets.
static const char *rainVertex=R"glsl(
uniform mat4 VP;
uniform vec3 eye,drift;
uniform vec2 screen;
uniform float clockSec,intensity;
out float alpha;
float rnd(uint n){
    n^=n>>16u; n*=0x7feb352du; n^=n>>15u; n*=0x846ca68bu; n^=n>>16u;
    return float(n&0xffffu)/65535.;
}
void main(){
    uint id=uint(gl_VertexID/6)*3u;
    float a=rnd(id),b=rnd(id+1u),c=rnd(id+2u);
    vec3 v=drift+vec3(0.,-9.-6.*b,0.);
    vec3 p=mod(vec3(a,b,c)*vec3(38,16,38)+v*clockSec-eye,vec3(38,16,38))-vec3(19,8,19);
    vec4 A=VP*vec4(eye+p,1.), B=VP*vec4(eye+p-v*(.009+.012*c),1.);
    if(min(A.w,B.w)<1.){gl_Position=vec4(2,2,2,1);alpha=0.;return;}
    vec2 d=(B.xy/B.w-A.xy/A.w)*screen;
    vec2 ortho=vec2(-d.y,d.x)*inversesqrt(.01+dot(d,d));
    int j=gl_VertexID%6;
    bool tip=(j==1 || j==2 || j==4);
    float edge=(j==2 || j>=4)?1.:-1.;
    vec4 pos=tip?B:A;
    pos.xy+=ortho*edge*pos.w*.78/screen;
    gl_Position=pos;
    alpha=intensity*(tip?.04:.5)*smoothstep(.8,2.,pos.w)*(1.-smoothstep(10.,19.,length(p)));
}
)glsl";
static const char *rainFragment=R"glsl(
in float alpha;
out vec4 color;
void main(){color=vec4(.77,.87,.95,alpha);}
)glsl";
}
