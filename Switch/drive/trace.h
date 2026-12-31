#pragma once
#include "platform.h"

namespace trace {
struct Frame {
    int64_t start;
    int elapsed, cpu, input, sim, draw, audio, swap, steps;
    int mode, view, height, lap, meters, calls, tris, mark, message, gc, usedKiB;
    int scenario, pass, dock, movie, movieUs, tailX, clockMs, streamUs;
    int variant, setupUs, skyUs, trackUs, carUs, resolveUs, hudUs;
    int audioBlocks, audioMix, audioGap, audioEmpty, activity;
    int apmMode,apmRc,charger,battery,socMc,usbMv,usbMa;
    uint32_t apmConfig;
    int probeUs, gpuFrame, gpuUs, cpuKHz, gpuKHz, emcKHz, clockAgeMs;
};
extern const char header[];
const Frame *previous(unsigned &sequence);
int format(char *out,size_t bytes,unsigned sequence,const Frame &r);
extern Frame current;
extern int marks;
int64_t begin();
unsigned sequence();
void mark();
float sinceMark();
bool save();
inline int micros(int64_t span) {
    if (span<0) return -1;
    return span>2147483647000LL ? 2147483647 : int(span/1000);
}
}
