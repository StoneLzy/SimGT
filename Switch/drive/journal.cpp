#ifdef __SWITCH__
#define _POSIX_C_SOURCE 200809L
#endif
// Driver records are separate from telemetry. Never truncate the active
// generation. On SD a short write or power loss leaves the other slot intact.
#include <cerrno>
#include <cstdio>
#include <cstdint>
#include <cstdlib>
#include <cstring>
#include <sys/stat.h>
#include <unistd.h>
#include <zstd.h>

namespace {
constexpr size_t maxBytes=3072;
char scratch[256];
bool location(int slot,char *path,size_t cap,bool create) {
#ifdef __SWITCH__
    const char *dir="sdmc:/config/SimGT-NX";
    if (create && mkdir("sdmc:/config",0755) && errno!=EEXIST) return false;
#else
    // No host profile by default, including local render and replay tests.
    const char *dir=getenv("NX_DRIVER_DIR");
#endif
    if (scratch[0]) dir=scratch;
    if (!dir || !dir[0]) return false;
    if (slot!=0 && slot!=1) return false;
    if (create && mkdir(dir,0755) && errno!=EEXIST) return false;
    int n=snprintf(path,cap,"%s/driver-%d.zst",dir,slot);
    return n>0 && size_t(n)<cap;
}
}

// -2 is an I/O error or an unknown format. Protect that file from writes.
// -1 is a damaged record, 0 is absent and 1 is a checked frame.
extern "C" int drive_load(int slot,void *dst,int size) {
    char path[512];
    if (!dst || size<=0 || size>int(maxBytes) || !location(slot,path,sizeof path,false)) return -2;
    FILE *f=fopen(path,"rb");
    if (!f) return errno==ENOENT?0:-2;
    unsigned char buffer[4096];
    const size_t n=fread(buffer,1,sizeof buffer,f);
    bool error=ferror(f);
    if (fclose(f) || error || n==sizeof buffer) return -2;
    if (n<6 || ZSTD_findFrameCompressedSize(buffer,n)!=n) return -1;
    if (ZSTD_getFrameContentSize(buffer,n)!=size_t(size)) return -2;
    if (!(buffer[4]&4)) return -1; // Content checksum must be present.
    return ZSTD_decompress(dst,size_t(size),buffer,n)==size_t(size)?1:-1;
}

extern "C" int drive_store(int slot,const void *src,int size) {
    char path[512];
    if (!src || size<=0 || size>int(maxBytes) || !location(slot,path,sizeof path,true)) return 0;
    unsigned char buffer[4096];
    ZSTD_CCtx *ctx=ZSTD_createCCtx();
    if (!ctx) return 0;
    const size_t param=ZSTD_CCtx_setParameter(ctx,ZSTD_c_checksumFlag,1);
    const size_t n=ZSTD_compress2(ctx,buffer,sizeof buffer,src,size_t(size));
    ZSTD_freeCCtx(ctx);
    if (ZSTD_isError(param) || ZSTD_isError(n)) return 0;
    FILE *f=fopen(path,"wb");
    if (!f) return 0;
    bool ok=fwrite(buffer,1,n,f)==n && !fflush(f) && !fsync(fileno(f));
    if (fclose(f)) ok=false;
    return ok && drive_load(slot,buffer,size)==1 && !memcmp(src,buffer,size);
}

// A fresh, exclusive directory for the fleet test. Never point test
// writes at a player's save. Only remove files in the directory we created.
extern "C" int64_t drive_ns();
extern "C" int drive_scratch(int begin) {
    char path[512];
    if (begin) {
        if (scratch[0]) return 0;
#ifdef __SWITCH__
        if (!location(0,path,sizeof path,true)) return 0;
        const char *dir="sdmc:/config/SimGT-NX";
#else
        const char *dir=".";
#endif
        snprintf(path,sizeof path,"%s/check-%lld",dir,(long long)drive_ns());
        if (strlen(path)>=sizeof scratch || mkdir(path,0700)!=0) return 0;
        strcpy(scratch,path);
        return 1;
    }
    if (!scratch[0]) return 0;
    bool ok=true;
    for (int i=0;i<2;i++) {
        if (!location(i,path,sizeof path,false) || (unlink(path) && errno!=ENOENT)) ok=false;
    }
    if (rmdir(scratch)) ok=false;
    scratch[0]=0;
    return ok?1:0;
}
