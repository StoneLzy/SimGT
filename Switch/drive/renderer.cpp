#include "platform.h"
#include "lab.h"
#include "version.h"
#include "probes.h"
#include "resolution.h"
#include "shaders.h"
#include <zstd.h>
#include <vector>
#include <array>
#include <algorithm>
#include <string>
#include <memory>
#define GLM_FORCE_PURE
#include <glm/glm.hpp>
#include <glm/gtc/matrix_transform.hpp>
#include <glm/gtc/type_ptr.hpp>
using namespace glm;
using std::vector;

namespace {
Bench bench;
int savedMarks=0;

GLuint vao, atlas, skies, surfaces, shadow, framebuffer, scene;
struct Target {GLuint fbo=0,color=0,depth=0;};
Target low, high;
#ifndef __SWITCH__
Target reference;
#endif
AdaptiveResolution resolution;
bool automatic=false;
GLuint skyProgram, worldProgram, solidProgram, wireProgram, carProgram, depthProgram, resolveProgram, hudProgram;
GLint output;
int width=960, height=540, batches=0, triangles=0;
char failure[1024];
const vec3 sunlight=normalize(vec3(-.62f,1.f,.37f));
mat4 lightVP;
vec3 eye;
const vec3 paints[]={vec3(.018,.098,.57),vec3(.82,.84,.86),vec3(.56,.012,.014),vec3(.026,.032,.04)};
int paintIndex=0;
struct Mesh {
    size_t offset;
    int base;
    int group,count;
    vec3 center,halfSize;
    float radius;
    size_t firstBox;
};
constexpr int chunkIndices=512*3; // NXTC v4, consecutive indices in the original order.
struct Box {vec3 center,half;};
vector<Box> boxes;
struct TrackDraws {
    vector<GLsizei> counts;
    vector<GLint> bases;
    vector<const void*> offsets;
    void prepare(size_t size) {
        counts.reserve(size);bases.reserve(size);offsets.reserve(size);
    }
    void add(const Mesh &m,int first,int n) {
        const size_t offset=m.offset+size_t(first)*2;
        if (!bases.empty() && bases.back()==m.base &&
            uintptr_t(offsets.back())+size_t(counts.back())*2==offset) {
            counts.back()+=n;
        } else {
            counts.push_back(n);bases.push_back(m.base);offsets.push_back((const void*)offset);
        }
        triangles+=n/3;
    }
    void submit() {
        if (counts.empty()) return;
        // Count actual index ranges in the HUD, even when sent in a single API call.
        batches+=int(counts.size());
#ifdef __SWITCH__
        if (!glMultiDrawElementsBaseVertex) {
            for (size_t i=0;i<counts.size();++i)
                glDrawElementsBaseVertex(GL_TRIANGLES,counts[i],GL_UNSIGNED_SHORT,offsets[i],bases[i]);
        } else
#endif
        glMultiDrawElementsBaseVertex(GL_TRIANGLES,counts.data(),GL_UNSIGNED_SHORT,offsets.data(),
                                      GLsizei(counts.size()),bases.data());
        counts.clear();bases.clear();offsets.clear();
    }
} trackDraws, solidDraws, wireDraws;
bool manualAA=true, fastPlay=false;
int lastDisplay=-1, portableHeight=540, consoleHeight=720;
#ifndef __SWITCH__
const bool supersample=getenv("NX_AA_REFERENCE")!=nullptr;
#endif
GLuint geom, storage;
size_t capacity, cursor;
vector<Mesh> meshes;
vector<vec2> route;
struct Stats {
    float fps=0,mean=0,peak=0,sim=0;
    float elapsed=0,high=0,cpu=0;
    int n=0,position=0,valid=0;
    float p99=0;
    std::array<float,300> ring{};

    void tick(float dt,float stepTime) {
        ring[position]=dt;
        position=(position+1)%ring.size();
        valid=std::min(int(ring.size()),valid+1);
        elapsed+=dt; high=std::max(high,dt);cpu+=stepTime;
        ++n;
        if (elapsed>=1) {
            fps=n/elapsed;mean=1000*elapsed/n;peak=high*1000;sim=cpu/n;
            auto copy=ring;
            int rank=(valid*99+99)/100-1;
            std::nth_element(copy.begin(),copy.begin()+rank,copy.begin()+valid);
            p99=copy[rank]*1000.f;
            n=0; elapsed=0;high=0;cpu=0;
        }
    }
} stats;
inline void set(GLuint p,const char *n,int v){glUniform1i(glGetUniformLocation(p,n),v);}
inline void set(GLuint p,const char *n,float v){glUniform1f(glGetUniformLocation(p,n),v);}
inline void set(GLuint p,const char *n,vec2 v){glUniform2fv(glGetUniformLocation(p,n),1,value_ptr(v));}
inline void set(GLuint p,const char *n,vec3 v){glUniform3fv(glGetUniformLocation(p,n),1,value_ptr(v));}
inline void set(GLuint p,const char *n,const mat4 &v){glUniformMatrix4fv(glGetUniformLocation(p,n),1,GL_FALSE,value_ptr(v));}

GLuint program(const char *vs,const std::string &fs) {
    if (failure[0]) return 0;
    GLuint prog=glCreateProgram();
    for (auto stage:{GL_VERTEX_SHADER,GL_FRAGMENT_SHADER}) {
        GLuint shaderID=glCreateShader(stage);
        const char *src[]={"#version 330 core\n",stage==GL_VERTEX_SHADER?vs:fs.c_str()};
        glShaderSource(shaderID,2,src,nullptr);
        glCompileShader(shaderID);
        GLint compiled=0;
        glGetShaderiv(shaderID,GL_COMPILE_STATUS,&compiled);
        if (!compiled) {
            glGetShaderInfoLog(shaderID,sizeof(failure)-1,nullptr,failure);
            return 0;
        }
        glAttachShader(prog,shaderID);
        glDeleteShader(shaderID);
    }
    glLinkProgram(prog);
    GLint linked=0;
    glGetProgramiv(prog,GL_LINK_STATUS,&linked);
    if (!linked) {
        glGetProgramInfoLog(prog,sizeof(failure)-1,nullptr,failure);
        return 0;
    }
    glUseProgram(prog);
    set(prog,"skyMap",0);set(prog,"surfaces",1);set(prog,"shadows",2);
    return prog;
}

namespace hud {
struct Point { vec2 position,uv;vec4 color; };
GLuint array,buffer;
vector<Point> stream;
float advance[192];
const vec4 white(1),ice(.82,.90,.97,1),teal(.20,1,.84,1),dark(.024,.057,.086,.86),red(1,.29,.21,1);
void init() {
    stream.reserve(13000);
    glGenVertexArrays(1,&array);glBindVertexArray(array);
    glGenBuffers(1,&buffer);glBindBuffer(GL_ARRAY_BUFFER,buffer);
    for (int i=0;i<3;i++){
        glEnableVertexAttribArray(i);
        glVertexAttribPointer(i,i==2?4:2,GL_FLOAT,GL_FALSE,sizeof(Point),(void*)(uintptr_t)(i*8));
    }
}
void quad(vec2 p,vec2 q,vec2 r,vec2 s,vec4 c,vec2 tl=vec2(-1),vec2 br=vec2(-1)){
    Point a{p,tl,c}, b{q,vec2(br.x,tl.y),c}, d{r,br,c}, e{s,vec2(tl.x,br.y),c};
    stream.insert(stream.end(),{a,b,d,a,d,e});
}
void rect(float x,float y,float w,float h,vec4 c,float slant=0){
    quad({x+slant,y},{x+w+slant,y},{x+w,y+h},{x,y+h},c);
}
void line(vec2 a,vec2 b,float t,vec4 c){
    vec2 d=b-a;
    if (dot(d,d)<.00001f) return;
    vec2 s=normalize(vec2(-d.y,d.x))*t*.5f;
    quad(a+s,b+s,b-s,a-s,c);
}
float measure(const char *str,float size,int face=0,float spacing=0){
    float sum=0;
    for (;*str;++str) sum+=advance[face*96+*str-32]*(size/48.f)+spacing;
    return sum;
}
void text(const char *str,float x,float y,float size,vec4 color,int face=0,float spacing=0){
    float scale=size/48.f;
    for (;*str;++str) {
        int code=face*96+*str-32;
        if (*str!=' ') {
            vec2 st(float(code%16),float(code/16)), cells(16,12);
            float l=x-6*scale,t=y-49*scale,r=l+64*scale,b=t+64*scale;
            quad({l,t},{r,t},{r,b},{l,b},color,(st+.5f/64.f)/cells,(st+1.f-.5f/64.f)/cells);
        }
        x+=advance[code]*scale+spacing;
    }
}
void right(const char *s,float x,float y,float size,vec4 c,int face=0){
    text(s,x-measure(s,size,face),y,size,c,face);
}
void flush(){
    glDisable(GL_DEPTH_TEST);
    glEnable(GL_BLEND); glBlendFunc(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA);
    glUseProgram(hudProgram);
    glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,atlas);
    glBindVertexArray(array); glBindBuffer(GL_ARRAY_BUFFER,buffer);
    glBufferData(GL_ARRAY_BUFFER,stream.size()*sizeof(Point),stream.data(),GL_STREAM_DRAW);
    glDrawArrays(GL_TRIANGLES,0,stream.size());
    glDisable(GL_BLEND);
    stream.clear();
}
void logo(){
    rect(46,38,7,24,teal,9); rect(57,38,7,24,teal,9);
    text("SimGT",74,63,36,white,1);
    text("NX",166,62,25,teal,1);
}
void loading(float part,const char *label){
    glBindFramebuffer(GL_FRAMEBUFFER,output);
    glViewport(0,0,1280,720);
    glClearColor(.023,.049,.079,1);glClear(GL_COLOR_BUFFER_BIT);
    logo();
    text("JAPAN     /     2.045 KM",59,318,17,teal,0,2);
    text("TSUKUBA CIRCUIT",50,415,115,white,1);
    rect(56,603,1168,4,vec4(.12,.18,.23,1));rect(56,603,1168*part,4,teal);
    text(label,56,644,21,ice);
    char s[32];snprintf(s,sizeof s,"%d%%",int(part*100));
    right(s,1224,644,21,teal);
    flush();loadingPresent();
}
void clockText(float time,char* str){
    if (time<=0 || time>5999) {strcpy(str,"--:--.---");return;}
    int ms=int(time*1000);
    snprintf(str,32,"%d:%02d.%03d",ms/60000,(ms/1000)%60,ms%1000);
}
void layout(const float* p,int mode,bool paused,bool profile,int view) {
    char s[128];
    if (mode==0) {
        rect(0,23,213,55,vec4(.01,.023,.049,.59),17);
        logo();
        right("TSUKUBA CIRCUIT    /    JAPAN      " SIMGT_NX_VERSION,1230,59,18,white);
        rect(699,547,528,34,dark,7);
        const char *choice=trace::current.dock==1?"DOCKED     SYSTEM POWER":
            (fastPlay?"L3   HANDHELD     FAST":"L3   HANDHELD     STANDARD");
        text(choice,719,570,18,white,0,.6f);
        if (automatic) snprintf(s,sizeof s,"DOWN   AUTO     AA %s",manualAA?"ON":"OFF");
        else snprintf(s,sizeof s,"DOWN   %dp     AA %s",height,manualAA?"ON":"OFF");
        right(s,1207,570,17,ice);
        rect(699,590,528,32,dark,7);
        text("X   TEST 540 / 720       L + X   TEST VIDEO SAVE",719,612,18,teal,0,.6f);
        rect(49,499,4,97,teal);
        text("NISSAN     /     2000     /     BNR34",70,521,18,teal,0,1);
        text("SKYLINE GT-R",66,593,86,white,1);
        text("V-spec II",517,592,36,ice,1);
        rect(47,630,176,47,teal,9);text("A    DRIVE",85,662,24,vec4(.01,.055,.08,1),1);
        text("Y   DEMO",260,661,21,white);
        text("STICK   ORBIT",405,661,19,ice);
        text("ZL / ZR   ZOOM",580,661,19,ice);
        text("< >   PAINT",780,661,19,ice);
        right("+   EXIT",1225,661,19,ice);
    } else {
        rect(37,34,230,91,dark,0); rect(37,34,4,91,teal);
        snprintf(s,sizeof s,"%s   /   LAP %02d",mode==2?"DEMO":"FREE RUN",int(p[13])+1);
        text(s,55,64,18,teal,0,1);
        clockText(p[11],s);text(s,53,110,45,white,1);
        if (p[12]>.1f && p[12]<5999) {
            rect(37,127,230,37,dark);text("BEST",55,152,16,teal);
            clockText(p[12],s);right(s,246,154,25,white,1);
        }
        const vec2 origin(1111,109);
        auto mapPos=[&](vec2 q){return origin+vec2(q.x,-q.y)*.326f;};
        for (int pass=0;pass<2;++pass)
            for (size_t i=0;i<route.size();++i)
                line(mapPos(route[i]),mapPos(route[(i+1)%route.size()]),pass?3.f:7.f,pass?white:dark);
        vec2 pm=mapPos(vec2(p[0],p[2]));
        rect(pm.x-6,pm.y-6,12,12,dark);
        rect(pm.x-4,pm.y-4,8,8,teal);
        rect(921,570,307,109,dark,20);
        for(int i=0;i<36;i++) {
            vec4 c=i<36*p[7]/8000.f?(i>=31?red:teal):vec4(.29,.36,.42,.71);
            rect(952+i*7.8f,581,6,9,c,2);
        }
        snprintf(s,sizeof s,"%d",int(std::abs(p[6])+.5f));
        right(s,1074,659,84,white,1);
        text("KM/H",1083,655,19,ice);
        rect(1155,606,56,56,teal,10);
        if (p[8]>.5f) snprintf(s,sizeof s,"%d",int(p[8])); else strcpy(s,"R");
        text(s,1173,653,52,vec4(.02,.06,.08,1),1);
        rect(41,635,188,42,dark,7);
        text("BRK",56,662,15,ice);text("GAS",138,662,15,ice);
        rect(94,649,34,13,vec4(.36,.39,.42,1));rect(94,649,34*p[10],13,red);
        rect(178,649,35,13,vec4(.36,.39,.42,1));rect(178,649,35*p[9],13,teal);
        if (p[30]<6 && !paused) {
            rect(332,638,527,37,dark,6);
            text(mode==2?"B  RETURN       R  CAMERA       -  PAUSE":"ZR  GAS       ZL  BRAKE       X  RECOVER       R  CAMERA",
                357,663,17,white);
        }
        if (bench.done) {
            rect(0,0,1280,720,vec4(.01,.03,.06,.60));
            rect(284,100,712,520,vec4(.015,.043,.067,.96));
            rect(284,100,712,4,teal);
            text("TEST COMPLETE",324,167,50,white,1);
#ifdef __SWITCH__
            right(appletGetOperationMode()==AppletOperationMode_Console?"DOCKED":"HANDHELD",952,161,18,teal);
#else
            right("MAC   /   FIXED STEP",952,161,18,teal);
#endif
            text("PASS",326,209,16,ice);
            right("FPS",575,209,16,ice);right("MAX MS",696,209,16,ice);
            right("K TRIS",820,209,16,ice);right("FRAMES",952,209,16,ice);
            rect(326,221,626,1,vec4(.30,.40,.44,.58));
            for (int i=0;i<bench.passes();++i) {
                const auto &q=bench.samples[i];
                const float y=250+i*32;
                text(bench.label(i+1),326,y,21,white);
#ifdef __SWITCH__
                if (bench.test==live::Stills) {
                    right("-",575,y,22,ice);right("-",696,y,22,ice);
                } else {
                    snprintf(s,sizeof s,"%.1f",q.fps());right(s,575,y,22,teal);
                    snprintf(s,sizeof s,"%.1f",q.peak*.001);right(s,696,y,22,q.peak>40000?red:white);
                }
#else
                right("-",575,y,22,ice);right("-",696,y,22,ice);
#endif
                snprintf(s,sizeof s,"%.1f",q.frames?q.triangleTotal*.001/q.frames:0.);
                right(s,820,y,22,white);
                snprintf(s,sizeof s,"%d",q.frames);right(s,952,y,22,white);
            }
            rect(326,428,626,1,vec4(.30,.40,.44,.58));
            if (bench.test==live::Stills)
                text("Image comparison only. Timing disabled.",326,467,20,ice);
            if (bench.test==live::Power || bench.test==live::Drive || bench.test==live::AA || bench.test==live::Auto)
                text("Check measured clocks in the log.",326,467,20,ice);
            if (bench.capturePair())
                text(bench.captureResult==0?"Clip requested. Check the Album to verify.":
                     bench.captureResult==-2?"Mac test only. No video requested.":"Clip request unavailable. See log.",326,467,20,ice);
            text(bench.saved?"Frame log saved":"Log failed. Press + to retry.",326,503,21,bench.saved?teal:red);
            rect(326,542,626,1,vec4(.30,.40,.44,.58));
            text("B    GARAGE",326,583,22,white);right("+    EXIT",952,583,22,white);
        } else if (paused) {
            rect(0,0,1280,720,vec4(.01,.03,.06,.67));
            text("PAUSED",488,311,98,white,1);
            text("-   RESUME         A   RESTART         B   GARAGE",411,390,23,teal);
            text("L   Handbrake      Right stick   Pedals      R   Camera",405,457,19,white);
            text("Up   Frame stats      Down   Resolution      +   Exit",413,492,19,white);
            text("D-pad right   Mark trace while driving     +   Save & exit",396,527,19,ice);
        }
        if (bench.active()) {
            rect(385,34,499,47,dark,9);
            const char *stage=bench.test==live::Profile && !bench.capturePair() ?
                              (bench.candidate()?"TEST B":"BASE A") : bench.label(bench.pass);
            snprintf(s,sizeof s,"%d / %d    %s    %dp    %s",bench.pass,bench.passes(),stage,height,live::connected()?"LIVE":"LOCAL");
            text(s,408,65,21,teal);
            if (bench.captureResult!=-1) {
                rect(414,86,445,35,dark,6);
                text(bench.captureResult==0?"SAVE REQUEST SENT":"UNAVAILABLE   /   HOLD CAPTURE NOW",434,110,18,white);
            }
        } else if (trace::marks>savedMarks && !paused) {
            rect(42,595,296,31,dark,5);
            snprintf(s,sizeof s,"MARK %02d     %.1f s      +   SAVE LOG",trace::marks,trace::sinceMark());
            text(s,56,616,16,teal);
        }
    }
    if (profile && !bench.done) {
        rect(38,187,318,154,dark);rect(38,187,4,154,teal);
        if (automatic && !bench.test)
            snprintf(s,sizeof s,"AUTO %dp   /   %.1f FPS%s",height,stats.fps,manualAA?"   AA":"");
        else snprintf(s,sizeof s,"%d x %d    /    %.1f FPS%s",width,height,stats.fps,trace::current.variant==2?"   AA":"");
        text(s,54,215,21,teal);
        snprintf(s,sizeof s,"Frame   %.2f ms   max %.2f",stats.mean,stats.peak);
        text(s,54,243,18,white);
        snprintf(s,sizeof s,"Sim   %.2f ms    /    %d steps",stats.sim,int(p[29]));
        text(s,54,270,18,ice);
        if (!bench.test && mode && fastPlay && trace::current.dock==0)
            snprintf(s,sizeof s,"APM   %s    /    LEFT   AA",
                     trace::current.apmConfig==0x92220007u?"FAST":"STANDARD");
        else snprintf(s,sizeof s,"%d draws   /   %d k tris",batches,triangles/1000);
        text(s,54,298,18,ice);
#ifdef __SWITCH__
        snprintf(s,sizeof s,"P99   %.2f ms   /   %d frames",stats.p99,stats.valid);
#else
        snprintf(s,sizeof s,"Mac fixed step   /   not live FPS");
#endif
        text(s,54,326,18,teal);
    }
    flush();
}
} // namespace hud

bool fail(const char *msg) {
    if (!failure[0]) snprintf(failure,sizeof(failure),"%s",msg);
    return false;
}
void surface(GLuint &id,int w,int h,const void *data,bool mono=false,bool mip=true) {
    glGenTextures(1,&id);glBindTexture(GL_TEXTURE_2D,id);
    glTexImage2D(GL_TEXTURE_2D,0,mono?GL_R8:GL_RGBA8,w,h,0,mono?GL_RED:GL_RGBA,GL_UNSIGNED_BYTE,data);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,mip?GL_LINEAR_MIPMAP_LINEAR:GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
    if (mip) glGenerateMipmap(GL_TEXTURE_2D);
}

bool prepareTarget(Target &target,int h){
    if (target.fbo) return true;
    const int w=h*16/9;
    glGenFramebuffers(1,&target.fbo);
    glGenRenderbuffers(1,&target.depth);
    glActiveTexture(GL_TEXTURE0);
    surface(target.color,w,h,nullptr,false,false);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);
    glBindFramebuffer(GL_FRAMEBUFFER,target.fbo);
    glFramebufferTexture2D(GL_FRAMEBUFFER,GL_COLOR_ATTACHMENT0,GL_TEXTURE_2D,target.color,0);
    glBindRenderbuffer(GL_RENDERBUFFER,target.depth);
    glRenderbufferStorage(GL_RENDERBUFFER,GL_DEPTH_COMPONENT24,w,h);
    glFramebufferRenderbuffer(GL_FRAMEBUFFER,GL_DEPTH_ATTACHMENT,GL_RENDERBUFFER,target.depth);
    return glCheckFramebufferStatus(GL_FRAMEBUFFER)==GL_FRAMEBUFFER_COMPLETE;
}

// Allocate each size once. Switching between them never reallocates storage
// or filters pixels outside the active image. HUD and output stay at 720p.
bool renderTarget(){
    Target *target=height==540 ? &low : height==720 ? &high : nullptr;
#ifndef __SWITCH__
    if (height==1440 && supersample) target=&reference;
#endif
    if (!target || !prepareTarget(*target,height)) return false;
    framebuffer=target->fbo;
    scene=target->color;
    return true;
}

bool selectHeight(int h) {
    if (h==height) return true;
    height=h;
    width=height*16/9;
    return renderTarget();
}

bool adapt(float dt) {
    const auto &f=trace::current;
    return selectHeight(resolution.update(int(trace::sequence()),f.gpuFrame,f.gpuUs,dt>.020f));
}

void geometryInit(){
    glGenVertexArrays(1,&geom);
    glBindVertexArray(geom);
    glGenBuffers(1,&storage);
    glBindBuffer(GL_ARRAY_BUFFER,storage);
    glBufferData(GL_ARRAY_BUFFER,capacity,nullptr,GL_STATIC_DRAW);
    glBindBuffer(GL_ELEMENT_ARRAY_BUFFER,storage);
    for (int i=0;i<5;i++) glEnableVertexAttribArray(i);
    glVertexAttribPointer(0,3,GL_FLOAT,GL_FALSE,24,nullptr);
    glVertexAttribPointer(1,3,GL_BYTE,GL_TRUE,24,(void*)12);
    glVertexAttribPointer(2,4,GL_UNSIGNED_BYTE,GL_TRUE,24,(void*)16);
    glVertexAttribPointer(3,2,GL_HALF_FLOAT,GL_FALSE,24,(void*)20);
    glVertexAttribPointer(4,1,GL_UNSIGNED_BYTE,GL_FALSE,24,(void*)15);
}

bool upload(uint32_t type,uint32_t key,const uint8_t *data,size_t size){
    glActiveTexture(GL_TEXTURE0);
    if (type==0 && size==sizeof(hud::advance)+1024*768){
        memcpy(hud::advance,data,sizeof(hud::advance));
        surface(atlas,1024,768,data+sizeof(hud::advance),true);
    } else if (type==1 && size==2048*1024*4){
        surface(skies,2048,1024,data);
    } else if (type==2 && key<7 && size==1024*1024*4){
        if (key==0) {
            glGenTextures(1,&surfaces);
            glBindTexture(GL_TEXTURE_2D_ARRAY,surfaces);
            glTexImage3D(GL_TEXTURE_2D_ARRAY,0,GL_RGBA8,1024,1024,7,0,GL_RGBA,GL_UNSIGNED_BYTE,nullptr);
            glTexParameteri(GL_TEXTURE_2D_ARRAY,GL_TEXTURE_MIN_FILTER,GL_LINEAR_MIPMAP_LINEAR);
            glTexParameteri(GL_TEXTURE_2D_ARRAY,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
        }
        glBindTexture(GL_TEXTURE_2D_ARRAY,surfaces);
        glTexSubImage3D(GL_TEXTURE_2D_ARRAY,0,0,0,key,1024,1024,1,GL_RGBA,GL_UNSIGNED_BYTE,data);
        if (key==6) glGenerateMipmap(GL_TEXTURE_2D_ARRAY);
    } else if (type==4 && size && size%sizeof(vec2)==0){
        route.resize(size/sizeof(vec2));memcpy(route.data(),data,size);
    } else if (type==5 && size>=32 && key<=12){
        struct Section {uint32_t vertices,indices;vec3 lo,hi;} h;
        static_assert(sizeof(Section)==32);
        memcpy(&h,data,sizeof h);
        size_t vertexBytes=size_t(h.vertices)*24, indexBytes=size_t(h.indices)*2;
        const size_t chunks=key>=10?(size_t(h.indices)+chunkIndices-1)/chunkIndices:0;
        static_assert(sizeof(Box)==24);
        if (!h.vertices || !h.indices || h.vertices>65535 || h.indices%3 ||
            vertexBytes+indexBytes+32+chunks*sizeof(Box)!=size ||
            cursor+vertexBytes+indexBytes>capacity) return fail("Bad geometry range");
        glBindBuffer(GL_ARRAY_BUFFER,storage);
        glBufferSubData(GL_ARRAY_BUFFER,cursor,vertexBytes+indexBytes,data+32);
        meshes.push_back({cursor+vertexBytes,int(cursor/24),int(key),int(h.indices),
                          (h.lo+h.hi)*.5f,(h.hi-h.lo)*.5f,length(h.hi-h.lo)*.5f,boxes.size()});
        for (size_t i=0;i<chunks;i++) {
            vec3 corners[2];
            memcpy(corners,data+32+vertexBytes+indexBytes+i*sizeof(Box),sizeof corners);
            boxes.push_back({(corners[0]+corners[1])*.5f,(corners[1]-corners[0])*.5f});
        }
        cursor+=vertexBytes+(indexBytes+23)/24*24;
    } else return fail("Unexpected pack section");
    return glGetError()==GL_NO_ERROR || fail("GPU upload failed");
}

bool load(){
#ifdef __SWITCH__
    const char *file="romfs:/tsukuba.pack";
#else
    const char *file="tsukuba.pack";
#endif
    vector<char> io(256*1024);
    std::unique_ptr<FILE,decltype(&fclose)> fp(fopen(file,"rb"),fclose);
    if (!fp) return fail("Cannot open Tsukuba pack");
    setvbuf(fp.get(),io.data(),_IOFBF,io.size());
    uint32_t hdr[5];
    if (fread(hdr,1,sizeof hdr,fp.get())!=sizeof hdr || memcmp(hdr,"NXTC",4) ||
        hdr[1]!=4 || hdr[2]>8192 || hdr[3]==0 || hdr[4]>96*1024*1024) return fail("Unexpected NXTC header");
    capacity=hdr[4];
    geometryInit();
    vector<uint8_t> raw,packed;
    std::unique_ptr<ZSTD_DCtx,decltype(&ZSTD_freeDCtx)> decoder(ZSTD_createDCtx(),ZSTD_freeDCtx);
    uint64_t decoded=0;
    int64_t next=0;
    for (unsigned i=0;i<hdr[2];++i) {
        uint32_t info[4];
        if (fread(info,1,sizeof info,fp.get())!=sizeof info) return fail("Incomplete section header");
        auto [type,key,length,size]=info;
        if (length==0 || length>12*1024*1024 || size>12*1024*1024 || !size || !decoder)
            return fail("Invalid block size");
        if (packed.size()<length) packed.resize(length);
        if (raw.size()<size) raw.resize(size);
        if (fread(packed.data(),1,length,fp.get())!=length) return fail("Short read from SD. Stop and check media.");
        if (ZSTD_decompressDCtx(decoder.get(),raw.data(),size,packed.data(),length)!=size)
            return fail("Asset checksum error. Check the copy of SimGT NX.");
        if (!upload(type,key,raw.data(),size)) return false;
        decoded+=size;
        if (drive_ns()>=next && atlas) {
            if (!beforeStart()) return false;
            hud::loading(.86f*decoded/hdr[3],type<=2?"SKY & SURFACES":type<5?"CIRCUIT":key<10?"SKYLINE GT-R":"TRACK GEOMETRY");
            next=drive_ns()+65000000;
        }
    }
    fp.reset();
    trackDraws.prepare(boxes.size());
    solidDraws.prepare(boxes.size());
    wireDraws.prepare(boxes.size());
    return (cursor==capacity && decoded==hdr[3] && !route.empty() && skies && surfaces && atlas && !meshes.empty())
        || fail("Incomplete Tsukuba pack");
}

void draw(const Mesh &m){
    glDrawElementsBaseVertex(GL_TRIANGLES,m.count,GL_UNSIGNED_SHORT,(const void*)m.offset,m.base);
    ++batches;triangles+=m.count/3;
}

bool lightMap() {
    // Static occluders are rendered once for this fixed daylight time.
    const vec3 center(140,0,40);
    lightVP=ortho(-340.f,340.f,-340.f,340.f,5.f,1250.f)*
        lookAt(center+sunlight*600.f,center,vec3(0,1,0));
    glGenTextures(1,&shadow);glBindTexture(GL_TEXTURE_2D,shadow);
    glTexImage2D(GL_TEXTURE_2D,0,GL_DEPTH_COMPONENT24,2048,2048,0,GL_DEPTH_COMPONENT,GL_UNSIGNED_INT,nullptr);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_COMPARE_MODE,GL_COMPARE_REF_TO_TEXTURE);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_COMPARE_FUNC,GL_LEQUAL);
    GLuint fb;
    glGenFramebuffers(1,&fb);glBindFramebuffer(GL_FRAMEBUFFER,fb);
    glFramebufferTexture2D(GL_FRAMEBUFFER,GL_DEPTH_ATTACHMENT,GL_TEXTURE_2D,shadow,0);
    glDrawBuffer(GL_NONE);glReadBuffer(GL_NONE);
    if (glCheckFramebufferStatus(GL_FRAMEBUFFER)!=GL_FRAMEBUFFER_COMPLETE) return fail("Shadow target failed");
    glViewport(0,0,2048,2048);
    glEnable(GL_DEPTH_TEST);glDepthFunc(GL_LESS);glClear(GL_DEPTH_BUFFER_BIT);
    glEnable(GL_POLYGON_OFFSET_FILL);glPolygonOffset(1.6f,2);
    glUseProgram(depthProgram);set(depthProgram,"sunVP",lightVP);
    glBindVertexArray(geom);
    for (auto &m:meshes) if (m.group==10) draw(m);
    glDisable(GL_POLYGON_OFFSET_FILL);glDeleteFramebuffers(1,&fb);
    return glGetError()==GL_NO_ERROR || fail("Shadow pass failed");
}

int mode=0, camera=0;
bool paused=false, profile=false, autoRotate=true;
float orbit=-.78f, orbitPitch=.16f, zoom=7.05f;
float frameDt=0;
int64_t last=0;
void render(const float *p,bool beforeHud=false) {
    const bool measure=bench.active() && bench.test!=live::Drive;
    const bool candidate=!measure || bench.candidate();
    auto &timing=trace::current;
    const bool filtered=timing.variant==2;
    int64_t then=measure?drive_ns():0;
    auto stage=[&](int &field) {
        if (!measure) return;
        const int64_t now=drive_ns();
        field=trace::micros(now-then);
        then=now;
    };
    vec3 car(p[0],p[1],p[2]);
    vec3 f(sinf(p[3]),0,cosf(p[3])),right(f.z,0,-f.x),up(0,1,0);
    mat4 body(1.f);
    body[2]=vec4(normalize(f+up*p[4]),0);
    body[1]=vec4(normalize(up-f*p[4]-right*p[5]),0);
    body[0]=vec4(cross(vec3(body[1]),vec3(body[2])),0);
    body[3]=vec4(car,1);
    vec3 target;
    float fov=48;
    if (!mode) {
        eye=car+(f*cosf(orbit)+right*sinf(orbit))*zoom*cosf(orbitPitch)+up*(.78f+zoom*sinf(orbitPitch));
        target=car+up*.32f; fov=34.f;
    } else if (camera==2) {
        eye=car+vec3(body[2])*1.72f+up*1.06f;
        target=eye+vec3(body[2])*16.f-up*.77f;
        fov=65;
    } else {
        float speed=clamp(p[6]*.005f,0.f,1.f);
        // FrameSampler supplies the desktop boom lag (degrees), height and
        // pitch (radians) at the same interpolation fraction as the body.
        const float heading=p[3]-radians(p[31]);
        const vec3 dir(sinf(heading),0,cosf(heading));
        const vec3 forward=dir*cosf(p[33])+up*sinf(p[33]);
        const vec3 vertical=up*cosf(p[33])-dir*sinf(p[33]);
        const vec3 pivot(car.x,p[32],car.z);
        eye=pivot-forward*((camera?8.1f:6.3f)+speed*.45f)+vertical*(camera?3.38f:2.09f);
        target=pivot+forward*3.f+vertical*.78f+vec3(dir.z,0,-dir.x)*(.0075f*clamp(p[31],-16.f,16.f));
        fov=(camera?49.f:47.f)+speed*6.f;
    }
    mat4 projection=perspective(radians(fov),16.f/9.f,.16f,680.f);
    projection[0][0]*=-1; // SimGT uses +Z forward, +X right.
    mat4 vp=projection*lookAt(eye,target,up);
    if (mode && camera!=2) {
        // R34 Tour outer lamp centres, projected into the 1280x720 output.
        // This measures camera motion without an expensive framebuffer read.
        const mat4 mvp=vp*body;
        const vec4 l=mvp*vec4(-.60f,.853f,-2.195f,1),r=mvp*vec4(.60f,.853f,-2.195f,1);
        if (l.w>.1f && r.w>.1f)
            trace::current.tailX=int(640000.f*(1.f+.5f*(l.x/l.w+r.x/r.w))+.5f);
    }
    glBindFramebuffer(GL_FRAMEBUFFER,framebuffer);glViewport(0,0,width,height);
    glClear(GL_DEPTH_BUFFER_BIT);
    glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,skies);
    glActiveTexture(GL_TEXTURE1);glBindTexture(GL_TEXTURE_2D_ARRAY,surfaces);
    glActiveTexture(GL_TEXTURE2);glBindTexture(GL_TEXTURE_2D,shadow);
    stage(timing.setupUs);
    auto drawSky=[&]() {
        glBindVertexArray(vao);
        glUseProgram(skyProgram);
        set(skyProgram,"eye",eye);set(skyProgram,"sun",sunlight);set(skyProgram,"invVP",inverse(vp));
        glDrawArrays(GL_TRIANGLES,0,3);
        stage(timing.skyUs);
    };
    if (!candidate) {glDisable(GL_DEPTH_TEST);drawSky();}
    glEnable(GL_DEPTH_TEST);
    glBindVertexArray(geom);
    auto use=[&](GLuint program) {
        glUseProgram(program);
        set(program,"VP",vp);set(program,"eye",eye);set(program,"sun",sunlight);
        set(program,"car",car);set(program,"sunVP",lightVP);
    };
    // Both visibility paths use exactly the same per-material shader.
    const mat4 tp=transpose(vp);
    const vec3 pixelX=vec3(tp[0])*(2.f/(width*projection[0][0]*projection[0][0]));
    const vec3 pixelY=vec3(tp[1])*(2.f/(height*projection[1][1]*projection[1][1]));
    GLuint activeGround=0;
    auto ground=[&](GLuint program) {
        if (activeGround==program) return;
        use(program);
        if (program==solidProgram) {
            set(program,"forward",vec2(f.x,f.z));
            set(program,"pixelX",pixelX);set(program,"pixelY",pixelY);
        }
        activeGround=program;
    };
    vec4 planes[6];
    for(int i=0;i<6;++i) {
        vec4 plane=tp[3]+(i%2?1.f:-1.f)*tp[i/2];
        planes[i]=plane/length(vec3(plane));
    }
    batches=triangles=0;
    for(const auto &m:meshes) {
        if (m.group<10 || distance(m.center,eye)>325.f+m.radius) continue;
        const bool wire=filtered && m.group==12;
        if (wire && distance(m.center,eye)>52.f+m.radius) continue;
        auto &list=wire ? wireDraws : m.group==10 ? solidDraws : trackDraws;
        bool visible=true;
        unsigned mask=0;
        for (int i=0;i<6;++i) {
            const vec4 plane=planes[i];
            // The packed extents enclose every triangle, including strips crossing cell edges.
            float extent=candidate ? dot(abs(vec3(plane)),m.halfSize)+.01f : m.radius;
            float d=dot(plane,vec4(m.center,1));
            if (d < -extent) {visible=false;break;}
            if (d<extent) mask|=1u<<i;
        }
        if (!visible) continue;
        if (!candidate) {
            ground(m.group==10?solidProgram:worldProgram);
            draw(m);
            continue;
        }
        if (!mask || m.count<=chunkIndices) {list.add(m,0,m.count);continue;}
        size_t box=m.firstBox;
        for (int j=0;j<m.count;j+=chunkIndices,++box) {
            const Box &b=boxes[box];
            bool keep=true;
            for (int i=0;i<6;++i) if (mask&(1u<<i)) {
                const vec4 plane=planes[i];
                if (dot(plane,vec4(b.center,1)) < -dot(abs(vec3(plane)),b.half)-.01f) {
                    keep=false;break;
                }
            }
            if (keep) list.add(m,j,std::min(chunkIndices,m.count-j));
        }
    }
    if (candidate) {
        // The pack stores opaque geometry first. Keep that order while
        // removing fragment discard from the opaque shader for early Z.
        if (!solidDraws.counts.empty()) {ground(solidProgram);solidDraws.submit();}
        if (!trackDraws.counts.empty()) {ground(worldProgram);trackDraws.submit();}
    }
    stage(timing.trackUs);
    if (!mode || camera!=2) {
        use(carProgram);
        set(carProgram,"paint",paints[paintIndex]);set(carProgram,"braking",p[10]);
        set(carProgram,"showroom",mode?0.f:1.f);
        for (auto &m:meshes) {
            if (m.group>=10) continue;
            mat4 transform=body;
            if (m.group) {
                int i=(m.group-1)%4;
                vec3 pivot((i%2?1.f:-1.f)*(i<2?.74f:.745f),.326f,i<2?1.3325f:-1.3325f);
                vec3 origin=car+right*pivot.x+f*pivot.z;
                origin.y=p[22+i];
                transform=rotate(translate(mat4(1),origin),p[3]+p[18+i],up);
                if (m.group<=4) transform=rotate(transform,p[14+i],vec3(1,0,0));
                transform=translate(transform,-pivot);
            }
            set(carProgram,"model",transform);draw(m);
        }
    }
    stage(timing.carUs);
    if (candidate) {
        // The fullscreen vertex shader emits z=w. Only the untouched far
        // plane should receive the sky, including holes in alpha-tested fences.
        glDepthFunc(GL_EQUAL);
        glDepthMask(GL_FALSE);
        drawSky();
        glDepthMask(GL_TRUE);
        glDepthFunc(GL_LESS);
    }
    if (filtered && !wireDraws.counts.empty()) {
        glBindVertexArray(geom);
        use(wireProgram);
        glDepthMask(GL_FALSE);
        glEnable(GL_BLEND);
        glBlendFunc(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA);
        wireDraws.submit();
        glDisable(GL_BLEND);
        glDepthMask(GL_TRUE);
    }
    glDisable(GL_DEPTH_TEST);
    glBindFramebuffer(GL_FRAMEBUFFER,output);glViewport(0,0,1280,720);
    glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,scene);
    glBindVertexArray(vao);glUseProgram(resolveProgram);
    set(resolveProgram,"pixel",vec2(1.f/width,1.f/height));
    set(resolveProgram,"fade",mode?0.f:1.f);
    int filterMode=filtered?(height==540?3:1):0;
#ifndef __SWITCH__
    if (supersample && bench.test==live::AA) filterMode=2;
#endif
    set(resolveProgram,"filterMode",filterMode);
    glDrawArrays(GL_TRIANGLES,0,3);
    stage(timing.resolveUs);
#ifndef __SWITCH__
    if (bench.test==live::Profile) snapshotComparison();
    if (bench.test==live::AA) snapshotEdges();
#endif
    if (beforeHud) return;
    hud::layout(p,mode,paused,profile,camera);
    stage(timing.hudUs);
}

// All four views of a pose use exactly the same vehicle, camera and sun.
// Return to the usual target before continuing the untimed demo.
bool comparePose(const float *p) {
    static constexpr int at[]={4500,24000,54500};
    if (bench.shot>=3 || trace::current.lap<at[bench.shot] || !live::connected()) return true;
    const int originalHeight=height;
    const auto frame=trace::current;
    ++bench.shot;
    for (int h:{540,720}) {
        if (!live::connected()) break;
        if (height!=h) {
            height=h;width=height*16/9;
            if (!renderTarget()) return false;
        }
        for (int filter=0;filter<=1;++filter) {
            trace::current.variant=filter+1;
            render(p,true);
            if (!live::still(bench.shot,height,filter!=0)) break;
        }
    }
    trace::current=frame;
    last=0;
    if (height==originalHeight) return true;
    height=originalHeight;width=height*16/9;
    return renderTarget();
}

bool initialize() {
    glGetIntegerv(GL_FRAMEBUFFER_BINDING,&output);
    glGenVertexArrays(1,&vao);
    hudProgram=program(shader::ui,shader::uiFrag);
    if (!hudProgram) return fail("HUD shader initialization failed");
    hud::init();
    if (!load()) return false;
    hud::loading(.88f,"SHADERS");
    std::string common=shader::common;
    skyProgram=program(shader::screen,common+shader::sky);
    const std::string trackVertex=std::string("#define STATIC_TRACK\n")+shader::geometry;
    worldProgram=program(trackVertex.c_str(),common+shader::varyings+shader::cutout);
    solidProgram=program(trackVertex.c_str(),common+shader::varyings+shader::ground);
    wireProgram=program(trackVertex.c_str(),common+shader::varyings+shader::wire);
    carProgram=program(shader::geometry,common+shader::varyings+shader::body);
    resolveProgram=program(shader::screen,shader::resolve);
    depthProgram=program(shader::depth,shader::depthFrag);
    if (!(skyProgram && worldProgram && solidProgram && wireProgram && carProgram && resolveProgram && depthProgram)) return fail("Shader initialization failed");
    hud::loading(.94f,"SUN & SHADOWS");
    if (!renderTarget() || !prepareTarget(high,720)) return fail("Display target failed");
    if (!lightMap()) return false;
    hud::loading(.98f,"PREPARING GRID");
    glFinish(); // One-time upload barrier, never on the driving path.
    return true;
}
bool opened=false;
bool saveOnExit=false;
}

extern "C" int drive_open(){
    if (!startDisplay()) {shutdownDisplay();reportFailure("EGL initialization failed. Use application mode.");return 0;}
    if (!initialize()) {
        shutdownDisplay();
        if (failure[0]) reportFailure(failure);
        return 0;
    }
    opened=true;
    bench.requested=live::openSession();
    return 1;
}

extern "C" int drive_input(float *axes) {
    if (failure[0]) return -1;
    Input in;
    const int64_t now=trace::begin();
    unsigned seq;
    if (const auto *previous=trace::previous(seq)) {
        bench.process(*previous);
        live::record(seq,*previous);
    }
    live::service();
    trace::current.streamUs=trace::micros(drive_ns()-now);
    if (!poll(in)) {saveOnExit=in.exitRequested && trace::marks>savedMarks;return -1;}
    trace::current.message=in.message;
    float dt=last?(now-last)*1e-9f:0;
    last=now;
#ifndef __SWITCH__
    dt=1.f/30;
#endif
    if (!mode && in.reset && !bench.requested)
        bench.requested=in.handbrake?live::Capture:live::Laps;
    if (bench.requested) {
        bench.test=bench.requested;
        bench.requested=0;
        bench.resolution=height;
        bench.advance=true;
        probes::adaptiveTiming(false);
        if (bench.test==live::Profile || bench.test==live::Power || bench.test==live::Auto ||
            bench.test==live::AA || bench.test==live::Drive)
            probes::start(bench.test==live::Drive);
    }
    if (bench.test && in.back) {
        probes::stop();
        live::finish(false);
        bench={};
        paused=false;
    }
#ifdef __SWITCH__
    // Refresh the idle countdown only during a finite foreground benchmark.
    // No button events, persistent power changes, or keep-awake on results.
    if (bench.test && !bench.done && now>=bench.nextActivity &&
        appletGetFocusState()==AppletFocusState_InFocus) {
        trace::current.activity=int(appletReportUserIsActive());
        bench.nextActivity=now+20000000000LL;
    }
#endif
    if (bench.advance) {
        bench.advance=false;
        if (bench.pass==bench.passes()) {
            bench.done=true;
            probes::stop();
            live::finish(true);
            hud::loading(1.f,"SAVING TEST LOG");
            bench.saved=bench.marked && trace::save();
            if (bench.saved) savedMarks=trace::marks;
            paused=true;
        } else {
            ++bench.pass;
            if (bench.test==live::Power) probes::powerPass(bench.pass);
            bench.marked=false;
            // Default for passes 1-2, faster handheld profile for 3-5,
            // restored configuration for the last 720p comparison.
            if (bench.test==live::AA) {
                if (bench.pass==1) probes::powerPass(1);
                if (bench.pass==3) probes::powerPass(3);
                if (bench.pass==6) probes::powerPass(5);
            }
            if (bench.test==live::Auto) {
                if (bench.pass==1) {probes::powerPass(1);probes::powerPass(3);}
                if (bench.pass==5) probes::powerPass(5);
            }
            resolution.select(int(trace::sequence()),540);
            int target=bench.targetHeight();
#ifndef __SWITCH__
            if (supersample && bench.test==live::AA) target=1440;
#endif
            if (!selectHeight(target)) {fail("Test resolution switch failed");return -1;}
            mode=2;camera=0;paused=false;
            profile=bench.test!=live::Stills && bench.test!=live::Drive && bench.test!=live::Auto;
            paintIndex=0;
            frameDt=0;last=0;stats={};
            for (int i=0;i<5;i++) axes[i]=0;
            axes[5]=1;
            trace::current.input=trace::micros(drive_ns()-now)-trace::current.streamUs;
            return 3;
        }
    }
    if (bench.test) in={};
    if (bench.active()) {
        if (bench.test==live::Drive) probes::playPower(bench.pass==2 || bench.pass==3);
        if (bench.test==live::Laps) probes::playPower(fastPlay);
        probes::poll();
        if (bench.adaptive() && !adapt(dt)) {fail("Adaptive target failed");return -1;}
    }
    int action=0;
    if (in.stats) profile=!profile;
    if (in.aa && mode) manualAA=!manualAA;
    if (!bench.test) {
        const int display=trace::current.dock==1?1:0;
        int &selected=display?consoleHeight:portableHeight;
        if (!mode && in.power && !display) fastPlay=!fastPlay;
        if (in.quality) selected=selected==540 ? 720 : selected==720 ? 0 : 540;
        automatic=selected==0;
        if (in.quality || display!=lastDisplay || (!automatic && height!=selected)) {
            lastDisplay=display;
            resolution.select(int(trace::sequence()),540);
            if (!selectHeight(automatic?540:selected)) {fail("Resolution switch failed");return -1;}
            stats={};
        }
    }
    if (!mode) {
        if (in.color) paintIndex=(paintIndex+1)%4;
        if (in.spin) autoRotate=!autoRotate;
        if (fabsf(in.steer)+fabsf(in.x)+fabsf(in.y)>.10f) autoRotate=false;
        orbit+=dt*(autoRotate?.18f:1.8f*(in.steer+in.x));
        orbitPitch=clamp(orbitPitch+dt*in.y,-.035f,.82f);
        zoom=clamp(zoom+dt*(in.brake-in.gas)*3,4.7f,9.f);
        if (in.start || in.demo) {mode=in.demo?2:1;action=mode+1;camera=0;stats={};}
    } else {
        if (in.mark && !paused) trace::mark();
        if (in.camera) camera=(camera+1)%3;
        if (in.pause) {paused=!paused;dt=0;}
        if (in.back) {mode=0;paused=false;action=2;autoRotate=true;orbit=-.78f;}
        else if (paused && in.start) {paused=false;action=mode+1;}
        else if (!paused) action=in.reset?4:1;
    }
    if (!bench.test) {
        const bool driving=mode && !paused;
        probes::playPower(driving && fastPlay);
        probes::adaptiveTiming(driving && automatic);
        if (automatic && driving) {
            if (action>=2 || in.camera || in.pause || in.aa)
                resolution.select(int(trace::sequence()),540);
            probes::poll();
            if (!adapt(dt)) {fail("Adaptive target failed");return -1;}
        }
    }
    // Reset before displaying the new mode, without integrating menu time.
    if (action==2 || action==3) {last=0;stats={};dt=0;}
    frameDt=dt;
    axes[5]=mode && !paused ? 1.f : 0.f;
    axes[0]=dt;axes[1]=in.steer;axes[2]=in.gas;axes[3]=in.brake;axes[4]=in.handbrake?1:0;
    trace::current.input=trace::micros(drive_ns()-now)-trace::current.streamUs-trace::current.probeUs;
    return action;
}

extern "C" void drive_frame(float *p) {
    auto &r=trace::current;
    r.variant=bench.active() ? (bench.filtered(manualAA)?2:int(bench.candidate())) : (manualAA?2:1);
    r.mode=paused?-mode:mode; r.view=camera; r.height=height; r.gc=int(p[34]);
    r.steps=int(p[29]); r.sim=int(p[28]*1000); r.lap=int(p[11]*1000); r.meters=int(p[26]*10);
    r.clockMs=int(p[30]*1000);
    bench.sample(p);
    int64_t before=drive_ns();
    if (frameDt>0 && !paused && bench.test!=live::Stills) stats.tick(frameDt,p[28]);
    if (bench.active() && bench.test==live::Stills && !comparePose(p)) {
        fail("Image comparison target failed");
        live::finish(false);
        bench.done=true;
        return;
    }
    probes::beginDraw();
    render(p);
    probes::endDraw();
    const int64_t drawn=drive_ns();
    r.draw=trace::micros(drawn-before); r.calls=batches; r.tris=triangles;
    sampleSound();
    const int64_t mixed=drive_ns();
    r.audio=int(p[35])+trace::micros(mixed-drawn);
    if (bench.active() && bench.test==live::Preview) live::preview(output);
    int64_t ready=drive_ns();
    r.streamUs+=trace::micros(ready-mixed);
    present();
    r.swap=trace::micros(drive_ns()-ready);
#ifdef __SWITCH__
    // Keep the result visible without redrawing a frozen lap at full rate.
    if (bench.done) svcSleepThread(100000000);
#endif
}

extern "C" void drive_close(int error){
    if (opened) {
        probes::stop();
        live::closeSession();
        if (saveOnExit && !error) {
            hud::loading(1.f,"SAVING FRAME LOG");
            if (!trace::save()) fail("Frame log could not be saved. Check SD card free space.");
        }
        shutdownDisplay();
        if (error) snprintf(failure,sizeof failure,"Simulation error %08X",(unsigned)error);
        if (failure[0]) reportFailure(failure);
    }
}
