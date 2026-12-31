// Deliberately separate from Drive. No SD mount, no launch or memory service.
// HDLS follows switchbrew/switch-examples, hid/hdls. One short action per
// authenticated connection, with release enforced here even if Wi-Fi drops.
#include <switch.h>
#include <sodium.h>
#include <arpa/inet.h>
#include <poll.h>
#include <sys/socket.h>
#include <sys/time.h>
#include <unistd.h>
#include <string.h>
#include "pair.h"  // generated locally, never distributed with the game

u32 __nx_applet_type = AppletType_None;
static unsigned char heap[0x80000] __attribute__((aligned(4096)));
static unsigned char work[4096] __attribute__((aligned(4096)));
static HiddbgHdlsSessionId session;
static HiddbgHdlsHandle controller;
static bool attached, initialized, finish;
static u64 lastInput;
static Result startup;

void __libnx_initheap(void) {
    extern char *fake_heap_start, *fake_heap_end;
    fake_heap_start=(char *)heap;
    fake_heap_end=fake_heap_start+sizeof(heap);
}

void __appInit(void) {
    startup=smInitialize();
    if (R_FAILED(startup)) return;
    startup=setsysInitialize();
    if (R_FAILED(startup)) return;
    SetSysFirmwareVersion version={0};
    startup=setsysGetFirmwareVersion(&version);
    if (R_SUCCEEDED(startup)) hosversionSet(MAKEHOSVERSION(version.major,version.minor,version.micro));
    setsysExit();
}
void __appExit(void) { smExit(); }

static u64 now(void) { return armTicksToNs(armGetSystemTick()) / 1000000; }
static void delay(u64 ms) { svcSleepThread(ms*1000000); }
static Result state(u64 bits) {
    HiddbgHdlsState s={.battery_level=4,.buttons=bits};
    return hiddbgSetHdlsState(controller,&s);
}
static Result detach(void) {
    Result rc=0;
    if (attached) {
        state(0);
        rc=hiddbgDetachHdlsVirtualDevice(controller);
        attached=false;
    }
    if (initialized) {
        hiddbgReleaseHdlsWorkBuffer(session);
        hiddbgExit();
        initialized=false;
    }
    return rc;
}
static Result attach(void) {
    if (attached) return 0;
    Result rc=hiddbgInitialize();
    if (R_FAILED(rc)) return rc;
    rc=hiddbgAttachHdlsWorkBuffer(&session,work,sizeof(work));
    if (R_FAILED(rc)) { hiddbgExit(); return rc; }
    initialized=true;
    const HiddbgHdlsDeviceInfo device={
        .deviceType=HidDeviceType_FullKey3, .npadInterfaceType=HidNpadInterfaceType_Bluetooth,
        .singleColorBody=RGBA8_MAXALPHA(22,34,44), .singleColorButtons=RGBA8_MAXALPHA(243,249,255),
        .colorLeftGrip=RGBA8_MAXALPHA(67,202,212), .colorRightGrip=RGBA8_MAXALPHA(67,202,212)
    };
    rc=hiddbgAttachHdlsVirtualDevice(&controller,&device);
    if (R_SUCCEEDED(rc)) {
        attached=true;
        rc=state(0);
        delay(400);
    }
    if (R_FAILED(rc)) detach();
    return rc;
}

enum Command { Status, Connect, Disconnect, Capture, Up, R, Plus, R_A, Stop };
static unsigned char buffer[crypto_secretbox_MACBYTES+16+CAPSSC_JPEG_BUFFER_SIZE]
    __attribute__((aligned(4096)));

static Result action(u32 cmd,u32 *size) {
    *size=0;
    switch (cmd) {
        case Status: return 0;
        case Stop: finish=true; return detach();
        case Disconnect: return detach();
        case Capture: {
            Result rc=capsscInitialize();
            if (R_FAILED(rc)) return rc;
            u64 len=0;
            rc=capsscCaptureJpegScreenShot(&len,buffer+32,CAPSSC_JPEG_BUFFER_SIZE,
                                            ViLayerStack_Default,100000000);
            capsscExit();
            if (R_SUCCEEDED(rc) && len<=CAPSSC_JPEG_BUFFER_SIZE) *size=(u32)len;
            return rc;
        }
        case Connect: lastInput=now(); return attach();
        default: break;
    }
    // Never connect and press in one request. A lost controller needs a
    // separate, explicit reconnect. No arbitrary button bitfields or macros.
    if (!attached || cmd<Up || cmd>R_A) return 0xffffffffU;
    Result rc;
    if (cmd==R_A) {
        rc=state(HidNpadButton_R);
        delay(180);
        if (R_SUCCEEDED(rc)) rc=state(HidNpadButton_R|HidNpadButton_A);
        delay(105);
        if (R_SUCCEEDED(rc)) rc=state(HidNpadButton_R);
        if (R_SUCCEEDED(rc)) delay(3600);
    } else {
        rc=state(cmd==Up?HidNpadButton_Up:cmd==R?HidNpadButton_R:HidNpadButton_Plus);
        delay(115);
    }
    Result neutral=state(0);
    if (R_FAILED(rc) || R_FAILED(neutral)) detach();
    lastInput=now();
    return R_FAILED(rc)?rc:neutral;
}

// Use the console CSPRNG instead of libsodium's Unix /dev/urandom backend.
static const char *rng_name(void) { return "csrng"; }
static void rng_bytes(void *p, size_t n) {
    if (R_FAILED(csrngGetRandomBytes(p,n))) svcExitProcess();
}
static u32 rng_word(void) { u32 r; rng_bytes(&r,sizeof(r)); return r; }
static randombytes_implementation rng={
    .implementation_name=rng_name, .random=rng_word, .buf=rng_bytes
};

static bool transfer(int fd,void *data,size_t size,bool writing) {
    unsigned char *p=data;
    u64 until=now()+(writing?4000:1200);
    while (size && now()<until) {
        ssize_t n=writing?send(fd,p,size,0):recv(fd,p,size,0);
        if (n<=0) return false;
        p+=n; size-=n;
    }
    return size==0;
}

static bool serve(int fd) {
    struct timeval tv={.tv_sec=1};
    if (setsockopt(fd,SOL_SOCKET,SO_RCVTIMEO,&tv,sizeof(tv)) ||
        setsockopt(fd,SOL_SOCKET,SO_SNDTIMEO,&tv,sizeof(tv))) return false;
    unsigned char nonce[crypto_secretbox_NONCEBYTES];
    randombytes_buf(nonce,sizeof(nonce));
    nonce[0]=0;
    unsigned char request[crypto_secretbox_MACBYTES+4];
    u32 cmd;
    if (!transfer(fd,nonce,sizeof(nonce),true) || !transfer(fd,request,sizeof(request),false) ||
        crypto_secretbox_open_easy((unsigned char*)&cmd,request,sizeof(request),nonce,pair_key)!=0 ||
        cmd>Stop) return false;
    u32 size=0;
    Result rc=action(cmd,&size);
    const u32 reply[]={rc,hosversionGet(),attached,cmd};
    memcpy(buffer+16,reply,sizeof(reply));
    nonce[0]=1;
    if (crypto_secretbox_easy(buffer,buffer+16,size+16,nonce,pair_key)==0) {
        u32 len=size+32;
        if (transfer(fd,&len,4,true)) transfer(fd,buffer,len,true);
    }
    sodium_memzero(buffer,size+32);
    return true;
}

int main(void) {
    if (R_FAILED(startup) || hosversionBefore(10,0,0) || R_FAILED(csrngInitialize())) return 1;
    if (randombytes_set_implementation(&rng) || sodium_init()<0) return 1;
    const SocketInitConfig cfg={
        .tcp_tx_buf_size=0x8000, .tcp_rx_buf_size=0x2000,
        .tcp_tx_buf_max_size=0x10000, .tcp_rx_buf_max_size=0x4000,
        .udp_tx_buf_size=0x1000, .udp_rx_buf_size=0x1000, .sb_efficiency=2,
        .num_bsd_sessions=2, .bsd_service_type=BsdServiceType_User
    };
    if (R_FAILED(socketInitialize(&cfg))) return 1;
    int listener=socket(AF_INET,SOCK_STREAM,0);
    struct sockaddr_in addr={.sin_family=AF_INET,.sin_port=htons(35168)};
    int yes=1;
    if (listener<0) return 1;
    setsockopt(listener,SOL_SOCKET,SO_REUSEADDR,&yes,sizeof(yes));
    if (bind(listener,(struct sockaddr*)&addr,sizeof(addr)) || listen(listener,2)) return 1;
    u64 idle=now();
    while (!finish && now()-idle<30*60*1000) {
        if (attached && now()-lastInput>30000) detach();
        struct pollfd p={.fd=listener,.events=POLLIN};
        int n=poll(&p,1,500);
        if (n<0 || (n>0 && !(p.revents&POLLIN))) break;
        if (!n) continue;
        struct sockaddr_in peer={0};
        socklen_t len=sizeof(peer);
        int fd=accept(listener,(struct sockaddr*)&peer,&len);
        if (fd<0) continue;
        if (peer.sin_addr.s_addr==htonl(PAIR_IPV4) && serve(fd)) idle=now();
        close(fd);
    }
    detach();
    close(listener);
    socketExit();
    csrngExit();
    return 0;
}
