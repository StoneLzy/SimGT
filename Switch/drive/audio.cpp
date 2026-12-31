#include "platform.h"
#include <algorithm>
#include <vector>

// Same crank-synchronous source tables as SimGT.Trackside. No files or
// allocation in the mixer. 1024 stereo samples occupy one aligned page.
namespace {
constexpr int count=1024, rate=48000;
struct Layer {
    std::vector<int16_t> samples;
    int layers;
    float phase=0,step;
    float at(float rpm,float band) {
        phase+=rpm*step;
        if (phase>=8192.f) phase-=8192.f;
        float v=std::clamp(band,0.f,1.f)*(layers-1);
        int j=std::min((int)v,layers-2), i=int(phase);
        float k=phase-i;
        auto row=[&](int n){
            return (1.f-k)*samples[n*8192+i]+k*samples[n*8192+((i+1)&8191)];
        };
        return row(j)*(1-(v-j))+row(j+1)*(v-j);
    }
} layers[3];
bool ready=false;
float rev=850,load=0,gain=0;
uint32_t noise=139;
float hiss=0;
void fill(int16_t *out,float rpm,float gas,float speed,float slip) {
    for(int i=0;i<count;i++){
        rev+=(std::clamp(rpm,800.f,9500.f)-rev)*.0018f;
        load+=(gas-load)*.0012f;
        gain+=((rpm>0?1.f:0.f)-gain)*.001f;
        float idle=std::clamp((1900-rev)/900,0.f,1.f);
        float run=layers[0].at(rev,(rev-1600)/6500);
        float tick=layers[1].at(rev,(rev-660)/1190);
        float coast=layers[2].at(rev,(rev-1100)/6800);
        float motor=idle*tick*.41f+(1-idle)*(run*(.21f+.55f*load)+coast*(1-load)*.43f);
        noise=noise*1664525u+1013904223u;
        hiss+=(float(noise>>16)-32768.f-hiss)*.17f;
        float wind=std::clamp(speed*.00068f+slip*.19f,0.f,.32f);
        int16_t sample=(int16_t)std::clamp(gain*(motor+hiss*wind),-31200.f,31200.f);
        out[2*i]=out[2*i+1]=sample;
    }
}
#ifdef __SWITCH__
alignas(4096) int16_t data[4][2*count];
AudioOutBuffer buffers[4];
bool device=false;
#endif
}

void setSamples(const uint8_t* bytes,size_t size) {
    for(auto &l:layers) {
        if (size<12) return;
        uint32_t h[3];memcpy(h,bytes,12);
        if (h[0]!=6 || h[1]<2 || h[1]>40 || !h[2]) return;
        size_t len=8192*h[1]*2;
        if (len+12>size) return;
        l.samples.resize(len/2);memcpy(l.samples.data(),bytes+12,len);
        l.layers=(int)h[1];
        l.step=8192.f/(60*rate*h[2]);
        size-=12+len;bytes+=12+len;
    }
    ready=true;
}
void advanceSound(float rpm,float gas,float speed,float skid) {
    if (!ready) return;
#ifdef __SWITCH__
    if (!device) {
        if (rpm<=0) return;
        if (R_FAILED(audoutInitialize())) {ready=false;return;}
        device=true;
        for (int i=0;i<4;i++) {
            buffers[i].buffer=data[i];
            buffers[i].buffer_size=buffers[i].data_size=sizeof(data[i]);
            fill(data[i],rpm,gas,speed,skid);
            if (R_FAILED(audoutAppendAudioOutBuffer(&buffers[i]))) {stopSound();return;}
        }
        if (R_FAILED(audoutStartAudioOut())) stopSound();
        return;
    }
    for (int i=0;i<4;i++){
        AudioOutBuffer* buf=nullptr;
        u32 n=0;
        if (R_FAILED(audoutGetReleasedAudioOutBuffer(&buf,&n)) || !n || !buf) break;
        fill(static_cast<int16_t*>(buf->buffer),rpm,gas,speed,skid);
        if (R_FAILED(audoutAppendAudioOutBuffer(buf))) {stopSound();return;}
    }
#else
    static int16_t chunk[count*2];
    fill(chunk,rpm,gas,speed,skid);
#endif
}
void stopSound() {
#ifdef __SWITCH__
    if (device) {audoutStopAudioOut();audoutExit();device=false;}
#endif
    ready=false;
}
