#include "platform.h"
Presentation screen;
#ifdef __SWITCH__
static EGLDisplay display;
static EGLContext context;
static EGLSurface surface;
static EGLConfig config;
static bool makeOutput(int w,int h) {
    NWindow *win=nwindowGetDefault();
    if(R_FAILED(nwindowSetDimensions(win,w,h)))return false;
    surface=eglCreateWindowSurface(display,config,win,nullptr);
    if(!surface)return false;
    if(!eglMakeCurrent(display,surface,surface,context)){
        eglDestroySurface(display,surface);surface=EGL_NO_SURFACE;
        return false;
    }
    eglSwapInterval(display,1);
    u32 actualW=0,actualH=0;
    if(R_FAILED(nwindowGetDimensions(win,&actualW,&actualH)) || actualW!=u32(w) || actualH!=u32(h)){
        eglMakeCurrent(display,EGL_NO_SURFACE,EGL_NO_SURFACE,EGL_NO_CONTEXT);
        eglDestroySurface(display,surface);surface=EGL_NO_SURFACE;
        return false;
    }
    screen={w,h};
    return true;
}
bool selectDisplay(bool tv){
    const int h=tv?1080:720;
    static int requested=0;
    if(surface && requested==h)return true;
    if(surface){
        // libnx rejects dimension changes while buffers are installed.
        // Mesa releases them on surface destruction. Retain the GL context
        // (assets, programs and every 3D target) across the transition.
        glFinish();
        if(!eglMakeCurrent(display,EGL_NO_SURFACE,EGL_NO_SURFACE,EGL_NO_CONTEXT))return false;
        if(!eglDestroySurface(display,surface))return false;
        surface=EGL_NO_SURFACE;
    }
    requested=h;
    return makeOutput(h*16/9,h) || (tv && makeOutput(1280,720));
}
static PadState pad;
extern "C" int64_t drive_ns() {
    u64 ticks=armGetSystemTick(), hz=armGetSystemTickFreq();
    return int64_t(ticks/hz)*1000000000LL + int64_t(ticks%hz)*1000000000LL/hz;
}
bool startDisplay() {
    padConfigureInput(1,HidNpadStyleSet_NpadStandard);
    padInitializeDefault(&pad);
    appletSetScreenShotPermission(AppletScreenShotPermission_Enable);
    if (appletGetAppletType()!=AppletType_Application && appletGetAppletType()!=AppletType_SystemApplication) {
        reportFailure("Application mode required. Hold R while opening a game.");
        return false;
    }
    display=eglGetDisplay(EGL_DEFAULT_DISPLAY);
    if (!display || !eglInitialize(display,nullptr,nullptr) || !eglBindAPI(EGL_OPENGL_API)) return false;
    EGLint cfg[] = {EGL_RENDERABLE_TYPE,EGL_OPENGL_BIT,EGL_RED_SIZE,8,EGL_GREEN_SIZE,8,
                    EGL_BLUE_SIZE,8,EGL_ALPHA_SIZE,8,EGL_NONE};
    EGLint n=0;
    if (!eglChooseConfig(display,cfg,&config,1,&n) || n<1) return false;
    EGLint attr[]={EGL_CONTEXT_OPENGL_PROFILE_MASK_KHR,EGL_CONTEXT_OPENGL_CORE_PROFILE_BIT_KHR,
                   EGL_CONTEXT_MAJOR_VERSION_KHR,4,EGL_CONTEXT_MINOR_VERSION_KHR,3,EGL_NONE};
    context=eglCreateContext(display,config,EGL_NO_CONTEXT,attr);
    if (!context || !selectDisplay(appletGetOperationMode()==AppletOperationMode_Console)) return false;
    return gladLoadGL()!=0;
}
void shutdownDisplay() {
    if (!display) return;
    eglMakeCurrent(display,EGL_NO_SURFACE,EGL_NO_SURFACE,EGL_NO_CONTEXT);
    if (context) eglDestroyContext(display,context);
    if (surface) eglDestroySurface(display,surface);
    eglTerminate(display);
    display=EGL_NO_DISPLAY;surface=EGL_NO_SURFACE;context=EGL_NO_CONTEXT;
}
void reportFailure(const char *msg) {
    ErrorApplicationConfig c;
    if (R_SUCCEEDED(errorApplicationCreate(&c,"SimGT NX could not start.",msg))) errorApplicationShow(&c);
}
void present() { eglSwapBuffers(display,surface); }
void loadingPresent() { present(); }
bool beforeStart() {
    if (!appletMainLoop()) return false;
    padUpdate(&pad);
    return !(padGetButtonsDown(&pad) & HidNpadButton_Plus);
}
static float axis(int v) {
    return copysignf(fminf(1.f,fmaxf(0.f,(fabsf(float(v))-3300.f)/29467.f)),float(v));
}
bool poll(Input &s) {
    // Follow appletMainLoop exactly, retaining any notification ID in the
    // trace. Never intercept or remap the system Capture button.
    if (R_SUCCEEDED(appletGetMessage(&s.message)) && !appletProcessMessage(s.message)) return false;
    padUpdate(&pad);
    const u64 d=padGetButtonsDown(&pad), h=padGetButtons(&pad);
    if (d&HidNpadButton_Plus) {s.exitRequested=true;return false;}
    s.mark=d&HidNpadButton_Right;
    s.start=d&HidNpadButton_A; s.demo=d&HidNpadButton_Y; s.back=d&HidNpadButton_B;
    s.reset=d&HidNpadButton_X; s.camera=d&HidNpadButton_R; s.pause=d&HidNpadButton_Minus;
    s.stats=d&HidNpadButton_Up; s.quality=d&HidNpadButton_Down; s.spin=d&HidNpadButton_StickR;
    s.power=d&HidNpadButton_StickL;
    s.previous=d&HidNpadButton_L;
    s.aa=d&HidNpadButton_Left;
    s.color=d&(HidNpadButton_Left|HidNpadButton_Right);
    s.handbrake=h&HidNpadButton_L;
    s.radio=h&HidNpadButton_R;s.pass=h&HidNpadButton_X;s.tow=h&HidNpadButton_A;
    s.side=h&HidNpadButton_Left?-1:h&HidNpadButton_Right?1:0;
    auto right=padGetStickPos(&pad,1);
    s.steer=axis(padGetStickPos(&pad,0).x);
    s.x=axis(right.x); s.y=axis(right.y);
    s.gas=(h&HidNpadButton_ZR)?1.f:fmaxf(0.f,s.y);
    s.brake=(h&HidNpadButton_ZL)?1.f:fmaxf(0.f,-s.y);
    return true;
}
#else
#include <chrono>
#include <vector>
#include <CoreGraphics/CoreGraphics.h>
#include <ImageIO/ImageIO.h>
static CGLContextObj ctx;
static GLuint fbo,output;
static int frame=0;
extern "C" int64_t drive_ns() {
    return std::chrono::duration_cast<std::chrono::nanoseconds>(
           std::chrono::steady_clock::now().time_since_epoch()).count();
}
bool selectDisplay(bool tv){
    if(output && screen.height==(tv?1080:720))return true;
    screen=tv?Presentation{1920,1080}:Presentation{};
    GLint active=0;
    glGetIntegerv(GL_TEXTURE_BINDING_2D,&active);
    if(!output)glGenTextures(1,&output);
    glBindTexture(GL_TEXTURE_2D,output);
    glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA8,screen.width,screen.height,0,GL_RGBA,GL_UNSIGNED_BYTE,nullptr);
    glBindTexture(GL_TEXTURE_2D,active);
    if(!fbo)glGenFramebuffers(1,&fbo);
    glBindFramebuffer(GL_FRAMEBUFFER,fbo);
    glFramebufferTexture2D(GL_FRAMEBUFFER,GL_COLOR_ATTACHMENT0,GL_TEXTURE_2D,output,0);
    return glCheckFramebufferStatus(GL_FRAMEBUFFER)==GL_FRAMEBUFFER_COMPLETE;
}
bool startDisplay() {
    CGLPixelFormatAttribute attributes[]={kCGLPFAOpenGLProfile,
        CGLPixelFormatAttribute(0x4100),kCGLPFAAccelerated,CGLPixelFormatAttribute(0)};
    CGLPixelFormatObj fmt=nullptr;
    GLint count=0;
    if (CGLChoosePixelFormat(attributes,&fmt,&count)!=kCGLNoError || !fmt) return false;
    CGLError err=CGLCreateContext(fmt,nullptr,&ctx);
    CGLDestroyPixelFormat(fmt);
    if (err!=kCGLNoError || CGLSetCurrentContext(ctx)!=kCGLNoError) return false;
    fprintf(stderr,"CGL %s, %s\n",glGetString(GL_RENDERER),glGetString(GL_VERSION));
    return selectDisplay(getenv("NX_TEST_TV")!=nullptr);
}
void shutdownDisplay() {
    if (!ctx) return;
    CGLSetCurrentContext(nullptr);
    CGLDestroyContext(ctx); ctx=nullptr;
}
void reportFailure(const char *msg) { fprintf(stderr,"NX startup failed: %s\n",msg); }
static void snapshot(int id) {
    const int w=screen.width,h=screen.height;
    std::vector<uint32_t> pixels(screen.pixels()),rgba(pixels.size());
    glBindFramebuffer(GL_FRAMEBUFFER,fbo);
    glReadPixels(0,0,w,h,GL_RGBA,GL_UNSIGNED_BYTE,pixels.data());
    for (int i=0;i<h;++i) memcpy(&rgba[i*w],&pixels[(h-1-i)*w],w*4);
    auto cs=CGColorSpaceCreateDeviceRGB();
    auto data=CGDataProviderCreateWithData(nullptr,rgba.data(),rgba.size()*4,nullptr);
    auto image=CGImageCreate(w,h,8,32,w*4,cs,kCGImageAlphaNoneSkipLast,data,nullptr,false,kCGRenderingIntentDefault);
    char path[64];
    snprintf(path,sizeof(path),"nx-%04d.png",id);
    auto url=CFURLCreateFromFileSystemRepresentation(nullptr,(const UInt8*)path,strlen(path),false);
    auto dst=CGImageDestinationCreateWithURL(url,CFSTR("public.png"),1,nullptr);
    CGImageDestinationAddImage(dst,image,nullptr);
    if (!CGImageDestinationFinalize(dst)) abort();
    CFRelease(dst); CFRelease(url); CGImageRelease(image); CGDataProviderRelease(data); CGColorSpaceRelease(cs);
}
void snapshotEdges() {
    const int i=(frame-1)%2271;
    if (frame<=2271*4 && ((i>=240 && i<248) || i==550 || i==825 || i==1393 || i==1759 || i==2099))
        snapshot(30000+frame);
}
void snapshotComparison() {
    // Only the fixed-step host regression reaches this before the HUD.
    const int lapFrame=(frame-1)%2271;
    if (frame<=2271*4 && lapFrame%200==100)
        snapshot(10000+frame);
}
void present() {
    if (auto err=glGetError()) {fprintf(stderr,"GL error %x at %d\n",err,frame);abort();}
    if (frame==1 || frame==3 || frame==5 || frame==60 || frame==150 || frame==350 || frame==800 || frame==1500 || frame==2300)
        snapshot(frame);
    if(getenv("NX_HOME_TEST")&&(frame==30||frame==44||frame==60||frame==90||frame==105||frame==125))snapshot(frame);
    if (getenv("NX_CUP_TEST") && (frame==4||frame==5||frame==6||frame==8||frame==10||frame==124||frame==130||frame==134))snapshot(frame);
    if (getenv("NX_SKY_TEST") && (frame==9||frame==13||frame==22||frame==26))snapshot(frame);
    if (getenv("NX_PIT_TEST") && (frame==5||frame==14||frame==132||frame==136))snapshot(frame);
    if (getenv("NX_WEEKEND_TEST") && (frame==21||frame==23||frame==24||frame==170))snapshot(frame);
    if (getenv("NX_PAINT_TEST") && (frame==2||frame==3||frame==4||frame==7||frame==9||frame==10||frame==14||frame==15||frame==16||frame==17))snapshot(frame);
    if (getenv("NX_TUNER_UI_TEST") && (frame==5||frame==6||frame==7||frame==8||frame==10||frame==14||frame==15||frame==16))snapshot(frame);
    if (getenv("NX_CATALOGUE_TEST") && (frame==2||frame==3||frame==4||frame==6||frame==8||frame==9||frame==10||frame==11||frame==18))snapshot(frame);
    if (getenv("NX_IDENTITY_TEST") && (frame==4||frame==7||frame==8||frame==9||frame==19||frame==23||frame==26||frame==27||frame==31))snapshot(frame);
    if (getenv("NX_TUNE_TEST") && (frame==7 || frame==10 || frame==14 || frame==20 || frame==25)) snapshot(frame);
    if (frame==2271*6+1) snapshot(frame);
}
bool beforeStart() { return true; }
void loadingPresent() {}
bool poll(Input &s) {
    ++frame;
    if(getenv("NX_HOME_TEST")){s.mark=frame==35;s.quality=frame==61;s.start=frame==65;s.back=frame==105;return frame<=130;}
    if (getenv("NX_CAREER_TEST")) {
        s.back=frame==2||frame==322||frame==323||frame==324;
        s.pause=frame==3;
        s.quality=frame==4;
        s.start=frame==5||frame==7||frame==155;
        s.demo=frame==6;
        s.radio=frame>=295&&frame<308;
        s.pass=s.reset=frame==295;
        s.tow=frame>295&&frame<301;
        s.camera=frame==295||frame==315;
        s.side=frame>=301&&frame<304?-1:0;
        s.aa=frame==301;
        s.brake=frame==304;
        s.gas=frame>=305&&frame<308;
        return frame<=325;
    }
    if (getenv("NX_CUP_TEST")) {
        // Club to City, compare points and training, workshop, direct the
        // loan car, restart, leave the season without scoring, drive manually.
        s.back=frame==2||frame==7||frame==9||frame==130||frame==133||frame==134;
        s.demo=frame==3||frame==11||frame==122||frame==131;
        s.camera=frame==4;
        s.pause=frame==5||frame==6||frame==126;
        s.reset=frame==8||frame==123;
        s.previous=frame==124;s.handbrake=frame==124;
        s.start=frame==12||frame==121||frame==127||frame==132;
        return frame<=136;
    }
    if (getenv("NX_SKY_TEST")) {
        // Free run, Storm, 21:00. Back, then disable automatic rain tyres.
        s.back=frame==2||frame==16||frame==18||frame==28;
        s.stats=frame==3||frame==7;
        s.mark=frame==4||frame==5||frame==6||frame==8||frame==9;
        s.color=s.mark;
        s.reset=frame==20;
        s.demo=frame==21;
        s.start=frame==10||frame==12||frame==23||frame==25;
        return frame<=30;
    }
    if (getenv("NX_PIT_TEST")) {
        // Endurance, MT, ABS off, power/fuel -1, different stock tyres.
        s.back=frame==2||frame==142;
        s.quality=frame==3||frame==7||frame==13;
        s.aa=frame==4||frame==12;
        s.reset=frame==5;
        s.mark=frame==6||frame==8||frame==14;
        s.color=s.aa||s.mark;
        s.stats=frame>=9 && frame<=12;
        s.start=frame==15||frame==17||frame==120;
        s.demo=frame==130;
        s.spin=frame==122||frame==132||frame==134;
        s.power=frame==125;
        s.pause=frame==135||frame==140;
        return frame<=145;
    }
    if (getenv("NX_WEEKEND_TEST")) {
        // Cancel a course change. Then choose LS / 2 laps / 7 cars / standard /
        // P1 / 12 m rolling start / no contact. Return to the garage.
        s.back=frame==2||frame==4||frame==5||frame==180;
        s.camera=frame==3||frame==6;
        s.quality=frame==7||frame==9||frame==11||frame==13||frame==15||frame==17||frame==19;
        s.mark=frame==8||frame==10||frame==16||frame==18||frame==20;
        s.aa=frame==12||frame==14;
        s.color=s.aa||s.mark;
        s.start=frame==22||frame==24;
        return frame<=181;
    }
    if (getenv("NX_PAINT_TEST")) {
        if(getenv("NX_PAINT_RELOAD")){s.spin=frame==2;s.handbrake=frame==2;s.back=frame==4;return frame<=5;}
        s.spin=frame==2||frame==6||frame==10||frame==16;
        s.handbrake=frame==2||frame==6;
        s.start=frame==3||frame==5||frame==7||frame==14;
        s.back=frame==4;
        s.camera=frame==8||frame==9||frame==15;
        s.stats=frame==11||frame==12||frame==13;
        s.reset=frame==17;
        return frame<=19;
    }
    if (getenv("NX_TUNER_UI_TEST")) {
        s.pause=frame==2||frame==11;s.spin=frame==3||frame==4;
        s.gas=frame==5||frame==12?1.f:0.f;
        s.previous=frame==6||frame==13;
        s.reset=frame==7||frame==9;
        s.back=frame==8;
        s.start=frame==10||frame==15||frame==16;
        s.demo=frame==14;
        return frame<=18;
    }
    if (getenv("NX_CATALOGUE_TEST")) {
        s.pause=frame==2||frame==14||frame==16;
        s.spin=frame==3||frame==6||frame==17||frame==18;
        s.mark=frame==4||frame==8||frame==9;
        s.aa=frame==5;
        s.power=frame==7;
        s.brake=frame==9;
        s.reset=frame==10||frame==12;
        s.back=frame==11||frame==20;
        s.start=frame==13||frame==15||frame==19;
        return frame<=21;
    }
    if (getenv("NX_IDENTITY_TEST")) {
        // Actual garage -> driver settings -> profile, not a direct journal write.
        if(getenv("NX_IDENTITY_RELOAD")){
            s.back=frame==2||frame==7||frame==8;s.reset=frame==3;s.spin=frame==4;s.camera=frame==6;
            return frame<=9;
        }
        s.back=frame==2||frame==8||frame==31||frame==32;
        s.reset=frame==3||frame==26;
        s.spin=frame==4||frame==9||frame==27;
        s.start=frame==5||frame==10||frame==19;
        s.quality=frame==6||frame==11||frame==13||frame==16||frame==18||frame==22||frame==24;
        s.mark=frame==7||frame==12||frame==14||frame==15||frame==17||frame==21||frame==23||frame==25||frame==29;
        s.camera=frame==20||frame==28;
        s.demo=frame==30;
        return frame<=33;
    }
    if (getenv("NX_TUNE_TEST")) {
        if (getenv("NX_TUNE_RELOAD")) {s.start=frame==2;return frame<=5;}
        // L, slot B, ECU, tyres, cancel the bill. Copy to C then undo.
        s.previous=frame==2||frame==15;
        s.handbrake=frame==2||frame==15;
        s.pause=frame==4;
        s.mark=s.color=frame==5||frame==7||frame==17;
        s.camera=frame==6||frame==23;
        s.start=frame==8||frame==11||frame==13||frame==14||frame==19||frame==24;
        s.back=frame==9||frame==18;
        s.demo=frame==10;
        s.reset=frame==12;
        return frame<=150;
    }
    if (getenv("NX_SHOP_TEST")) {
        s.pause=frame==2||frame==10||frame==14;
        s.reset=frame==4 || frame==7;
        s.back=frame==6;
        s.start=frame==8;
        s.color=frame==9;
        s.demo=frame==11||frame==15;
        return frame<=60;
    }
    if (getenv("NX_EVENT_TEST")) {
        // Use the garage and controls a player uses, without any nxlink plan.
        s.camera=frame==2 || frame==130 || frame==154 || frame==180 || frame==210 || frame==240 || frame==270;
        s.start=frame==3 || frame==146 || frame==156 || frame==182 || frame==212 || frame==242 || frame==272;
        s.pause=frame==120 || frame==126 || frame==143;
        s.back=frame==151 || frame==177 || frame==207 || frame==237 || frame==267 || frame==338;
        s.gas=frame>=4 && frame<120?1.f:0.f;
        return frame<=340;
    }
    if (getenv("NX_INPUT_TEST")) {
        s.start=frame==3 || frame==340;
        s.power=frame==2 || frame==366;
        s.gas=(frame>3 && frame<160)?1.f:0.f;
        s.steer=(frame>40 && frame<50)?.2f:0.f;
        s.pause=frame==80 || frame==110 || frame==335;
        s.brake=(frame>=160 && frame<220)?1.f:0.f;
        s.reset=frame==240;
        s.back=frame==360;
        s.demo=frame==370;
        return frame<=390;
    }
    s.demo=frame==4;
    s.camera=frame==140 || frame==300 || frame==410;
    s.stats=frame==320 || frame==390;
    s.quality=frame==120 || frame==430;
    if (frame==2) s.color=true;
    int limit=getenv("NX_FRAMES")?atoi(getenv("NX_FRAMES")):180;
    if (getenv("NX_TRACE_TEST")) {
        s.aa=frame==520 || frame==810 || frame==1050;
        s.mark=frame==480 || frame==1140;
        s.exitRequested=frame>limit;
    }
    return frame<=limit;
}
#endif
