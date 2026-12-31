#include "probes.h"
#include "trace.h"
#include "power.h"

namespace probes {
namespace {
constexpr unsigned capacity=16;
GLuint queries[capacity]{};
int submitted[capacity];
unsigned head, pending;
bool running, timers, measuring, drivingTest, standalone;
#ifdef __SWITCH__
Power power,play;
bool clockService, resumeAutoSleep;
int64_t sampledAt;
struct Clock {
    ClkrstSession session{};
    bool open=false;
    int khz=-1;

    void start(PcvModuleId module) {
        open=R_SUCCEEDED(clkrstOpenSession(&session,module,3));
    }
    void read() {
        u32 hz=0;
        khz=open && R_SUCCEEDED(clkrstGetClockRate(&session,&hz)) && hz ? int(hz/1000) : -1;
    }
    void stop() {
        if (open) clkrstCloseSession(&session);
        open=false;
        khz=-1;
    }
} cpu,gpu,emc;
#endif
}

static void startTimers() {
    GLint bits=0;
#ifdef __SWITCH__
    if (glGetQueryiv && glGenQueries && glGetQueryObjectui64v && glGetQueryObjectiv &&
        glBeginQuery && glEndQuery && glDeleteQueries)
#endif
        glGetQueryiv(GL_TIME_ELAPSED,GL_QUERY_COUNTER_BITS,&bits);
    if (glGetError()==GL_NO_ERROR && bits>0) {
        glGenQueries(capacity,queries);
        timers=glGetError()==GL_NO_ERROR;
    }
}

static void stopTimers() {
    if (timers) glDeleteQueries(capacity,queries);
    timers=measuring=standalone=false;
    head=pending=0;
}

void adaptiveTiming(bool enabled) {
    if (running || enabled==standalone) return;
    if (!enabled) {stopTimers();return;}
    standalone=true;
    startTimers();
}

void start(bool driving) {
    if (running) return;
    adaptiveTiming(false);
    running=true;
    drivingTest=driving;
    head=pending=0;
    if (!drivingTest) startTimers();
#ifdef __SWITCH__
    bool disabled=false;
    resumeAutoSleep=R_SUCCEEDED(appletIsAutoSleepDisabled(&disabled)) && !disabled &&
                    R_SUCCEEDED(appletSetAutoSleepDisabled(true));
    power.start();
    sampledAt=0;
    clockService=R_SUCCEEDED(clkrstInitialize());
    if (clockService) {
        cpu.start(PcvModuleId_CpuBus);
        gpu.start(PcvModuleId_GPU);
        emc.start(PcvModuleId_EMC);
    }
#endif
}

void powerPass(int pass) {
#ifdef __SWITCH__
    if (running) {
        sampledAt=0;
        power.pass(pass);
    }
#else
    (void)pass;
#endif
}

void playPower(bool requested) {
#ifdef __SWITCH__
    // Use the applet-owned APM session. No PSM, clock or temperature service
    // needs to be opened for ordinary driving.
    if (running && !drivingTest) return;
    Power &state=running ? power : play;
    const bool wanted=requested && state.handheld();
    if (!wanted) {
        if (state.eligible || state.changed) state.restore();
        // A driving comparison retains the monitor sessions and restoration
        // result. Manual play only needs to remember a pending retry.
        if (!running && !state.changed) state=Power{};
        return;
    }
    if (!state.eligible && !state.changed && state.rc==-1) {
        state.pass(1);
        state.pass(3);
    }
    if (!running) state.sample(trace::current.start,trace::current);
#else
    (void)requested;
#endif
}

void poll() {
    if (!running && !standalone) return;
    auto &f=trace::current;
    int64_t start=drive_ns();
    // Read at most one older result. Never ask for its value while unavailable.
    // A full queue skips measurements instead of waiting for the hardware.
    if (pending) {
        GLint available=0;
        glGetQueryObjectiv(queries[head],GL_QUERY_RESULT_AVAILABLE,&available);
        if (available) {
            GLuint64 ns=0;
            glGetQueryObjectui64v(queries[head],GL_QUERY_RESULT,&ns);
            if (ns>0 && ns<2147483647000ULL) {
                f.gpuFrame=submitted[head];
                f.gpuUs=trace::micros(int64_t(ns));
            }
            head=(head+1)%capacity;
            --pending;
        }
    }
#ifdef __SWITCH__
    if (running) power.sample(start,f);
    if (running && clockService) {
        if (!sampledAt || start-sampledAt>=100000000) {
            cpu.read();gpu.read();emc.read();
            sampledAt=start;
        }
        f.cpuKHz=cpu.khz;f.gpuKHz=gpu.khz;f.emcKHz=emc.khz;
        f.clockAgeMs=trace::micros(start-sampledAt)/1000;
    }
#endif
    f.probeUs=trace::micros(drive_ns()-start);
}

void beginDraw() {
    measuring=timers && pending<capacity;
    if (!measuring) return;
    const unsigned index=(head+pending)%capacity;
    submitted[index]=int(trace::sequence());
    glBeginQuery(GL_TIME_ELAPSED,queries[index]);
}

void endDraw() {
    if (!measuring) return;
    glEndQuery(GL_TIME_ELAPSED);
    ++pending;
    measuring=false;
}

void stop() {
    playPower(false);
    stopTimers();
    if (!running) return;
    running=drivingTest=false;
#ifdef __SWITCH__
    power.stop();
    if (clockService) {
        cpu.stop();gpu.stop();emc.stop();
        clkrstExit();
        clockService=false;
    }
    if (resumeAutoSleep) appletSetAutoSleepDisabled(false);
    resumeAutoSleep=false;
#endif
}
}
