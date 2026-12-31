#ifdef __SWITCH__
#define _POSIX_C_SOURCE 200809L
#endif
#include "trace.h"
#include "version.h"
#include <cerrno>
#include <fcntl.h>
#include <sys/stat.h>
#include <unistd.h>
#ifndef __SWITCH__
#include <time.h>
#endif

namespace trace {
// Store the last few minutes in RAM. Never open a file during the drive.
// Export after an explicit benchmark or on + exit after a manual marker.
constexpr unsigned capacity=32768;
static Frame ring[capacity];
static_assert(sizeof(ring)<=7*1024*1024);
static unsigned count;
static int64_t lastCPU=-1, lastMark;
static int usedKiB=-1;
Frame current;
int marks;

static int64_t cpuTime() {
#ifdef __SWITCH__
    u64 v=0;
    const auto kind=hosversionAtLeast(13,0,0)?InfoType_ThreadTickCount:InfoType_ThreadTickCountDeprecated;
    if (R_FAILED(svcGetInfo(&v,kind,threadGetCurHandle(),TickCountInfo_Total))) return -1;
    return armTicksToNs(v);
#else
    return clock_gettime_nsec_np(CLOCK_THREAD_CPUTIME_ID);
#endif
}

int64_t begin() {
    const int64_t now=drive_ns(), cpu=cpuTime();
    if (current.start) {
        current.elapsed=micros(now-current.start);
        current.cpu=lastCPU<0 || cpu<0 ? -1 : micros(cpu-lastCPU);
        ring[count++%capacity]=current;
    }
    lastCPU=cpu;
    current={};
    current.start=now;
    current.movie=-1;
    current.activity=-1;
    current.apmMode=current.apmRc=current.charger=current.battery=-1;
    current.socMc=current.usbMv=current.usbMa=-1;
    current.tailX=-1;
    current.dock=-1;
    current.gpuFrame=current.gpuUs=-1;
    current.cpuKHz=current.gpuKHz=current.emcKHz=current.clockAgeMs=-1;
#ifdef __SWITCH__
    current.dock=appletGetOperationMode()==AppletOperationMode_Console;
    static int64_t memoryNext;
    if (now>=memoryNext) {
        u64 bytes=0;
        usedKiB=R_SUCCEEDED(svcGetInfo(&bytes,InfoType_UsedMemorySize,CUR_PROCESS_HANDLE,0)) ? int(bytes/1024) : -1;
        memoryNext=now+1000000000LL;
    }
#endif
    current.usedKiB=usedKiB;
    return now;
}

unsigned sequence() {return count;}

const Frame *previous(unsigned &sequence) {
    if (!count) return nullptr;
    sequence=count-1;
    return &ring[sequence%capacity];
}

void mark() {
    current.mark=++marks;
    lastMark=current.start;
}
float sinceMark() {return (current.start-lastMark)*1e-9f;}

const char header[]="frame,start_us,frame_us,thread_us,input_us,sim_us,draw_us,audio_us,swap_us,steps,"
    "mode,view,height,lap_ms,station_dm,draws,tris,mark,applet,gc0,used_kib,scenario,pass,docked,"
    "capture_rc,capture_us,tail_mpx,simulation_ms,stream_us,variant,setup_us,sky_us,track_us,car_us,"
    "resolve_us,hud_us,probe_us,gpu_frame,gpu_us,cpu_khz,gpu_khz,emc_khz,clock_age_ms,"
    "audio_blocks,audio_mix_us,audio_gap_us,audio_empty,activity_rc,"
    "apm_mode,apm_config,apm_rc,charger,battery_pct,soc_mc,usb_mv,usb_ma\n";

int format(char *out,size_t bytes,unsigned i,const Frame &r) {
    return snprintf(out,bytes,"%u,%lld,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d"
        ",%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d,%d"
        ",%d,%u,%d,%d,%d,%d,%d,%d\n",
        i,(long long)(r.start/1000),r.elapsed,r.cpu,r.input,r.sim,r.draw,r.audio,r.swap,r.steps,
        r.mode,r.view,r.height,r.lap,r.meters,r.calls,r.tris,r.mark,r.message,r.gc,r.usedKiB,
        r.scenario,r.pass,r.dock,r.movie,r.movieUs,r.tailX,r.clockMs,r.streamUs,
        r.variant,r.setupUs,r.skyUs,r.trackUs,r.carUs,r.resolveUs,r.hudUs,
        r.probeUs,r.gpuFrame,r.gpuUs,r.cpuKHz,r.gpuKHz,r.emcKHz,r.clockAgeMs,
        r.audioBlocks,r.audioMix,r.audioGap,r.audioEmpty,r.activity,
        r.apmMode,r.apmConfig,r.apmRc,r.charger,r.battery,r.socMc,r.usbMv,r.usbMa);
}

bool save() {
    if (!marks || !count) return true;
#ifdef __SWITCH__
    const char *folder="sdmc:/config/SimGT-NX";
#else
    const char *folder="traces";
#endif
    if (mkdir(folder,0755)<0 && errno!=EEXIST) return false;
    char path[160];
    snprintf(path,sizeof path,"%s/nx" SIMGT_NX_VERSION "-%lld.csv",folder,(long long)(drive_ns()/1000));
    int fd=open(path,O_WRONLY|O_CREAT|O_EXCL,0644);
    if (fd<0) return false;
    FILE *out=fdopen(fd,"w");
    if (!out) {close(fd);return false;}
    static char buffer[65536];
    setvbuf(out,buffer,_IOFBF,sizeof buffer);
    bool ok=fputs(header,out)>=0;
    const unsigned first=count>capacity?count-capacity:0;
    for (unsigned i=first;i<count && ok;i++) {
        char line[768];
        int n=format(line,sizeof line,i,ring[i%capacity]);
        ok=n>0 && size_t(n)<sizeof line && fwrite(line,1,n,out)==size_t(n);
    }
    if (fflush(out) || ferror(out) || fsync(fd)) ok=false;
    if (fclose(out)) ok=false;
    return ok;
}
}
