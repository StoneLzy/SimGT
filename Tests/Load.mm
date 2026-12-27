// Passive macOS performance samples. Track only the Unity player started
// by the test harness and whole-machine activity. No process enumeration.
#import <Foundation/Foundation.h>
#import <CoreGraphics/CGDisplayConfiguration.h>
#include <IOKit/IOKitLib.h>
#include <mach/mach.h>
#include <mach/mach_time.h>
#include <libproc.h>
#include <sys/resource.h>
#include <cstdio>
#include <chrono>
#include <thread>
#include <csignal>
#include <cmath>
#include <unistd.h>
static host_cpu_load_info_data_t ticks(){
    static mach_port_t host=mach_host_self();
    host_cpu_load_info_data_t result{};
    mach_msg_type_number_t n=HOST_CPU_LOAD_INFO_COUNT;
    host_statistics(host,HOST_CPU_LOAD_INFO,(host_info_t)&result,&n);
    return result;
}
struct Load {float device,renderer,tiler;};
struct PlayerClock {
    uint64_t tick,work;
};
static PlayerClock player(pid_t pid){
    rusage_info_v0 info{};
    if(pid<=0||proc_pid_rusage(pid,RUSAGE_INFO_V0,(rusage_info_t*)&info))return {};
    // Both counters are in mach absolute time units on macOS.
    return {mach_absolute_time(),info.ri_user_time+info.ri_system_time};
}
static Load gpu(io_service_t dev){
    if(!dev)return {-1,-1,-1};
    NSDictionary* stats=CFBridgingRelease(IORegistryEntryCreateCFProperty(dev,CFSTR("PerformanceStatistics"),kCFAllocatorDefault,kNilOptions));
    auto read=[&](NSString* key)->float {
        NSNumber* util=stats[key];
        return util?util.floatValue:-1.f;
    };
    return {read(@"Device Utilization %"),read(@"Renderer Utilization %"),read(@"Tiler Utilization %")};
}
int main(int argc,char** argv){
    @autoreleasepool {
        io_service_t dev=IOServiceGetMatchingService(kIOMainPortDefault,IOServiceMatching("AGXAccelerator"));
        pid_t pid=argc>1?atoi(argv[1]):0;
        unsigned n=argc>2?unsigned(atoi(argv[2])):6;
        auto prev=ticks();
        auto start=player(pid);
        int cpus=(int)NSProcessInfo.processInfo.activeProcessorCount;
        puts("unix,cpu_pct,device_pct,thermals,renderer_pct,tiler_pct,low_power,asleep,player_cpu_pct,external_cpu_estimate");
        for(unsigned i=0;pid?kill(pid,0)==0:i<n;i++) {
            @autoreleasepool {
                std::this_thread::sleep_for(std::chrono::milliseconds(500));
                auto cur=ticks();
                auto end=player(pid);
                unsigned all=0;
                for(int k=0;k<CPU_STATE_MAX;k++)all+=cur.cpu_ticks[k]-prev.cpu_ticks[k];
                if(!all)continue;
                double cpu=100.-100.*(cur.cpu_ticks[CPU_STATE_IDLE]-prev.cpu_ticks[CPU_STATE_IDLE])/all;
                auto use=gpu(dev);
                auto info=NSProcessInfo.processInfo;
                printf("%.3lf,%.2lf,%.1f,%ld,%.1f,%.1f,%d,%d,",[NSDate date].timeIntervalSince1970,cpu,use.device,(long)info.thermalState,use.renderer,use.tiler,info.lowPowerModeEnabled?1:0,CGDisplayIsAsleep(CGMainDisplayID())?1:0);
                if(start.tick&&end.tick>start.tick&&end.work>=start.work&&cpus>0){
                    double game=100.*double(end.work-start.work)/double(end.tick-start.tick)/cpus;
                    printf("%.2lf,%.2lf\n",game,fmax(0.,cpu-game));
                }else puts(",");
                start=end;
                fflush(stdout);
                prev=cur;
            }
        }
        if(dev)IOObjectRelease(dev);
    }
}
