#include "platform.h"
#include "lab.h"
#include "grid.h"
#include "scene_base.h"
#include "version.h"
#include "probes.h"
#include "resolution.h"
#include "shaders.h"
#include "atmosphere.h"
#include <zstd.h>
#include <zlib.h>
#include <ft2build.h>
#include FT_FREETYPE_H
#include <png.h>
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
bool m5Verified=false;
int savedMarks=0;

GLuint vao, atlas, skies, surfaces, shadow, framebuffer, scene;
struct Conditions {
    GLuint sky=0,solid=0,world=0,wire=0,car=0,staff=0,air=0,front=0,rain=0;
    GLuint lamps=0;
    vec4 layout{},tone{};
    int shadowKey=0;
} weather;
struct Target {GLuint fbo=0,color=0,depth=0;};
Target low, high;
struct Multisample { GLuint fbo=0,color=0,depth=0; GLint samples=0; };
Multisample lowAA, highAA;
#ifndef __SWITCH__
Target reference;
#endif
AdaptiveResolution resolution;
bool automatic=false;
GLuint previousAsphalt[2]{};bool inspectOldAsphalt=false;
GLuint skyProgram, worldProgram, solidProgram, wireProgram, carProgram, staffProgram, depthProgram, resolveProgram, hudProgram,studioProgram,marina,plateProgram;
GLint output;
int width=960, height=540, batches=0, triangles=0;
char failure[1024];
const vec3 sunlight=normalize(vec3(-.62f,1.f,.37f));
mat4 lightVP;
vec3 eye;
const vec3 paints[]={vec3(.018,.098,.57),vec3(.82,.84,.86),vec3(.56,.012,.014),vec3(.026,.032,.04)};
int paintIndex=0;
vec3 playerCustomPaint{};bool hasCustomPaint=false;
struct Mesh {
    size_t offset;
    int base;
    int group,count;
    vec3 center,halfSize;
    float radius;
    size_t firstBox;
};
constexpr int maxModels=128;
struct CarAsset {
    struct Info {char key[24];vec3 wheel[4];} info{};
    vector<Mesh> parts,lower,plate;
    vec2 plateAspect{};
} cars[maxModels*2];
static_assert(sizeof(CarAsset::Info)==72);
struct Listing {
    struct Names {char key[24],make[24],label[40],code[12],driver[16];} names;
    int asset,year,limit,pp,price,copies,hp,mass;
    bool direct;
    float bumperBias;
} models[maxModels];
static_assert(sizeof(Listing::Names)==116);
int modelCount=0,packedCount=0,selectedCar=0,defaultCar=0;
int order[maxModels],highlight=0;
struct StockShelf {
    char labels[3][64]{};
    int membership[maxModels]{};
};
vector<StockShelf> shelves[2];
struct Browse {
    int view=0,group=0,shelf=0;
    vector<int> rows;
} browse;
void browseRefresh(int prefer){
    browse.rows.clear();
    for(int i=0;i<modelCount;i++){
        int id=order[i];
        if(browse.view==0){browse.rows.push_back(id);continue;}
        if(shelves[browse.group].empty())continue;
        int flag=shelves[browse.group][browse.shelf].membership[id];
        if(browse.view==1?(flag&1)&&models[id].copies>0:(flag&2))browse.rows.push_back(id);
    }
    const auto it=std::find(browse.rows.begin(),browse.rows.end(),prefer);
    highlight=it==browse.rows.end()?0:int(it-browse.rows.begin());
}
int browseModel(){return browse.rows.empty()?-1:browse.rows[highlight];}
bool stockModel(int id){return id>=0&&!shelves[0].empty()&&(shelves[0][0].membership[id]&2);}
bool choosing=false,buying=false,comparing=false;
int serial=0,remainingSlots=0;
struct Sheet {
    char labels[32][48]{};
    int count=0,row=0,active=0,flags=0;
    bool openKey=false;
} sheet;
struct CupPanel {
    char lines[32][64]{};
    int view=0,cursor=0,round=0,flags=0;
} cups;
struct AcademyPanel {
    char lines[24][384]{};int view=0,row=0,flags=0,homeCourse=0,homeChoice=0;
    GLuint program=0,guideProgram=0,vao=0,buffer=0;int vertices=0;
    bool ready=false;
    vector<float> stations;
} academy;
struct IdentityPanel {
    int page=0,row=0,n=0,colors[8]{};
    char text[24][128]{},driver[64]{};
} driverIdentity;
struct TunerPanel {char lines[24][384]{};int open=0,row=0,count=0,flags=0;} tunerPanel;
struct PaintPanel {char lines[24][192]{};int colors[8]{},open=0,page=0,row=0,count=0,flags=0;} paintPanel;
struct ArchivePanel {char lines[40][160]{};int open=0,row=0;} archivePanel;
bool inCup=false,directing=false,inCareer=false,radioCamera=false;
char currentRadio[160]{};
char market[6][64]{};
int activeSlot=0,activePP=0,activeLimit=0;
constexpr int pageSize=8;
const vec3 liveries[grid::maxCars]={{0,0,0},{.86f,.56f,.012f},{.78f,.044f,.012f},{.8f,.82f,.87f},
    {.058f,.092f,.17f},{.015f,.25f,.34f},{.55f,.52f,.43f},{.11f,.40f,.14f}};
int eventChoice=0;
struct Ledger {
    long long credits=0;
    int wins=0,starts=0,award=0,state=0;
    float best=0;
    bool visible=false;
} ledger;
const char* saveNote() {
    return ledger.state==1?"已读取备份":ledger.state==2?"只读模式":ledger.state==3?"保存失败":"";
}
int raceState=0;
constexpr int chunkIndices=512*3; // NXTC v6, consecutive indices in the original order.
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
} trackDraws, solidDraws, wireDraws, staffDraws;
int manualAA=2; // 1 legacy, 2 standard AA, 3 multisample + spatial AA
bool fastPlay=false;
bool highSupported(){return lowAA.samples==2 && highAA.samples==2;}
const char *filterName(int variant){return variant==3?"高":variant==2?"开":"关";}
int lastDisplay=-1, portableHeight=540, consoleHeight=720;
#ifndef __SWITCH__
const bool supersample=getenv("NX_AA_REFERENCE")!=nullptr;
#endif
GLuint geom, storage;
size_t capacity, cursor,commonSize;
constexpr int circuitCount=16;
struct SectionIndex {char key[4];uint32_t offset,length,gpu;};
struct VenueInfo {char code[4],title[44],nation[4];};
struct Circuit {VenueInfo info;int metres;};
SectionIndex library[1+circuitCount];
Circuit circuits[circuitCount];
static_assert(sizeof(SectionIndex)==16 && sizeof(VenueInfo)==52);
int venue=0;
// The order, labels and per-car inventory are supplied by the shared simulation.
constexpr int maxTyres=24;
struct Fitment {
    char names[maxTyres][8]{},titles[maxTyres][24]{};
    int order[maxTyres]{},count=0;
    int car=-1,vin=-1,mask=0,compound=0,capacity=0;
    bool ev=false;
    const char *label(int id)const{return id>=0&&id<count?names[id]:"保留";}
    int next(int tyre,int dir)const{
        if(!count || !mask)return -1;
        int row=0;
        while(row<count && order[row]!=tyre)row++;
        for(int n=0;n<count;n++){
            row=(row+dir+count)%count;
            if(mask&(1<<order[row]))return order[row];
        }
        return -1;
    }
} fit;
// In the order supplied by Drive.RegisterCourses. Check every table's
// length before any native menu becomes visible.
using MenuLine=char[48];
MenuLine skiesMenu[7],hoursMenu[6],difficulties[5],assistLevels[4],slowing[4],
    radioNames[7],invalidNames[7],predictionLabels[4],kinds[4],shiftNames[2],startNames[4];
int starter[7]{};
// All seven original forecasts, six day parts and a final dry reference.
constexpr int climateCases[][2]={{0,2},{1,1},{2,2},{3,4},{4,3},{5,0},{6,5},{0,4},{0,3},{0,2}};
constexpr int climates=sizeof(climateCases)/sizeof(climateCases[0]);
struct WeekendSettings {
    int circuit=0,kind=0,laps=1,grid=8,level=3,position=0,start=0;
    bool noContact=false,flying=false,consumption=false;
    bool driverPage=false,team=false;
    int aid[7]={1,1,2,2,2,0,0}; // AT, ABS, TC, ESC, steering, cornering, braking
    int energy=-1,tyre=-1,sky=0,hour=2;
    bool autoWet=true;
    int gridTyre()const{return tyre>=0?tyre:autoWet?starter[sky]:fit.compound;}
    bool race()const{return kind==grid::Sprint || kind==grid::Endurance;}
    int rows()const{return driverPage?10:kind==grid::Free?6:kind==grid::Trial?4:10;}
    void change(int row,int dir){
        if(driverPage){
            if(row<7){
                if(row==0 && models[selectedCar].direct)return;
                const int n=row<2?2:4;
                aid[row]=(aid[row]+dir+n)%n;
            }else if(row==7 && fit.capacity){
                const int step=fit.ev?5:1;
                energy=std::clamp((energy<0?fit.capacity:energy)+step*dir,step,fit.capacity);
            }else if(row==8)tyre=fit.next(gridTyre(),dir);
            else if(row==9)team=!team;
            return;
        }
        if(row==rows()-2){hour=(hour+dir+6)%6;return;}
        if(row==rows()-1){sky=(sky+dir+7)%7;tyre=-1;return;}
        if(row==0)circuit=(circuit+dir+circuitCount)%circuitCount;
        if(row==1){
            kind=(kind+dir+4)%4;
            if(kind==grid::Endurance)laps=std::max(laps,4);
        }
        if(kind==0){
            if(row==2)flying=!flying;
            if(row==3)consumption=!consumption;
        }
        if(!race())return;
        if(row==2)laps=std::clamp(laps+dir,kind==grid::Endurance?4:1,12);
        if(row==3){grid=std::clamp(grid+dir,2,8);position=std::min(position,grid);}
        if(row==4)level=(level+dir+5)%5;
        if(row==5)position=(position+dir+grid+1)%(grid+1);
        if(row==6)start=(start+dir+4)%4;
        if(row==7)noContact=!noContact;
    }
    void write(float* axes)const{
        axes[11]=float(venue);axes[12]=float(grid);axes[13]=float(level);axes[14]=float(position);
        axes[15]=float(start);axes[16]=noContact;axes[17]=flying;axes[18]=consumption;
        for(int i=0;i<7;i++)axes[19+i]=float(aid[i]);
        axes[26]=float(energy);axes[27]=float(tyre);
        axes[32]=float(sky);axes[33]=float(hour);axes[34]=autoWet;axes[35]=race() && team;
    }
} options,draft;
int optionRow=0;
bool planning=false;
vec2 mapCenter;
float mapFactor;
float sceneRadius;
int64_t loadUs=0;
vector<Mesh> meshes,studioMeshes[3],forgedMeshes[30];
// Static body choices and measured fit are supplied only on a new session or
// changed draft, not recomputed by the renderer every frame.
struct VisualFit {
    int model=-1,rims=0,wing=0,splitter=0,skirts=0,diffuser=0,roof=0,team69=0;
    vec4 fender{},tub{};
    float drop=0,rake=0,track[2]{},width[2]{1,1},rimWidth[2]{1,1},radius[2]{},camber[2]{},bodyWidth=1.8f,length=4.4f;
} visual[grid::maxCars];
constexpr int bodyBase=16,lowerBase=256,plateGroup=512;
GLuint plateTexture[grid::maxCars]{};bool plateActive[grid::maxCars]{};
// Only matching original hardware is submitted. Registration islands remain
// visible until the independently rendered original stamp is installed.
bool bodyVisible(int group,const VisualFit &v,bool replacementPlate=false){
    if(group>=lowerBase){int q=group-lowerBase;return (q<=2&&v.splitter==q)||(q>=3&&q<=4&&v.skirts==q-2)||(q>=5&&q<=6&&v.diffuser==q-4);}
    if(group<bodyBase)return true;
    const int f=group-bodyBase;
    return (!(f&1)||v.wing==0)&&(!(f&2)||v.wing==1)&&(!(f&4)||v.wing==2)&&!(f&8)&&(!(f&16)||v.roof)&&(!(f&32)||!v.team69)&&(!(f&64)||!replacementPlate);
}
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
    set(prog,"airLut",3);set(prog,"frontMap",4);set(prog,"venueFlux",5);
    return prog;
}

#include "driver_studio.h"
#include "vinyl.h"

namespace hud {
struct Point { vec2 position,uv;vec4 color;float field=0; };
GLuint array,buffer;
vec4 panelMotor{},panelPedal{};
float panelElectric=0;
mat4 raceMatrix{1};
vector<Point> stream;
float advance[192];
const vec4 white(1),ice(.82,.90,.97,1),teal(.423,.809,1,1),dark(.057,.079,.12,.88),red(1,.29,.21,1);
void init() {
    stream.reserve(13000);
    glGenVertexArrays(1,&array);glBindVertexArray(array);
    glGenBuffers(1,&buffer);glBindBuffer(GL_ARRAY_BUFFER,buffer);
    for (int i=0;i<3;i++){
        glEnableVertexAttribArray(i);
        glVertexAttribPointer(i,i==2?4:2,GL_FLOAT,GL_FALSE,sizeof(Point),(void*)(uintptr_t)(i*8));
    }
    glEnableVertexAttribArray(3);
    glVertexAttribPointer(3,1,GL_FLOAT,GL_FALSE,sizeof(Point),(void*)(uintptr_t)32);
}
void quad(vec2 p,vec2 q,vec2 r,vec2 s,vec4 c,vec2 tl=vec2(-1),vec2 br=vec2(-1),float field=0){
    Point a{p,tl,c,field}, b{q,vec2(br.x,tl.y),c,field}, d{r,br,c,field}, e{s,vec2(tl.x,br.y),c,field};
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
float asciiWidth(const char *str,float size,int face=0,float spacing=0){
    float sum=0;
    for (;*str;++str) sum+=advance[face*96+*str-32]*(size/48.f)+spacing;
    return sum;
}
void asciiText(const char *str,float x,float y,float size,vec4 color,int face=0,float spacing=0){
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
#include "glyphs.h"
void flush(){
    glDisable(GL_DEPTH_TEST);
    glEnable(GL_BLEND); glBlendFunc(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA);
    glUseProgram(hudProgram);
    glUniform4fv(glGetUniformLocation(hudProgram,"_Motor"),1,value_ptr(panelMotor));
    glUniform4fv(glGetUniformLocation(hudProgram,"_Pedal"),1,value_ptr(panelPedal));
    set(hudProgram,"_Electric",panelElectric);
    glActiveTexture(GL_TEXTURE1);glBindTexture(GL_TEXTURE_2D,letters);
    glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,atlas);
    glBindVertexArray(array); glBindBuffer(GL_ARRAY_BUFFER,buffer);
    glBufferData(GL_ARRAY_BUFFER,stream.size()*sizeof(Point),stream.data(),GL_STREAM_DRAW);
    glDrawArrays(GL_TRIANGLES,0,stream.size());
    glDisable(GL_BLEND);
    stream.clear();
}
void clockText(float time,char* str);
#include "instruments.h"
void logo(){
    rect(44,39,6,22,red,8);
    text("SimGT",62,62,34,white,Italic);
    text("NX",150,60,22,white,Italic);
}
void loading(float part,const char *label){
    glBindFramebuffer(GL_FRAMEBUFFER,output);
    glViewport(0,0,screen.width,screen.height);
    glClearColor(.023,.049,.079,1);glClear(GL_COLOR_BUFFER_BIT);
    logo();
    const auto &c=circuits[venue];
    char caption[48];
    snprintf(caption,sizeof caption,"%s     /     %d.%03d KM",c.info.nation,c.metres/1000,c.metres%1000);
    text(caption,59,318,17,teal,0,2);
    float size=std::min(115.f,115.f*1162.f/measure(c.info.title,115,1));
    text(c.info.title,50,415,size,white,1);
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
void standings(const float* p,int mode) {
    const bool final=p[grid::state]==grid::Results;
    char s[80];
    rect(0,0,1280,720,vec4(.006,.018,.033,.65));
    rect(146,54,988,610,vec4(.014,.037,.064,.96));
    rect(146,54,988,5,teal);
    text(final?"比赛结果":"冲线",190,130,53,white,1);
    snprintf(s,sizeof s,"%s    /    %d 圈    /    %s",circuits[venue].info.title,int(p[grid::laps]),
             inCareer?"指挥生涯":inCup?"锦标赛":p[grid::pit+2]?"耐力赛":mode==2?"观摩":"冲刺赛");
    right(s,1094,122,18,teal);
    text("名次",193,182,16,ice);text("车手",275,182,16,ice);
    text("车辆",518,182,16,ice);right("罚时",869,182,16,ice);
    const bool enduro=p[grid::pit+2]>0;
    if(enduro)right("进站",759,182,16,ice);
    right("总用时",1088,182,16,ice);
    for (int i=0;i<int(p[grid::count]);++i) {
        const float *q=p+grid::stride*i;
        int position=int(q[grid::rank]);
        const auto &car=models[int(q[grid::model])].names;
        float y=190+48*(position-1);
        vec4 color=i?white:teal;
        if (!i) rect(173,y,934,46,vec4(.035,.19,.20,1));
        rect(183,y+45,912,1,vec4(.16,.24,.32,.76));
        snprintf(s,sizeof s,"%02d",position);
        text(s,193,y+32,28,color,1);
        const char* name=i||!driverIdentity.driver[0]?models[i].names.driver:driverIdentity.driver;
        text(name,275,y+32,fitSize(name,214,22),color);
        text(car.label,500,y+32,std::min(21.f,21.f*(enduro?200.f:256.f)/measure(car.label,21)),color);
        if(enduro){
            snprintf(s,sizeof s,"%d",int(p[grid::stops+2*i]));
            right(s,758,y+32,21,p[grid::stops+2*i+1]?red:color);
        }
        if (q[grid::penalty]>0) snprintf(s,sizeof s,"+%.1f s",q[grid::penalty]);
        else strcpy(s,"-");
        right(s,869,y+32,21,q[grid::penalty]>0?red:ice);
        if (q[grid::finish]>0) clockText(q[grid::finish],s);
        else strcpy(s,"赛道上");
        right(s,1088,y+32,25,color,1);
    }
    if (final) snprintf(s,sizeof s,"最终名次     %d / %d",int(p[grid::rank]),int(p[grid::count]));
    else snprintf(s,sizeof s,"暂定成绩     已完赛 %d / %d",int(p[grid::finishers]),int(p[grid::count]));
    text(s,193,629,22,teal);
    if (final && mode==1 && ledger.visible && !bench.test) {
        if (ledger.state>=2) snprintf(s,sizeof s,"%s",saveNote());
        else snprintf(s,sizeof s,"+ %d CR",ledger.award);
        text(s,562,629,21,ledger.state>=2?red:teal,1);
    }
    if(inCareer && final){
        auto c=p+grid::career;
        int m=int(c[5]);
        snprintf(s,sizeof s,"本站目标   %d / 3     /     首次达成    +%d Cr.",(m&1)+((m>>1)&1)+((m>>2)&1),int(c[7]));
        text(s,193,595,19,teal,1);
    }
    if (!bench.test) right(inCareer?(final?"A   指挥生涯":"B   指挥生涯"):inCup?(final?"A   赛程":"B   赛程"):final?"A   再次比赛          B   车库":"B   车库",1088,629,20,white);
}

void catalogue() {
    char s[112];
    rect(0,0,1280,720,vec4(.005,.019,.035,.73));
    rect(108,37,1064,647,vec4(.012,.034,.054,.97));
    rect(108,37,1064,5,teal);
    const char* headings[]={"选择车辆","我的车库","汽车展厅"};
    text(headings[browse.view],151,106,50,white,1);
    if(browse.view!=0&&!shelves[browse.group].empty()){
        const auto& filter=shelves[browse.group][browse.shelf];
        text(filter.labels[0],480,106,25,teal,Medium);
        if(filter.labels[2][0])text(filter.labels[2],480,129,16,ice,Medium);
    }
    if (ledger.visible) {
        snprintf(s,sizeof s,"%lld CR",ledger.credits);
        right(s,878,100,23,white,1);
    }
    snprintf(s,sizeof s,"%02d   /   %02d     车型",browse.rows.empty()?0:highlight+1,int(browse.rows.size()));
    right(s,1133,100,20,teal);
    text("品牌",174,155,16,ice);
    text("车型",416,155,16,ice);
    right("年份",977,155,16,ice);
    right("PP",1108,155,16,ice);
    int start=highlight/pageSize*pageSize;
    for (int j=0;j<pageSize && j+start<int(browse.rows.size());++j) {
        int row=start+j;
        const auto &m=models[browse.rows[row]];
        float y=166+j*53;
        vec4 c=row==highlight ? teal : white;
        if (row==highlight) {rect(147,y,987,52,vec4(.018,.203,.221,1));rect(147,y,4,52,teal);}
        rect(147,y+52,987,1,vec4(.13,.23,.27,.7));
        text(m.names.make,174,y+35,20,c);
        text(m.names.label,416,y+36,26,c,1);
        snprintf(s,sizeof s,"%d",m.year);right(s,977,y+35,22,c);
        snprintf(s,sizeof s,"%d",m.pp);right(s,1108,y+35,24,c,1);
        if (browse.rows[row]==selectedCar) rect(1119,y+23,7,7,teal);
    }
    if(browse.rows.empty()){
        center("没有符合条件的车辆",640,345,28,ice,Medium);
        text("← → 分类    L3 品牌 / 类别    R3 切换    B 返回",151,652,20,ice);
        return;
    }
    if (ledger.visible && (!bench.test || bench.test==live::Interface || bench.test==live::M5 || bench.test==live::Showroom)) {
        const auto &car=models[browseModel()];
        const bool space=remainingSlots>0;
        const bool canBuy=stockModel(browseModel()) && space && ledger.state<2 && ledger.credits>=car.price;
        if(comparing&&!buying){
            rect(0,0,1280,720,vec4(.002,.01,.019,.72));
            rect(172,139,936,434,vec4(.011,.034,.055,1));rect(172,139,936,4,teal);
            text("车辆对比",212,208,35,white,Headline);
            text("当前车辆 · 已选调校",212,251,18,ice,Medium);
            text("候选车辆 · 原厂",690,251,18,ice,Medium);
            const auto &current=models[selectedCar];const char* names[]={current.names.label,car.names.label};
            for(int j=0;j<2;j++){int x=j?690:212;const char* name=names[j];
                text(name,x,290,fitSize(name,387,28,Headline),white,Headline);}
            rect(640,235,1,259,rule);
            snprintf(s,sizeof s,"%d",activePP?activePP:current.pp);text("PP",216,333,19,ice);right(s,603,333,25,teal,Headline);
            snprintf(s,sizeof s,"%d",car.pp);text("PP",692,333,19,ice);right(s,1068,333,25,teal,Headline);
            text("马力",216,379,20,ice,Medium);text("质量",216,425,20,ice,Medium);
            right(market[3][0]?market[3]:"—",603,379,25,white,Headline);right(market[4][0]?market[4]:"—",603,425,25,white,Headline);
            snprintf(s,sizeof s,"%d hp",car.hp);text("马力",692,379,20,ice,Medium);right(s,1068,379,25,white,Headline);
            snprintf(s,sizeof s,"%d kg",car.mass);text("质量",692,425,20,ice,Medium);right(s,1068,425,25,white,Headline);
            snprintf(s,sizeof s,"%d CR",car.price);text("原厂售价",692,476,20,ice,Medium);right(s,1068,476,25,white,Headline);
            text("松开 ZL 返回",216,540,20,teal,Medium);
            return;
        }
        if (buying) {
            rect(0,0,1280,720,vec4(.003,.01,.018,.74));
            rect(300,205,680,310,vec4(.012,.034,.054,1));
            rect(300,205,680,5,teal);
            text("确认购买",342,265,34,white,1);
            text(car.names.label,342,318,29,ice,1);
            snprintf(s,sizeof s,"%d CR",car.price);
            right(s,935,374,36,teal,1);
            text("售价",342,372,21,ice);
            snprintf(s,sizeof s,"购车后余额       %lld Cr.",ledger.credits-car.price);
            text(s,342,417,20,white);
            text("A   购买              B   取消",342,477,22,teal);
        } else {
            snprintf(s,sizeof s,"%d Cr.    /    已收藏 %d 辆",car.price,car.copies);
            text(s,156,621,19,white);
            text(ledger.state>=2 ? saveNote() : !space ? "车库已满" :
                 (!stockModel(browseModel())?"改装车商店专售":canBuy?"X    购买":"余额不足"),156,655,18,canBuy?teal:red);
            if (car.copies>1) text("Y    下一辆",467,655,18,teal);
            if(browse.view==0)right("L / R 翻页    R3 切换车库 / 展厅",1123,621,17,ice);
            else right(browse.view==2?"L / R 翻页   ← → 分类   L3 品牌 / 类别   R3 切换   ZR 改装":"L / R 翻页    ← → 分类    L3 品牌 / 类别    R3 切换",1123,621,16,ice);
            right(browse.view==2&&car.copies==0?"ZL 对比    A 试车    B 返回":"ZL 对比    A 选择    B 返回",1122,655,20,teal);
        }
        return;
    }
    text("↑ ↓    选择       ← →    翻页",157,644,19,ice);
    right("A   选择          B   返回",1122,644,22,teal);
}

void schedule(){
    char s[96];
    const auto &c=circuits[draft.circuit];
    rect(0,0,1280,720,vec4(.005,.019,.035,.76));
    rect(106,37,1068,646,vec4(.012,.034,.054,.96));rect(106,37,1068,5,teal);
    text(draft.driverPage?"驾驶设定":"比赛周末",151,110,52,white,1);
    snprintf(s,sizeof s,"%02d   /   %02d    赛道",draft.circuit+1,circuitCount);
    right(draft.driverPage?models[selectedCar].names.label:s,1129,103,21,teal);
    int row=0;
    auto choice=[&](const char *label,const char *value) {
        float h=draft.driverPage?44:draft.race()?44:54,y=145+row*h;
        bool focus=row==optionRow;
        if(focus){rect(147,y,987,h-1,vec4(.018,.203,.221,1));rect(147,y,4,h-1,teal);}
        rect(147,y+h-1,987,1,vec4(.13,.23,.27,.7));
        text(label,173,y+36,21,focus?teal:ice);
        right(value,1093,y+37,27,focus?teal:white,1);
        if(focus)right(">",1120,y+35,20,teal);
        row++;
    };
    if(draft.driverPage){
        const int *a=draft.aid;
        choice("变速箱",models[selectedCar].direct?"直接驱动":shiftNames[a[0]]);
        choice("ABS",a[1]?"开":"关");
        choice("牵引力控制",assistLevels[a[2]]);
        choice("车身稳定控制",assistLevels[a[3]]);
        choice("转向辅助",assistLevels[a[4]]);
        choice("弯道辅助",assistLevels[a[5]]);
        choice("制动辅助",slowing[a[6]]);
        snprintf(s,sizeof s,"%d / %d %s",draft.energy<0?fit.capacity:draft.energy,fit.capacity,fit.ev?"%":"L");
        choice(fit.ev?"起步电量":"起步油量",s);
        choice(draft.tyre<0 && draft.autoWet?"起步轮胎    /    自动":"起步轮胎    /    已有",fit.label(draft.gridTyre()));
        choice("车手    /    冲刺赛和耐力赛",draft.team?"车队指挥  B-Spec":"亲自驾驶");
        text("Y    自动雨胎",173,605,17,ice);text(draft.autoWet?"开":"关",408,605,17,teal);
    }else{
        snprintf(s,sizeof s,"%s    /    %s    /    %d.%03d KM",c.info.title,c.info.nation,c.metres/1000,c.metres%1000);
        choice("赛道",s);
        choice("赛事",kinds[draft.kind]);
        if(draft.race()){
            snprintf(s,sizeof s,"%d",draft.laps);choice("圈数",s);
            snprintf(s,sizeof s,"%d",draft.grid);choice("参赛车辆",s);
            choice("对手水平",difficulties[draft.level]);
            snprintf(s,sizeof s,"P%d",draft.position);
            choice("发车位置",draft.position?s:"自动");
            choice("发车方式",startNames[draft.start]);
            choice("车辆碰撞",draft.noContact?"关":"开");
        } else if(draft.kind==0) {
            choice("发车方式",draft.flying?"行进间发车":"静止发车");
            choice("轮胎磨损与能量消耗",draft.consumption?"开":"关");
            text("自由驾驶，通过起点线开始计时。",173,530,20,ice);
        } else text("行进间发车，通过起点线开始计时。",173,449,20,ice);
        choice("时段",hoursMenu[draft.hour]);
        choice("天气",skiesMenu[draft.sky]);
    }
    text(draft.driverPage?"↑ ↓   选择     ← →   调整     R3   车手资料     X   赛事":
         "L / R  赛道    X  驾驶    Y  锦标赛    −  生涯    R3  驾照",154,637,18,ice);
    right("A   应用          B   取消",1124,638,22,teal,1);
}

void career(){
    const auto &t=cups.lines;
    rect(0,0,1280,720,vec4(.002,.010,.020,.74));
    rect(79,38,1122,643,vec4(.011,.030,.048,.97));rect(79,38,1122,5,teal);
    text(t[0],126,113,42,white,1);right(t[1],1157,110,25,teal,1);
    text(t[3],128,159,20,ice);right(t[9],1157,160,20,ice);
    rect(125,181,1030,1,vec4(.13,.23,.27,.9));
    text("阶段赛事",129,225,19,teal,1);
    for(int i=0;i<3;i++){
        float y=245+86*i;
        bool active=cups.cursor==i;
        rect(125,y,472,79,active?vec4(.018,.18,.205,1):vec4(.028,.068,.10,1));
        if(active)rect(125,y,4,79,teal);
        text(t[10+i],149,y+33,std::min(23.f,23.f*428/measure(t[10+i],23,1)),active?teal:white,1);
        text(t[14+i],149,y+60,17,ice);
    }
    text(t[4],128,534,17,teal);
    text(t[7],647,225,fitSize(t[7],290,18,Headline),teal,Headline);
    right(t[19],1155,225,fitSize(t[19],197,17,Medium),ice,Medium);
    int goals[]={17,6,5};
    for(int i=0;i<3;i++){
        float y=245+60*i;
        bool done=(cups.flags>>i)&1;
        rect(649,y+21,12,12,done?teal:vec4(.21,.32,.39,1));
        text(t[goals[i]],679,y+35,21,done?teal:white,1);
    }
    text(t[8],648,463,17,ice);text(t[2],647,526,fitSize(t[2],496,24,Italic),white,Italic);
    text(t[18],647,562,19,teal);
    rect(125,604,1030,1,vec4(.13,.23,.27,.9));
    text("L / R   阶段      ↑ ↓   赛事      Y   下一站",128,649,18,ice);
    text(cups.flags&8?"A   开始":"未解锁",841,649,21,cups.flags&8?teal:ice,1);
    right("B   锦标赛",1150,649,19,ice);
}

void calendar(){
    if(cups.view==4){career();return;}
    const auto &t=cups.lines;
    const bool locked=cups.flags&2;
    const char *headers[]={"","赛程","积分榜","车队训练"};
    const char *labels[]={"车辆","车手","对手水平","发车方式","发车位置"};
    rect(0,0,1280,720,vec4(.002,.011,.021,.73));
    rect(79,38,1122,643,vec4(.011,.030,.048,.97));rect(79,38,1122,5,teal);
    text(t[0],126,113,43,white,1);
    right(t[1],1157,110,25,teal,1);
    text(headers[cups.view],128,159,19,teal,1);
    right(t[9],1157,160,20,ice);
    rect(125,181,1030,1,vec4(.13,.23,.27,.9));
    auto focus=[](int i,int width,float y,int h){
        if(cups.cursor!=i)return;
        rect(124,y,width,h,vec4(.018,.18,.205,1));rect(124,y,4,h,teal);
    };
    if(cups.view==1){
        for(int i=0;i<5;i++){
            float y=201+58*i;
            focus(i,489,y,56);
            bool fixed=locked && (i==0 || i==2);
            vec4 shade=fixed?vec4(.51,.66,.72,1):cups.cursor==i?teal:white;
            text(labels[i],145,y+36,18,ice);
            right(t[2+i],593,y+37,std::min(23.f,23.f*329/measure(t[2+i],23,1)),shade,1);
        }
        text(t[7],142,531,20,ice);text(t[8],142,563,18,ice);
        for(int i=0;i<4;i++){
            float y=201+i*90;
            bool current=cups.round==i;
            rect(655,y,499,81,current?vec4(.04,.14,.16,1):vec4(.028,.068,.10,1));
            char n[8];snprintf(n,sizeof n,"%02d",i+1);
            text(n,674,y+47,27,current?teal:ice,1);
            text(t[10+i],728,y+34,std::min(24.f,24.f*404/measure(t[10+i],24,1)),current?teal:white,1);
            text(t[14+i],728,y+61,17,ice);
        }
        right(locked?"车辆和难度已锁定":"← →   调整",1151,581,16,ice);
    }else if(cups.view==2){
        for(int i=0;i<8;i++){
            if(!t[18+i][0])break;
            float y=201+i*48;
            if(!(i%2))rect(124,y,1031,47,vec4(.024,.069,.099,1));
            text(t[18+i],153,y+32,23,white,1);
        }
    }else{
        text(t[26],143,251,26,teal,1);
        for(int i=0;i<3;i++){
            float y=282+66*i;
            focus(i,1031,y,63);
            text(t[27+i],145,y+40,24,white,1);
        }
        text(t[30],144,536,20,ice);
    }
    rect(125,604,1030,1,vec4(.13,.23,.27,.9));
    text("L / R   锦标赛       −   切换",128,649,19,ice);
    if(cups.view==1){
        text("Y   车手     X   调校",409,649,19,ice);
        if(locked && cups.round<4)text("R3   重置",684,649,19,ice);
        text(t[31],859,649,21,teal,1);
    } else if(cups.view==3)text("A   训练",859,649,21,teal,1);
    right("B   返回",1150,649,19,ice);
    if(cups.flags&1){
        rect(0,0,1280,720,vec4(.002,.009,.015,.79));
        rect(298,256,684,208,vec4(.026,.078,.109,1));rect(298,256,684,4,red);
        text("重置本项锦标赛？",345,333,40,white,1);
        text("本项锦标赛的积分和比赛进度将被清除。",345,376,21,ice);
        text("A   重置           B   取消",345,425,21,teal,1);
    }
}

void workshop(){
    char s[112];
    auto &lines=sheet.labels;
    const auto &car=models[selectedCar].names;
    const vec4 stripe(.018,.203,.221,1);
    rect(0,0,1280,720,vec4(.005,.019,.035,.76));
    rect(78,32,1124,656,vec4(.012,.034,.054,.97));
    rect(78,32,1124,5,teal);
    text("改装工坊",119,95,42,white,1);
    text(lines[8],392,90,18,ice);
    float size=std::min(30.f,30.f*382.f/measure(car.label,30,1));
    right(car.label,960,91,size,white,1);
    for(int i=0;i<3;i++){
        float x=992+56*i;
        bool active=sheet.active==i;
        rect(x,58,46,43,active?teal:stripe);
        s[0]='A'+i;s[1]=0;
        text(s,x+15,88,25,active?dark:white,1);
    }
    text(lines[0],122,148,21,teal,1);
    right("L / R    翻页",690,147,17,ice);
    const float step=std::min(50.f,409.f/sheet.count);
    for(int j=0;j<sheet.count;j++){
        float y=164+j*step;
        bool focus=j==sheet.row;
        if(focus){rect(115,y,593,step,stripe);rect(115,y,4,step,teal);}
        rect(115,y+step-1,593,1,vec4(.13,.23,.27,.75));
        text(lines[10+2*j],137,y+step*.5f+8,20,focus?teal:ice);
        right(lines[11+2*j],687,y+step*.5f+8,22,focus?teal:white,1);
    }
    text("已保存     /     修改后",764,148,19,ice);
    const char *units[]={"PP","PS","KG","轮胎"};
    for(int i=0;i<4;i++){
        float y=167+i*51;
        text(units[i],765,y+30,19,ice);
        right(lines[1+i],1154,y+31,26,i?white:teal,1);
    }
    rect(762,379,392,1,ice);
    const char *costs[]={"余额","购买轮胎","保存后"};
    snprintf(s,sizeof s,"%lld CR",ledger.credits);
    for(int i=0;i<3;i++){
        float y=417+i*44;
        text(costs[i],765,y,18,ice);
        right(i==0?s:i==1?lines[5]:lines[9],1155,y,23,i==1?teal:white,1);
    }
    if(lines[6][0] && !(sheet.flags&1))right(lines[6],1154,557,19,red);
    else right(lines[7],1154,557,18,(sheet.flags&4)?teal:ice,1);
    rect(115,587,1040,1,vec4(.22,.4,.5,.87));
    text("↑ ↓   选择       ← →   调整       −   方案       Y   复制",121,620,19,ice);
    text("X   撤销",122,661,19,(sheet.flags&2)?white:vec4(.41,.55,.62,1));
    text("R3   恢复原厂",268,661,19,ice);
    right("A   保存并使用             B   返回",1154,661,21,teal,1);
    if(sheet.flags&1){
        rect(0,0,1280,720,vec4(.003,.01,.018,.8));
        rect(256,246,768,228,vec4(.012,.034,.054,1));
        rect(256,246,768,4,teal);
        text(lines[6],303,337,29,white,1);
        text("A   确认            B   取消",303,420,22,teal);
    }
}

void strategy(const float *p,bool demo){
    const float *q=p+grid::pit;
    const int phase=int(q[0]),stops=int(q[1]),supply=int(q[12]),notice=int(q[14]);
    const bool required=q[2] && !stops,ev=q[5]>0;
    const char *unit=ev?"%":"L";
    char s[112];
    plate(332,425,616,77,13,slate);
    const char *phaseNames[]={"赛道上","已预约进站","正在进站","维修中","正在出站"};
    const char *label=phaseNames[phase];
    if(!phase)label=required?"规定进站":stops?"已完成进站":"赛道上";
    if(!phase && notice==3)label="最后一圈";
    if(!phase && notice==4)label="无法进站";
    if(!phase && notice==5)label="已取消";
    text(label,354,455,20,required && !phase?amber:teal,Medium);
    const char* tyre=q[9]<0?"保留轮胎":fit.label(int(q[9]));
    snprintf(s,sizeof s,"%s   →   %s",fit.label(int(q[7])),tyre);
    text(s,537,455,18,white,Medium);
    snprintf(s,sizeof s,"%.1f / %d %s",q[3],int(q[4]),unit);
    right(s,925,455,19,white,Headline);
    if(phase==4)snprintf(s,sizeof s,"限速 %d km/h    /    已进站 %d 次",int(roundf(q[13])),stops);
    else if(phase || notice==1){
        const char *order=supply==2?(ev?"正在充电":"正在加油"):q[10]?(ev?"充电":"加油"):"不补给";
        snprintf(s,sizeof s,"%s   /   %.1f 秒   %s",order,q[11],!demo && phase<3?"   L3  选胎":"");
    }else if(demo)snprintf(s,sizeof s,"自动驾驶    /    已进站 %d 次",stops);
    else if(required && int(p[13])+2==int(p[grid::laps]))strcpy(s,"终圈前请预约进站");
    else strcpy(s,"L3   切换轮胎");
    text(s,354,484,17,ice);
    const bool finalLap=p[grid::laps]>0 && p[13]+1>=p[grid::laps];
    if(!demo)right(supply==2?"R3   结束补给":supply==1?"R3   切换补给":
                   phase==4?"自动出站":phase==3?"准备出站":phase==1?"R3   取消":
                   finalLap?"手动进站":"R3   预约进站",925,484,17,teal);
}
#include "school_hud.h"
#include "identity_hud.h"
void tunerSalon(){
    const auto& t=tunerPanel;auto s=t.lines;const bool whole=t.flags&1,kit=t.flags&2;
    rect(0,0,1280,720,vec4(.005,.017,.032,.74));rect(72,38,1136,644,vec4(.014,.038,.061,.98));
    rect(72,38,1136,5,teal);text("改装车商店",117,109,44,white,Headline);
    right(s[8],1159,106,27,teal,Medium);
    text(s[17],119,154,19,ice);rect(119,171,474,1,rule);
    for(int i=0;i<t.count;i++){
        float y=176+i*50;bool active=i==t.row;
        if(active){rect(119,y,473,48,vec4(.017,.195,.213,1));rect(119,y,4,48,teal);}
        text(s[i],138,y+31,fitSize(s[i],434,22,Medium),active?teal:white,Medium);
        rect(122,y+49,470,1,rule);
    }
    rect(620,172,539,432,vec4(.025,.068,.092,1));
    text(s[9],643,220,fitSize(s[9],490,26,Headline),white,Headline);
    text(s[10],643,257,27,teal,Medium);text(s[11],643,291,fitSize(s[11],492,21,Medium),ice,Medium);
    text(s[12],643,339,25,white,Headline);text(s[13],643,371,19,ice,Medium);
    rect(643,392,493,1,rule);
    text("改装整车",643,434,22,white,Medium);
    right(s[14],1136,434,27,whole?teal:red,Headline);
    text("改装套件",643,486,22,white,Medium);
    right(s[15],1136,486,27,kit?teal:ice,Headline);
    text(s[18],643,521,19,ice,Medium);text(s[16],643,566,19,teal,Medium);
    text("L / R 分类   ↑ ↓ 选择   X 整车   Y 套件   B 返回",117,651,21,ice);
    if(t.flags&12){
        rect(0,0,1280,720,vec4(.002,.01,.019,.76));rect(280,185,720,350,vec4(.012,.036,.058,1));rect(280,185,720,4,teal);
        text(s[19],322,252,32,white,Medium);text(s[10],322,295,24,teal,Medium);
        text(s[20],322,343,22,ice,Medium);right(s[22],960,384,28,white,Headline);
        text(s[21],322,432,20,ice);text("A 确认交付       B 取消",322,493,22,teal,Medium);
    }
}

#include "paint_hud.h"
void layout(const float* p,int mode,bool paused,bool profile,int view) {
    char s[128];
    const int entries=int(p[grid::count]);
    const bool sprint=entries>1;
    if(!bench.done && !mode && paintPanel.open){paintDesk();flush();return;}
    if(!bench.done && !mode && tunerPanel.open){tunerSalon();flush();return;}
    if(!bench.done && !mode && driverIdentity.page){identityPanel();flush();return;}
    if(!bench.done && (academy.view==1 || academy.view==3 || academy.view==4)){academyPanel();flush();return;}
    if (mode && !bench.done && !academy.view && p[grid::state]>0) {standings(p,mode);flush();return;}
    if (mode==0 && cups.view) {calendar();flush();return;}
    if (mode==0 && planning) {schedule();flush();return;}
    if (mode==0 && sheet.count) {workshop();flush();return;}
    if (mode==0 && choosing) {catalogue();flush();return;}
    if (mode==0) {
        const auto &c=circuits[venue];
        const auto &car=models[selectedCar];
        const bool owned=car.copies!=0;
        outline=true;
        logo();
        rect(204,37,1,26,rule);
        text("车库",225,59,24,white,Medium);
        if(ledger.visible){
            snprintf(s,sizeof s,"%lld",ledger.credits);
            right("Cr.",1228-measure(s,25,Headline)-13,57,17,amber,Headline);
            right(s,1228,59,25,white,Headline);
        }
        outline=false;
        // Keep the turntable clear. The card ends above the nose of the car.
        plate(37,88,346,ledger.visible?252:152,18,slate);
        snprintf(s,sizeof s,"%s   /   %d",car.names.make,car.year);
        text(s,60,125,fitSize(s,210,16),ice);
        plate(281,104,80,28,14,owned?amber:white);
        center(owned?"已收藏":"自由试驾",321,124,15,ink,Medium);
        text(car.names.label,58,171,fitSize(car.names.label,302,40,Italic),white,Italic);
        text(ledger.visible?market[0]:car.names.code,60,201,17,ice);
        if(ledger.visible){
            rect(60,217,300,1,rule);
            const char* fields[]={"最大功率","车重","性能点数"};
            const char* units[]={"PS","kg","PP"};
            for(int i=0;i<3;i++){
                float x=60+98*i;
                text(fields[i],x,242,15,ice,Medium);
                const char* value=market[i+3];
                float size=fitSize(value,i==2?80:65,22,Headline);
                text(value,x,270,size,i==2?amber:white,Headline);
                text(units[i],x+measure(value,size,Headline)+4,269,13,ice);
            }
            text(market[1],60,297,fitSize(market[1],300,16),ice);
            text(market[2],60,321,16,ice);
            outline=true;
            if(owned)snprintf(s,sizeof s,"VIN %04d   /   调校方案 %c",serial,'A'+activeSlot);
            else snprintf(s,sizeof s,"自由试驾   /   调校方案 %c",'A'+activeSlot);
            text(s,47,538,18,white,Medium);
            if(ledger.state)text(saveNote(),47,571,20,ledger.state>1?red:amber,Medium);
            else{
                snprintf(s,sizeof s,"参赛 %d 次   /   获胜 %d 次",ledger.starts,ledger.wins);
                text(s,47,572,17,ice,Medium);
            }
            char best[32];clockText(ledger.best,best);
            text("个人最佳",47,607,17,ice,Medium);text(best,137,608,22,white,Instruments);
            outline=false;
        }
        plate(830,438,410,178,18,slate);
        text("B    比赛周末",853,476,18,ice,Medium);
        right(c.info.title,1216,476,fitSize(c.info.title,227,21,Medium),white,Medium);
        rect(853,491,364,1,rule);
        text("R    切换赛事",853,524,18,ice,Medium);
        if(options.race())snprintf(s,sizeof s,"%s   /   %d 圈",kinds[options.kind],options.laps);
        else strcpy(s,kinds[options.kind]);
        right(s,1216,526,24,amber,Medium);
        rect(853,542,364,1,rule);
        const char *choice=trace::current.dock==1?"主机模式":fastPlay?"L3   掌机高性能":"L3   掌机标准";
        text(choice,853,571,16,ice,Medium);
        if(automatic)snprintf(s,sizeof s,"↓   自动    /    AA %s",filterName(manualAA));
        else snprintf(s,sizeof s,"↓   %dp    /    AA %s",height,filterName(manualAA));
        right(s,1216,571,16,ice);
        text("L+R3 涂装    X 测试",853,598,16,ice);
        snprintf(s,sizeof s,"界面 %dp",screen.height);
        right(s,1216,598,16,ice);
        plate(38,638,1200,53,20,slate);
        auto key=[](float x,const char *button,const char *label){
            disk({x,664},14,white);center(button,x,670,16,ink,Headline);text(label,x+23,671,18,white,Medium);
        };
        key(66,"A",options.race()?"比赛":"出发");key(175,"Y","观摩");key(286,"−","选车");
        if(ledger.visible)key(394,"L","改装工坊");
        text("ZL / ZR   缩放      ← →   车身颜色      摇杆   旋转",556,671,18,ice,Medium);
        key(1149,"+","退出");
    } else {
        bool study=academy.view==2 && p[grid::school]!=0 && !bench.done;
        if(study && p[grid::school+1] && !paused){academyDrive(p,false);flush();return;}
        instruments(p,profile,study);
        if(study)academyDrive(p,paused);
        // Free timing uses the regular lap table with the actual PB/reference delta.
        if(directing && !paused && !bench.done){
            const auto q=p+grid::command;
            plate(332,524,616,124,13,dark);
            snprintf(s,sizeof s,"车队指挥    /    %s    /    %s",radioNames[int(q[1])],q[2]<0?"左侧":q[2]>0?"右侧":"自动");
            text(s,351,565,21,teal,1);
            if(q[3]>0){
                snprintf(s,sizeof s,"%.0f S",ceilf(q[3]));right(s,925,565,21,white);
            }else if(inCareer){
                snprintf(s,sizeof s,"第 %d 站",int(p[grid::career]));right(s,925,565,17,white);
            }else if(inCup){
                snprintf(s,sizeof s,"第 %d / 4 站",int(q[6]));right(s,925,565,17,white);
            }
            const auto v=p+grid::career;
            if(v[8]){
                const char* live[]={"","超车","尾流","制动","油门","走线"};
                snprintf(s,sizeof s,"实时指挥   /   %s   /   %s",live[int(v[8])],v[9]<0?"左侧":v[9]>0?"右侧":"自动");
                text(s,351,602,17,white);
            }else text("A   节奏       Y   超车       X   防守       L   选侧",351,602,17,ice);
            text(currentRadio,351,632,fitSize(currentRadio,560,17,Medium),blue,Medium);
            if(inCareer && p[grid::countdown]<=0 && p[30]>3){
                const char* goals[]={"追击秒数","干净超车","干净圈","保胎省油秒数","攻防","进站并跑出干净圈","获胜","安全圈"};
                snprintf(s,sizeof s,"前 %d 名      /      %s     %d / %d",int(v[4]),goals[int(v[1])],std::min(int(v[2]),int(v[3])),int(v[2]));
                plate(404,113,471,36,10,dark);
                text(s,427,138,18,v[3]>=v[2]?teal:white,1);
            }
        }
        if(!paused && !bench.done && (!bench.test || bench.test==live::Enduro) &&
           (p[grid::pit] || p[grid::pit+14]>=0 || (p[grid::pit+2] && p[13]+2>=p[grid::laps] && !p[grid::pit+1]))){
            strategy(p,mode==2);
        }else if (!academy.view && !bench.test && !paused && !directing) {
            outline=true;
            if(mode==2)center("观摩     B 返回     R 视角     − 暂停",640,57,17,white,Medium);
            else if(p[30]<6 && p[grid::countdown]<=0)
                center("ZR 油门     ZL 制动     X 复位     R 视角     − 暂停",640,57,17,white,Medium);
            outline=false;
        }
        const float sinceGreen=p[30]-(!bench.test&&sprint&&options.start?4.f:0.f);
        if (!paused && (sprint || (!bench.test && eventChoice==4)) && (p[grid::countdown]>0 || sinceGreen<.72f)) {
            const bool go=p[grid::countdown]<=0;
            if (go) strcpy(s,"出发");
            else snprintf(s,sizeof s,"%d",std::min(3,int(ceilf(p[grid::countdown]))));
            plate(575,120,130,80,15,dark);
            center(s,640,go?176:183,go?46:62,go?amber:white,Headline);
        }
        if (bench.done) {
            rect(0,0,1280,720,vec4(.01,.03,.06,.60));
            rect(284,100,712,520,vec4(.015,.043,.067,.96));
            rect(284,100,712,4,teal);
            asciiText("TEST COMPLETE",324,167,50,white,1);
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
                if (bench.untimed()) {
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
            if (bench.untimed())
                text("界面与功能检查，不计入性能统计。",326,467,20,ice);
            if (bench.test==live::Power || bench.test==live::Drive || bench.test==live::AA || bench.test==live::Auto)
                text("请在运行记录中查看实际工作状态。",326,467,20,ice);
            if (bench.capturePair())
                text(bench.captureResult==0?"已请求保存录屏，请在本机确认。":
                     bench.captureResult==-2?"Mac test only. No video requested.":"无法请求录屏，请查看记录。",326,467,20,ice);
            asciiText(bench.saved?"Frame log saved":"Log failed. Press + to retry.",326,503,21,bench.saved?vec4(.20,1,.84,1):red);
            rect(326,542,626,1,vec4(.30,.40,.44,.58));
            text("B    车库",326,583,22,white);asciiText("+    EXIT",952-asciiWidth("+    EXIT",22),583,22,white);
        } else if (paused) {
            rect(0,0,1280,720,vec4(.01,.03,.06,.67));
            plate(282,113,716,465,22,slate);
            center("暂停",640,198,47,white,DisplayCN);
            center(academy.view==2?"−   继续       A   重新挑战       B   返回学院":academy.view==5?"−   继续       B   返回基准列表":inCareer?"−   继续       A   重新开始       B   指挥生涯":
                    inCup?"−   继续       A   重新开始       B   赛程":
                    "−   继续       A   重新开始       B   车库",640,260,23,teal,Medium);
            rect(335,291,610,1,rule);
            center(directing?"A   节奏      Y   超车      X   防守      L   选侧":"L   手刹      右摇杆   油门与制动      R   视角",640,339,19,white);
            if(mode==1 && !academy.view){
                center("R3   预约进站或补给      L3   切换轮胎",640,381,19,white);
                if(directing)center("按住 R    X 超车    A 尾流    方向键 走线    ZL / ZR 踏板",640,421,18,white);
                if(!directing)center(p[grid::pit+15]?"自动变速     X  赛道救援":"A   升挡       Y   降挡       X   赛道救援",640,421,19,white);
            }
            rect(335,455,610,1,rule);
            center("↑   性能数据       ↓   分辨率       ←   抗锯齿",640,499,17,ice);
            center("行驶中按 → 标记       +   保存记录并退出",640,539,17,ice);
        }
        if (bench.active() && !bench.untimed() && !bench.race()) {
            rect(385,34,499,47,dark,9);
            const char *stage=bench.test==live::Profile && !bench.capturePair() ?
                              (bench.candidate()?"TEST B":"BASE A") : bench.label(bench.pass);
            snprintf(s,sizeof s,"%d / %d    %s    %dp    %s",bench.pass,bench.passes(),stage,height,live::connected()?"LIVE":"LOCAL");
            text(s,408,65,21,teal);
            if (bench.captureResult!=-1) {
                rect(414,86,445,35,dark,6);
                text(bench.captureResult==0?"已请求保存录屏":"请长按录屏键",434,110,18,white);
            }
        } else if (trace::marks>savedMarks && !paused && !bench.test) {
            plate(42,386,310,33,7,dark);
            snprintf(s,sizeof s,"标记 %02d     %.1f s      +   保存记录",trace::marks,trace::sinceMark());
            text(s,56,409,16,teal);
        }
    }
    if (profile && !bench.done && !paused) {
        float offset=mode?0.f:880.f;
        plate(offset+38,187,318,154,12,slate);rect(offset+38,187,4,154,teal);
        if (automatic && !bench.test)
            snprintf(s,sizeof s,"自动 %dp   /   %.1f FPS%s",height,stats.fps,manualAA==3?"   2X":manualAA==2?"   AA":"");
        else snprintf(s,sizeof s,"%d x %d    /    %.1f FPS%s",width,height,stats.fps,trace::current.variant==3?"   2X":trace::current.variant==2?"   AA":"");
        text(s,offset+54,215,21,teal);
        snprintf(s,sizeof s,"单帧   %.2f ms   最高 %.2f",stats.mean,stats.peak);
        text(s,offset+54,243,18,white);
        snprintf(s,sizeof s,"运算   %.2f ms    /    %d 步",stats.sim,int(p[29]));
        text(s,offset+54,270,18,ice);
        if (!bench.test && mode && fastPlay && trace::current.dock==0)
            snprintf(s,sizeof s,"APM   %s    /    ←   AA",
                     trace::current.apmConfig==0x92220007u?"高性能":"标准");
        else snprintf(s,sizeof s,"提交 %d 次   /   %d k 三角形",batches,triangles/1000);
        text(s,offset+54,298,18,ice);
#ifdef __SWITCH__
        snprintf(s,sizeof s,"P99   %.2f ms   /   %d 帧",stats.p99,stats.valid);
#else
        snprintf(s,sizeof s,"Mac fixed step   /   not live FPS");
#endif
        text(s,offset+54,326,18,teal);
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

// Geometry coverage is resolved before the spatial pass. HUD glyphs are
// appended after both passes at native panel resolution.
void prepareMultisample(Multisample &target,int h) {
#ifdef __SWITCH__
    if (!glRenderbufferStorageMultisample || !glBlitFramebuffer || !glGetRenderbufferParameteriv) return;
#endif
    GLint limit=0;
    glGetIntegerv(GL_MAX_SAMPLES,&limit);
    if (limit<2) return;
    glGenFramebuffers(1,&target.fbo);
    glBindFramebuffer(GL_FRAMEBUFFER,target.fbo);
    auto allocate=[&](GLuint &buffer,GLenum format,GLenum attachment) {
        glGenRenderbuffers(1,&buffer);
        glBindRenderbuffer(GL_RENDERBUFFER,buffer);
        glRenderbufferStorageMultisample(GL_RENDERBUFFER,2,format,h*16/9,h);
        glFramebufferRenderbuffer(GL_FRAMEBUFFER,attachment,GL_RENDERBUFFER,buffer);
    };
    allocate(target.color,GL_RGBA8,GL_COLOR_ATTACHMENT0);
    allocate(target.depth,GL_DEPTH_COMPONENT24,GL_DEPTH_ATTACHMENT);
    glGetRenderbufferParameteriv(GL_RENDERBUFFER,GL_RENDERBUFFER_SAMPLES,&target.samples);
    if (glCheckFramebufferStatus(GL_FRAMEBUFFER)!=GL_FRAMEBUFFER_COMPLETE || glGetError()!=GL_NO_ERROR || target.samples!=2) {
        glDeleteFramebuffers(1,&target.fbo);
        glDeleteRenderbuffers(1,&target.color);
        glDeleteRenderbuffers(1,&target.depth);
        target={};
        (void)glGetError();
    }
#ifndef __SWITCH__
    fprintf(stderr,"Geometry coverage at %dp: %d samples\n",h,target.samples);
#endif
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
// or filters pixels outside the active image. The output and the HUD keep their native size.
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
    } else if (type==2 && key<10 && size==1024*1024*4){
        if (key==0) {
            glGenTextures(1,&surfaces);
            glBindTexture(GL_TEXTURE_2D_ARRAY,surfaces);
            glTexImage3D(GL_TEXTURE_2D_ARRAY,0,GL_RGBA8,1024,1024,10,0,GL_RGBA,GL_UNSIGNED_BYTE,nullptr);
            glTexParameteri(GL_TEXTURE_2D_ARRAY,GL_TEXTURE_MIN_FILTER,GL_LINEAR_MIPMAP_LINEAR);
            glTexParameteri(GL_TEXTURE_2D_ARRAY,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
        }
        glBindTexture(GL_TEXTURE_2D_ARRAY,surfaces);
        glTexSubImage3D(GL_TEXTURE_2D_ARRAY,0,0,0,key,1024,1024,1,GL_RGBA,GL_UNSIGNED_BYTE,data);
        if (key==9) glGenerateMipmap(GL_TEXTURE_2D_ARRAY);
    } else if (type==4 && size && size%sizeof(vec2)==0){
        route.resize(size/sizeof(vec2));memcpy(route.data(),data,size);
    } else if (type==6 && key<maxModels*2 && size==sizeof(CarAsset::Info)){
        auto &info=cars[key].info;
        if (info.key[0]) return fail("Duplicate model");
        memcpy(&info,data,size);
        if (!info.key[0] || info.key[23]) return fail("Bad model key");
        packedCount=std::max(packedCount,int(key)+1);
    } else if(type==11&&key<maxModels*2&&key%2==0&&size==sizeof(vec2)){
        memcpy(&cars[key].plateAspect,data,size);const auto &a=cars[key].plateAspect;
        if(!(a.x>0)||a.y<0||!std::isfinite(a.x)||!std::isfinite(a.y))return fail("Invalid measured registration aspect");
    } else if(type==8&&key==0&&size==2048*1024*4){
        surface(marina,2048,1024,data);
    } else if ((type==5 || type==7 || type==9 || type==10) && size>=32){
        const bool track=type==5&&key>=10&&key<=14;
        const unsigned slot=type==9?key/1024:key/16;
        const int group=type==9?key%1024:type==5?key%16:0;
        if((type==5&&!track&&(slot>=maxModels*2||group>8))||
           (type==9&&(slot>=maxModels*2||group<bodyBase||(group>lowerBase+6&&group!=plateGroup)))||(type==7&&key>=3)||(type==10&&key>=30))return fail("Bad common geometry section");
        struct Section {uint32_t vertices,indices;vec3 lo,hi;} h;
        static_assert(sizeof(Section)==32);
        memcpy(&h,data,sizeof h);
        size_t vertexBytes=size_t(h.vertices)*24, indexBytes=size_t(h.indices)*2;
        const size_t chunks=track?(size_t(h.indices)+chunkIndices-1)/chunkIndices:0;
        static_assert(sizeof(Box)==24);
        if (!h.vertices || !h.indices || h.vertices>65535 || h.indices%3 ||
            vertexBytes+indexBytes+32+chunks*sizeof(Box)!=size ||
            cursor+vertexBytes+indexBytes>capacity) return fail("Bad geometry range");
        glBindBuffer(GL_ARRAY_BUFFER,storage);
        glBufferSubData(GL_ARRAY_BUFFER,cursor,vertexBytes+indexBytes,data+32);
        auto &list=track?meshes:type==7?studioMeshes[key]:type==10?forgedMeshes[key]:group==plateGroup?cars[slot].plate:group>=lowerBase?cars[slot].lower:cars[slot].parts;
        list.push_back({cursor+vertexBytes,int(cursor/24),int(track?key:group),int(h.indices),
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

bool readSegment(FILE *fp,const SectionIndex &part,bool common,float base,float span){
    uint32_t hdr[5];
    uint64_t consumed=sizeof hdr;
    if(fseek(fp,part.offset,SEEK_SET) || fread(hdr,1,sizeof hdr,fp)!=sizeof hdr || memcmp(hdr,"NXTC",4) ||
       hdr[1]!=6 || !hdr[2] || hdr[2]>32768 || !hdr[3] || hdr[4]!=part.gpu) return fail("Unexpected NXTC header");
    const size_t end=cursor+part.gpu;
    if(end>capacity)return fail("Track exceeds scene budget");
    vector<uint8_t> raw,packed;
    std::unique_ptr<ZSTD_DCtx,decltype(&ZSTD_freeDCtx)> decoder(ZSTD_createDCtx(),ZSTD_freeDCtx);
    uint64_t decoded=0;
    int64_t next=0;
    for (unsigned i=0;i<hdr[2];++i) {
        uint32_t info[4];
        if (fread(info,1,sizeof info,fp)!=sizeof info) return fail("Incomplete section header");
        auto [type,key,length,size]=info;
        consumed+=sizeof info+uint64_t(length);
        if (consumed>part.length || length==0 || length>12*1024*1024 || size>12*1024*1024 || !size || !decoder)
            return fail("Invalid block size");
        if (packed.size()<length) packed.resize(length);
        if (raw.size()<size) raw.resize(size);
        if (fread(packed.data(),1,length,fp)!=length) return fail("Short read from SD. Stop and check media.");
        if (ZSTD_decompressDCtx(decoder.get(),raw.data(),size,packed.data(),length)!=size)
            return fail("Asset checksum error. Check the copy of SimGT NX.");
        bool continueUpload=true,inactive=false;
        if (common) {
            if(type==4 || (type==5 && key%16>8))return fail("Track in common segment");
        } else if (type==4) {
            if(key!=unsigned(venue))continueUpload=false;
        } else if (type==5) {
            unsigned mask=key>>8;
            key&=255;
            if(key<10 || key>14 || mask>7 || (mask && venue<13))return fail("Unexpected track geometry");
            // Upload every section once. Omit the inactive Eifel layers from the draw list.
            if(mask && !(mask&(1u<<(venue-13))))inactive=true;
        } else return fail("Bad track segment");
        if (continueUpload && !upload(type,key,raw.data(),size)) return false;
        if(inactive){boxes.resize(meshes.back().firstBox);meshes.pop_back();}
        decoded+=size;
        if (drive_ns()>=next && atlas) {
            if (!beforeStart()) return false;
            hud::loading(base+span*decoded/hdr[3],type<=2?"正在加载天气与路面":type<5?"赛道":(key>=10 && key<=14)?"正在加载赛道":"正在准备发车");
            next=drive_ns()+65000000;
        }
    }
    return (consumed==part.length && decoded==hdr[3] && cursor==end) || fail("Incomplete scene segment");
}

bool readTrack(int id,bool boot){
    int64_t start=drive_ns();
    if(id<0 || id>=circuitCount)return fail("Unknown circuit");
    venue=id;
    auto &part=library[venue+1];
    vector<char> io(256*1024);
    std::unique_ptr<FILE,decltype(&fclose)> fp(fopen(scenes::path(),"rb"),fclose);
    if(!fp)return fail("Cannot reopen circuits");
    setvbuf(fp.get(),io.data(),_IOFBF,io.size());
    if(!boot)hud::loading(0,"正在读取赛道");
    // Never discard the car data, or touch the disk during a timed lap.
    cursor=commonSize;
    meshes.clear();boxes.clear();route.clear();
    if(!readSegment(fp.get(),part,false,boot?.62f:0.f,boot?.24f:.94f))return false;
    if(route.size()<3 || route.size()>512 || meshes.empty())return fail("Missing course or map");
    vec2 lo=route[0],hi=lo;
    for(auto &p:route){lo=min(lo,p);hi=max(hi,p);}
    mapCenter=(lo+hi)*.5f;
    mapFactor=155.f/std::max(hi.x-lo.x,hi.y-lo.y);
    sceneRadius=0;
    for(auto &p:route)sceneRadius=std::max(sceneRadius,length(p-mapCenter));
    if(!std::isfinite(mapFactor) || sceneRadius<10 || sceneRadius>10000)return fail("Invalid course bounds");
    trackDraws.prepare(boxes.size());
    solidDraws.prepare(boxes.size());
    wireDraws.prepare(boxes.size());
    staffDraws.prepare(boxes.size());
    loadUs=(drive_ns()-start)/1000;
    return true;
}
bool load(){
    vector<char> io(256*1024);
    std::unique_ptr<FILE,decltype(&fclose)> fp(fopen(scenes::path(),"rb"),fclose);
    if (!fp) return fail("Cannot open circuit archive");
    setvbuf(fp.get(),io.data(),_IOFBF,io.size());
    uint32_t h[4];
    if(fread(h,1,sizeof h,fp.get())!=sizeof h || memcmp(h,"NXGP",4) || h[1]!=1 || h[2]!=circuitCount+1 ||
       h[3]!=sizeof(SectionIndex) || fread(library,1,sizeof library,fp.get())!=sizeof library)
        return fail("Unexpected circuit index");
    uint64_t next=sizeof h+sizeof library;
    size_t trackBytes=0;
    for(int i=0;i<=circuitCount;i++){
        const auto &part=library[i];
        if(memcmp(part.key,i?circuits[i-1].info.code:"CARS",4) || !part.gpu || part.length<20 ||
           part.gpu%24!=0 || part.gpu>256*1024*1024)return fail("Circuit index mismatch");
        if(i>=15){
            if(memcmp(&library[14].offset,&part.offset,12))return fail("Bad Eifel reference");
        } else {
            if(part.offset!=next)return fail("Invalid circuit offset");
            next+=part.length;
        }
        if(i)trackBytes=std::max(trackBytes,size_t(part.gpu));
    }
    commonSize=library[0].gpu;
    capacity=commonSize+trackBytes;
    if(next>=0x80000000ULL || capacity>512*1024*1024)return fail("Invalid circuit budget");
    geometryInit();
    if(!readSegment(fp.get(),library[0],true,0.f,.62f))return false;
    fp.reset();
    if (!packedCount || packedCount%2) return fail("Incomplete model set");
    for (int i=0;i<packedCount;++i) {
        auto &car=cars[i];
        int mask=0;
        for (const Mesh &m:car.parts) if(m.group<9)mask|=1<<m.group;
        if (!car.info.key[0] || strcmp(car.info.key,cars[i&~1].info.key) || (mask&31)!=31) return fail("Missing body or wheels");
    }
    for(int i=0;i<packedCount;i+=2)if(cars[i].plate.empty()!=(cars[i].plateAspect.x==0.f))return fail("Incomplete registration carrier bank");
    if(!skies || !surfaces || !atlas || !marina || studioMeshes[0].empty() || studioMeshes[1].empty() || studioMeshes[2].empty() || std::any_of(std::begin(forgedMeshes),std::end(forgedMeshes),[](const auto& m){return m.empty();}))return fail("Common surfaces or original studio hardware missing");
    return readTrack(0,true);
}

void draw(const Mesh &m){
    glDrawElementsBaseVertex(GL_TRIANGLES,m.count,GL_UNSIGNED_SHORT,(const void*)m.offset,m.base);
    ++batches;triangles+=m.count/3;
}

bool lightMap(vec3 light=sunlight,int key=0) {
    // Bake for a fixed time of day at session change, never once per frame.
    weather.shadowKey=key;
    const vec3 center=venue==0?vec3(140,0,40):vec3(mapCenter.x,0,mapCenter.y);
    float radius=venue==0?340.f:sceneRadius*1.10f+100.f;
    float distance=venue==0?600.f:radius*1.8f;
    lightVP=ortho(-radius,radius,-radius,radius,5.f,2.f*distance+50.f)*
        lookAt(center+light*distance,center,vec3(0,1,0));
    if(!shadow)glGenTextures(1,&shadow);
    glBindTexture(GL_TEXTURE_2D,shadow);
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
    for (auto &m:meshes) if (m.group==10 || m.group==14) draw(m);
    glDisable(GL_POLYGON_OFFSET_FILL);glDeleteFramebuffers(1,&fb);
    return glGetError()==GL_NO_ERROR || fail("Shadow pass failed");
}

int mode=0, camera=0;
bool paused=false, profile=false, autoRotate=true;
float orbit=radians(39.f), orbitPitch=radians(12.85f), zoom=7.65f;
float frameDt=0;
int64_t last=0;
// Keep the ordinary noon shaders unchanged. Weather adds no texture fetches
// or lighting branches to the default timed race.
bool loadWeather(int n,int m,int k,const unsigned char *air,const unsigned char *front){
    if(n!=192 || m!=96 || k!=24 || !air || !front)return false;
    GLint limit=0;
    glGetIntegerv(GL_MAX_TEXTURE_SIZE,&limit);
    if(limit<2*m*k)return fail("Atmosphere texture unavailable");
    auto map=[](GLuint &id,bool tile){
        glGenTextures(1,&id);glBindTexture(GL_TEXTURE_2D,id);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,tile?GL_REPEAT:GL_CLAMP_TO_EDGE);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,tile?GL_REPEAT:GL_CLAMP_TO_EDGE);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
        glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,tile?GL_LINEAR_MIPMAP_LINEAR:GL_LINEAR);
    };
    glActiveTexture(GL_TEXTURE3);map(weather.air,false);
    glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA16F,n,2*m*k,0,GL_RGBA,GL_HALF_FLOAT,air);
    glActiveTexture(GL_TEXTURE4);map(weather.front,true);
    glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA8,1024,1024,0,GL_RGBA,GL_UNSIGNED_BYTE,front);
    glGenerateMipmap(GL_TEXTURE_2D);glActiveTexture(GL_TEXTURE0);
    std::string common=std::string(shader::common)+shader::atmosphere;
    const std::string track=std::string("#define STATIC_TRACK\n")+shader::geometry;
    weather.sky=program(shader::screen,common+shader::sky);
    weather.world=program(track.c_str(),common+shader::varyings+shader::cutout);
    weather.solid=program(track.c_str(),common+shader::varyings+shader::ground);
    weather.wire=program(track.c_str(),common+shader::varyings+shader::wire);
    weather.staff=program(track.c_str(),std::string("#define NX_STAFF\n")+common+shader::varyings+shader::ground);
    const std::string coach=std::string("#define NX_COACH_PANEL\n")+shader::geometry;
    weather.car=program(coach.c_str(),common+shader::varyings+shader::body);
    weather.rain=program(shader::rainVertex,shader::rainFragment);
    return weather.sky && weather.world && weather.solid && weather.wire && weather.staff && weather.car &&
           weather.rain && glGetError()==GL_NO_ERROR;
}

namespace harbour {extern bool enabled,active,ready,showcase,settings,night;void render(float,bool,int);void archiveUI();void settingsUI();void showcaseUI();}
namespace chart {extern bool open,ready;void draw(float,bool,int);}
void render(const float *p,bool beforeHud=false) {
    if(chart::open&&chart::ready&&!bench.done){chart::draw(frameDt,beforeHud,trace::current.variant>=2?(height==540?3:1):0);return;}
    if(harbour::active&&harbour::ready&&!bench.done){
        harbour::render(frameDt,beforeHud,trace::current.variant>=2?(height==540?3:1):0);return;
    }
    const auto w=p+grid::weather;
    const bool studio=!mode;
    const int studioIndex=tunerPanel.open?2:choosing&&browse.view==2?1:0;
    const auto &vf=visual[0];
    bool lit=mode && w[31]>0;
    int shadowKey=lit?(1+int(w[0])*6+int(w[1])):0;
    const vec3 sun=studio?normalize(vec3(.281f,1.f,.363f)):lit?make_vec3(w+4):sunlight;
    if(!studio&&shadowKey!=weather.shadowKey){
        if(!lightMap(sun,shadowKey))return;
        last=0;
    }
    GLuint skyPass=lit?weather.sky:skyProgram,groundPass=lit?weather.solid:solidProgram;
    // Compile the historical shader only when the developer has explicitly
    // requested frozen before/after pictures. It is not a player setting.
    if(inspectOldAsphalt && bench.active() && bench.test==live::RoadGrain){
        GLuint &previous=previousAsphalt[lit?1:0];
        if(!previous){
            const std::string vs=std::string("#define STATIC_TRACK\n")+shader::geometry;
            const std::string fs=std::string("#define NX_GRAIN_REFERENCE\n")+shader::common+
                (lit?shader::atmosphere:"")+shader::varyings+shader::ground;
            previous=program(vs.c_str(),fs);
        }
        if(!previous)return;
        groundPass=previous;
    }
    GLuint foliagePass=lit?weather.world:worldProgram,wirePass=lit?weather.wire:wireProgram,staffPass=lit?weather.staff:staffProgram;
    GLuint carPass=lit?weather.car:carProgram;
    const bool measure=bench.active() && bench.test!=live::Drive && !bench.race();
    const bool candidate=!measure || bench.candidate();
    auto &timing=trace::current;
    const bool filtered=timing.variant>=2;
    int64_t then=measure?drive_ns():0;
    auto stage=[&](int &field) {
        if (!measure) return;
        const int64_t now=drive_ns();
        field=trace::micros(now-then);
        then=now;
    };
    const int entries=studio?1:int(p[grid::count]);
    vec3 car=studio?vec3(0,vf.drop,0):vec3(p[0],p[1],p[2]);
    vec3 f=studio?vec3(0,0,1):vec3(sinf(p[3]),0,cosf(p[3])),right(f.z,0,-f.x),up(0,1,0);
    auto chassis=[&](const float *q,vec3 position,vec3 heading,vec3 side) {
        mat4 body(1.f);
        body[2]=vec4(normalize(heading+up*q[4]),0);
        body[1]=vec4(normalize(up-heading*q[4]-side*q[5]),0);
        body[0]=vec4(cross(vec3(body[1]),vec3(body[2])),0);
        body[3]=vec4(position,1);
        return body;
    };
    mat4 body=studio?rotate(translate(mat4(1),car),-vf.rake,vec3(1,0,0)):chassis(p,car,f,right);
    vec3 target;
    float fov=48;
    if (!mode) {
        target=vec3(0,.692f,models[int(p[grid::model])].bumperBias);
        float span=abs(sinf(orbit))*vf.length+abs(cosf(orbit))*vf.bodyWidth;
        float distance=zoom*std::max(1.f,span/5.31f);
        eye=target+(f*cosf(orbit)+right*sinf(orbit))*distance*cosf(orbitPitch)+up*distance*sinf(orbitPitch);
        fov=harbour::showcase?24.52f:studioIndex==1?35.06f:28.64f;
    } else if (camera==2) {
        eye=car+vec3(body[2])*1.72f+up*1.06f;
        target=eye+vec3(body[2])*16.f-up*.77f;
        fov=65;
    } else {
        const float t=clamp((p[6]/3.6f-8.f)/62.f,0.f,1.f);
        const float speed=t*t*(3.f-2.f*t);
        // FrameSampler supplies the desktop boom lag (degrees), height and
        // pitch (radians) at the same interpolation fraction as the body.
        const float heading=p[3]-radians(p[31]);
        const vec3 dir(sinf(heading),0,cosf(heading));
        const vec3 forward=dir*cosf(p[33])+up*sinf(p[33]);
        const vec3 vertical=up*cosf(p[33])-dir*sinf(p[33]);
        const vec3 pivot(car.x,p[32],car.z);
        // Original Director: Chase then Near, same chassis-relative
        // camera and vertical FOV at the same physical speed.
        const bool far=camera==0;
        const float bias=models[int(p[grid::model])].bumperBias;
        eye=pivot+forward*(-((far?6.13f:4.93f)+.226f*speed)+bias)+vertical*(far?1.94f:1.481f);
        target=pivot+forward*(far?3.046f:2.552f)+vertical*(far?.637f:.599f)+vec3(dir.z,0,-dir.x)*(.0075f*clamp(p[31],-16.f,16.f));
        fov=(far?51.5f:52.61f)+speed*5.241f;
#ifndef NX_SCENERY_FIXTURE
        // Keep the previously qualified road-grain regression's exact
        // framing, on both its historically broken and corrected images.
        // This branch is not accessible to a normal player.
        if(bench.active()&&bench.test==live::RoadGrain){
            const float oldSpeed=clamp(p[6]*.005f,0.f,1.f);
            eye=pivot-forward*((camera?8.1f:6.3f)+oldSpeed*.45f)+vertical*(camera?3.38f:2.09f);
            target=pivot+forward*3.f+vertical*.78f+vec3(dir.z,0,-dir.x)*(.0075f*clamp(p[31],-16.f,16.f));
            fov=(camera?49.f:47.f)+oldSpeed*6.f;
        }
#endif
    }
    mat4 projection=perspective(radians(fov),16.f/9.f,studio?.064f:.16f,studio?57.f:venue==10?4110.f:680.f);
    projection[0][0]*=-1; // SimGT uses +Z forward, +X right.
    if(!mode&&paintPanel.open)projection[2][0]=.36f;
    mat4 vp=projection*lookAt(eye,target,up);
    if(mode)hud::raceMatrix=vp;
    if (mode && camera!=2) {
        // R34 Tour outer lamp centres, projected into the 1280x720 output.
        // This measures camera motion without an expensive framebuffer read.
        const mat4 mvp=vp*body;
        const vec4 l=mvp*vec4(-.60f,.853f,-2.195f,1),r=mvp*vec4(.60f,.853f,-2.195f,1);
        if (l.w>.1f && r.w>.1f)
            trace::current.tailX=int(640000.f*(1.f+.5f*(l.x/l.w+r.x/r.w))+.5f);
    }
    const GLuint coverage=timing.variant==3?(height==540?lowAA.fbo:height==720?highAA.fbo:0):0;
    glBindFramebuffer(GL_FRAMEBUFFER,coverage?coverage:framebuffer);glViewport(0,0,width,height);
    if(studio){glClearColor(.075f,.085f,.102f,1);glClear(GL_COLOR_BUFFER_BIT|GL_DEPTH_BUFFER_BIT);}
    else glClear(GL_DEPTH_BUFFER_BIT);
    glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,skies);
    glActiveTexture(GL_TEXTURE1);glBindTexture(GL_TEXTURE_2D_ARRAY,surfaces);
    glActiveTexture(GL_TEXTURE2);glBindTexture(GL_TEXTURE_2D,shadow);
    if(lit){
        glActiveTexture(GL_TEXTURE3);glBindTexture(GL_TEXTURE_2D,weather.air);
        glActiveTexture(GL_TEXTURE4);glBindTexture(GL_TEXTURE_2D,weather.front);
        glActiveTexture(GL_TEXTURE5);glBindTexture(GL_TEXTURE_2D,weather.lamps);
        glActiveTexture(GL_TEXTURE0);
    }
    auto conditions=[&](GLuint program){
        if(!lit)return;
        // Convert the linear light table to this renderer's film curve.
        const float exposure=1.f+.34f*w[11]+4.75f*w[7]*w[7];
        const vec3 beam=make_vec3(w+8)*(.365f*exposure);
        const vec3 dome=make_vec3(w+12)*vec3(2.38f,2.1f,1.7f)*exposure;
        glUniform4fv(glGetUniformLocation(program,"weather[0]"),8,w);
        glUniform4fv(glGetUniformLocation(program,"layoutUV"),1,value_ptr(weather.layout));
        glUniform4fv(glGetUniformLocation(program,"ballast"),1,value_ptr(weather.tone));
        set(program,"directLight",beam);set(program,"skyLight",dome);
        set(program,"driverPos",car);set(program,"travel",vec2(f.x,f.z));
        set(program,"exposure",exposure);
        set(program,"horizon",dome*.52f+beam*.14f);
    };
    stage(timing.setupUs);
    auto drawSky=[&]() {
        glBindVertexArray(vao);
        glUseProgram(skyPass);conditions(skyPass);
        set(skyPass,"eye",eye);set(skyPass,"sun",sun);set(skyPass,"invVP",inverse(vp));
        glDrawArrays(GL_TRIANGLES,0,3);
        stage(timing.skyUs);
    };
    if (!candidate&&!studio) {glDisable(GL_DEPTH_TEST);drawSky();}
    glEnable(GL_DEPTH_TEST);
    glBindVertexArray(geom);
    auto use=[&](GLuint program) {
        glUseProgram(program);
        set(program,"VP",vp);set(program,"eye",eye);set(program,"sun",sun);
        conditions(program);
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
        if (program==groundPass || program==staffPass) {
            set(program,"forward",vec2(f.x,f.z));
            vec4 footprints[grid::maxCars];
            for (int i=1;i<entries;++i) {
                const float *q=p+grid::stride*i;
                footprints[i-1]=vec4(q[0],q[2],sinf(q[3]),cosf(q[3]));
            }
            glUniform1i(glGetUniformLocation(program,"rivals"),entries-1);
            if (entries>1) glUniform4fv(glGetUniformLocation(program,"footprint[0]"),entries-1,value_ptr(footprints[0]));
            set(program,"pixelX",pixelX);set(program,"pixelY",pixelY);
            if(program==staffPass)glUniform1f(glGetUniformLocation(program,"staffMagnify"),projection[1][1]);
        }
        activeGround=program;
    };
    vec4 planes[6];
    for(int i=0;i<6;++i) {
        vec4 plane=tp[3]+(i%2?1.f:-1.f)*tp[i/2];
        planes[i]=plane/length(vec3(plane));
    }
    batches=triangles=0;
    if(studio){
        use(studioProgram);set(studioProgram,"studioIndex",studioIndex);set(studioProgram,"studioDark",harbour::showcase&&harbour::night?1.f:0.f);set(studioProgram,"carSize",vec2(vf.bodyWidth,vf.length));
        set(studioProgram,"carBias",models[int(p[grid::model])].bumperBias);
        if(studioIndex==1){glActiveTexture(GL_TEXTURE8);glBindTexture(GL_TEXTURE_2D,marina);set(studioProgram,"marinaMap",8);glActiveTexture(GL_TEXTURE0);}
        for(const auto &m:studioMeshes[studioIndex])draw(m);
    } else for(const auto &m:meshes) {
        // Extend the authored Tokyo skyline, not the costly nearby detail.
        // Garage staff retain the desktop apparent-height fade in their own pass.
        const bool staff=m.group==13,opaque=m.group==10||m.group==14;
        const float range=m.group==14?4110.f:staff?325.f:(venue==10&&opaque?750.f:325.f);
        if (m.group<10 || distance(m.center,eye)>range+m.radius) continue;
        const bool wire=filtered && m.group==12;
        if (wire && distance(m.center,eye)>52.f+m.radius) continue;
        auto &list=staff ? staffDraws : wire ? wireDraws : opaque ? solidDraws : trackDraws;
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
            ground(staff?staffPass:opaque?groundPass:foliagePass);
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
    if (candidate&&!studio) {
        // The pack stores opaque geometry first. Keep that order while
        // removing fragment discard from the opaque shader for early Z.
        if (!solidDraws.counts.empty()) {ground(groundPass);solidDraws.submit();}
        if (!trackDraws.counts.empty()) {ground(foliagePass);trackDraws.submit();}
        if (!staffDraws.counts.empty()) {ground(staffPass);staffDraws.submit();}
    }
    stage(timing.trackUs);
    mat4 plateBodies[grid::maxCars];int plateModels[grid::maxCars]{};bool plateVisible[grid::maxCars]{};
    if (entries>1 || !mode || camera!=2) {
        use(carPass);
        set(carPass,"showroom",studio?1.f:0.f);set(carPass,"studioIndex",studioIndex);set(carPass,"studioDark",harbour::showcase&&harbour::night?1.f:0.f);
        for (int id=(mode && camera==2)?1:0;id<entries;++id) {
            const float *q=p+id*grid::stride;
            const auto &shape=visual[id];
            const vec3 pos=studio?car:vec3(q[0],q[1],q[2]);
            if (id) {
                bool hidden=distance(pos,eye)>325.f;
                for (const auto &plane:planes) if (dot(plane,vec4(pos,1)) < -4.f) hidden=true;
                if (hidden) continue;
            }
            const vec3 dir=studio?vec3(0,0,1):vec3(sinf(q[3]),0,cosf(q[3])),side(dir.z,0,-dir.x);
            auto base=id?chassis(q,pos,dir,side):body;
            if(!studio){base[3].y+=shape.drop;base=rotate(base,-shape.rake,vec3(1,0,0));}
            glUniform4fv(glGetUniformLocation(carPass,"fender"),1,value_ptr(shape.fender));
            glUniform4fv(glGetUniformLocation(carPass,"tub"),1,value_ptr(shape.tub));
            const int assetIndex=models[int(q[grid::model])].asset+(id?1:0);
            const auto &asset=cars[assetIndex];
            const auto &tag=cars[assetIndex&~1];
            const bool customPlate=plateActive[id]&&!tag.plate.empty();
            if(customPlate){plateBodies[id]=base;plateModels[id]=assetIndex&~1;plateVisible[id]=true;}
            set(carPass,"car",pos);vinyl::use(carPass,id==0);
            set(carPass,"paint",id?liveries[id]:hasCustomPaint?playerCustomPaint:paints[paintIndex]);
            set(carPass,"braking",studio?0.f:q[10]);
            auto wheel=[&](int i,bool rotating,bool forged) {
                const vec3 pivot=asset.info.wheel[i];int axle=i/2;float sideSign=i%2?1.f:-1.f;
                vec3 origin=pos+side*(sideSign*shape.track[axle]*.5f)+dir*pivot.z;
                origin.y=studio?shape.radius[axle]:q[22+i];
                auto transform=rotate(translate(mat4(1),origin),studio?0.f:q[3]+q[18+i],up);
                transform=rotate(transform,sideSign*shape.camber[axle],vec3(0,0,1));
                if(rotating&&!studio)transform=rotate(transform,q[14+i],vec3(1,0,0));
                if(forged)return scale(transform,vec3(sideSign*shape.rimWidth[axle],shape.radius[axle]/.334f,shape.radius[axle]/.334f));
                return translate(scale(transform,vec3(shape.width[axle],1,1)),-pivot);
            };
            for (const Mesh &m:asset.parts) {
                if(m.group>0&&m.group<9){if(shape.rims)continue;int i=(m.group-1)%4;
                    set(carPass,"meshGroup",m.group);set(carPass,"coach",0);set(carPass,"model",wheel(i,m.group<=4,false));draw(m);continue;}
                if(!bodyVisible(m.group,shape,customPlate))continue;
                set(carPass,"meshGroup",0);set(carPass,"coach",1);set(carPass,"model",base);draw(m);
            }
            if(shape.splitter||shape.skirts||shape.diffuser)for(const auto &m:cars[assetIndex&~1].lower)if(bodyVisible(m.group,shape)){
                set(carPass,"meshGroup",0);set(carPass,"coach",1);set(carPass,"model",base);draw(m);
            }
            if(shape.rims){
                for(int i=0;i<4;++i){
                    set(carPass,"meshGroup",i+1);set(carPass,"coach",0);set(carPass,"model",wheel(i,true,true));
                    for(const auto&m:forgedMeshes[0])draw(m);
                    for(const auto&m:forgedMeshes[2+2*(shape.rims-1)+(id?1:0)])draw(m);
                    set(carPass,"meshGroup",i+5);set(carPass,"model",wheel(i,false,true));
                    for(const auto&m:forgedMeshes[1])draw(m);
                }
            }
        }
    }
    bool tags=false;for(int i=0;i<entries;++i)tags|=plateVisible[i];
    if(tags){
        use(plateProgram);set(plateProgram,"stamp",0);set(plateProgram,"showroom",studio?1.f:0.f);
        for(int i=0;i<entries;++i)if(plateVisible[i]){
            glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,plateTexture[i]);set(plateProgram,"model",plateBodies[i]);
            for(const auto&m:cars[plateModels[i]].plate)draw(m);
        }
        glBindTexture(GL_TEXTURE_2D,skies);
    }
    stage(timing.carUs);
    if (candidate&&!studio) {
        // The fullscreen vertex shader emits z=w. Only the untouched far
        // plane should receive the sky, including holes in alpha-tested fences.
        glDepthFunc(GL_EQUAL);
        glDepthMask(GL_FALSE);
        drawSky();
        glDepthMask(GL_TRUE);
        glDepthFunc(GL_LESS);
    }
    if (!studio&&filtered && !wireDraws.counts.empty()) {
        glBindVertexArray(geom);
        use(wirePass);
        glDepthMask(GL_FALSE);
        glEnable(GL_BLEND);
        glBlendFunc(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA);
        wireDraws.submit();
        glDisable(GL_BLEND);
        glDepthMask(GL_TRUE);
    }
    if(mode && p[grid::guide]>.01f){
        if(!academy.guideProgram)academy.guideProgram=program(
            "layout(location=0) in vec3 pos;layout(location=1) in vec3 normal;uniform mat4 VP,model;out float edge;void main(){edge=abs(normalize(mat3(model)*normal).y);gl_Position=VP*model*vec4(pos,1.);}",
            "in float edge;uniform float alpha;out vec4 colour;void main(){colour=vec4(.28+.46*edge,.68+.21*edge,1.,alpha*(.27+.24*edge));}");
        if(academy.guideProgram){
            glUseProgram(academy.guideProgram);glBindVertexArray(geom);
            set(academy.guideProgram,"VP",vp);set(academy.guideProgram,"alpha",p[grid::guide]);
            auto q=p+grid::guide+1;vec3 pos=make_vec3(q),dir(sinf(q[3]),0,cosf(q[3])),side(dir.z,0,-dir.x);
            const auto &asset=cars[models[int(q[grid::model])].asset+1];
            glDepthMask(GL_FALSE);glEnable(GL_BLEND);glBlendFunc(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA);
            const auto base=chassis(q,pos,dir,side);
            for(const auto &m:asset.parts){
                mat4 transform=base;
                if(m.group>=bodyBase&&!bodyVisible(m.group,visual[0]))continue;
                if(m.group>0&&m.group<9){int i=(m.group-1)%4;vec3 pivot=asset.info.wheel[i];
                    auto at=pos+side*pivot.x+dir*pivot.z;at.y=q[22+i];
                    transform=rotate(translate(mat4(1),at),q[3]+q[18+i],up);
                    if(m.group<=4)transform=rotate(transform,q[14+i],vec3(1,0,0));
                    transform=translate(transform,-pivot);
                }
                set(academy.guideProgram,"model",transform);draw(m);
            }
            glDisable(GL_BLEND);glDepthMask(GL_TRUE);
        }
    }
    if(mode && academy.view==2 && academy.vertices){
        glUseProgram(academy.program);set(academy.program,"VP",vp);
        glEnable(GL_DEPTH_TEST);glDepthMask(GL_FALSE);glEnable(GL_BLEND);glBlendFunc(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA);
        glBindVertexArray(academy.vao);glDrawArrays(GL_TRIANGLES,0,academy.vertices);
        glDisable(GL_BLEND);glDepthMask(GL_TRUE);
    }
    if(lit && w[25]>.015f && w[30]>.01f){
        const GLuint rain=weather.rain;
        glBindVertexArray(vao);glUseProgram(rain);
        set(rain,"VP",vp);set(rain,"eye",eye);set(rain,"clockSec",p[30]);
        set(rain,"drift",vec3(1.9f,0,-.95f));set(rain,"screen",vec2(width,height));
        set(rain,"intensity",w[25]*w[30]);
        int drops=int((2600.f+1700.f*w[27])*w[25]);
        glEnable(GL_BLEND);glBlendFunc(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA);
        glDepthMask(GL_FALSE);
        glDrawArrays(GL_TRIANGLES,0,drops*6);++batches;triangles+=drops*2;
        glDepthMask(GL_TRUE);glDisable(GL_BLEND);
    }
    glDisable(GL_DEPTH_TEST);
    if (coverage) {
        glBindFramebuffer(GL_DRAW_FRAMEBUFFER,framebuffer);
        glBlitFramebuffer(0,0,width,height,0,0,width,height,GL_COLOR_BUFFER_BIT,GL_NEAREST);
    }
    glBindFramebuffer(GL_FRAMEBUFFER,output);glViewport(0,0,screen.width,screen.height);
    glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,scene);
    glBindVertexArray(vao);glUseProgram(resolveProgram);
    set(resolveProgram,"pixel",vec2(1.f/width,1.f/height));
    set(resolveProgram,"fade",mode?0.f:1.f);
    int filterMode=coverage?4:(filtered?(height==540?3:1):0);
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
    if(archivePanel.open&&!bench.done)harbour::archiveUI();
    else if(harbour::settings&&!bench.done)harbour::settingsUI();
    else if(harbour::showcase&&!bench.done)harbour::showcaseUI();
    else hud::layout(p,mode,paused,profile,camera);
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
            trace::current.variant=filter && highSupported()?3:2;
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

#include "harbour.h"
#include "atlas.h"
bool initialize(const unsigned char *font,int size,const char *dial,int length) {
    glGetIntegerv(GL_FRAMEBUFFER_BINDING,&output);
    glGenVertexArrays(1,&vao);
    hudProgram=program(shader::ui,shader::uiFrag+std::string(dial,length)+shader::uiMain);
    if (!hudProgram) return fail("HUD shader initialization failed");
    hud::init();
    if(!hud::fontBank(font,size))return fail("Invalid SimGT MenuGlyphs");
    if (!scenes::start())return fail("Dev build requires the original SimGT NX 0.6.0 on SD. Use the full Drive NRO instead.");
    if (!load()) return false;
    hud::loading(.88f,"正在准备着色器");
    std::string common=shader::common;
    skyProgram=program(shader::screen,common+shader::sky);
    const std::string trackVertex=std::string("#define STATIC_TRACK\n")+shader::geometry;
    worldProgram=program(trackVertex.c_str(),common+shader::varyings+shader::cutout);
    solidProgram=program(trackVertex.c_str(),common+shader::varyings+shader::ground);
    wireProgram=program(trackVertex.c_str(),common+shader::varyings+shader::wire);
    staffProgram=program(trackVertex.c_str(),std::string("#define NX_STAFF\n")+common+shader::varyings+shader::ground);
    studioProgram=program(trackVertex.c_str(),common+shader::varyings+shader::studio);
    plateProgram=program(shader::geometry,common+shader::varyings+shader::registration);
    const std::string coach=std::string("#define NX_COACH_PANEL\n")+shader::geometry;
    carProgram=program(coach.c_str(),common+shader::varyings+shader::body);
    resolveProgram=program(shader::screen,shader::resolve);
    depthProgram=program(shader::depth,shader::depthFrag);
    if (!(skyProgram && worldProgram && solidProgram && wireProgram && staffProgram && carProgram && studioProgram && plateProgram && resolveProgram && depthProgram)) return fail("Shader initialization failed");
    hud::loading(.94f,"正在准备光照");
    if (!renderTarget() || !prepareTarget(high,720)) return fail("Display target failed");
    prepareMultisample(lowAA,540);
    prepareMultisample(highAA,720);
    if (!lightMap()) return false;
    hud::loading(.98f,"正在准备参赛车辆");
    glFinish(); // One-time upload barrier, never on the driving path.
    return true;
}
bool opened=false;
bool saveOnExit=false;
}

extern "C" int drive_words(int group,int count,const char* captions){
    auto copy=[&](auto& table){
        if(!captions || count!=int(std::size(table)))return 0;
        memcpy(table,captions,sizeof table);
        return 1;
    };
    switch(group){
        case 0:return copy(skiesMenu);
        case 1:return copy(hoursMenu);
        case 2:return copy(difficulties);
        case 3:return copy(assistLevels);
        case 4:return copy(slowing);
        case 5:return copy(radioNames);
        case 6:return copy(invalidNames);
        case 7:return copy(predictionLabels);
        case 8:return copy(kinds);
        case 9:return copy(shiftNames);
        case 10:return copy(startNames);
        default:return 0;
    }
}

extern "C" int drive_venue(int id,int count,const VenueInfo *info,int metres){
    if(count!=circuitCount || id<0 || id>=count || !info || metres<=0 ||
       !info->title[0] || info->title[43] || info->code[2] || info->nation[3])return 0;
    circuits[id]={*info,metres};
    return 1;
}

extern "C" int drive_open(const unsigned char *font,int size,const char *dial,int length){
    if (!startDisplay()) {shutdownDisplay();reportFailure("EGL initialization failed. Use application mode.");return 0;}
    if (!initialize(font,size,dial,length)) {
        scenes::stop();
        shutdownDisplay();
        if (failure[0]) reportFailure(failure);
        return 0;
    }
    opened=true;
    bench.requested=live::openSession();
#ifdef __SWITCH__
    harbour::enabled=bench.requested==0||bench.requested==live::Home;
#else
    harbour::enabled=bench.requested==live::Home||(bench.requested==0&&getenv("NX_HOME_TEST"));
#endif
    harbour::active=harbour::enabled;
    if (bench.requested==live::Stills || bench.requested==live::Quality)
        live::coverage(lowAA.samples,highAA.samples);
    return bench.requested==live::Home ? 14 : bench.requested==live::Paintwork ? 13 : bench.requested==live::Showroom ? 12 : bench.requested==live::M5 ? 11 : bench.requested==live::RoadGrain ? 10 : bench.requested==live::Mastery ? 9 : bench.requested==live::Guides ? 8 : bench.requested==live::School ? 7 : bench.requested==live::Interface ? 6 : bench.requested==live::Career ? 5 : bench.requested==live::Cup ? 4 : bench.requested==live::Fleet ? 3 : bench.requested ? 2 : 1;
}

extern "C" void drive_probe_result(int success) {
    ledger={};
    live::inventory(success!=0);
}

extern "C" void drive_paint_menu(int open,int page,int row,int count,int flags,const char* captions,const int* colors){
    if(!open){paintPanel.open=0;return;}
    if(!captions||!colors||count<1||count>8||row<0||row>=count)return;
    memcpy(paintPanel.lines,captions,sizeof paintPanel.lines);memcpy(paintPanel.colors,colors,sizeof paintPanel.colors);
    // Original fallback font, only on a changed menu caption, never in render().
    for(const auto &line:paintPanel.lines)hud::nameGlyphs(line);
    paintPanel.open=1;paintPanel.page=page;paintPanel.row=row;paintPanel.count=count;paintPanel.flags=flags;
}
extern "C" int drive_plate_aspects(int model,float *aspects){
    if(model<0||model>=modelCount||!aspects)return 0;const auto &q=cars[models[model].asset].plateAspect;
    aspects[0]=q.x;aspects[1]=q.y;return 1;
}
extern "C" int drive_plate_texture(int slot,int h,const unsigned char* rgba){
    if(slot<0||slot>=grid::maxCars)return 0;
    if(!h){plateActive[slot]=false;return 1;}
    if((h!=192&&h!=384)||!rgba)return 0;
    glActiveTexture(GL_TEXTURE0);if(plateTexture[slot])glDeleteTextures(1,&plateTexture[slot]);plateTexture[slot]=0;surface(plateTexture[slot],640,h,rgba);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
    // surface() creates a texture, so existing tags are released on change.
    plateActive[slot]=glGetError()==GL_NO_ERROR;return plateActive[slot];
}
extern "C" int drive_atlas(const unsigned char*w,int wn,const unsigned char*c,int cn,const unsigned char*e,int en,const unsigned char*a,int an){return chart::load(w,wn,c,cn,e,en,a,an);}
extern "C" int drive_home_wanted(){return harbour::enabled;}
extern "C" int drive_harbour(const unsigned char* photo,int n,const unsigned char* depth,int d,const unsigned char* icons,int a,const unsigned char* motion,int m){
    if(!harbour::enabled)return 0;
    if(!harbour::load(photo,n,depth,d,icons,a,motion,m)){harbour::release();return 0;}
    // Original Chinese and English navigation captions, prepared once.
    for(auto title:harbour::titles)hud::nameGlyphs(title);
    return 1;
}
extern "C" void drive_archive(int open,int row,const char* captions){
    if(!open){archivePanel.open=0;return;}
    if(!captions||row<0||row>2)return;
    archivePanel.open=1;archivePanel.row=row;memcpy(archivePanel.lines,captions,sizeof archivePanel.lines);
    for(const auto &line:archivePanel.lines)hud::nameGlyphs(line);
}
extern "C" int drive_visual(int slot,int model,const int *options,const float *fit){
    if(slot<0||slot>=grid::maxCars||model<0||model>=modelCount||!options||!fit)return 0;
    auto &v=visual[slot];if(options[0]<0||options[0]>14||options[1]<0||options[1]>2)return 0;
    v.model=model;v.rims=options[0];v.wing=options[1];v.splitter=options[2];v.skirts=options[3];v.diffuser=options[4];v.roof=options[5];v.team69=options[6];
    v.drop=fit[0];v.rake=fit[1];for(int i=0;i<2;i++){v.track[i]=fit[2+i];v.width[i]=fit[4+i];v.rimWidth[i]=fit[6+i];v.radius[i]=fit[8+i];v.camber[i]=fit[10+i];}
    v.bodyWidth=fit[12];v.length=fit[13];
    v.fender=vec4(fit[14],fit[15],fit[16],fit[17]);v.tub=vec4(fit[8],fit[9],fit[18],fit[19]);return 1;
}
extern "C" int drive_paint_text(int kind,char* value,int cap){
    if(!value||cap<32||cap>512||kind<0||kind>1)return -1;
    if(bench.active()&&bench.test==live::Paintwork){const char* sample=kind?"NX EDIT":"336699";memcpy(value,sample,strlen(sample)+1);return int(strlen(sample));}
#ifdef __SWITCH__
    SwkbdConfig keyboard{};if(R_FAILED(swkbdCreate(&keyboard,0)))return -1;
    swkbdConfigMakePresetDefault(&keyboard);swkbdConfigSetType(&keyboard,SwkbdType_QWERTY);
    swkbdConfigSetGuideText(&keyboard,kind?"贴花文字":"颜色代码");swkbdConfigSetStringLenMax(&keyboard,kind?18:7);
    swkbdConfigSetInitialText(&keyboard,value);
    char fresh[512]{};Result r=swkbdShow(&keyboard,fresh,sizeof fresh);swkbdClose(&keyboard);
    if(R_FAILED(r)||strlen(fresh)>=size_t(cap))return -1;
    memcpy(value,fresh,strlen(fresh)+1);last=0;
#else
    if(!getenv("NX_PAINT_TEST"))return -1;
    const char* text=getenv(kind?"NX_MARK_TEXT":"NX_PAINT_HEX");
    if(!text||strlen(text)>=size_t(cap))return -1;memcpy(value,text,strlen(text)+1);
#endif
    return int(strlen(value));
}
extern "C" void drive_finish(int accent,int alloy,int caliper,int finish,int stripe,int number,int flake,int clear,int rim){
    vinyl::style(accent,alloy,caliper,finish,stripe,number,flake,clear,rim);
}
extern "C" int drive_vinyl_init(const unsigned char* data,int length){return vinyl::init(data,length);}
extern "C" int drive_vinyl(const float* p,int count,float w,float h,float len,float bias,int bonnet,int canopy){
    return vinyl::bake(p,count,w,h,len,bias,bonnet,canopy);
}
extern "C" void drive_player_paint(int encoded){
    hasCustomPaint=encoded>0&&encoded<=0x1000000;
    if(hasCustomPaint){int rgb=encoded-1;playerCustomPaint=pow(vec3((rgb>>16)&255,(rgb>>8)&255,rgb&255)/255.f,vec3(2.2f));}
}
extern "C" void drive_tuner(int open,int row,int n,int flags,const char* captions){
    if(!open){tunerPanel.open=0;choosing=flags==1;if(choosing)browseRefresh(selectedCar);return;}
    if(!captions||n<1||n>8||row<0||row>=n)return;
    memcpy(tunerPanel.lines,captions,sizeof tunerPanel.lines);
    tunerPanel.open=1;tunerPanel.row=row;tunerPanel.count=n;tunerPanel.flags=flags;
}
extern "C" int drive_shelf(int group,int index,int n,const char* labels,const int* membership){
    if(group<0||group>1||index!=int(shelves[group].size())||index>48||n!=modelCount||!labels||!membership)return 0;
    StockShelf shelf;
    memcpy(shelf.labels,labels,sizeof shelf.labels);
    for(int i=0;i<n;i++){if(membership[i]<0||membership[i]>3||membership[i]==2)return 0;shelf.membership[i]=membership[i];}
    shelves[group].push_back(shelf);return 1;
}
extern "C" void drive_catalogue_state(int* state){
    if(!state)return;const int id=browseModel();
    state[0]=choosing;state[1]=browse.view;state[2]=browse.group;state[3]=browse.shelf;
    state[4]=int(browse.rows.size());state[5]=id;state[6]=stockModel(id);state[7]=buying;
}
extern "C" void drive_balance(int64_t credits,int wins,int starts,float best,int award,int status) {
    ledger={credits,wins,starts,award,status,best,true};
}

// Model IDs belong to the simulation, independent of asset order and
// alphabetical presentation. Both LODs must be present for every model.
extern "C" int drive_car(int id,int count,const char *text,int year,int limit,int pp,int direct,int initial,float bumperBias,int hp,int mass) {
    if (count*2!=packedCount || id!=modelCount || id<0 || id>=count ||
        initial<0 || initial>=count || !text) return fail("Bad model catalogue");
    Listing &m=models[id];
    memcpy(&m.names,text,sizeof m.names);
    m.asset=-1;
    for (int j=0;j<packedCount;j+=2) {
        if (!strcmp(m.names.key,cars[j].info.key)) {
            if (m.asset!=-1) return fail("Duplicate asset");
            m.asset=j;
        }
    }
    if (m.asset<0) return fail("Missing car model");
    for (int k=0;k<id;k++) if (models[k].asset==m.asset) return fail("Duplicate model ID");
    m.year=year;m.limit=limit;m.pp=pp;m.direct=direct!=0;m.bumperBias=bumperBias;m.hp=hp;m.mass=mass;
    order[modelCount++]=id;
    if (modelCount==count) {
        std::sort(order,order+modelCount,[](int a,int b){
            const auto &x=models[a].names,&y=models[b].names;
            int cmp=strcmp(x.make,y.make);
            return cmp ? cmp<0 : strcmp(x.label,y.label)<0;
        });
        selectedCar=defaultCar=initial;
    }
    return 1;
}

extern "C" void drive_offer(int id,int price,int copies) {
    if (id<0 || id>=modelCount) return;
    models[id].price=price;models[id].copies=copies;
}
extern "C" void drive_pick(int id,int vin,int hue,int freeSlots) {
    if (id<0 || id>=modelCount || hue<0 || hue>=4) return;
    selectedCar=id;serial=vin;paintIndex=hue;remainingSlots=freeSlots;
    buying=false;
}

extern "C" int drive_compound(int row,int id,int count,const char *code) {
    if(!code || count>maxTyres || row<0 || row>=count || id<0 || id>=count)return 0;
    fit.count=count;fit.order[row]=id;
    snprintf(fit.names[id],sizeof fit.names[id],"%s",code);
    snprintf(fit.titles[id],sizeof fit.titles[id],"%s",code+8);
    return 1;
}
// Read the same SGN2..5 fixed irradiance field as NightRig.Prepare.
// Only one unpacked light texture is resident. Direct specular banks are omitted.
extern "C" int drive_night(int course,const unsigned char *data,int length){
    struct Header{uint32_t magic;int32_t n,k,count;float x,z,scale;} h;
    if(!data || length<int(sizeof h) || course<0 || course>=circuitCount)return 0;
    memcpy(&h,data,sizeof h);
    int fmt=int(h.magic>>24)-'0';
    if((h.magic&0xffffff)!=0x4e4753 || fmt<2 || fmt>5 || h.count<1 || h.count>384 ||
        h.n<1 || h.n>2048 || h.k<1 || h.k>512 || !(h.scale>0))return 0;
    int offset=sizeof h+16*h.count*(fmt==4?3:2);
    if(offset+4>length)return 0;
    int32_t bays=0;memcpy(&bays,data+offset,4);
    if(bays<0 || bays>=48)return 0;
    offset+=4+32*bays+4*h.k*h.k;
    if(offset>=length)return 0;
    vector<unsigned char> flux(size_t(h.n)*h.n*(fmt==2?2:4));
    z_stream z{};
    z.next_in=const_cast<unsigned char*>(data+offset);z.avail_in=length-offset;
    z.next_out=flux.data();z.avail_out=flux.size();
    if(inflateInit2(&z,-MAX_WBITS)!=Z_OK)return 0;
    bool decoded=inflate(&z,Z_FINISH)==Z_STREAM_END && !z.avail_out;
    inflateEnd(&z);
    if(!decoded)return 0;
    if(!weather.lamps)glGenTextures(1,&weather.lamps);
    glActiveTexture(GL_TEXTURE5);glBindTexture(GL_TEXTURE_2D,weather.lamps);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
    glTexImage2D(GL_TEXTURE_2D,0,fmt==2?GL_RG8:GL_RGBA8,h.n,h.n,0,fmt==2?GL_RG:GL_RGBA,GL_UNSIGNED_BYTE,flux.data());
    glActiveTexture(GL_TEXTURE0);
    weather.layout=vec4(h.x,h.z,h.scale,fmt==3 || fmt==4?1.f:0.f);
    const char *code=circuits[course].info.code;
    auto is=[&](const char *test){return strcmp(code,test)==0;};
    weather.tone=is("TK")?vec4(.856,.959,1.041,1.):is("YM")?vec4(.928,.969,1.026,.789):
        is("DY")?vec4(.981,.958,.891,.813):is("FJ")||is("SZ")?vec4(.84,.939,1.092,.693):
        is("NG")||is("NN")||is("NE")?vec4(.942,.964,1.01,.748):vec4(.976,.927,.881,.69);
    return glGetError()==GL_NO_ERROR;
}

extern "C" int drive_sky(int n,int m,int k,const unsigned char *air,const unsigned char *front){
    return loadWeather(n,m,k,air,front)?1:0;
}
extern "C" void drive_forecast(const int *tyres,int count){
    if(count==7)std::copy(tyres,tyres+7,starter);
}
extern "C" void drive_rating(int id,int slot,int points,int redline,int mask,int compound,int capacity,int electric,const char* display) {
    if(id!=selectedCar || id<0 || id>=modelCount)return;
    if(id!=fit.car || serial!=fit.vin || slot!=activeSlot || fit.mask!=mask || fit.compound!=compound){
        options.energy=options.tyre=-1;
    }
    fit.car=id;fit.vin=serial;fit.mask=mask;fit.compound=compound;
    fit.capacity=capacity;fit.ev=electric!=0;
    memcpy(market,display,sizeof market);
    activeSlot=slot;activePP=points;activeLimit=redline;
}
extern "C" void drive_sheet(const char *labels,int count,int row,int active,int flags) {
    if(!labels || count<1 || count>11){sheet={};return;}
    memcpy(sheet.labels,labels,(10+count*2)*48);
    sheet.count=count;sheet.row=row;sheet.active=active;sheet.flags=flags;
}

extern "C" void drive_cups(int view,int cursor,int round,int flags,const char *lines){
    if(!lines || view<1 || view>4){cups={};return;}
    memcpy(cups.lines,lines,sizeof cups.lines);
    cups.view=view;cups.cursor=cursor;cups.round=round;cups.flags=flags;
}
static bool selectCircuit(int id){
    if(id<0 || id>=circuitCount)return false;
    if(id==venue)return true;
    const int64_t startLoad=drive_ns();
    if(!readTrack(id,false) || !lightMap())return false;
    glFinish();
    loadUs=(drive_ns()-startLoad)/1000;
    hud::loading(1,"准备完成");
    return true;
}
extern "C" int drive_identity_text(const char* name){
    return hud::nameGlyphs(name);
}
extern "C" int drive_identity_font(const unsigned char* bytes,int length){
    return hud::loadNameFont(bytes,length);
}
extern "C" int drive_identity_gear(const unsigned char* bytes,int length){
    return driverStudio::upload(bytes,length);
}
extern "C" int drive_identity_numbers(const unsigned char* bytes,int length){
    return driverStudio::uploadNumbers(bytes,length);
}
extern "C" void drive_identity_number(int number){driverStudio::number=clamp(number,0,99);}
extern "C" void drive_identity(int page,int row,int n,const char* labels,const int* colors){
    if(page<=0){driverIdentity.page=0;return;}
    if(page>2 || n<1 || n>7 || row<0 || row>=n || !labels || !colors)return;
    memcpy(driverIdentity.text,labels,sizeof driverIdentity.text);memcpy(driverIdentity.colors,colors,sizeof driverIdentity.colors);
    driverIdentity.page=page;driverIdentity.row=row;driverIdentity.n=n;
}
extern "C" void drive_identity_name(const char* name){snprintf(driverIdentity.driver,sizeof driverIdentity.driver,"%s",name?name:"");}
extern "C" void drive_m5_result(int ok,int car,int slot,int balance,int layers,int driver){
    if(bench.test!=live::M5||!bench.active())return;
    m5Verified=ok!=0;live::m5Report(ok,car,slot,balance,layers,driver);
}
extern "C" int drive_card_text(int field,char* value,int cap){
    if(!value||cap<16||cap>512)return -1;
    if(bench.active()&&bench.test==live::Paintwork&&field==1){const char* sample="B123GT";memcpy(value,sample,strlen(sample)+1);return int(strlen(sample));}
    if(bench.active()&&bench.test==live::M5&&field==0){
        // A deterministic applet-return fixture exercises the same name
        // filter and original font on real hardware, without opening the
        // system keyboard during an unattended batch.
        const char* sample="蘇蘭测试";memcpy(value,sample,strlen(sample)+1);return int(strlen(sample));
    }
#ifdef __SWITCH__
    SwkbdConfig keyboard{};if(R_FAILED(swkbdCreate(&keyboard,0)))return -1;
    swkbdConfigMakePresetDefault(&keyboard);swkbdConfigSetType(&keyboard,field?SwkbdType_QWERTY:SwkbdType_Normal);
    swkbdConfigSetGuideText(&keyboard,field?"车牌号码":"车手名");
    swkbdConfigSetStringLenMax(&keyboard,field?8:12);
    swkbdConfigSetInitialText(&keyboard,value);
    char fresh[512]{};Result r=swkbdShow(&keyboard,fresh,sizeof fresh);swkbdClose(&keyboard);
    if(R_FAILED(r)||!*fresh || strlen(fresh)>=size_t(cap))return -1;
    memcpy(value,fresh,strlen(fresh)+1);last=0;
#else
    if(!getenv("NX_IDENTITY_TEST"))return -1;
    const char* text=getenv(field?"NX_PLATE_INPUT":"NX_NAME_INPUT");
    if(!text||strlen(text)>=size_t(cap))return -1;
    memcpy(value,text,strlen(text)+1);
#endif
    return int(strlen(value));
}
extern "C" void drive_school(int view,int row,int flags,const char* lines){
    if(lines && view>0 && view<=5){memcpy(academy.lines,lines,sizeof academy.lines);}
    if(!academy.view && view==1){academy.homeCourse=venue;academy.homeChoice=eventChoice;}
    if(!view){planning=true;draft.driverPage=false;}
    academy.row=row;academy.flags=flags;academy.view=view;
}
extern "C" int drive_school_scene(int course,int redline,int watch){
    bool leaving=course<0;
    if(!selectCircuit(leaving?academy.homeCourse:course))return 0;
    mode=leaving?0:watch?2:1;
    paused=inCup=inCareer=directing=false;raceState=0;
    if(!leaving){paintIndex=0;activeLimit=redline;}
    academy.ready=!leaving;academy.vertices=0;
    if(leaving)eventChoice=academy.homeChoice;
    camera=0;frameDt=0;last=0;stats={};
    return venue+1;
}
extern "C" int drive_school_free(int course,int redline,int paint){
    int ok=drive_school_scene(course,redline,0);
    if(ok){academy.ready=false;paintIndex=paint;eventChoice=4;}
    return ok;
}
extern "C" void drive_radio_text(const char* s){snprintf(currentRadio,sizeof currentRadio,"%s",s?s:"");}
extern "C" void drive_school_scale(const float* g,int n){
    if(!g||n<=0)academy.stations.clear();else academy.stations.assign(g,g+n);
}
extern "C" void drive_school_marks(const float* v,int n){
    academy.vertices=0;
    if(!v||n<=0)return;
    if(!academy.program){
        academy.program=program("layout(location=0) in vec4 mark; uniform mat4 VP; flat out int idx; void main(){idx=int(mark.w);gl_Position=VP*vec4(mark.xyz,1.);}",
            "flat in int idx;out vec4 colour;void main(){const vec4 t[6]=vec4[6](vec4(.29,.91,1.,.96),vec4(.35,1.,.71,.94),vec4(1.,.32,.12,.93),vec4(.08,.95,.58,.19),vec4(1.,1.,1.,.89),vec4(.04,.09,.15,.74));colour=t[idx];}");
        if(!academy.program)return;
        glGenVertexArrays(1,&academy.vao);glGenBuffers(1,&academy.buffer);
    }
    glBindVertexArray(academy.vao);glBindBuffer(GL_ARRAY_BUFFER,academy.buffer);
    glBufferData(GL_ARRAY_BUFFER,4*sizeof(float)*n,v,GL_DYNAMIC_DRAW);
    glEnableVertexAttribArray(0);glVertexAttribPointer(0,4,GL_FLOAT,GL_FALSE,0,nullptr);
    academy.vertices=n;
}
extern "C" int drive_round(int course,int paint,int redline){
    if(!selectCircuit(course))return 0;
    options.circuit=venue;
    mode=1;paused=false;inCup=true;inCareer=cups.view==4;paintIndex=paint;activeLimit=redline;
    raceState=0;camera=0;stats={};frameDt=0;last=0;
    return 1;
}
// Short isolated path through the real input handlers. Keys never leave
// the process. A physical B or + still cancels a run.
static Input masterInput(int n){
    Input in{};
    if(n==1||n==8||n==15||n==16||n==17)in.back=true;
    if(n==2)in.spin=true;
    if(n==3)in.previous=true;
    if(n==4)in.stats=true;
    if(n==9)in.camera=true;
    if(n==10||n==11)in.quality=true;
    if(n==5||n==6||n==12||n==13||n==18)in.start=true;
    return in;
}
static void masterFrame(const float* p){
    int n=bench.tickWait;bool ok=true,shot=false;
    switch(n){
        case 0:ok=!mode&&ledger.visible;break;
        case 1:ok=planning;break;
        case 2:case 3:case 4:case 8:case 9:case 10:case 11:case 15:
            ok=academy.view==1;shot=n==4||n==11;break;
        case 5:case 12:ok=academy.view==2&&mode==1&&academy.ready;break;
        case 6:case 13:ok=academy.view==2&&!academy.ready&&int(p[grid::school])==(n==6?88:100);break;
        case 7:case 14:
            if(academy.view==2&&p[30]<520){
                if((n==7&&bench.shot==1&&p[grid::school+4]>=1)||(n==14&&bench.shot==4&&p[30]>=20)){
                    live::still(++bench.shot,height,true);last=0;
                }
                return;
            }
            ok=academy.view==3&&int(p[grid::school+2])==1;shot=true;break;
        case 16:ok=planning&&!academy.view;break;
        case 17:ok=!planning&&!mode;break;
        case 18:ok=mode==1&&!academy.view;break;
    }
    if(!ok){char err[96];snprintf(err,sizeof err,"Mastery check %d: view %d course %.0f",n,academy.view,p[grid::school]);
        live::finish(false);bench.done=true;fail(err);return;}
    if(shot){live::still(++bench.shot,height,true);last=0;}
    ++bench.tickWait;if(n==18)bench.advance=true;
}
static Input guideInput(int step){
    Input in{};
    if(step==1||step==10||step==17||step==20||step==23||step==24||step==25||step==26)in.back=true;
    if(step==2||step==18||step==21)in.spin=true;
    if(step==3||step==14)in.reset=true;
    if(step==4)in.camera=true;
    if(step==5)in.previous=true;
    if(step==6)in.stats=true;
    if(step==7)in.pause=true;
    if(step==8)in.quality=true;
    if(step==9)in.mark=true;
    if(step==11)in.demo=true;
    if(step==12||step==15||step==27)in.start=true;
    return in;
}
static void guideFrame(const float* p){
    const int n=bench.tickWait;bool ok=true,shot=false;
    switch(n){
        case 0:ok=!mode&&ledger.visible;break;
        case 1:ok=planning;break;
        case 2:case 24:ok=academy.view==1&&!(academy.flags&8);break;
        case 3:case 4:case 5:case 6:case 10:ok=academy.view==1&&(academy.flags&8);shot=n==3;break;
        case 7:case 8:case 9:ok=academy.view==4;shot=n==7;break;
        case 11:ok=academy.view==2&&mode==2&&academy.ready;shot=true;break;
        case 12:ok=mode==2&&!academy.ready;break;
        case 13:
            if(academy.view==2&&p[30]<4)return;
            ok=mode==2&&p[grid::school]==-1;shot=true;break;
        case 14:ok=mode==1&&academy.ready;break;
        case 15:ok=mode==1&&!academy.ready;break;
        case 16:
            if(academy.view==2&&p[30]<180){
                if(bench.shot==4 && p[grid::guide]>.5f){live::still(++bench.shot,height,true);last=0;}
                return;
            }
            ok=academy.view==3&&int(p[grid::school+2])==1&&bench.shot==5;shot=true;break;
        case 17:ok=academy.view==1&&(academy.flags&8)&&!mode;shot=true;break;
        case 18:case 21:ok=academy.view==5 && mode==1 && p[grid::school]==0;break;
        case 19:
            if(p[13]==0 && p[30]<240){
                if(bench.shot==7&&p[30]>6){live::still(++bench.shot,height,true);last=0;}
                return;
            }
            ok=p[13]==1;break;
        case 20:case 23:ok=academy.view==1&&(academy.flags&8)&&!mode;break;
        case 22:
            if(p[grid::guide]<=.45f&&p[30]<110)return;
            ok=p[grid::guide]>.45f && bench.shot==8;shot=true;break;
        case 25:ok=planning&&!academy.view;break;
        case 26:ok=!mode&&!planning;break;
        case 27:ok=mode==1&&!academy.view;break;
    }
    if(!ok){char err[96];snprintf(err,sizeof err,"Guide check %d: view %d flags %d shots %d",n,academy.view,academy.flags,bench.shot);
        live::finish(false);bench.done=true;fail(err);return;}
    if(shot){live::still(++bench.shot,height,true);last=0;}
    ++bench.tickWait;if(n==27)bench.advance=true;
}
static Input schoolInput(int step){
    Input in{};
    if(step==1 || step==18 || step==19 || step==20)in.back=true;
    if(step==2)in.spin=true;
    if(step==3)in.camera=true;
    if(step==5)in.previous=true;
    if(step==6)in.demo=true;
    if(step==4 || step==7 || step==9 || step==10 || step==12 || step==13 || step==15 || step==16 || step==21)in.start=true;
    if(step==11)in.gas=1;
    return in;
}
static void schoolFrame(const float* p){
    const int n=bench.tickWait;
    bool ok=true,take=false;
    switch(n){
        case 0:ok=ledger.visible && !mode;break;
        case 1:ok=planning;break;
        case 2:case 5:ok=academy.view==1 && (academy.flags&2);take=n==2;break;
        case 3:case 4:ok=academy.view==1 && !(academy.flags&2);break;
        case 6:ok=academy.view==2 && mode==2 && academy.ready && academy.vertices>0;take=true;break;
        case 9:case 12:case 15:ok=academy.view==2 && mode==1 && academy.ready;break;
        case 7:case 10:case 13:case 16:ok=academy.view==2 && !academy.ready && p[grid::school]==1;break;
        case 8:case 11:case 14:case 17:
            if(academy.view==2){
                if(p[30]>75)ok=false;
                else {
                    bool approach=n==8 && bench.shot==2 && p[grid::school+5]<32 && p[grid::school+5]>0;
                    bool braking=n==14 && bench.shot==5 && p[grid::hud+3] && p[grid::school+5]>0;
                    bool inside=n==14 && bench.shot==6 && p[grid::school+5]<-.15f;
                    if(approach||braking||inside){
                        if(p[grid::hud]<=0|| (n==8?(p[grid::hud+9]||!p[grid::hud+4]):!p[grid::hud+9])){
                            live::finish(false);bench.done=true;fail("Wrong lesson HUD timing data");return;}
                        live::still(++bench.shot,height,true);last=0;
                    }
                    return;
                }
            }else ok=academy.view==3 && int(p[grid::school+2])==(n==11?6:1);
            take=n!=17;
            break;
        case 18:ok=academy.view==1 && !mode && venue==academy.homeCourse && int(p[grid::model])==selectedCar;take=true;break;
        case 19:ok=!academy.view && planning;break;
        case 20:ok=!planning && !mode;break;
        case 21:ok=mode==1 && !academy.view;break;
    }
    if(!ok){char msg[96];snprintf(msg,sizeof msg,"School check %d: view %d mode %d flags %d",n,academy.view,mode,academy.flags);
        live::finish(false);bench.done=true;fail(msg);return;}
    if(take){live::still(++bench.shot,height,true);last=0;}
    ++bench.tickWait;
    if(n==21)bench.advance=true;
}
static Input interfaceInput(int frame){
    Input in{};
    switch(frame){
        case 1:case 10:case 11:case 12:case 16:case 17:in.pause=true;break;
        case 2:case 5:case 6:case 13:case 14:case 18:case 19:case 20:in.back=true;break;
        case 3:in.previous=true;break;
        case 4:in.camera=true;break;
        case 7:case 8:in.reset=true;break;
        case 9:in.demo=true;break;
        case 15:case 21:in.start=true;break;
    }
    return in;
}
static void interfaceFrame(){
    int step=bench.tickWait++;
    bool ok=true;
    switch(step){
        case 0:ok=ledger.visible && !mode && !choosing;break;
        case 1:ok=choosing;break;
        case 3:case 4:ok=sheet.count>0;break;
        case 6:case 7:ok=planning && draft.driverPage==(step==7);break;
        case 9:case 10:case 11:case 12:ok=cups.view==step-8;break;
        case 15:case 16:case 17:case 21:ok=mode==1 && paused==(step==16);break;
        case 18:ok=!mode && !planning;break;
        case 19:ok=planning;break;
        default:return;
    }
    if(!ok){
        live::finish(false);bench.done=true;fail("Unexpected interface screen");return;
    }
    live::still(++bench.shot,height,true);
    last=0;
    if(step==21)bench.advance=true;
}

static Input m5Input(int step){
    Input in{};
    switch(step){
        case 1:case 10:case 20:case 24:in.back=true;break;
        case 2:case 9:case 19:case 23:case 25:in.reset=true;break;
        case 3:case 12:case 15:in.spin=true;break;
        case 4:case 26:case 31:case 32:in.start=true;break;
        case 5:in.quality=true;break;
        case 6:case 8:case 13:case 17:case 18:in.mark=true;break;
        case 7:in.camera=true;break;
        case 11:case 27:in.pause=true;break;
        case 14:in.aa=true;break;
        case 16:in.power=true;break;
        case 21:case 28:in.gas=1.f;break;
        case 22:case 29:in.previous=true;break;
        case 30:in.demo=true;break;
    }
    return in;
}
static void m5Frame(){
    int step=bench.tickWait++;bool valid=true;
    switch(step){
        case 3:case 6:valid=driverIdentity.page==1;break;
        case 8:valid=driverIdentity.page==2;break;
        case 12:valid=choosing&&browse.view==1&&browse.rows.size()==1;break;
        case 13:valid=choosing&&browse.rows.empty();break;
        case 18:valid=choosing&&browse.view==2&&browse.rows.size()==1;break;
        case 19:valid=buying&&ledger.credits==175000;break;
        case 22:case 23:valid=tunerPanel.open&&tunerPanel.count==5&&ledger.credits==175000;break;
        case 26:valid=!tunerPanel.open&&!choosing&&ledger.credits==125200&&hasCustomPaint&&vinyl::active;break;
        case 31:valid=sheet.count>0&&ledger.credits==125200;break;
        case 33:valid=m5Verified&&!sheet.count&&activeSlot==1&&ledger.credits==125200&&vinyl::active;break;
        default:return;
    }
    if(!valid){char msg[96];snprintf(msg,sizeof msg,"M5 unexpected state at step %d",step);fail(msg);live::finish(false);bench.done=true;return;}
    live::still(++bench.shot,height,true);last=0;
    if(step==33)bench.advance=true;
}

// Actual garage navigation, not a direct save-file mutation. The keyboard
// uses deterministic applet returns in this isolated developer launch.
static bool paintVerified=false;
extern "C" void drive_appearance_result(int ok,int rgb,int layers,int style,int rims,int arches,int wing,int kit){
    if(bench.active()&&bench.test==live::Paintwork){paintVerified=ok!=0;live::appearanceReport(ok,rgb,layers,style,rims,arches,wing,kit);}
}
static Input paintInput(int n){
    Input i{};
    switch(n){
        case 1:case 5:i.spin=i.handbrake=true;break;
        case 2:case 4:case 6:case 13:case 25:case 46:i.start=true;break;
        case 3:case 17:case 27:i.back=true;break;
        case 7:case 8:case 14:i.camera=true;break;
        case 9:case 15:case 19:i.spin=true;break;
        case 10:case 11:case 12:i.stats=true;break;
        case 16:case 18:case 26:i.reset=true;break;
        case 20:case 21:case 23:case 24:case 32:case 40:case 42:case 44:i.quality=true;break;
        case 22:case 31:case 33:case 39:case 41:case 43:case 45:i.mark=true;break;
        case 28:i.previous=i.handbrake=true;break;
        case 30:case 34:case 35:case 36:case 37:case 38:i.previous=true;break;
    }
    return i;
}
static void paintFrame(){
    int n=bench.tickWait++;bool good=true,take=false;
    switch(n){
        case 3:good=paintPanel.open&&paintPanel.flags==1;take=true;break;
        case 4:good=!paintPanel.open&&!hasCustomPaint;take=true;break;
        case 13:good=paintPanel.open&&vinyl::active;take=true;break;
        case 16:good=!paintPanel.open&&vinyl::active&&hasCustomPaint;take=true;break;
        case 25:good=driverIdentity.page==1&&plateActive[0];take=true;break;
        case 33:good=sheet.count>0&&visual[0].rims==1&&visual[0].fender.x>0;take=true;break;
        case 47:good=paintVerified&&!sheet.count&&visual[0].rims==1&&visual[0].wing==1&&plateActive[0]&&ledger.credits==175000;take=true;break;
        case 48:good=paintVerified&&plateActive[0];take=true;break;
        default:return;
    }
    if(!good){char msg[128];snprintf(msg,sizeof msg,"Paintwork state failed at %d",n);fail(msg);live::finish(false);bench.done=true;return;}
    if(take){live::still(++bench.shot,height,true);last=0;}
    if(n==47){orbit=radians(147.f);autoRotate=false;}
    if(n==48)bench.advance=true;
}

// One isolated walk through the 11 real stations, preferences, driver card
// and exit cancellation. Uses exactly the same A/B dispatch as real players.
static int homeTarget=-1,homePhase=0,homeTicks=0,homeCar=-1,homeVin=-1;
static int atlasCourse=0,atlasStage=0,atlasWait=0,atlasMask=0,atlasRegions=0,atlasModes=0;
static Input atlasInput(){
    Input in{};
    if(atlasStage==0&&chart::open&&!chart::regional){
        if(atlasCourse==16){chart::kind=4;in.start=true;atlasStage=6;}
        else{
            chart::select(chart::groupOf(atlasCourse));chart::kind=atlasCourse%4;
            in.start=true;atlasStage=1;
        }
    }else if(atlasStage==2){
        const auto &group=chart::groups[chart::area];
        for(int j=0;j<group.count;++j)if(group.ids[j]==atlasCourse){chart::select(j);break;}
        in.start=true;atlasStage=1;
    }else if(atlasStage==3){in.back=true;atlasStage=4;}
    else if(atlasStage==4&&chart::open&&chart::regional){in.back=true;atlasStage=5;}
    else if(atlasStage==7){in.back=true;atlasStage=8;}
    else if(atlasStage==9){in.back=true;atlasStage=10;}
    return in;
}
static Input homeInput(){
    Input in{};using namespace harbour;
    if(homeTarget<0||homeTarget>13)return in;
    if(homeTarget==0&&homePhase==4)return atlasInput();
    if(homePhase==0&&!returning){
        if(homeTarget<11) {choose(homeTarget);in.start=true;}
        else if(homeTarget==11)in.pause=true;
        else if(homeTarget==12)in.spin=true;
        else in.back=true;
        homePhase=1;homeTicks=0;
    }else if(homePhase==2){in.back=true;homePhase=3;homeTicks=0;}
    else if(homePhase==3&&!active&&++homeTicks%12==0){in.back=true;}
    return in;
}
static void homeFrame(){
    using namespace harbour;
    auto shot=[](){if(!live::still(++bench.shot,height,true)){fail("Home screenshot interrupted");live::finish(false);bench.done=true;}last=0;};
    auto bad=[](){char text[128];snprintf(text,sizeof text,"Home station %d phase %d failed",homeTarget,homePhase);fail(text);live::finish(false);bench.done=true;};
    if(homeTarget<0){
        if(!active||!ready||!ledger.visible)return bad();
        homeCar=selectedCar;homeVin=serial;shot();homeTarget=0;return;
    }
    if(homeTarget==0&&homePhase==4){
        if(++atlasWait>14000){bad();return;}
        if(atlasStage==1){
            if(chart::open&&chart::regional){
                if(chart::age<.74f)return;
                if(atlasCourse==0||atlasCourse==5||atlasCourse==13)shot();
                atlasRegions|=1<<chart::area;atlasStage=2;
            }else if(planning){
                if(draft.circuit!=atlasCourse||draft.kind!=chart::events[atlasCourse%4]){bad();return;}
                atlasMask|=1<<atlasCourse;atlasModes|=1<<(atlasCourse%4);
                if(atlasCourse==0||atlasCourse==8||atlasCourse==15)shot();
                atlasStage=3;
            }
        }else if((atlasStage==4||atlasStage==5)&&chart::open&&!chart::regional){++atlasCourse;atlasStage=0;}
        else if(atlasStage==6&&cups.view==1){atlasModes|=16;atlasStage=7;}
        else if(atlasStage==8&&chart::open&&!cups.view)atlasStage=9;
        else if(atlasStage==10&&active&&!returning){
            if(atlasMask!=65535||atlasRegions!=((1<<3)|(1<<5)|(1<<9))||atlasModes!=31){bad();return;}
            live::atlasReport(atlasMask,atlasRegions,atlasModes);homePhase=3;
        }
        return;
    }
    if(homePhase==1){
        bool reached=false;
        switch(homeTarget){
        case 0:reached=!active&&chart::open&&chart::ready;break;
        case 1:reached=!active&&!planning&&!choosing&&!mode;break;
        case 2:reached=!active&&choosing&&browse.view==2;break;
        case 3:reached=!active&&sheet.count>0;break;
        case 4:reached=!active&&cups.view==1;break;
        case 5:reached=!active&&showcase;break;
        case 6:reached=!active&&paintPanel.open;break;
        case 7:reached=!active&&archivePanel.open;break;
        case 8:reached=!active&&academy.view>0;break;
        case 9:reached=!active&&tunerPanel.open;break;
        case 10:reached=!active&&cups.view==4;break;
        case 11:reached=!active&&settings;break;
        case 12:reached=!active&&driverIdentity.page>0;break;
        case 13:reached=active&&confirm;break;
        }
        if(reached){if(homeTarget==0&&chart::age<.72f)return;shot();homePhase=homeTarget==0?4:2;homeTicks=0;}
        else if(++homeTicks>720)bad();
    }
    if(homePhase==3){
        if(active&&!returning&&!confirm){
            if(homeTarget<11&&place!=homeTarget)return bad();
            if(selectedCar!=homeCar||serial!=homeVin||ledger.credits!=175000||activeSlot!=0)return bad();
            if(++homeTarget==14){shot();live::homeReport(14,ledger.credits,selectedCar,serial,activeSlot);bench.advance=true;}
            homePhase=0;homeTicks=0;
        }else if(++homeTicks>720)bad();
    }
}
extern "C" int drive_input(float *axes) {
    axes[9]=axes[10]=0;
    axes[28]=axes[29]=axes[30]=axes[31]=axes[36]=axes[37]=0;
    for(int i=38;i<44;i++)axes[i]=0;
    WeekendSettings{}.write(axes);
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
    // The gallery explicitly exercises both surfaces, then restores the
    // actual mode. No change to the operation mode, clocks or scene scale.
#ifdef __SWITCH__
    bool tv=appletGetOperationMode()==AppletOperationMode_Console;
#else
    bool tv=getenv("NX_TEST_TV")!=nullptr;
#endif
    if(bench.active() && bench.test==live::Interface && bench.tickWait>=17 && bench.tickWait<=20)tv=!tv;
    int previousOutput=screen.height;
    if(!selectDisplay(tv)){fail("Display surface change failed");return -1;}
    if(previousOutput!=screen.height)last=0;
    float dt=last?(now-last)*1e-9f:0;
    last=now;
#ifndef __SWITCH__
    dt=1.f/30;
#endif
    int action=0;
    const bool gallery=bench.active() && (bench.test==live::Interface || bench.test==live::M5 || bench.test==live::Paintwork || bench.test==live::Home) && !bench.advance && !in.back;
    const bool garageAudit=gallery&&bench.test==live::M5;
    const bool harbourAudit=gallery&&bench.test==live::Home;
    const bool lessonReplay=bench.active() && bench.study() && !bench.advance && !in.back;
    if(harbourAudit)in=homeInput();
    else if(gallery){in=bench.test==live::Paintwork?paintInput(bench.tickWait):garageAudit?m5Input(bench.tickWait):interfaceInput(bench.tickWait);if(bench.test==live::Paintwork&&bench.tickWait==47)axes[43]=1.f;if(garageAudit&&bench.tickWait==33)axes[43]=1.f;}
    if(lessonReplay){
        if(bench.test==live::Mastery){in=masterInput(bench.tickWait);axes[43]=bench.tickWait==7||bench.tickWait==14;}
        else if(bench.test==live::Guides){in=guideInput(bench.tickWait);axes[43]=(bench.tickWait==16||bench.tickWait==19||bench.tickWait==22)?1.f:0.f;}
        else {in=schoolInput(bench.tickWait);axes[43]=(bench.tickWait==14||bench.tickWait==17)?1.f:0.f;}
    }
    // The original offline harbour returns to the previous station without
    // constructing races, changing the selected VIN, or integrating menu time.
    auto homeIdle=[&](){frameDt=dt;axes[0]=0;axes[5]=0;axes[8]=float(selectedCar);options.write(axes);trace::current.input=trace::micros(drive_ns()-now)-trace::current.streamUs;return 0;};
    if(harbour::enabled&&harbour::ready&&harbour::active&&!bench.requested&&!bench.done&&!bench.advance){
        using namespace harbour;
        if(confirm){if(in.start)return -1;if(in.back)confirm=false;return homeIdle();}
        if(travelling){
            if(in.back){travelling=false;returning=true;travelTime=std::min(travelTime,.51f);return homeIdle();}
            travelTime+=clamp(dt,0.f,.062f);if(travelTime<.595f)return homeIdle();
            travelling=returning=false;travelTime=0;active=false;origin=place;entered=true;
            switch(place){
                case 0:chart::begin(options.circuit,options.kind);if(!chart::ready)axes[9]=11;break;
                case 1:break;
                case 2:choosing=true;browse.view=2;browse.group=0;browse.shelf=0;browseRefresh(selectedCar);break;
                case 3:axes[9]=4;break;
                case 4:axes[9]=5;break;
                case 5:showcase=true;hideUI=night=false;break;
                case 6:axes[9]=9;break;
                case 7:axes[9]=10;break;
                case 8:axes[9]=6;break;
                case 9:axes[9]=8;break;
                case 10:axes[9]=5;axes[10]=14;break;
            }
            return homeIdle();
        }
        if(returning){travelTime=std::max(0.f,travelTime-clamp(dt,0.f,.062f));if(travelTime==0) returning=false;}
        if(in.pause){active=false;origin=-2;entered=true;openSettings();return homeIdle();}
        if(in.spin){active=false;origin=-3;entered=true;axes[9]=7;return homeIdle();}
        if(in.back){confirm=true;return homeIdle();}
        if(in.stats)navigate(vec2(0,-1));if(in.quality)navigate(vec2(0,1));if(in.aa)navigate(vec2(-1,0));if(in.mark)navigate(vec2(1,0));
        if(in.start){travelling=true;returning=false;travelTime=0;}
        return homeIdle();
    }
    if(chart::open&&!bench.advance&&!bench.done){
        if(in.back){
            if(chart::regional)chart::worldView();
            else {chart::open=false;harbour::returnHome();}
        }else if(in.demo||(in.start&&chart::event()==grid::Cup)){
            chart::open=false;chart::fromCup=true;axes[9]=5;
        }else if(in.start){
            if(!chart::regional&&chart::groups[chart::area].count>1)chart::regionView();
            else {chart::open=false;chart::fromPlanning=true;planning=true;draft=options;draft.driverPage=false;
                  draft.circuit=chart::course();draft.kind=chart::event();if(draft.kind==grid::Endurance)draft.laps=std::max(4,draft.laps);optionRow=0;}
        }else {
            if(in.previous||in.camera)chart::kind=(chart::kind+(in.camera?1:4))%5;
            if(in.stats)chart::navigate(0,-1);if(in.quality)chart::navigate(0,1);if(in.aa)chart::navigate(-1,0);if(in.mark)chart::navigate(1,0);
        }
        return homeIdle();
    }
    if(harbour::enabled&&harbour::settings){
        using namespace harbour;auto &g=globalDraft;
        int dir=in.mark?1:in.aa?-1:0;
        if(in.stats)settingRow=(settingRow+10)%11;if(in.quality)settingRow=(settingRow+1)%11;
        auto heightStep=[](int h,int d){const int sizes[]={0,540,720};int i=h==0?0:h==540?1:2;return sizes[(i+3+d)%3];};
        if(dir){if(settingRow==0)g.portable=heightStep(g.portable,dir);else if(settingRow==1)g.console=heightStep(g.console,dir);
            else if(settingRow==2){int n=highSupported()?3:2;g.aa=1+(g.aa-1+n+dir)%n;}
            else if(settingRow==3)g.fast=!g.fast;else {g.driving.driverPage=true;g.driving.change(settingRow-4,dir);}}
        if(in.reset){g.portable=540;g.console=720;g.aa=2;g.fast=false;g.driving=WeekendSettings{};}
        if(in.back){settings=false;returnHome();}
        else if(in.start){portableHeight=g.portable;consoleHeight=g.console;manualAA=g.aa;fastPlay=g.fast;
            std::copy(std::begin(g.driving.aid),std::end(g.driving.aid),std::begin(options.aid));
            int desired=trace::current.dock==1?consoleHeight:portableHeight;automatic=desired==0;
            if(!selectHeight(automatic?540:desired)){fail("Display setting failed");return -1;}settings=false;returnHome();}
        return homeIdle();
    }
    if(harbour::enabled&&harbour::showcase){
        if(in.back){harbour::showcase=harbour::hideUI=harbour::night=false;harbour::returnHome();return homeIdle();}
        if(in.reset)harbour::hideUI=!harbour::hideUI;if(in.demo)harbour::night=!harbour::night;if(in.spin)autoRotate=!autoRotate;
        if(fabsf(in.steer)+fabsf(in.x)+fabsf(in.y)>.10f)autoRotate=false;
        orbit+=dt*(autoRotate?radians(4.7f):1.8f*(in.steer+in.x));orbitPitch=clamp(orbitPitch+dt*in.y,radians(3.f),radians(31.5f));
        zoom=clamp(zoom+dt*(in.brake-in.gas)*3,3.11f,12.61f);return homeIdle();
    }
    if(archivePanel.open){int key=in.back?12:in.stats?1:in.quality?2:in.aa?3:in.mark?4:in.previous?5:in.camera?6:in.reset?9:0;if(key){axes[9]=10;axes[10]=key;}return homeIdle();}
    if(harbour::enabled&&harbour::ready&&!mode&&!planning&&!choosing&&!sheet.count&&!cups.view&&!academy.view&&!driverIdentity.page&&!paintPanel.open&&!tunerPanel.open&&in.back&&(!bench.test||harbourAudit)){harbour::returnHome();return homeIdle();}
    if(paintPanel.open){
        if(fabsf(in.x)+fabsf(in.steer)+fabsf(in.y)>.10f)autoRotate=false;
        orbit+=dt*(autoRotate?radians(4.7f):1.8f*(in.steer+in.x));orbitPitch=clamp(orbitPitch+dt*in.y,radians(3.f),radians(31.5f));
        zoom=clamp(zoom+dt*(in.brake-in.gas)*3,3.11f,12.61f);
        int key=in.back?12:in.start?11:in.stats?1:in.quality?2:in.aa?3:in.mark?4:
            in.previous?5:in.camera?6:in.power?7:in.demo?8:in.reset?9:in.spin?10:0;
        if(key){axes[9]=9;axes[10]=key;}in={};
    }
    if(tunerPanel.open){
        int key=in.back?12:in.start?11:in.stats?1:in.quality?2:in.previous?5:in.camera?6:in.demo?8:in.reset?9:0;
        if(key){axes[9]=8;axes[10]=key;}in={};
    }
    if(driverIdentity.page){
        driverStudio::move(in);
        int k=in.back?12:in.start?11:in.stats?1:in.quality?2:in.aa?3:in.mark?4:
            in.previous?5:in.camera?6:in.demo?8:in.reset?9:0;
        if(k){axes[9]=7;axes[10]=k;}in={};
    }
    if(academy.view && (!bench.test || lessonReplay || harbourAudit)){
        int key=0;
        if(academy.view==5){if(in.back){key=12;in={};}}
        else if(academy.view==1 || academy.view==3 || academy.view==4){
            key=in.back?12:in.start?11:in.stats?1:in.quality?2:in.aa?3:in.mark?4:
                in.previous?5:in.camera?6:in.pause?7:in.demo?8:in.reset?9:in.spin?10:0;
            in={};
        }else if(in.back){key=12;in={};}
        else if(academy.ready){
            if(in.reset && mode==2)key=18;
            else if(in.start){key=16;academy.ready=false;}
            in={};
        }else if((paused && in.start)||in.reset){
            key=(mode==2&&!paused)?18:17;in={};
        }
        if(key){axes[9]=6;axes[10]=key;}
    }
    if (!mode && !planning && !choosing && !paintPanel.open && ledger.visible && (!bench.test || gallery || lessonReplay) && !bench.requested) {
        // Open on release so holding L then pressing X still starts the capture test.
        if(sheet.count || cups.view){
            int key=in.back?12:in.start?11:in.stats?1:in.quality?2:in.aa?3:in.mark?4:
                in.previous?5:in.camera?6:in.pause?7:in.demo?8:in.reset?9:in.spin?10:0;
            if(key){axes[9]=cups.view?5:4;axes[10]=float(key);}
            in={};
        } else {
            if(in.spin&&in.handbrake&&!paintPanel.open){sheet.openKey=false;axes[9]=9;axes[10]=0;in={};}
            if(in.previous)sheet.openKey=true;
            if(in.reset || in.start || in.demo || in.pause)sheet.openKey=false;
            if(sheet.openKey && !in.handbrake){
                sheet.openKey=false;
                axes[9]=4;in={};
            }
        }
    }
    if (!mode && !choosing && !planning && in.reset && !bench.requested)
        bench.requested=in.handbrake?live::Capture:live::Laps;
    if (bench.requested) {
        bench.test=bench.requested;
        browse.view=browse.group=browse.shelf=0;
        bench.requested=0;
        bench.resolution=height;
        bench.advance=true;
        probes::adaptiveTiming(false);
        if (bench.test==live::Profile || bench.test==live::Power || bench.test==live::Auto ||
            bench.test==live::AA || bench.test==live::Drive || bench.test==live::Showroom || bench.race())
            probes::start(bench.test==live::Drive || bench.race());
    }
    if (bench.test && in.back && !gallery && !lessonReplay) {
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
            if(bench.test==live::Home||bench.test==live::Paintwork||bench.test==live::M5||bench.test==live::Showroom)mode=1; // display the common completion screen after the garage-only test
            probes::stop();
            live::finish(true);
            hud::loading(1.f,"正在保存测试记录");
            bench.saved=bench.marked && trace::save();
            if (bench.saved) savedMarks=trace::marks;
            paused=true;
        } else {
            ++bench.pass;bench.stageStart=0;
            // Replay the high-level reference driver's direct steering; normal players keep their own assists.
            if(bench.test==live::Guides||bench.test==live::Mastery)options.aid[4]=0;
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
            mode=(bench.calendar() || bench.study() || bench.test==live::Interface || bench.test==live::Home || bench.test==live::Paintwork || bench.test==live::M5 || bench.test==live::Showroom || bench.test==live::Fleet || bench.test==live::Tour)?0:2;camera=0;paused=false;
            profile=!bench.race() && !bench.study() && bench.test!=live::Interface && bench.test!=live::Home && bench.test!=live::Paintwork && bench.test!=live::M5 && bench.test!=live::Showroom && bench.test!=live::Climate && bench.test!=live::Tour && bench.test!=live::Fleet && bench.test!=live::Stills && bench.test!=live::Drive && bench.test!=live::Auto;
            paintIndex=0;
            frameDt=0;last=0;stats={};
            for (int i=0;i<5;i++) axes[i]=0;
            axes[5]=1;
            if(bench.test==live::Wet){axes[32]=3;axes[33]=4;}
            axes[6]=bench.test==live::Enduro?grid::Endurance:bench.race()?grid::Sprint:grid::Free;
            axes[7]=bench.test==live::Enduro?4:1;axes[8]=float(defaultCar);axes[9]=-1; // factory test, bypass the manual setup
            if(bench.test==live::Showroom){
                selectedCar=defaultCar;
                if(bench.pass>=3){
                    auto cost=[](int id){size_t n=0;for(const auto &m:cars[models[id].asset].parts)n+=m.count;return n;};
                    for(int id=0;id<modelCount;++id)if(cost(id)>cost(selectedCar))selectedCar=id;
                }
                axes[8]=float(selectedCar);autoRotate=true;orbit=radians(39.f);orbitPitch=radians(12.85f);zoom=7.65f;
            }
            raceState=0;
            trace::current.input=trace::micros(drive_ns()-now)-trace::current.streamUs;
            return mode?3:2;
        }
    }
    if (bench.test && !gallery && !lessonReplay) in={};
    if(bench.active() && bench.calendar() && !mode){
        // Garage -> weekend -> calendar -> B-Spec -> start. Route the
        // same keys to the managed menu on the isolated launch.
        in.back=bench.tickWait==1;
        const bool rookie=bench.test==live::Career;
        in.demo=!rookie && bench.tickWait==2;
        in.pause=rookie && bench.tickWait==2;
        if(cups.view && ((!rookie && bench.tickWait==3) || bench.tickWait==4)){
            axes[9]=5;axes[10]=bench.tickWait==3?8:11;
        }
    }
    if(bench.active() && bench.test==live::Climate && bench.tickWait){
        bench.tickWait=0;
        axes[32]=float(climateCases[bench.shot][0]);
        axes[33]=float(climateCases[bench.shot][1]);
        std::fill(axes,axes+5,0.f);
        axes[5]=1;axes[6]=grid::Free;axes[7]=1;axes[8]=float(defaultCar);axes[9]=-1;
        last=0;frameDt=0;raceState=0;
        return 3;
    }
    if(bench.active() && bench.test==live::RoadGrain){
        mode=1;camera=0;paused=false;frameDt=0;axes[0]=0;axes[43]=1+bench.shot/2;return 0;
    }
    if (bench.active() && bench.test==live::Fleet) {
        // The same picker, drive and return handling as local controls.
        // Two updates after launching let the car advance past the reset.
        int step=(bench.shot-1)%7;
        in.pause=step==0;
        in.quality=step==1;
        in.start=step==2;
        in.demo=step==3;
        in.back=step==6 && bench.shot<modelCount*7;
    }
    if (bench.active()) {
        if (bench.race()) probes::playPower(!raceState);
        if (bench.test==live::Drive) probes::playPower(bench.pass==2 || bench.pass==3);
        if (bench.test==live::Laps) probes::playPower(fastPlay);
        probes::poll();
        if (bench.adaptive() && !adapt(dt)) {fail("Adaptive target failed");return -1;}
    }
    if (bench.active() && bench.test==live::Tour) {
        // Drive five seconds on each layout and loop back to the first. Use
        // the very same B / R / A / Y menu path as a player.
        int step=(bench.shot-1)%6;
        in.back=step==0 || (step==5 && bench.shot<(circuitCount+1)*6);
        in.camera=step==1 && bench.shot>6;
        in.start=step==2;
        in.demo=step==3;
    }
    if(!mode && !choosing && !sheet.count && (!bench.test || gallery || lessonReplay || bench.test==live::Tour || bench.calendar()) &&
       !academy.view && !bench.requested && (planning || in.back)){
        if(!planning){draft=options;draft.driverPage=false;optionRow=0;planning=true;sheet.openKey=false;}
        else if(in.back){planning=false;if(chart::fromPlanning){chart::fromPlanning=false;chart::open=true;}}
        else if(in.spin && draft.driverPage && ledger.visible){axes[9]=7;axes[10]=0;}
        else if(in.spin && !draft.driverPage && ledger.visible){
            planning=false;axes[9]=6;axes[10]=0;
        }
        else if(in.reset){draft.driverPage=!draft.driverPage;optionRow=0;}
        else if(in.demo && draft.driverPage){draft.autoWet=!draft.autoWet;draft.tyre=-1;}
        else if(in.pause && !draft.driverPage && ledger.visible){
            planning=false;axes[9]=5;axes[10]=14;
        }
        else if(in.demo && ledger.visible){
            planning=false;axes[9]=5;axes[10]=0;
        }
        else if(in.start){
            if(!selectCircuit(draft.circuit))return -1;
            options=draft;
            eventChoice=options.kind==1?std::min(options.laps,3):options.kind==2?4:options.kind==3?5:0;
            planning=false;chart::fromPlanning=false;action=2;
        } else {
            if(in.stats)optionRow=(optionRow+draft.rows()-1)%draft.rows();
            if(in.quality)optionRow=(optionRow+1)%draft.rows();
            if(in.mark || in.aa)draft.change(optionRow,in.mark?1:-1);
            if(!draft.driverPage && (in.camera || in.previous))draft.change(0,in.camera?1:-1);
        }
        in={};
    }
    if (!mode && (!bench.test || gallery || bench.test==live::Fleet) && (choosing || in.pause)) {
        comparing=ledger.visible&&(!bench.test||garageAudit)&&in.brake>.55f;
        if (!choosing) {
            choosing=true;browseRefresh(selectedCar);
        } else if (buying) {
            if (in.back || in.pause) buying=false;
            else if (in.start && browseModel()>=0) {
                buying=choosing=false;
                axes[9]=1;axes[10]=float(browseModel());
            }
        } else if (in.back || in.pause) choosing=false;
        else if(ledger.visible && (!bench.test||garageAudit) && browse.view==2 && in.gas>.95f) {
            choosing=false;axes[9]=8;axes[10]=0;
        }
        else if (ledger.visible && (!bench.test||garageAudit) && in.spin) {
            int old=browseModel();browse.view=(browse.view+1)%3;browse.group=0;browse.shelf=0;browseRefresh(old);
        } else if (ledger.visible && (!bench.test||garageAudit) && browse.view && in.power) {
            int old=browseModel();browse.group=1-browse.group;browse.shelf=0;browseRefresh(old);
        } else if (ledger.visible && (!bench.test||garageAudit) && browse.view && (in.mark||in.aa)) {
            int old=browseModel(),n=int(shelves[browse.group].size());
            if(n){browse.shelf=(browse.shelf+n+(in.mark?1:-1))%n;browseRefresh(old);}
        } else if (!browse.rows.empty()) {
            int id=browseModel(),n=int(browse.rows.size());
            if (ledger.visible && (!bench.test||garageAudit) && in.reset) {
                buying=stockModel(id)&&remainingSlots>0&&ledger.state<2&&ledger.credits>=models[id].price;
            } else if (ledger.visible && (!bench.test||garageAudit) && in.demo && models[id].copies>1) {
                choosing=false;axes[9]=2;axes[10]=float(id);
            } else if (in.start) {
                choosing=false;
                if (selectedCar!=id) {selectedCar=id;action=2;paintIndex=0;orbit=radians(39.f);}
            } else {
                if (in.stats) highlight=(highlight+n-1)%n;
                if (in.quality) highlight=(highlight+1)%n;
                if ((!browse.view && in.mark)||in.camera) highlight=std::min(n-1,highlight+pageSize);
                if ((!browse.view && in.aa)||in.previous) highlight=std::max(0,highlight-pageSize);
            }
        }
        in={};
    }
    if (in.stats) profile=!profile;
    // R is a camera tap in B-Spec. Held radio inputs use the original
    // PitWallInput and consume conflicting buttons for this frame only.
    if(mode==1 && directing && !paused && !raceState && !bench.test){
        if(in.radio){
            if(in.camera)radioCamera=true;
            in.camera=false;
            if(in.pass || in.tow || in.side || in.gas>0 || in.brake>0)radioCamera=false;
            axes[38]=in.pass;axes[39]=in.tow;axes[40]=in.gas;axes[41]=in.brake;axes[42]=in.side;
            in.start=in.reset=in.mark=in.aa=false;
        }else if(radioCamera){in.camera=true;radioCamera=false;}
    }else radioCamera=false;
    if (in.aa && mode) manualAA=manualAA==1 ? 2 : manualAA==2 && highSupported() ? 3 : 1;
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
        if (in.camera) {
            eventChoice=(eventChoice+1)%6;
            options.kind=eventChoice==0?0:eventChoice==4?2:eventChoice==5?3:1;
            if(options.kind==grid::Endurance)options.laps=std::max(options.laps,4);
            if(options.kind==1)options.laps=eventChoice;
        }
        if (in.color) {
            paintIndex=(paintIndex+1)%4;
            if (ledger.visible && !bench.test) {axes[9]=3;axes[10]=float(paintIndex);}
        }
        if (in.spin) autoRotate=!autoRotate;
        if (fabsf(in.steer)+fabsf(in.x)+fabsf(in.y)>.10f) autoRotate=false;
        orbit+=dt*(autoRotate?radians(4.7f):1.8f*(in.steer+in.x));
        orbitPitch=clamp(orbitPitch+dt*in.y,radians(3.f),radians(31.5f));
        zoom=clamp(zoom+dt*(in.brake-in.gas)*3,3.11f,12.61f);
        if (in.start || in.demo) {mode=in.demo?2:1;action=mode+1;camera=0;stats={};}
    } else {
        if(inCup && (in.back || (raceState==grid::Results && in.start))){
            axes[9]=5;axes[10]=13;in={};in.back=true;inCup=inCareer=false;
        }
        if (raceState && !bench.test) {
            in.pause=false;in.reset=false;in.camera=false;in.mark=false;
            if (raceState==grid::Results && in.start) paused=true;
        }
        if (in.mark && !paused) trace::mark();
        if (in.camera) camera=(camera+1)%3;
        if (in.pause) {paused=!paused;dt=0;}
        if (in.back) {mode=0;paused=false;action=2;autoRotate=true;orbit=radians(39.f);}
        else if (paused && in.start) {paused=false;action=mode+1;}
        else if (!paused) action=in.reset && !directing?4:1;
    }
    if (action==2 || action==3) raceState=0;
    if (!bench.test) {
        const bool driving=mode && !paused && !raceState;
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
    axes[6]=mode?(inCareer?grid::Career:inCup?grid::Cup:options.kind):grid::Free;
    axes[7]=options.race() ? options.laps : 1;
    if(mode==1 && !bench.test && !raceState && action==1){
        axes[28]=academy.view?0.f:float(in.spin);axes[29]=academy.view?0.f:float(in.power);
        axes[30]=in.start;axes[31]=in.demo;axes[36]=in.reset;axes[37]=in.previous;
    }
    if(bench.active() && bench.test==live::Career && action==1 && bench.tickWait==5){
        axes[30]=1;bench.tickWait=6; // One Push request at the start.
    }
    options.write(axes);
    axes[8]=float(selectedCar);
    axes[0]=dt;axes[1]=in.steer;axes[2]=in.gas;axes[3]=in.brake;axes[4]=in.handbrake?1:0;
    trace::current.input=trace::micros(drive_ns()-now)-trace::current.streamUs-trace::current.probeUs;
    return action;
}

extern "C" void drive_frame(float *p) {
    auto &r=trace::current;
    raceState=int(p[grid::state]);directing=p[grid::command]>0;
    r.variant=manualAA;
    if (bench.active() && bench.test!=live::Laps && bench.test!=live::Preview) {
        r.variant=bench.filtered(true)?2:int(bench.candidate());
        if (bench.test==live::Quality && highSupported()) r.variant=3;
#ifndef __SWITCH__
        if (bench.test==live::AA && getenv("NX_COMPARE_HIGH") && !supersample)
            r.variant=bench.filtered(true) && highSupported()?3:2;
#endif
    }
    r.mode=paused?-mode:mode; r.view=camera; r.height=height; r.gc=int(p[34]);
    r.steps=int(p[29]); r.sim=int(p[28]*1000); r.lap=int(p[11]*1000); r.meters=int(p[26]*10);
    r.clockMs=int(p[30]*1000);
    bench.sample(p);
    if(chart::fromCup&&!cups.view&&!mode&&!planning){chart::fromCup=false;chart::open=true;}
    if(harbour::enabled&&!harbour::active&&harbour::entered&&!mode&&harbour::origin!=0&&harbour::origin!=1&&!chart::open&&
       !planning&&!choosing&&!sheet.count&&!cups.view&&!academy.view&&!driverIdentity.page&&!paintPanel.open&&!tunerPanel.open&&!archivePanel.open&&!harbour::settings&&!harbour::showcase)harbour::returnHome();
    int64_t before=drive_ns();
    if (frameDt>0 && !paused && bench.test!=live::Stills) stats.tick(frameDt,p[28]);
    if(bench.active() && bench.test==live::RoadGrain && mode==1){
        for(int i=0;i<2;i++){
            inspectOldAsphalt=i==0;render(p,true);
            if(failure[0]||!live::still(++bench.shot,height,true)){
                inspectOldAsphalt=false;fail("Road material comparison interrupted");live::finish(false);bench.done=true;return;
            }
        }
        inspectOldAsphalt=false;last=0;if(bench.shot==8)bench.advance=true;
    }
    if (bench.active() && bench.test==live::Stills && !comparePose(p)) {
        fail("Image comparison target failed");
        live::finish(false);
        bench.done=true;
        return;
    }
    probes::beginDraw();
    render(p);
    probes::endDraw();
    if (bench.active() && bench.test==live::Interface)interfaceFrame();
    if (bench.active() && bench.test==live::M5)m5Frame();
    if (bench.active() && bench.test==live::Paintwork)paintFrame();
    if (bench.active() && bench.test==live::Home)homeFrame();
    if (bench.active() && bench.test==live::School)schoolFrame(p);
    if (bench.active() && bench.test==live::Guides)guideFrame(p);
    if (bench.active() && bench.test==live::Mastery)masterFrame(p);
    if (bench.active() && bench.test==live::Fleet) {
        const int frame=bench.shot;
        const int stage=(frame-1)%7,row=(frame-1)/7;
        // Consecutive presents can be less than a 240 Hz tick apart after
        // a blocking image read. Wait for physics, never count a zero step.
        if (stage==5 && !r.steps && bench.tickWait<24) ++bench.tickWait;
        else ++bench.shot;
        if (stage==5 && (r.steps || frame!=bench.shot)) {
            bench.tickWait=0;
            int id=int(p[grid::model]);
            live::vehicle(id,models[id].names.key,r.steps);
        }
        int still=frame==0 ? 1 : frame==2 ? 2 : 0;
        if (stage==2 && (row==0 || row==22 || row==44)) still=3+row/22;
        if (still && live::connected()) {live::still(still,height,true);last=0;}
        bench.advance=frame==modelCount*7;
    }
    if (bench.active() && bench.test==live::Tour) {
        const int frame=bench.shot,stage=(frame-1)%6,row=(frame-1)/6;
        if(stage==4 && p[30]>=5.f && r.steps){
            live::course(venue,circuits[venue].info.code,p,loadUs,cursor,capacity);
            if(live::connected())live::still(row+1,height,true);
            last=0;
            ++bench.shot;
        } else if(stage!=4)++bench.shot;
        if(frame==(circuitCount+1)*6)bench.advance=true;
    }
    if(bench.active() && bench.test==live::Climate && p[30]>=4 && r.steps){
        live::climate(bench.shot,p);
        if(live::connected())live::still(bench.shot+1,height,true);
        last=0;
        if(++bench.shot==climates)bench.advance=true;
        else bench.tickWait=1;
    }
    if(bench.active() && bench.calendar()){
        const bool ready[]={cups.view && bench.tickWait==3,inCup && p[30]>=14,raceState==grid::Results};
        if(bench.shot<3 && ready[bench.shot]){
            live::still(++bench.shot,height,true);
            last=0;
        }
        if(bench.tickWait<5)++bench.tickWait;
    }
    if (bench.active() && bench.test==live::Enduro && live::connected()) {
        // One shot per physical transition, not a guessed time on the lap.
        const int phase=int(p[grid::pit]);
        const bool ready[]={phase==2,phase==3,phase==4,raceState==grid::Results};
        if(bench.shot<4 && ready[bench.shot]){
            live::still(++bench.shot,height,true);
            last=0;
        }
    }
    if (bench.active() && bench.test==live::Grid && live::connected()) {
        // Dedicated, untimed validation. These are the actual 720p output
        // images, including the HUD. Pause the simulation clock for readback.
        const bool ready[]={p[grid::countdown]>1, p[30]>=2, p[11]>=12, p[11]>=45, raceState==grid::Results};
        if (bench.shot<5 && ready[bench.shot]) {
            live::still(++bench.shot,height,true);
            last=0;
        }
    }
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
        scenes::stop();
        if (saveOnExit && !error) {
            hud::loading(1.f,"正在保存运行记录");
            if (!trace::save()) fail("Frame log could not be saved. Check SD card free space.");
        }
        if(harbour::ready)harbour::release();chart::release();
        glDeleteTextures(grid::maxCars,plateTexture);
        vinyl::release();
        driverStudio::release();
        hud::releaseNameFont();
        shutdownDisplay();
        if (error) snprintf(failure,sizeof failure,"Simulation error %08X",(unsigned)error);
        if (failure[0]) reportFailure(failure);
    }
}
