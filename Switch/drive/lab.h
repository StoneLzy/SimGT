#pragma once
#include "trace.h"

// Only the launcher's nxlink peer can receive data. No command server on NX.
namespace live {
enum Test { Off=0, Laps=1, Capture=2, Preview=3, Suite=4 };
int openSession();
bool connected();
void record(unsigned sequence,const trace::Frame &frame);
void preview(GLint output);
void finish(bool complete);
void service();
void closeSession();
}

struct Bench {
    int test=0,pass=0,requested=0;
    bool done=false, marked=false, advance=false, saved=false;
    int captureResult=-1;
    struct Summary {
        int frames=0, peak=0;
        int64_t total=0;
        double fps() const {return total?frames*1e6/total:0;}
    } samples[4];
    bool active() const {return pass>0 && !done;}
    int passes() const {return test==live::Preview?1:test==live::Suite?4:2;}
    bool capturePair() const {return test==live::Capture || (test==live::Suite && pass>2);}
    int targetHeight() const {
        return test==live::Laps || test==live::Suite ? (pass==2?720:540) : resolution;
    }
    const char *label(int n) const {
        if (test==live::Preview) return "PREVIEW";
        if (test==live::Capture || n>2) return n==passes()?"VIDEO SAVE":"CONTROL";
        return n==1?"540p":"720p";
    }
    int resolution=540;
    void process(const trace::Frame &f);
    void sample(const float *p);
};
