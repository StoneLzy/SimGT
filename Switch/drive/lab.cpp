#include "lab.h"
#include "grid.h"
#include "version.h"
#include <zstd.h>
#include <algorithm>
#include <cerrno>
#include <fcntl.h>
#include <memory>
#include <new>
#include <netinet/in.h>
#include <arpa/inet.h>
#include <poll.h>
#include <sys/socket.h>
#include <unistd.h>
#ifdef __SWITCH__
#include <switch/runtime/nxlink.h>
extern "C" {
extern int __system_argc;
extern char **__system_argv;
}
#endif

void Bench::process(const trace::Frame &f) {
    if (!active() || advance || f.pass!=pass || (test==live::Showroom ? (!marked || f.mode) : (f.mode!=2 || f.lap<=0 || (race() && f.steps==0)))) return;
    auto &s=samples[pass-1];
    ++s.frames;
    s.total+=f.elapsed;
    s.triangleTotal+=f.tris;
    s.peak=std::max(s.peak,f.elapsed);
}

void Bench::sample(const float *p) {
    if (!active()) return;
    auto &f=trace::current;
    f.scenario=test;
    f.pass=pass;
    if(test==live::Showroom){
        if(!stageStart)stageStart=f.start;
        if(!marked&&f.start-stageStart>=2000000000LL){trace::mark();marked=true;}
        advance=f.start-stageStart>=7000000000LL;return;
    }
    if (test==live::Home || test==live::Paintwork || test==live::M5 || test==live::RoadGrain || study() || test==live::Interface || test==live::Climate || test==live::Fleet || test==live::Tour) {
        if (!marked) {trace::mark();marked=true;}
        return;
    }
    if (f.lap>=(capturePair()?53300:24000) && !marked) {
        marked=true;
        trace::mark();
        if (capturePair() && pass==passes()) {
            // The dedicated save test is the only path that requests a clip.
#ifdef __SWITCH__
            const int64_t start=drive_ns();
            f.movie=int(appletRequestFlushGamePlayingMovieForDebug());
            f.movieUs=trace::micros(drive_ns()-start);
#else
            f.movie=-2; // Mac has no Switch album. Never report a simulated save.
#endif
            captureResult=f.movie;
        }
    }
    // If the player is the last finisher, all ranks are already available
    // on the crossing tick. Always send a zero-step classified frame so a
    // complete lap remains distinguishable from a truncated stream.
    advance=race() ? p[grid::state]==grid::Results && !f.steps : p[13]>=1;
    if (race() && advance) live::classification(p);
}

namespace live {
namespace {
int fd=-1;
bool closing=false;
#ifdef __SWITCH__
bool initialized=false;
#endif
constexpr int w=320,h=180;
constexpr size_t bytes=size_t(w)*h*4;
char pending[bytes+65536];
size_t head,tail;
int64_t nextSend,nextPicture;
GLuint target,color;

void disconnect() {
    if (fd>=0) close(fd);
    fd=-1;head=tail=0;
}
bool append(const char *data,size_t length) {
    if (fd<0) return false;
    if (tail+length>sizeof pending && head) {
        memmove(pending,pending+head,tail-head);
        tail-=head;head=0;
    }
    if (tail+length>sizeof pending) {disconnect();return false;}
    memcpy(pending+tail,data,length);
    tail+=length;
    return true;
}
void pump() {
    if (fd<0 || head==tail) return;
    // One non-blocking attempt. Recording, rendering and AI never wait for
    // the Mac to read a packet. A slow reader falls back to the SD trace.
    ssize_t n=send(fd,pending+head,tail-head,0);
    if (n<0 && (errno==EWOULDBLOCK || errno==EAGAIN || errno==EINTR)) return;
    if (n<=0) {disconnect();return;}
    head+=size_t(n);
    if (head==tail) {
        head=tail=0;
        nextSend=drive_ns()+200000000;
        if (closing) disconnect();
    }
}
int plan(const char *arg) {
    if (arg && !strcmp(arg,"sg-laps")) return Laps;
    if (arg && !strcmp(arg,"sg-save")) return Capture;
    if (arg && !strcmp(arg,"sg-preview")) return Preview;
    if (arg && !strcmp(arg,"sg-suite")) return Suite;
    if (arg && !strcmp(arg,"sg-profile")) return Profile;
    if (arg && !strcmp(arg,"sg-power")) return Power;
    if (arg && !strcmp(arg,"sg-aa")) return AA;
    if (arg && !strcmp(arg,"sg-stills")) return Stills;
    if (arg && !strcmp(arg,"sg-drive")) return Drive;
    if (arg && !strcmp(arg,"sg-auto")) return Auto;
    if (arg && !strcmp(arg,"sg-race")) return Race;
    if (arg && !strcmp(arg,"sg-roadgrain"))return RoadGrain;
    if (arg && !strcmp(arg,"sg-mastery")) return Mastery;
    if (arg && !strcmp(arg,"sg-guides")) return Guides;
    if (arg && !strcmp(arg,"sg-school")) return School;
    if (arg && !strcmp(arg,"sg-ui")) return Interface;
    if (arg && !strcmp(arg,"sg-m5")) return M5;
    if (arg && !strcmp(arg,"sg-showroom")) return Showroom;
    if (arg && !strcmp(arg,"sg-home"))return Home;
    if (arg && !strcmp(arg,"sg-paintwork")) return Paintwork;
    if (arg && !strcmp(arg,"sg-grid")) return Grid;
    if (arg && !strcmp(arg,"sg-fleet")) return Fleet;
    if (arg && !strcmp(arg,"sg-tour")) return Tour;
    if (arg && !strcmp(arg,"sg-climate")) return Climate;
    if (arg && !strcmp(arg,"sg-career")) return Career;
    if (arg && !strcmp(arg,"sg-cup")) return Cup;
    if (arg && !strcmp(arg,"sg-wet")) return Wet;
    if (arg && !strcmp(arg,"sg-enduro")) return Enduro;
    if (arg && !strcmp(arg,"sg-quality")) return Quality;
    return Off;
}
}

int openSession() {
    int test=Off;
#ifdef __SWITCH__
    const uint32_t ip=ntohl(__nxlink_host.s_addr);
    if (ip>>24!=10 && ip>>20!=0xac1 && ip>>16!=0xc0a8) return Off;
    for (int i=1;i<__system_argc && !test;i++) test=plan(__system_argv[i]);
    if (!test) return Off;
    if (R_FAILED(socketInitializeDefault())) return test;
    initialized=true;
    // libnx connects back to the nxlink -s process that loaded this NRO.
    // Use its socket without redirecting Mono's own stdout or stderr.
    fd=nxlinkConnectToHost(false,false);
#else
    test=plan(getenv("NX_LAB"));
    const char *number=getenv("NX_LAB_FD");
    if (!test || !number || atoi(number)<3) return test;
    fd=atoi(number); // inherited socketpair for host-only regression
#endif
    if (fd<0) return test;
#ifdef SO_NOSIGPIPE
    int one=1;
    setsockopt(fd,SOL_SOCKET,SO_NOSIGPIPE,&one,sizeof one);
#endif
    int flags=fcntl(fd,F_GETFL,0);
    if (flags<0 || fcntl(fd,F_SETFL,flags|O_NONBLOCK)<0) {disconnect();return test;}
    char hello[64];
    int n=snprintf(hello,sizeof hello,"SimGT-NX/" SIMGT_NX_VERSION " %d\n",test);
    append(hello,size_t(n));append(trace::header,strlen(trace::header));pump();
    return test;
}

bool connected() {return fd>=0 && !closing;}

void record(unsigned seq,const trace::Frame &r) {
    if (!connected()) return;
    char line[768];
    int n=trace::format(line,sizeof line,seq,r);
    if (n<1 || size_t(n)>=sizeof line) { disconnect();return; }
    append(line,size_t(n));
    if (r.mark || trace::current.start>=nextSend || tail-head>=8192) pump();
}

// Explicit, untimed image run only. The instrumented performance tests
// never allocate this staging memory, wait for a socket or read a framebuffer.
bool still(int shot,int height,bool aa) {
    if (!connected()) return false;
    const size_t length=screen.pixels()*4;
    std::unique_ptr<uint8_t[]> data(new(std::nothrow) uint8_t[length]);
    if (!data) {disconnect();return false;}
    glReadPixels(0,0,screen.width,screen.height,GL_RGBA,GL_UNSIGNED_BYTE,data.get());
    if (glGetError()!=GL_NO_ERROR) {disconnect();return false;}
    // An uncompressed frame is 3.5 MiB. On busy Wi-Fi the first still
    // could hit the old five-second deadline and discard the whole batch.
    std::unique_ptr<uint8_t[]> packed(new(std::nothrow) uint8_t[length]);
    size_t size=packed ? ZSTD_compress(packed.get(),length,data.get(),length,1) : 0;
    if (ZSTD_isError(size) || size>=length) size=0;
    if (size) data.swap(packed);
    char tag[64];
    int n=snprintf(tag,sizeof tag,"@still %d %d %d %zu %d %d\n",shot,height,int(aa),size,screen.width,screen.height);
    if (!append(tag,size_t(n))) return false;
    const size_t total=size?size:length;
    const int64_t end=drive_ns()+30000000000LL;
    int64_t progress=drive_ns();
    size_t offset=0;
    while (connected() && drive_ns()<end && drive_ns()-progress<8000000000LL) {
        if (tail==head && offset==total) return true;
        if (tail==head) {
            size_t part=std::min(total-offset,sizeof pending);
            if (!append(reinterpret_cast<char*>(data.get()+offset),part)) return false;
            offset+=part;
        }
        pollfd p{fd,POLLOUT,0};
        size_t before=tail-head;
        if (::poll(&p,1,10)>0) pump();
        if (tail-head<before) progress=drive_ns();
    }
    disconnect();
    return false;
}

void preview(GLint output) {
    // Explicit preview run only. Never perform readback during measurements.
    if (!connected() || trace::current.start<nextPicture || tail-head>4096) return;
    nextPicture=trace::current.start+250000000;
    if (!target) {
        glGenFramebuffers(1,&target);
        glGenRenderbuffers(1,&color);
        glBindRenderbuffer(GL_RENDERBUFFER,color);
        glRenderbufferStorage(GL_RENDERBUFFER,GL_RGBA8,w,h);
        glBindFramebuffer(GL_FRAMEBUFFER,target);
        glFramebufferRenderbuffer(GL_FRAMEBUFFER,GL_COLOR_ATTACHMENT0,GL_RENDERBUFFER,color);
        if (glCheckFramebufferStatus(GL_FRAMEBUFFER)!=GL_FRAMEBUFFER_COMPLETE) {
            glBindFramebuffer(GL_FRAMEBUFFER,output);
            nextPicture=INT64_MAX;
            return;
        }
    }
    glBindFramebuffer(GL_READ_FRAMEBUFFER,output);
    glBindFramebuffer(GL_DRAW_FRAMEBUFFER,target);
    glBlitFramebuffer(0,0,screen.width,screen.height,0,h,w,0,GL_COLOR_BUFFER_BIT,GL_LINEAR);
    glBindFramebuffer(GL_READ_FRAMEBUFFER,target);
    char tag[64];
    int n=snprintf(tag,sizeof tag,"@pic %d\n",trace::current.clockMs);
    if (tail+size_t(n)+bytes>sizeof pending) {glBindFramebuffer(GL_FRAMEBUFFER,output);return;}
    glReadPixels(0,0,w,h,GL_RGBA,GL_UNSIGNED_BYTE,pending+tail+n);
    glBindFramebuffer(GL_FRAMEBUFFER,output);
    if (glGetError()!=GL_NO_ERROR) {nextPicture=INT64_MAX;return;}
    memcpy(pending+tail,tag,size_t(n));
    tail+=size_t(n)+bytes;
    pump();
}

void course(int index,const char *code,const float *p,int64_t micros,size_t active,size_t capacity) {
    if(!connected())return;
    char data[192];
    int size=snprintf(data,sizeof data,"@venue %d %s %d %d %d %d %d %d %d %d %lld %zu %zu\n",index,code,
        int(p[grid::track]),int(p[grid::track+1]),int(p[grid::track+2]),int(p[grid::track+3]),
        int(p[grid::track+4]),int(p[grid::track+5]),int(p[grid::track+6]),int(p[30]*1000),
        (long long)micros,active,capacity);
    if(size>0 && size<int(sizeof data))append(data,size_t(size));
}

extern "C" void drive_master_check(int id,int sky,int gates,int passed,int lap,int ms,int rank,int paid,int g1,int g2,int ok){
    if(!connected())return;
    char line[144];int n=snprintf(line,sizeof line,"@master %d %d %d %d %d %d %d %d %d %d %d\n",id,sky,gates,passed,lap,ms,rank,paid,g1,g2,ok);
    if(n>0 && size_t(n)<sizeof line)append(line,size_t(n));
}
extern "C" void drive_personal_check(int round,int best,int standard,int vehicle,int normal,int money,int ok){
    if(!connected())return;
    char msg[130];int n=snprintf(msg,sizeof msg,"@personal %d %d %d %d %d %d %d\n",round,best,standard,vehicle,normal,money,ok);
    if(n>0 && size_t(n)<sizeof msg)append(msg,size_t(n));
}
extern "C" void drive_guide_check(int track,int level,int ms,int rank,int prior,int current,int parked,int verified){
    if(!connected())return;
    char line[120];int n=snprintf(line,sizeof line,"@guide %d %d %d %d %d %d %d %d\n",track,level,ms,rank,prior,current,parked,verified);
    if(n>0 && size_t(n)<sizeof line)append(line,size_t(n));
}
extern "C" void drive_school_check(int watch,int reason,int rank,int ms,int station,int paid,int64_t balance,int medal,int car,int valid){
    if(!connected())return;
    char line[144];
    int n=snprintf(line,sizeof line,"@school %d %d %d %d %d %d %lld %d %d %d\n",watch,reason,rank,ms,station,paid,(long long)balance,medal,car,valid);
    if(n>0 && size_t(n)<sizeof line)append(line,size_t(n));
}
extern "C" void drive_season(int round,int rank,int points,int64_t balance,int xp,int valid){
    if(!connected())return;
    char line[128];
    int n=snprintf(line,sizeof line,"@season %d %d %d %lld %d %d\n",round,rank,points,(long long)balance,xp,valid);
    if(n>0 && size_t(n)<sizeof line)append(line,size_t(n));
}
void atlasReport(int courses,int regions,int modes){
    char row[96];int n=snprintf(row,sizeof row,"@atlas %d %d %d\n",courses,regions,modes);
    if(n>0&&size_t(n)<sizeof row)append(row,size_t(n));
}
void homeReport(int count,int balance,int car,int vin,int slot){
    char row[96];int n=snprintf(row,sizeof row,"@home %d %d %d %d %d\n",count,balance,car,vin,slot);
    if(n>0&&size_t(n)<sizeof row)append(row,size_t(n));
}
void appearanceReport(int ok,int rgb,int layers,int style,int rims,int arches,int wing,int kit){
    char row[128];int n=snprintf(row,sizeof row,"@appearance %d %d %d %d %d %d %d %d\n",ok,rgb,layers,style,rims,arches,wing,kit);
    if(n>0)append(row,size_t(n));
}
void m5Report(int ok,int car,int slot,int balance,int layers,int driver){
    char line[128];int n=snprintf(line,sizeof line,"@m5 %d %d %d %d %d %d\n",ok,car,slot,balance,layers,driver);
    if(connected())append(line,size_t(n));
}
void inventory(bool success) {
    const char *line=success?"@inventory ok\n":"@inventory failed\n";
    if (connected()) append(line,strlen(line));
}
void coverage(int low,int high) {
    if (!connected()) return;
    char line[48];
    int n=snprintf(line,sizeof line,"@coverage %d %d\n",low,high);
    if (n>0 && size_t(n)<sizeof line) append(line,size_t(n));
}

void vehicle(int id,const char *key,int ticks) {
    char line[80];
    int n=snprintf(line,sizeof line,"@car %d %s %d\n",id,key,ticks);
    if (n>0 && size_t(n)<sizeof line) append(line,size_t(n));
}

void climate(int row,const float *p){
    const float *w=p+grid::weather;
    if(!connected())return;
    char line[192];
    int n=snprintf(line,sizeof line,"@sky %d %d %d %d %d %d %d %d %d %d %d\n",
        row,int(w[0]),int(w[1]),int(w[2]*60+.001f),int(w[3]),int(p[grid::pit+7]),
        w[31]?int(w[25]*1000):0,w[31]?int(w[26]*1000):0,w[31]?int(w[7]*1000):0,
        int(p[30]*1000),int(p[grid::track+6]));
    if(n>0 && size_t(n)<sizeof line)append(line,size_t(n));
}
void classification(const float *p) {
    if (!connected()) return;
    for (int i=0;i<int(p[grid::count]);++i) {
        const float *q=p+grid::stride*i;
        char line[108];
        int n=snprintf(line,sizeof line,"@place %d %d %d %d %d %d\n",i,int(q[grid::model]),
                       int(q[grid::rank]),int(q[13]),int(q[grid::penalty]*1000),int(q[grid::finish]*1000));
        if (n<=0 || size_t(n)>=sizeof line || !append(line,size_t(n))) return;
        if(p[grid::pit+2]) {
            const float *stops=p+grid::stops+2*i;
            n=snprintf(line,sizeof line,"@stops %d %d %d\n",i,int(stops[0]),int(stops[1]));
            if(n<=0 || size_t(n)>=sizeof line || !append(line,size_t(n)))return;
        }
    }
}

void finish(bool complete) {
    if (!connected()) return;
    const char *msg=complete?"@end ok\n":"@end stopped\n";
    append(msg,strlen(msg));
    closing=true;
    pump();
}
void service() {if (closing) pump();}
void closeSession() {
    finish(false);
    // Flush pending bytes only on exit, with a finite deadline.
    for (int i=0;i<12 && fd>=0 && tail>head;++i) {
        pollfd p{fd,POLLOUT,0};
        if (::poll(&p,1,20)>0) pump();
    }
    disconnect();
    if (target) glDeleteFramebuffers(1,&target);
    if (color) glDeleteRenderbuffers(1,&color);
#ifdef __SWITCH__
    if (initialized) socketExit();
#endif
}
}
