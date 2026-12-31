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
    uint32_t message=0;
    bool start=false, demo=false, back=false, reset=false, camera=false, pause=false;
    bool stats=false, quality=false, spin=false, handbrake=false, color=false;
    float steer=0, gas=0, brake=0, x=0, y=0;
};
bool startDisplay();
bool poll(Input &input);
void present();
#ifndef __SWITCH__
void snapshotComparison();
#endif
void shutdownDisplay();
void reportFailure(const char *msg);
bool beforeStart();
void loadingPresent();
void advanceSound(float rpm, float gas, float speed, float skid);
void setSamples(const uint8_t* bytes, size_t size);
void stopSound();
extern "C" int64_t drive_ns();
