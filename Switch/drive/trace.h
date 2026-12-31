#pragma once
#include "platform.h"

namespace trace {
struct Frame {
    int64_t start;
    int elapsed, cpu, input, sim, draw, audio, swap, steps;
    int mode, view, height, lap, meters, calls, tris, mark, message, gc, usedKiB;
};
extern Frame current;
extern int marks;
int64_t begin();
void mark();
float sinceMark();
bool save();
inline int micros(int64_t span) {
    if (span<0) return -1;
    return span>2147483647000LL ? 2147483647 : int(span/1000);
}
}
