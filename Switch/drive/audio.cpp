#include "trace.h"
#include <algorithm>
#include <atomic>
#ifndef __SWITCH__
#include <thread>
#include <chrono>
#endif

// Only the MotorDSP worker touches audout. Its four page-aligned buffers hold
// 10 ms each, regardless of the time spent in rendering or presentation.
namespace {
constexpr int block=480;
std::atomic<int> blocks{0}, maxMix{0}, maxGap{0}, empty{0};
int64_t started, submitted;
#ifdef __SWITCH__
constexpr int pages=4;
alignas(4096) int16_t data[pages][2048];
AudioOutBuffer buffers[pages];
AudioOutBuffer *next;
bool device, playing;
int filled;
#else
int16_t scratch[2*block];
#endif

void peak(std::atomic<int>& value,int sample) {
    int old=value.load(std::memory_order_relaxed);
    while (sample>old && !value.compare_exchange_weak(old,sample,std::memory_order_relaxed)) {}
}
}

void sampleSound() {
    auto &f=trace::current;
    f.audioBlocks=blocks.load(std::memory_order_relaxed);
    f.audioMix=maxMix.exchange(0,std::memory_order_relaxed);
    f.audioGap=maxGap.exchange(0,std::memory_order_relaxed);
    f.audioEmpty=empty.load(std::memory_order_relaxed);
}

extern "C" int drive_audio_open(int samples) {
    if (samples!=block) return 0;
#ifdef __SWITCH__
    if (R_FAILED(audoutInitialize())) return 0;
    device=true;
    if (audoutGetSampleRate()!=48000 || audoutGetChannelCount()!=2 ||
        audoutGetPcmFormat()!=PcmFormat_Int16) return 0;
    for (int i=0;i<pages;i++) {
        buffers[i].buffer=data[i];
        buffers[i].buffer_size=sizeof(data[i]);
        buffers[i].data_size=block*2*sizeof(int16_t);
    }
#endif
    return 1;
}

extern "C" int drive_audio_wait() {
#ifdef __SWITCH__
    if (!device) return -1;
    if (!playing) next=&buffers[filled];
    else {
        u32 count=0;
        next=nullptr;
        // Timeout lets the managed thread join on exit even during suspend.
        Result rc=audoutWaitPlayFinish(&next,&count,40000000);
        if (R_VALUE(rc)==KERNELRESULT(TimedOut)) return 0;
        if (R_FAILED(rc)) return -1;
        if (!next || !count) return 0;
        u32 queued=0;
        if (R_SUCCEEDED(audoutGetAudioOutBufferCount(&queued)) && !queued)
            empty.fetch_add(1,std::memory_order_relaxed);
    }
#else
    // The Mac harness has no console device. Pace the same DSP on a separate
    // thread without playing through or changing the user's audio output.
    if (submitted) std::this_thread::sleep_for(std::chrono::milliseconds(10));
#endif
    started=drive_ns();
    return 1;
}

extern "C" int drive_audio_submit(const float *pcm) {
#ifdef __SWITCH__
    int16_t *out=static_cast<int16_t*>(next->buffer);
#else
    int16_t *out=scratch;
#endif
    for (int i=0;i<2*block;++i)
        out[i]=int16_t(std::clamp(pcm[i]*32767.f,-32767.f,32767.f));
    const int64_t mixed=drive_ns();
    peak(maxMix,trace::micros(mixed-started));
#ifdef __SWITCH__
    if (R_FAILED(audoutAppendAudioOutBuffer(next))) return 0;
    if (!playing && ++filled==pages) {
        if (R_FAILED(audoutStartAudioOut())) return 0;
        playing=true;
    }
#endif
    const int64_t now=drive_ns();
    if (submitted) peak(maxGap,trace::micros(now-submitted));
    submitted=now;
    blocks.fetch_add(1,std::memory_order_relaxed);
    return 1;
}

extern "C" void drive_audio_close(int error) {
    if (error) blocks.store(-error,std::memory_order_relaxed);
#ifdef __SWITCH__
    if (playing) audoutStopAudioOut();
    if (device) audoutExit();
#endif
}
