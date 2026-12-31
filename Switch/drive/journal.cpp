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
constexpr size_t maxBytes=2048;
bool location(int slot,char *path,size_t cap,bool create) {
#ifdef __SWITCH__
    const char *dir="sdmc:/config/SimGT-NX";
    if (create && mkdir("sdmc:/config",0755) && errno!=EEXIST) return false;
#else
    // No host profile by default, including local render and replay tests.
    const char *dir=getenv("NX_DRIVER_DIR");
    if (!dir || !dir[0]) return false;
#endif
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
