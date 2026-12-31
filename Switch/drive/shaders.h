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
    float h=clamp(dir.y,0.,1.);
    vec3 sky=environment(dir,0.)*mix(vec3(1.07,1.05,1.),vec3(.61,.85,1.18),sqrt(h));
    float d=max(0.,dot(dir,sun));
    sky+=vec3(1.,.77,.54)*(.3*pow(d,10.)+3.4*pow(d,450.));
    color=vec4(film(mix(vec3(.65,.71,.75),sky,smoothstep(-.06,.16,h))),1.);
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
    vec4 p=model*vec4(pos,1.);
    world=p.xyz;
    N=mat3(model)*normal;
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
    return texture(shadows,vec3(projected.xy,projected.z-.00022));
}
)glsl";

static const char *ground = R"glsl(
uniform sampler2DArray surfaces;
uniform vec3 car;
uniform vec2 forward;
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
        if(material==1) st=tex*vec2(.18,.15);
        vec3 sampleColor=texture(surfaces,vec3(st,float(material-1))).rgb;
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
    } else if(material>=5 && material<=7){
        vec4 leaf=texture(surfaces,vec3(tex,float(material-1)));
        if(leaf.a<.42)discard;
        c*=leaf.rgb*leaf.rgb;
        light=.54+.16*abs(dot(n,sun));indirect=.29;
    } else if(material==8){
        vec2 grid=tex*vec2(11.,12.);
        vec2 gap=abs(fract(grid)-.5);
        if(dist>52. || min(gap.x,gap.y)>.041)discard;
        c*=.56;
    } else if(material==9)c=mix(c,vec3(.13,.19,.24),.63);
    else if(material==10)c=vec3(.13,.25,.29);
    else if(material==13)c+=.32;
    vec3 lit=c*(indirect*vec3(.84,.97,1.2)+light*shade*vec3(1.02,.95,.81));
    if(material>=1 && material<=4 || material==11 || material==12){
        vec2 rel=world.xz-car.xz;
        vec2 local=vec2(dot(rel,vec2(forward.y,-forward.x)),dot(rel,forward));
        vec2 offset=local+vec2(dot(sun.xz,vec2(forward.y,-forward.x)),dot(sun.xz,forward))*.48;
        float groundShadow=1.-smoothstep(.0,.39,length(max(abs(offset)-vec2(.86,2.12),vec2(0.))));
        float contact=1.-smoothstep(.0,.54,length(max(abs(local)-vec2(.76,1.84),vec2(0.))));
        lit*=1.-.73*contact;
        lit*=1.-.54*groundShadow*shade;
    }
    float fog=1.-exp(-.000007*dist*dist);
    color=vec4(film(mix(lit,vec3(.59,.67,.76),fog)),1.);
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
    vec3 col=c*(vec3(.29,.34,.44)*(.76+.35*n.y)+highlight*(1.36*l*shade));
    col+=spec*reflectance;
    col+=highlight*pow(h,gloss)*reflectance*shade*9.;
    col*=mix(.43,1.,ao);
    if(material==23)col+=vec3(1.8,.029,.006)*(.066+braking);
    if(material==24)col+=vec3(.17,.19,.21);
    color=vec4(film(col),1.);
})glsl";

static const char *resolve = R"glsl(
in vec2 uv;
uniform sampler2D scene;
uniform vec2 pixel;
uniform float fade;
out vec4 color;
void main(){
    vec3 c=texture(scene,uv).rgb;
    vec3 a=texture(scene,uv+pixel*vec2(0.,1.)).rgb;
    vec3 b=texture(scene,uv-pixel*vec2(0.,1.)).rgb;
    vec3 d=texture(scene,uv+pixel*vec2(1.,0.)).rgb;
    vec3 e=texture(scene,uv-pixel*vec2(1.,0.)).rgb;
    vec3 avg=(a+b+d+e)*.25;
    c=mix(c,avg,.46*smoothstep(.095,.47,length(c-avg)));
    vec2 p=(uv-.5)*vec2(1.22,1.);
    c*=1.-.28*dot(p,p);
    c*=mix(1.,(.19+.81*smoothstep(.0,.46,uv.y))*(1.-.43*smoothstep(.81,1.,uv.y)),fade);
    color=vec4(c,1.);
})glsl";

static const char *ui = R"glsl(
layout(location=0) in vec2 pos;
layout(location=1) in vec2 uv;
layout(location=2) in vec4 tint;
out vec2 st;
out vec4 paint;
void main(){
    gl_Position=vec4(pos.x/640.-1.,1.-pos.y/360.,0.,1.);
    st=uv;paint=tint;
})glsl";
static const char *uiFrag = R"glsl(
in vec2 st;
in vec4 paint;
out vec4 color;
uniform sampler2D font;
void main(){
    float a=st.x<0.?1.:texture(font,st).r;
    color=vec4(paint.rgb,paint.a*a);
})glsl";
}
