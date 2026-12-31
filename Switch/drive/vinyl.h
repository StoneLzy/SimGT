// Original Vinyl.shader and PaintZones.cginc port. Once-per-change bake;
// no per-car, per-frame RT allocation, and no modification to stock meshes.
namespace vinyl {
GLuint letters=0,atlas=0,fbo=0,programID=0,vao=0,vbo=0;
bool active=false;vec3 dimensions{},bonnet{},canopy{},accent{},alloy{},caliper{};
float bias=0,bn=0,cp=0,alloyOn=0,caliperOn=0,flakes=0,clearcoat=0;
int finishMode=0,stripes=0,number=0,rimFinish=0;
void style(int a,int wheel,int brake,int finish,int stripe,int no,int flake,int clear,int rim){
    accent=vec3(((a>>16)&255)/255.f,((a>>8)&255)/255.f,(a&255)/255.f);accent=pow(accent,vec3(2.2f));
    alloyOn=wheel>0;caliperOn=brake>0;
    alloy=alloyOn?driverStudio::dye(wheel-1):vec3(0);
    caliper=caliperOn?driverStudio::dye(brake-1):vec3(0);
    finishMode=clamp(finish,0,4);stripes=clamp(stripe,0,6);number=clamp(no,0,99);
    flakes=clamp(flake*.01f,0.f,1.01f);clearcoat=clamp(clear*.0037f,-.13f,.13f);rimFinish=clamp(rim,0,4);
}
constexpr int extent=1024;
static const char* vs=R"glsl(
layout(location=0) in vec2 pos;
layout(location=1) in vec2 clip;
layout(location=2) in vec4 shape;
layout(location=3) in vec4 ink;
out vec2 uv;out vec4 symbol,c;
void main(){gl_Position=vec4(pos*2.-1.,0.,1.);uv=clip;symbol=shape;c=ink;}
)glsl";
static const char* fs=R"glsl(
uniform sampler2D glyphMap;
in vec2 uv;in vec4 symbol,c;out vec4 color;
float soften(float v){return clamp(.5-v/max(.0001,fwidth(v)),0.,1.);}
void main(){
    vec2 p=symbol.xy,b=abs(p);float x=p.x,y=p.y,s=symbol.z,d=max(b.x,b.y)-1.,a=1.;
    if(s==1.)d=length(p)-.99;
    else if(s==2.)d=b.y+.5*x-.5;
    else if(s==3.)d=abs(y-.58*x-sign(x)*-.2)-.205;
    else if(s==4.)d=abs(.6+x-1.18*b.y)-.39;
    else if(s==5.)a=step(.5,fract(floor(5.*x)*.5+floor(2.*y)*.5));
    else if(s==6.)d=abs(length(p)-.862)-.129;
    else if(s==7.){float q=atan(x,y),f=abs(fract(q*.7957747+.5)-.5)*6.2831853;d=length(p)*(cos(f*.2)+2.12*sin(f*.2))-.98;}
    else if(s==8.)d=abs(fract((x-y*.25)*2.)-.5)-.245;
    else if(s==9.)d=b.x+b.y-1.;
    else if(s==10.)d=max(.88*b.x-y-.97,b.x+.12*y*y-.95);
    else if(s==11.)d=max(.12-y,abs(length(p)-.86)-.128);
    else if(s==12.)d=min(b.x,b.y)-.293;
    else if(s==13.)a=.5-.5*x;
    else if(s==14.){float id=symbol.w;vec2 cell=vec2(mod(id,8.),5.-floor(id/8.));a=texture(glyphMap,(cell+.5+.48*p)/vec2(8.,6.)).r;}
    vec2 edge=min(uv,1.-uv);if(min(edge.x,edge.y)<.004)discard;
    float opacity=soften(d)*c.a*a;color=vec4(c.rgb*opacity,opacity);
}
)glsl";
vec3 decode(int c){return driverStudio::dye(c-1);}
void release(){
    if(letters)glDeleteTextures(1,&letters);if(atlas)glDeleteTextures(1,&atlas);
    if(fbo)glDeleteFramebuffers(1,&fbo);if(programID)glDeleteProgram(programID);
    if(vao)glDeleteVertexArrays(1,&vao);if(vbo)glDeleteBuffers(1,&vbo);
    letters=atlas=fbo=programID=vao=vbo=0;active=false;
}
bool init(const unsigned char* p,int n){
    if(programID)return true;
    if(!p||n<=0)return false;
    png_image img{};img.version=PNG_IMAGE_VERSION;
    if(!png_image_begin_read_from_memory(&img,p,n))return false;
    if(img.width!=768||img.height!=768){png_image_free(&img);return false;}
    img.format=PNG_FORMAT_RGBA;vector<unsigned char> rgba(PNG_IMAGE_SIZE(img)),alpha(size_t(img.width)*img.height);
    if(!png_image_finish_read(&img,nullptr,rgba.data(),0,nullptr)){png_image_free(&img);return false;}
    for(unsigned y=0;y<img.height;++y)for(unsigned x=0;x<img.width;++x)
        alpha[(img.height-1-y)*img.width+x]=rgba[(size_t(y)*img.width+x)*4+3];
    glActiveTexture(GL_TEXTURE0);glGenTextures(1,&letters);glBindTexture(GL_TEXTURE_2D,letters);
    glTexImage2D(GL_TEXTURE_2D,0,GL_R8,img.width,img.height,0,GL_RED,GL_UNSIGNED_BYTE,alpha.data());png_image_free(&img);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
    glGenTextures(1,&atlas);glBindTexture(GL_TEXTURE_2D,atlas);
    glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA8,extent,extent,0,GL_RGBA,GL_UNSIGNED_BYTE,nullptr);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR_MIPMAP_LINEAR);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
    glGenFramebuffers(1,&fbo);glBindFramebuffer(GL_FRAMEBUFFER,fbo);glFramebufferTexture2D(GL_FRAMEBUFFER,GL_COLOR_ATTACHMENT0,GL_TEXTURE_2D,atlas,0);
    if(glCheckFramebufferStatus(GL_FRAMEBUFFER)!=GL_FRAMEBUFFER_COMPLETE){glBindFramebuffer(GL_FRAMEBUFFER,output);release();return false;}
    programID=program(vs,fs);if(!programID){glBindFramebuffer(GL_FRAMEBUFFER,output);release();return false;}
    glGenVertexArrays(1,&vao);glBindVertexArray(vao);glGenBuffers(1,&vbo);glBindBuffer(GL_ARRAY_BUFFER,vbo);
    for(int i=0;i<4;i++){glEnableVertexAttribArray(i);glVertexAttribPointer(i,i<2?2:4,GL_FLOAT,GL_FALSE,48,(void*)(uintptr_t)(i==0?0:i==1?8:i==2?16:32));}
    glBindFramebuffer(GL_FRAMEBUFFER,output);return glGetError()==GL_NO_ERROR;
}
bool bake(const float* p,int n,float wide,float high,float length,float offset,int b,int c){
    if(n<0||n>48*2*19*6||n%3||wide<=0||high<=0||length<=0)return false;
    dimensions=vec3(wide,high,length);bias=offset;bn=b>0?1.f:0.f;cp=c>0?1.f:0.f;
    bonnet=bn?decode(b):vec3(0);canopy=cp?decode(c):vec3(0);
    active=n>0;
    if(!active)return true;
    if(!p||!programID)return false;
    glBindFramebuffer(GL_FRAMEBUFFER,fbo);glViewport(0,0,extent,extent);
    glDisable(GL_DEPTH_TEST);glClearColor(0,0,0,0);glClear(GL_COLOR_BUFFER_BIT);
    glEnable(GL_BLEND);glBlendFunc(GL_ONE,GL_ONE_MINUS_SRC_ALPHA);
    glUseProgram(programID);set(programID,"glyphMap",0);glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,letters);
    glBindVertexArray(vao);glBindBuffer(GL_ARRAY_BUFFER,vbo);glBufferData(GL_ARRAY_BUFFER,size_t(n)*12*sizeof(float),p,GL_DYNAMIC_DRAW);
    glDrawArrays(GL_TRIANGLES,0,n);glDisable(GL_BLEND);
    glBindFramebuffer(GL_FRAMEBUFFER,output);glViewport(0,0,screen.width,screen.height);
    glBindTexture(GL_TEXTURE_2D,atlas);glGenerateMipmap(GL_TEXTURE_2D);
    return glGetError()==GL_NO_ERROR;
}
void use(GLuint p,bool player){
    bool a=player&&active;
#ifndef __SWITCH__
    if(getenv("NX_DISABLE_VINYL"))a=false;
#endif
    set(p,"panelFlags",player?vec3(a?1.f:0.f,bn,cp):vec3(0));
    set(p,"panelDimensions",dimensions);set(p,"panelBias",bias);
    set(p,"bonnetPaint",bonnet);set(p,"canopyPaint",canopy);
    set(p,"accentPaint",accent);set(p,"alloyPaint",alloy);set(p,"caliperPaint",caliper);
    set(p,"finishMode",player?finishMode:0);set(p,"stripeMode",player?stripes:0);
    set(p,"paintNumber",number);set(p,"rimFinish",player?rimFinish:0);
    set(p,"flakeAmount",player?flakes:0.f);set(p,"coatClear",player?clearcoat:0.f);
    set(p,"accessoryPigments",player?vec2(alloyOn,caliperOn):vec2(0));
    if(player&&stripes>=4&&driverStudio::digits){glActiveTexture(GL_TEXTURE7);glBindTexture(GL_TEXTURE_2D,driverStudio::digits);set(p,"paintNumbers",7);glActiveTexture(GL_TEXTURE0);}

    if(a){glActiveTexture(GL_TEXTURE6);glBindTexture(GL_TEXTURE_2D,atlas);set(p,"transferMap",6);glActiveTexture(GL_TEXTURE0);}
}
}
