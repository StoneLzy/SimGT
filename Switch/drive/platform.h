#pragma once
#include <cstdint>
#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <cstring>

#ifdef __SWITCH__
#include <switch.h>
#include <EGL/egl.h>
#include <EGL/eglext.h>
#include <glad/glad.h>
#else
#define GL_SILENCE_DEPRECATION
#include <OpenGL/OpenGL.h>
#include <OpenGL/gl3.h>
#endif

struct Input {
    bool mark=false, exitRequested=false;
    bool radio=false,pass=false,tow=false;
    int side=0;
    uint32_t message=0;
    bool start=false, demo=false, back=false, reset=false, camera=false, pause=false;
    bool previous=false, stats=false, power=false, aa=false, quality=false, spin=false, handbrake=false, color=false;
    float steer=0, gas=0, brake=0, x=0, y=0;
};
// Output dimensions are independent of the 3D render targets.
// UI coordinates always use a 1280 x 720 design surface.
struct Presentation {
    int width=1280,height=720;
    float scale()const{return height/720.f;}
    size_t pixels()const{return size_t(width)*height;}
};
extern Presentation screen;
bool selectDisplay(bool tv);
bool startDisplay();
bool poll(Input &input);
void present();
#ifndef __SWITCH__
void snapshotComparison();
void snapshotEdges();
#endif
void shutdownDisplay();
void reportFailure(const char *msg);
bool beforeStart();
void loadingPresent();
void sampleSound();
extern "C" int64_t drive_ns();
