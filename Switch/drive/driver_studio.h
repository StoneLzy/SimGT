// Original SimGT Overalls.sgmesh (SGM3), used by desktop DriverStudio.
// This independent portrait target never changes the car/track frame or
// their native MSAA/AA settings.
namespace driverStudio {
struct Piece {GLuint vao=0,vbo=0,ebo=0;GLuint count=0;int mode=0;vec3 pivot{};};
vector<Piece> parts;
GLuint shader=0,fbo=0,col=0,depth=0,digits=0;
bool multisample=false;
float yaw=24.f,turn=24.f,zoom=.56f,goal=.56f;
int number=7;
bool available=false;
constexpr int baseW=384,baseH=294;
int w=0,h=0;
static const char* vs=R"glsl(
layout(location=0) in vec3 pos;
layout(location=1) in vec3 normal;
layout(location=2) in vec4 tint;
uniform mat4 vp,model;
out vec3 p,n,v,world;
void main(){vec4 q=model*vec4(pos,1.);p=pos;n=mat3(model)*normal;v=tint.rgb;world=q.xyz;gl_Position=vp*q;}
)glsl";
static const char* fs=R"glsl(
in vec3 p,n,v,world;
out vec4 color;
uniform int mode,pattern,no;
uniform vec3 baseDye,trimDye,accentDye,eye;
uniform sampler2D numbers;
float digit(int d,vec2 uv){return textureGrad(numbers,vec2((float(d)+uv.x)*.1,uv.y),dFdx(uv)*vec2(.1,1.),dFdy(uv)*vec2(.1,1.)).r;}
vec3 colour(){
    vec3 c=pow(v,vec3(2.2));
    if(mode==2)return baseDye;
    if(v.g>.62&&v.r>.46&&v.b<.48)return accentDye;
    if(mode==1){
        if(v.b<.44)return c;
        vec3 dye=baseDye;float a=abs(p.x),t=atan(p.x,p.z+.009),d=.2;
        if(pattern==1)d=abs(a-.034)-.015;
        if(pattern==2)d=abs(p.y+.057*sin(2.*t+1.36)-.02)-.024;
        if(pattern==3)d=abs(p.y+.117*abs(abs(t)-1.55)-.061)-.027;
        if(pattern==4 && abs(p.y-.055)<.074)dye=mix(dye,accentDye,mod(floor((t+3.141593)*5.093)+floor((p.y+.244)*35.),2.));
        if(pattern==5)d=abs(p.y+.023*p.z-.083)-.019;
        float w=max(.00034,fwidth(d));
        dye=mix(dye,accentDye,1.-smoothstep(-w,w,d));
        dye=mix(dye,trimDye,1.-smoothstep(.0016-w,.0016+w,abs(d-.0065)));
        vec2 badge=vec2(p.x,p.y-.009);float r=length(badge);
        if(p.z<-.084&&r<.0656){
            vec2 uv=vec2(badge.x/.036+1.,.5+badge.y/.057);
            float mark=0.;if(uv.x>=0.&&uv.x<=2.&&uv.y>=0.&&uv.y<=1.)mark=digit(uv.x<1.?no/10:no%10,vec2(fract(uv.x),uv.y));
            dye=mix(dye,accentDye,1.-smoothstep(.052,.053,r));
            dye=mix(dye,mix(vec3(.896,.889,.868),vec3(.011,.015,.021),mark),1.-smoothstep(.049,.05,r));
        }
        return dye;
    }
    if(mode==3)return c;
    if(v.r>.67&&v.g>.68&&v.b>.65)return trimDye;
    if(v.b>.168&&v.b>v.r*1.19&&v.r<.29)return baseDye*clamp(v.g/.183,.56,1.37);
    return c;
}
void main(){
    vec3 N=normalize(n),V=normalize(eye-world);
    vec3 L=normalize(vec3(.35,.65,1.)),R=normalize(vec3(-.65,.45,-.8));
    float a=max(dot(N,L),0.),b=max(dot(N,R),0.);
    float sheen=pow(max(dot(N,normalize(L+V)),0.),mode==2?46.:mode==1?68.:15.);
    float rim=pow(1.-abs(dot(N,V)),2.8);
    vec3 c=colour()*(vec3(.35,.42,.5)+a*vec3(.78,.82,.84)+.40*b*vec3(.76,.87,1.));
    c+=sheen*(mode<3?.42:.07)*vec3(.77,.88,1.)+rim*(mode<3?.07:.035);
    color=vec4(pow(clamp(c,vec3(0.),vec3(1.)),vec3(1./2.2)),1.);
}
)glsl";
void release(){
    for(auto &p:parts){glDeleteVertexArrays(1,&p.vao);glDeleteBuffers(1,&p.vbo);glDeleteBuffers(1,&p.ebo);}
    parts.clear();
    if(shader)glDeleteProgram(shader);
    if(fbo)glDeleteFramebuffers(1,&fbo);
    if(col){if(multisample)glDeleteRenderbuffers(1,&col);else glDeleteTextures(1,&col);}
    if(digits)glDeleteTextures(1,&digits);
    if(depth)glDeleteRenderbuffers(1,&depth);
    fbo=col=depth=shader=digits=0;w=h=0;available=false;
}
bool uploadNumbers(const unsigned char* p,int n){
    if(digits)return true;
    if(!p||n<=0)return false;
    png_image img{};img.version=PNG_IMAGE_VERSION;
    if(!png_image_begin_read_from_memory(&img,p,n))return false;
    if(img.width!=2000||img.height!=298){png_image_free(&img);return false;}
    img.format=PNG_FORMAT_RGBA;vector<unsigned char> rgba(PNG_IMAGE_SIZE(img)),alpha(size_t(img.width)*img.height);
    if(!png_image_finish_read(&img,nullptr,rgba.data(),0,nullptr)){png_image_free(&img);return false;}
    for(unsigned y=0;y<img.height;++y)for(unsigned x=0;x<img.width;++x)
        alpha[(img.height-1-y)*img.width+x]=rgba[(size_t(y)*img.width+x)*4+3];
    glActiveTexture(GL_TEXTURE0);glGenTextures(1,&digits);glBindTexture(GL_TEXTURE_2D,digits);
    glTexImage2D(GL_TEXTURE_2D,0,GL_R8,img.width,img.height,0,GL_RED,GL_UNSIGNED_BYTE,alpha.data());
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR_MIPMAP_LINEAR);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);glGenerateMipmap(GL_TEXTURE_2D);
    png_image_free(&img);return glGetError()==GL_NO_ERROR;
}
bool upload(const unsigned char* src,int bytes){
    if(available)return true;
    if(!src||bytes<8||memcmp(src,"SGM3",4))return false;
    const unsigned char* p=src+4,*end=src+bytes;
    auto read=[&](void* dst,size_t n){if(size_t(end-p)<n)return false;memcpy(dst,p,n);p+=n;return true;};
    auto label=[&](std::string& s){uint16_t n=0;if(!read(&n,2)||n>128||end-p<n)return false;s.assign(reinterpret_cast<const char*>(p),n);p+=n;return true;};
    uint32_t count=0;if(!read(&count,4)||count!=6)return false;
    for(uint32_t i=0;i<count;++i){
        Piece part;std::string name,mat;float a[3];uint32_t n,t;
        if(!label(name)||!label(mat)||!read(a,12)||!read(&n,4)||!read(&t,4)||!n||!t||n>65535||t>100000){release();return false;}
        part.pivot=vec3(a[0],a[1],a[2]);part.mode=name=="Helmet"?1:name=="Visor"?2:name=="Gasket"?3:name=="Gauntlets"?4:name=="Overalls"?6:7;
        size_t vbytes=size_t(n)*36,ibytes=size_t(t)*12;
        if(size_t(end-p)<vbytes+ibytes){release();return false;}
        for(size_t j=0;j<ibytes;j+=4){uint32_t idx;memcpy(&idx,p+vbytes+j,4);if(idx>=n){release();return false;}}
        glGenVertexArrays(1,&part.vao);glBindVertexArray(part.vao);
        glGenBuffers(1,&part.vbo);glBindBuffer(GL_ARRAY_BUFFER,part.vbo);glBufferData(GL_ARRAY_BUFFER,vbytes,p,GL_STATIC_DRAW);p+=vbytes;
        for(int a=0;a<3;a++){glEnableVertexAttribArray(a);glVertexAttribPointer(a,a==2?4:3,a==2?GL_UNSIGNED_BYTE:GL_FLOAT,a==2,36,(void*)(uintptr_t)(a*12));}
        glGenBuffers(1,&part.ebo);glBindBuffer(GL_ELEMENT_ARRAY_BUFFER,part.ebo);
        glBufferData(GL_ELEMENT_ARRAY_BUFFER,ibytes,p,GL_STATIC_DRAW);p+=ibytes;part.count=t*3;parts.push_back(part);
    }
    if(p!=end || !(shader=program(vs,fs))||glGetError()!=GL_NO_ERROR){release();return false;}
    available=true;return true;
}
bool target(bool forceSingle=false){
    int nw=int(baseW*screen.scale()+.5f),nh=int(baseH*screen.scale()+.5f);
    if(fbo&&w==nw&&h==nh)return true;
    if(fbo){glDeleteFramebuffers(1,&fbo);if(multisample)glDeleteRenderbuffers(1,&col);else glDeleteTextures(1,&col);glDeleteRenderbuffers(1,&depth);}
    w=nw;h=nh;glGenFramebuffers(1,&fbo);glBindFramebuffer(GL_FRAMEBUFFER,fbo);
    GLint limit=0;glGetIntegerv(GL_MAX_SAMPLES,&limit);
    multisample=!forceSingle&&limit>=2;
#ifdef __SWITCH__
    multisample=multisample&&glRenderbufferStorageMultisample&&glBlitFramebuffer;
#endif
    if(multisample){
        glGenRenderbuffers(1,&col);glBindRenderbuffer(GL_RENDERBUFFER,col);
        glRenderbufferStorageMultisample(GL_RENDERBUFFER,2,GL_RGBA8,w,h);
        glFramebufferRenderbuffer(GL_FRAMEBUFFER,GL_COLOR_ATTACHMENT0,GL_RENDERBUFFER,col);
    }else{
        glGenTextures(1,&col);glBindTexture(GL_TEXTURE_2D,col);glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA8,w,h,0,GL_RGBA,GL_UNSIGNED_BYTE,nullptr);
        glFramebufferTexture2D(GL_FRAMEBUFFER,GL_COLOR_ATTACHMENT0,GL_TEXTURE_2D,col,0);
    }
    glGenRenderbuffers(1,&depth);glBindRenderbuffer(GL_RENDERBUFFER,depth);
    if(multisample)glRenderbufferStorageMultisample(GL_RENDERBUFFER,2,GL_DEPTH_COMPONENT24,w,h);
    else glRenderbufferStorage(GL_RENDERBUFFER,GL_DEPTH_COMPONENT24,w,h);
    glFramebufferRenderbuffer(GL_FRAMEBUFFER,GL_DEPTH_ATTACHMENT,GL_RENDERBUFFER,depth);
    bool ok=glCheckFramebufferStatus(GL_FRAMEBUFFER)==GL_FRAMEBUFFER_COMPLETE&&glGetError()==GL_NO_ERROR;
    if(!ok){
        bool retry=multisample;
        glDeleteFramebuffers(1,&fbo);if(multisample)glDeleteRenderbuffers(1,&col);else glDeleteTextures(1,&col);glDeleteRenderbuffers(1,&depth);
        fbo=col=depth=0;w=h=0;
        while(glGetError()!=GL_NO_ERROR){}
        if(retry)return target(true);
    }
    return ok;
}
vec3 dye(int value){return pow(vec3((value>>16)&255,(value>>8)&255,value&255)/255.f,vec3(2.2f));}
void move(const Input& i){
    turn+=i.x*3.0f;goal=clamp(goal+(i.gas-i.brake)*.016f,0.f,1.f);
}
bool show(){
    if(!available||!digits)return false;
    if(!target()){glBindFramebuffer(GL_FRAMEBUFFER,output);return false;}
    glBindFramebuffer(GL_FRAMEBUFFER,fbo);glViewport(0,0,w,h);
    glDisable(GL_BLEND);glEnable(GL_DEPTH_TEST);glDepthMask(GL_TRUE);glDisable(GL_CULL_FACE);
    glClearColor(.027f,.072f,.098f,1);glClear(GL_COLOR_BUFFER_BIT|GL_DEPTH_BUFFER_BIT);
    // Same original portrait view range and rear/front pivot; simple light
    // rig keeps the original authored gear mesh and colour parameters.
    yaw=mix(yaw,turn,.30f);zoom=mix(zoom,goal,.30f);
    float aim=zoom<.55f?mix(.744f,1.382f,zoom/.55f):mix(1.382f,1.68f,(zoom-.55f)/.45f);
    float tall=zoom<.55f?mix(2.76f,1.203f,zoom/.55f):mix(1.203f,.60f,(zoom-.55f)/.45f);
    vec3 focus(0,aim,0),cam=focus+normalize(vec3(0,.059f,1))*tall*1.99f;
    mat4 vp=perspective(2.f*atan(.5f/1.99f),float(w)/h,.048f,16.f)*lookAt(cam,focus,vec3(0,1,0));
    mat4 model=rotate(mat4(1),radians(yaw),vec3(0,1,0));
    glUseProgram(shader);glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,digits);set(shader,"numbers",0);set(shader,"vp",vp);set(shader,"eye",cam);
    const auto& d=driverIdentity;set(shader,"pattern",d.colors[6]);set(shader,"no",number);
    set(shader,"accentDye",dye(d.colors[1]));set(shader,"trimDye",dye(d.colors[4]));
    for(const auto& part:parts){
        auto m=model;if(part.mode<=3)m=translate(m,part.pivot);
        set(shader,"model",m);set(shader,"mode",part.mode);
        set(shader,"baseDye",dye(d.colors[part.mode==1?0:part.mode==2?2:part.mode==4?5:3]));
        glBindVertexArray(part.vao);glDrawElements(GL_TRIANGLES,part.count,GL_UNSIGNED_INT,nullptr);
    }
    // UI remains native-sized independent of the main scene. A strict small
    // destination region leaves the title and plate controls outside portrait.
    glDisable(GL_DEPTH_TEST);
    glBindFramebuffer(GL_READ_FRAMEBUFFER,fbo);glBindFramebuffer(GL_DRAW_FRAMEBUFFER,output);
    float scale=screen.scale();int x=int(130*scale+.5f),y=int((720-494)*scale+.5f);
    glBlitFramebuffer(0,0,w,h,x,y,x+w,y+h,GL_COLOR_BUFFER_BIT,GL_NEAREST);
    glBindFramebuffer(GL_FRAMEBUFFER,output);glViewport(0,0,screen.width,screen.height);
    return glGetError()==GL_NO_ERROR;
}
}
