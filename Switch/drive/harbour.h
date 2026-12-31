#pragma once
// Original photo/axial-depth compositor and authored moving traffic. No
// full city mesh, reflection captures, gameplay physics or extra HUD target.
namespace harbour {
constexpr int stationCount=11;
const char *titles[stationCount]={"赛事中心","车库","汽车展厅","改装工坊","锦标赛","摄影棚","涂装中心","圈速档案","驾照学院","改装车商店","指挥生涯"};
const char *quarters[stationCount]={"WORLD CIRCUITS","GARAGE","MOTOR GALLERY","WORKS","CHAMPIONSHIPS","PHOTO STUDIO","LIVERY STUDIO","RECORDS","DRIVING ACADEMY","TUNER COLLECTION","B-SPEC CAREER"};
vec2 flags[stationCount]={{-116,-86},{0,-81},{2,-93},{6,-85},{0,-87},{-57,59},{-12,-90},{-12,-86},{62,-86},{12,59},{16,56}};
vec3 marks[stationCount]{};vec2 positions[stationCount]{};
float lift[stationCount]{},clock=0,travelTime=0,titleTime=0,scale=1;
vec2 offset{};mat4 projection(1),view(1),vp(1);
const vec3 eye(0,248,-768);
bool enabled=false,active=false,ready=false,travelling=false,returning=false,confirm=false,showcase=false,hideUI=false,night=false;
int place=1,previous=1,origin=-1;bool entered=false;
GLuint photo=0,depth=0,icons=0,panoramaProgram=0,trafficProgram=0,array=0,vertex=0,index=0;
struct Lane{vector<vec4> samples;float length=0;};
struct Piece{int base=0,count=0;size_t offset=0;};
struct Traveller{int lane,mesh,ink;float start,speed;};
vector<Lane> lanes;vector<Piece> pieces;vector<Traveller> traffic;
vec4 window{};
bool settings=false;int settingRow=0;
struct GlobalDraft{int portable,console,aa;bool fast;WeekendSettings driving;} globalDraft{};
static const char* panoramaFrag=R"glsl(
in vec2 uv;out vec4 color;
uniform sampler2D photoMap,firstHit;
uniform vec4 crop;uniform mat4 P;uniform float clock;
float hash(vec2 p){vec3 t=fract(p.xyx*.1031);t+=dot(t,t.yzx+33.33);return fract((t.x+t.y)*t.z);}
float field(vec2 p){vec2 q=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(hash(q),hash(q+vec2(1,0)),f.x),mix(hash(q+vec2(0,1)),hash(q+1.),f.x),f.y);}
void main(){
    vec2 tex=crop.zw+(uv-.5)*crop.xy,d=abs(tex-.5);float letterbox=smoothstep(.49,.621,max(d.x,d.y));
    tex=.5+sign(tex-.5)*(.5-abs(fract(.5+.5*d)*2.-1.5));
    float z=textureLod(firstHit,tex,0.).r,depth=abs(z);vec4 clip=P*vec4(0,0,-min(32900.,max(2.,depth+.166)),1.);
    gl_FragDepth=clamp(.5+.5*clip.z/clip.w,0.,1.);
    vec2 ray=(tex-.5)*vec2(1.624,.9135),plane=depth*vec2(ray.x,.94693+.321439*ray.y);
    vec3 c=texture(photoMap,tex).rgb;c*=c;
    if(z<0.){vec2 p=plane*vec2(.226,.816);float w=field(p+vec2(.49*clock,-.373*clock));
        float r=field(p*1.984-vec2(.331*clock,.629*clock));float k=clamp(.52+.38*sin(p.y+.65*p.x+3.*r+clock*2.2)+.21*w,0.,1.);
        float sheen=exp(-11.*abs(ray.x+.21+.05*sin(ray.y*3.1)));
        c*=.912+.105*w+.071*k;float sparkle=smoothstep(.705,.924,.57*w+.43*r)*(1.-.89*smoothstep(890.,1560.,depth));
        c+=(.017+.386*sheen)*vec3(1,.958,.875)*sparkle*(.21+.79*k);
    }
    float cloud=field(plane*.0029+vec2(.022*clock,.007*clock));cloud=.69*cloud+.31*field(plane*.0067+vec2(.046*clock,.018*clock));
    c*=1.-.205*smoothstep(.49,.901,cloud)*(1.-smoothstep(1000.,1880.,depth));
    float l=dot(c,vec3(.2126,.7152,.0722));c=mix(vec3(l),c,1.068)*vec3(1.04,1.035,1.05);
    c+=vec3(.006,.01,.019)*(1.-smoothstep(0.,.202,l));c*=1.-.226*dot(ray,ray);
    color=vec4(sqrt(clamp(mix(c,vec3(.013,.025,.045),letterbox),0.,1.)),1.);
})glsl";
static const char* trafficVS=R"glsl(
layout(location=0) in vec3 pos;layout(location=1) in vec3 normal;layout(location=2) in vec4 tint;
uniform mat4 vp,model;uniform vec3 eye,ink;out vec3 rgb;
void main(){vec4 p=model*vec4(pos,1.);vec3 n=normalize(mat3(model)*normal),l=normalize(vec3(-1.,.83,.34));
    vec3 base=mix(tint.rgb*tint.rgb,ink,tint.a),h=normalize(l+normalize(eye-p.xyz));
    rgb=base*(vec3(.265,.323,.379)+max(0.,dot(l,n))*vec3(1.19,.997,.894))+pow(max(0.,dot(n,h)),22.)*.96+vec3(.097,.158,.19)*max(0.,n.y)*(.42+.58*(1.-tint.a));
    gl_Position=vp*p;
})glsl";
static const char* trafficFS=R"glsl(in vec3 rgb;out vec4 color;void main(){color=vec4(sqrt(clamp(rgb,0.,1.)),1.);})glsl";

void release(){
    for(auto tex:{photo,depth,icons})if(tex)glDeleteTextures(1,&tex);
    if(array)glDeleteVertexArrays(1,&array);if(vertex)glDeleteBuffers(1,&vertex);if(index)glDeleteBuffers(1,&index);
    if(panoramaProgram)glDeleteProgram(panoramaProgram);if(trafficProgram)glDeleteProgram(trafficProgram);
    ready=false;photo=depth=icons=array=vertex=index=panoramaProgram=trafficProgram=0;lanes.clear();pieces.clear();traffic.clear();
}
bool png(GLuint &target,const unsigned char* data,int bytes,unsigned w,unsigned h,bool mip){
    png_image img{};img.version=PNG_IMAGE_VERSION;if(!png_image_begin_read_from_memory(&img,data,bytes))return false;
    if(img.width!=w||img.height!=h){png_image_free(&img);return false;}img.format=PNG_FORMAT_RGBA;
    vector<unsigned char> rgba(PNG_IMAGE_SIZE(img));if(!png_image_finish_read(&img,nullptr,rgba.data(),0,nullptr)){png_image_free(&img);return false;}
    png_image_free(&img);size_t stride=size_t(w)*4;
    for(unsigned y=0;y<h/2;++y)std::swap_ranges(rgba.begin()+y*stride,rgba.begin()+(y+1)*stride,rgba.begin()+(h-1-y)*stride);
    surface(target,w,h,rgba.data(),false,mip);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);return glGetError()==GL_NO_ERROR;
}
bool load(const unsigned char* img,int imgBytes,const unsigned char* heights,int hBytes,const unsigned char* atlas,int aBytes,const unsigned char* motion,int mBytes){
    if(ready)return true;
    if(!img||!heights||!atlas||!motion||imgBytes<=0||aBytes<=0||hBytes!=4096*2304*2||mBytes<16||mBytes>2*1024*1024)return false;
    const unsigned char *cur=motion,*end=motion+mBytes;
    auto read=[&](void* to,size_t bytes){if(size_t(end-cur)<bytes)return false;memcpy(to,cur,bytes);cur+=bytes;return true;};
    char magic[4];uint32_t ms,ls,ps;
    if(!read(magic,4)||memcmp(magic,"NXHB",4)||!read(&ms,4)||ms!=stationCount||!read(&ls,4)||ls!=4||!read(&ps,4)||!ps||ps>40||!read(marks,sizeof marks))return false;
    lanes.resize(ls);
    for(unsigned i=0;i<ls;++i){uint32_t kind,n;
        if(!read(&kind,4)||kind>2||!read(&n,4)||n<2||n>2048)return false;
        auto &l=lanes[i];l.samples.resize(n);if(!read(l.samples.data(),size_t(n)*sizeof(vec4)))return false;
        l.length=l.samples.back().w;if(!(l.length>0))return false;
        for(unsigned j=1;j<n;++j)if(!(l.samples[j].w>l.samples[j-1].w))return false;
        int count=kind==2?8:kind==1?9:6;
        for(int j=0;j<count;++j){int id=int(traffic.size());float phase=kind==2?(j%4)*.013f+(j/4)*.304f:(j+.26f*sinf(6.12f*id))/count;
            traffic.push_back({int(i),(j+id*4)%int(ps),id%8,(.105f+phase)*l.length,kind==2?38.4f:kind==1?12.3f:10.2f});}
    }
    vector<unsigned char> vertices,indices;
    for(unsigned i=0;i<ps;++i){uint32_t n,t;if(!read(&n,4)||!read(&t,4)||!n||n>65535||!t||t%3||t>300000)return false;
        size_t vb=size_t(n)*20,ib=size_t(t)*2;if(size_t(end-cur)<vb+ib)return false;
        pieces.push_back({int(vertices.size()/20),int(t),indices.size()});vertices.insert(vertices.end(),cur,cur+vb);cur+=vb;
        indices.insert(indices.end(),cur,cur+ib);cur+=ib;
    }
    if(cur!=end||traffic.size()!=29)return false;
    glActiveTexture(GL_TEXTURE0);
    if(!png(photo,img,imgBytes,4096,2304,true)||!png(icons,atlas,aBytes,1024,768,true))return false;
    glGenTextures(1,&depth);glBindTexture(GL_TEXTURE_2D,depth);glTexImage2D(GL_TEXTURE_2D,0,GL_R16F,4096,2304,0,GL_RED,GL_HALF_FLOAT,heights);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_NEAREST);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_NEAREST);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
    glGenVertexArrays(1,&array);glBindVertexArray(array);glGenBuffers(1,&vertex);glBindBuffer(GL_ARRAY_BUFFER,vertex);glBufferData(GL_ARRAY_BUFFER,vertices.size(),vertices.data(),GL_STATIC_DRAW);
    glEnableVertexAttribArray(0);glVertexAttribPointer(0,3,GL_FLOAT,GL_FALSE,20,nullptr);
    glEnableVertexAttribArray(1);glVertexAttribPointer(1,3,GL_BYTE,GL_TRUE,20,(void*)12);
    glEnableVertexAttribArray(2);glVertexAttribPointer(2,4,GL_UNSIGNED_BYTE,GL_TRUE,20,(void*)16);
    glGenBuffers(1,&index);glBindBuffer(GL_ELEMENT_ARRAY_BUFFER,index);glBufferData(GL_ELEMENT_ARRAY_BUFFER,indices.size(),indices.data(),GL_STATIC_DRAW);
    panoramaProgram=program(shader::screen,panoramaFrag);trafficProgram=program(trafficVS,trafficFS);
    ready=panoramaProgram&&trafficProgram&&glGetError()==GL_NO_ERROR;return ready;
}
float smooth(float t){t=clamp(t,0.f,1.f);return t*t*(3-2*t);}
float ease(float t){t=1-clamp(t,0.f,1.f);return 1-t*t*t;}
vec2 point(vec3 p,const mat4& matrix){vec4 clip=matrix*vec4(p,1);return vec2((clip.x/clip.w*.5f+.5f)*1920,(.5f-.5f*clip.y/clip.w)*1080);}
void frame(float dt){
    dt=clamp(dt,0.f,.062f);clock+=dt;titleTime+=dt;
    for(int i=0;i<stationCount;++i){float goal=i==place?1.f:0.f,step=dt*(i==place?4.65f:6.15f);lift[i]+=clamp(goal-lift[i],-step,step);}
    float approach=smooth(travelTime/.602f),impulse=1-smooth(titleTime/.49f),k=1-expf(-dt*7.8f);
    scale=mix(scale,1.f+.0036f*sinf(.197f*clock)+.036f+.025f*impulse,k);float z=scale*(1.f+1.77f*approach);
    view=lookAt(eye,eye+vec3(0,-sinf(radians(18.75f)),cosf(radians(18.75f))),vec3(0,1,0));
    projection=perspective(2*atanf(.7f*1080.f/(1920.f*z)),16.f/9.f,1.f,33500.f);projection[0][0]*=-1;
    vec2 aim=vec2(960,540)-point(marks[place],projection*view);vec2 pan=aim*(.094f/(1+1.77f*approach));
    float r=length(pan);if(r>61)pan*=61/r;pan+=vec2(6*sinf(clock*.122f),4*sinf(clock*.19f));offset=mix(offset,pan,k);
    float w=1920*z*1.16f,h=1080*z*1.16f;vec2 crop=mix(offset,aim,approach),limit=max(vec2(0),vec2(w-1920,h-1080)*.5f-1.f);crop=clamp(crop,-limit,limit);
    projection[2][0]=-2*crop.x/1920;projection[2][1]=2*crop.y/1080;vp=projection*view;
    window=vec4(1920/w,1080/h,.5f-crop.x/w,.5f+crop.y/h);
    for(int i=0;i<stationCount;++i)positions[i]=clamp(point(marks[i],vp)+flags[i],vec2(106,203),vec2(1814,826))*2.f/3.f;
}
vec3 along(const Lane &l,float s){s=fmodf(s,l.length);if(s<0)s+=l.length;auto it=std::lower_bound(l.samples.begin(),l.samples.end(),s,[](vec4 a,float b){return a.w<b;});if(it==l.samples.begin())return vec3(*it);if(it==l.samples.end())return vec3(l.samples.back());auto a=it[-1],b=*it;return mix(vec3(a),vec3(b),(s-a.w)/(b.w-a.w));}
void draw(){
    glBindVertexArray(vao);glUseProgram(panoramaProgram);set(panoramaProgram,"P",projection);glUniform4fv(glGetUniformLocation(panoramaProgram,"crop"),1,value_ptr(window));set(panoramaProgram,"clock",clock);
    glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,photo);set(panoramaProgram,"photoMap",0);glActiveTexture(GL_TEXTURE1);glBindTexture(GL_TEXTURE_2D,depth);set(panoramaProgram,"firstHit",1);
    glEnable(GL_DEPTH_TEST);glDepthMask(GL_TRUE);glDepthFunc(GL_ALWAYS);glDrawArrays(GL_TRIANGLES,0,3);glDepthFunc(GL_LESS);
    glBindVertexArray(array);glUseProgram(trafficProgram);set(trafficProgram,"vp",vp);set(trafficProgram,"eye",eye);
    static const int inks[]={0xf5f7fb,0x0e45b7,0xfdcc25,0xff3725,0xf4f2e0,0x384560,0xacced9,0xf04d16};
    for(const auto&t:traffic){const auto&l=lanes[t.lane];float q=t.start+clock*t.speed;vec3 p=along(l,q),f=along(l,q+1.7f)-along(l,q-1.7f);if(dot(f,f)<.001f)continue;
        f=normalize(f);vec3 u(0,1,0),r=normalize(cross(u,f));u=normalize(cross(f,r));mat4 model(1);model[0]=vec4(r,0);model[1]=vec4(u,0);model[2]=vec4(f,0);model[3]=vec4(p+vec3(0,.17f,0),1);
        set(trafficProgram,"model",model);set(trafficProgram,"ink",driverStudio::dye(inks[t.ink]));const auto&m=pieces[t.mesh];glDrawElementsBaseVertex(GL_TRIANGLES,m.count,GL_UNSIGNED_SHORT,(const void*)m.offset,m.base);++batches;triangles+=m.count/3;
    }
    glDisable(GL_DEPTH_TEST);glActiveTexture(GL_TEXTURE0);
}
void choose(int next){if(next<0||next>=stationCount||next==place||travelling)return;previous=place;place=next;titleTime=0;}
void navigate(vec2 direction){float best=-1;int next=place;for(int i=0;i<stationCount;++i){if(i==place)continue;vec2 d=positions[i]-positions[place];float len=length(d);if(len<1)continue;float forward=dot(d,direction);if(forward<=0)continue;float score=forward/(len*len);if(score>best){best=score;next=i;}}
    if(next==place)next=(place+(direction.x+direction.y>0?1:stationCount-1))%stationCount;choose(next);}
void returnHome(){active=true;returning=true;travelling=false;confirm=false;travelTime=.51f;titleTime=0;origin=-1;entered=false;}
}

namespace harbour {
// Draw original split pictogram atlas in the same native-resolution HUD
// batch as the rest of the interface. Field 997 is used only by this page.
void gradient(float x,float y,float w,float h,vec4 a,vec4 b){
    auto p=[&](vec2 at,vec4 c){return hud::Point{at,vec2(-1),c,0};};
    const auto A=p({x,y},a),B=p({x+w,y},a),C=p({x+w,y+h},b),D=p({x,y+h},b);
    hud::stream.insert(hud::stream.end(),{A,B,C,A,C,D});
}
void disk(float x,float y,float r,vec4 c){hud::quad({x-r,y-r},{x+r,y-r},{x+r,y+r},{x-r,y+r},c,vec2(0),vec2(1),998.f);}
void icon(int tile,float x,float y,float size,vec4 tint,float angle=0,float stretch=1.f){
    if(tint.a<.002f||size<1)return;
    float w=size*(56.f/48.f)*stretch*.5f,h=size*(56.f/48.f)*.5f,a=radians(angle),co=cosf(a),si=sinf(a);
    auto p=[&](float px,float py){return vec2(x+co*px-si*py,y+si*px+co*py);};
    float u=(tile%8)*.125f,v=1.f-float(tile/8)/6.f;
    hud::quad(p(-w,-h),p(w,-h),p(w,h),p(-w,h),tint,{u,v},{u+.125f,v-1.f/6.f},997.f);
}
void pictogram(int j,vec2 at,float size,float focus,float beat,float alpha){
    vec4 ink=mix(vec4(.89f,.95f,1,alpha),vec4(.039f,.098f,.22f,alpha),smooth((focus-.25f)/.46f));
    vec4 red=mix(ink,vec4(.929f,.20f,.141f,alpha),focus);
    float swing=sinf(beat*3.14159265f),settle=sinf(beat*6.2831853f)*swing,x=at.x,y=at.y;
    if(j==10){
        float s=size/48;for(int i=0;i<14;i++){float a=i*3.14159265f/14,b=(i+1)*3.14159265f/14;hud::line({x+17*s*cosf(a),y-17*s*sinf(a)},{x+17*s*cosf(b),y-17*s*sinf(b)},3.7f*s,ink);}
        for(int side:{-1,1})hud::rect(x+(16*side-4)*s,y-4*s,8*s,16*s,ink);
        hud::line({x+16*s,y+10*s},{x+12*s,y+16*s},3*s,ink);hud::rect(x,y+14*s,13*s,3*s,ink);hud::rect(x-5*s,y+12*s,10*s,7*s,red);return;
    }
    if(j!=2&&j!=3&&j!=8&&j!=9)icon(j,x,y,size,ink);
    switch(j){
        case 0:icon(10,x-12*size/48.f*.16f*settle,y,size,ink,5*settle,1-.16f*settle);break;
        case 1:icon(11,x,y-swing*size*.057f,size,ink);icon(21,x,y,size,red);break;
        case 2:icon(12,x-size*.19f*settle,y,size,ink);icon(22,x,y,size,red);break;
        case 3:icon(13,x,y,size,ink,-133*(1-ease(beat)));icon(23,x,y,size,red);break;
        case 4:icon(14,x,y-swing*size*.045f,size,ink,8*settle);icon(24,x,y-swing*size*.045f,size,red,8*settle);break;
        case 5:icon(25,x,y,size,red,312*(1-smooth(beat)));break;
        case 6:icon(26,x+swing*size*.081f,y,size,red);break;
        case 7:icon(27,x,y,size,red,245*(ease(beat)-1));break;
        case 8:icon(18,x,y,size,ink,50*settle);icon(28,x,y,size,red,50*settle);break;
        case 9:icon(19,x,y+size*.042f*settle,size,ink);icon(29,x,y+size*.042f*settle,size,red);break;
    }
}
void destination(int j,float alpha){
    float appear=ease((clock-.026f*j)/.53f),amount=alpha*appear;if(amount<.002f)return;
    float a=smooth(lift[j]),arc=lift[j]-1;arc=1+arc*arc*(2.22f*arc+1.22f);
    float beat=j==place?clamp(titleTime/.71f,0.f,1.f):1.f;
    vec2 at=positions[j];at.y+=(-7*arc+(1-appear)*17)*2/3.f;
    float size=(71+18*arc)*(.9f+.1f*appear)*2/3.f;
    disk(at.x,at.y+2.38f,size*.501f,vec4(.027f,.078f,.15f,.24f*amount));
    disk(at.x,at.y,size*.5f,mix(vec4(.039f,.098f,.22f,.92f*amount),vec4(.93f,.96f,.99f,amount),a));
    icon(40,at.x,at.y,size*1.023f,vec4(1,1,1,.29f*(1-a)*amount));
    if(a>.003f){float w=(size+7.33f)*1.044f;icon(40,at.x,at.y,w,vec4(1,1,1,.94f*a*amount));icon(41,at.x,at.y,w,vec4(.929f,.20f,.141f,a*amount),-31-112*(1-ease(beat)));}
    pictogram(j,at,size*.627f,a,beat,amount);
    float y=at.y+size*.5f+20.f;float w=hud::measure(titles[j],15,hud::Medium)+22;
    if(j==place)hud::rect(at.x-w*.5f,y-15,w,21,vec4(.027f,.078f,.15f,.73f*amount));
    hud::outline=true;hud::center(titles[j],at.x,y,15.f+.5f*a,vec4(1,1,1,amount),hud::Medium);hud::outline=false;
}
void detail(int j,char *s,size_t cap){
    const auto &m=models[selectedCar];
    switch(j){
        case 0:snprintf(s,cap,"%s  /  %s",circuits[options.circuit].info.title,kinds[options.kind]);break;
        case 1:{int total=0;for(int i=0;i<modelCount;++i)total+=models[i].copies;snprintf(s,cap,"收藏 %d 辆     %s  /  方案 %c",total,m.names.code,'A'+activeSlot);break;}
        case 2:snprintf(s,cap,"%d 款车型  /  原厂目录",modelCount);break;
        case 3:snprintf(s,cap,"%s  /  动力、悬挂与车身套件",m.names.code);break;
        case 4:snprintf(s,cap,"18 组锦标赛  /  选择参赛车辆");break;
        case 5:snprintf(s,cap,"%s  /  全景赏车",m.names.code);break;
        case 6:snprintf(s,cap,"车漆、拉花与轮圈配色");break;
        case 7:snprintf(s,cap,"个人圈速  /  车辆、赛道、天气、时段");break;
        case 8:snprintf(s,cap,"100 节驾照课程  /  48 档赛道基准");break;
        case 9:snprintf(s,cap,"改装整车与专属套件");break;
        default:snprintf(s,cap,"B-Spec  /  指挥生涯");break;
    }
}
void ui(){
    using namespace hud;float show=1-smooth(travelTime/.34f),nav=1-smooth((travelTime-.09f)/.359f);const vec4 dark(.027f,.078f,.145f,.87f*nav);
    gradient(0,0,1280,148,dark,vec4(dark.r,dark.g,dark.b,0));gradient(0,485,1280,235,vec4(0,0,0,0),vec4(.017f,.045f,.08f,.90f*show));
    rect(42,26,5,21,vec4(1,.27f,.20f,nav),7);text("SimGT",57,47,30,vec4(1,1,1,nav),Italic);text("NX",118,45,20,vec4(1,1,1,nav),Italic);
    rect(155,19,1,34,vec4(1,1,1,.27f*nav));
    const auto&m=models[selectedCar];char s[192];
    text(m.names.make,176,30,13,vec4(.90f,.94f,.98f,nav));text(m.names.label,176,51,fitSize(m.names.label,302,23,Headline),vec4(1,1,1,nav),Headline);
    rect(487,19,1,34,vec4(1,1,1,.22f*nav));snprintf(s,sizeof s,"PP %d",activePP?activePP:m.pp);text(s,500,43,22,vec4(1,.80f,.4f,nav),Headline);
    if(market[3][0])snprintf(s,sizeof s,"%s PS",market[3]);else snprintf(s,sizeof s,"%d PS",m.hp);text(s,612,42,19,vec4(1,1,1,nav),Medium);
    text("R3 车手资料",728,42,18,vec4(1,1,1,nav),Medium);icon(30,715,35,24,vec4(1,1,1,nav));
    icon(4,857,35,22,vec4(1,1,1,nav));icon(14,857,35,22,vec4(1,1,1,nav));snprintf(s,sizeof s,"%02d",ledger.wins);text(s,875,43,20,vec4(1,1,1,nav));
    rect(918,19,1,34,vec4(1,1,1,.22f*nav));snprintf(s,sizeof s,"Cr. %lld",ledger.credits);right(s,1127,43,26,vec4(1,1,1,nav),Headline);
    icon(31,1178,34,27,vec4(1,1,1,nav));icon(32,1230,34,27,vec4(1,1,1,nav));
    for(int i=0;i<stationCount;++i)if(i!=place)destination(i,show);destination(place,1-smooth((travelTime-.075f)/.274f));
    detail(place,s,sizeof s);float t=ease(titleTime/.319f)*show;
    text(quarters[place],52,592,19,vec4(.85f,.93f,1,t),Inter);text(titles[place],51,635,32,vec4(1,1,1,t),Medium);text(s,53,671,18,vec4(.88f,.95f,1,t));
    right("− 设置      十字键 移动      A 进入      B 退出",1228,677,18,vec4(1,1,1,show),Medium);
    if(travelTime>.403f)rect(0,0,1280,720,vec4(.008f,.016f,.029f,.957f*smooth((travelTime-.403f)/.178f)));
    if(confirm){rect(0,0,1280,720,vec4(.003,.012,.026,.74));rect(319,224,642,260,vec4(.013,.035,.058,1));rect(319,224,642,4,teal);
        text("退出游戏",357,298,32,white,Headline);text("车库、圈速和锦标赛进度自动保存。",357,357,22,ice);text("A 保存并退出      B 取消",357,441,22,teal,Medium);}
    glUseProgram(hudProgram);glActiveTexture(GL_TEXTURE2);glBindTexture(GL_TEXTURE_2D,icons);set(hudProgram,"homeIcons",2);glActiveTexture(GL_TEXTURE0);flush();
}
void openSettings(){settings=true;settingRow=0;globalDraft={portableHeight,consoleHeight,manualAA,fastPlay,options};}
void settingsUI(){
    using namespace hud;rect(0,0,1280,720,vec4(.004,.013,.024,.73));rect(241,35,798,651,vec4(.012,.033,.058,1));rect(241,35,798,4,teal);
    text("游戏设定",276,101,36,white,Headline);text("本次运行 · 确认后生效",276,132,19,ice);
    const char* names[]={"掌机 3D 分辨率","底座 3D 分辨率","抗锯齿","掌机运行档位","自动挡","ABS","牵引力控制","车身稳定控制","转向辅助","过弯辅助","制动辅助"};
    auto size=[](int h){return h==0?"自动":h==540?"540p":"720p";};
    const auto& g=globalDraft;const auto& aid=g.driving.aid;
    const char* values[]={size(g.portable),size(g.console),g.aa==1?"关闭":g.aa==2?"开启":"高",g.fast?"性能":"标准",aid[0]?"开启":"关闭",aid[1]?"开启":"关闭",assistLevels[aid[2]],assistLevels[aid[3]],assistLevels[aid[4]],slowing[aid[5]],slowing[aid[6]]};
    for(int i=0;i<11;++i){float y=154+42*i;if(i==settingRow){rect(263,y,753,40,vec4(.018,.186,.212,1));rect(263,y,4,40,teal);}text(names[i],282,y+28,21,i==settingRow?teal:ice,Medium);right(values[i],994,y+28,22,white,Medium);}
    text("← → 调整       X 恢复默认       A 确定       B 取消",282,658,20,ice);
    flush();
}
void archiveUI(){
    using namespace hud;auto &a=archivePanel;
    rect(0,0,1280,720,vec4(.003,.012,.025,.77));rect(70,39,1140,642,vec4(.013,.036,.058,1));rect(70,39,1140,4,teal);
    text("圈速档案",105,98,37,white,Headline);text(a.lines[3],108,132,20,ice);
    for(int i=0;i<3;++i){float x=107+i*355;rect(x,151,338,62,i==a.row?vec4(.019,.182,.201,1):vec4(.025,.069,.095,1));text(a.lines[i],x+14,190,fitSize(a.lines[i],306,23,Medium),i==a.row?teal:white,Medium);}
    for(int i=0;i<16;++i){float x=106+554*(i/8),y=233+47*(i%8);rect(x,y,528,45,(i%2)?vec4(.019,.05,.074,1):vec4(.025,.066,.092,1));text(a.lines[4+2*i],x+14,y+31,fitSize(a.lines[4+2*i],335,22,Medium),white);right(a.lines[5+2*i],x+508,y+31,23,teal,Headline);}
    text("↑ ↓ 条件   ← → 选择   L/R 换车   X 当前车辆   B 返回",108,658,18,ice);flush();
}
void showcaseUI(){if(hideUI)return;using namespace hud;rect(27,30,286,78,vec4(.012,.034,.057,.85));text("摄影棚 · 全景赏车",46,77,28,white,Medium);rect(31,629,1218,53,vec4(.013,.036,.057,.89));text("摇杆 旋转    ZL/ZR 缩放    R3 自动旋转    X 隐藏界面    Y 灯光    B 返回",50,663,21,ice);flush();}
void render(float dt,bool beforeHud,int filterMode){
    frame(dt);batches=triangles=0;
    glBindFramebuffer(GL_FRAMEBUFFER,framebuffer);glViewport(0,0,width,height);glClear(GL_COLOR_BUFFER_BIT|GL_DEPTH_BUFFER_BIT);
    draw();glBindFramebuffer(GL_FRAMEBUFFER,output);glViewport(0,0,screen.width,screen.height);
    glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,::scene);
    glBindVertexArray(vao);glUseProgram(resolveProgram);set(resolveProgram,"pixel",vec2(1.f/width,1.f/height));set(resolveProgram,"fade",-1.f);set(resolveProgram,"filterMode",filterMode);glDrawArrays(GL_TRIANGLES,0,3);
    if(!beforeHud)ui();
}
}
