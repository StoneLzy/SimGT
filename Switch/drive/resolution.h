#pragma once

// Two native targets with a gap between promotion and demotion. These limits
// are calibrated against Switch GPU samples, not the 16.67 ms display period.
struct AdaptiveResolution {
    int height=540, first=0, last=-1, streak=0;

    void select(int frame, int next) {
        first=frame;
        height=next;
        last=-1;
        streak=0;
    }

    int update(int frame, int source, int gpuUs, bool missed) {
        // Timers are delayed. Never use work from the previous resolution,
        // a previous lap, or a camera that has already been reset.
        if (missed || (height==720 && frame-(last>=0 ? last : first)>24)) {
            select(frame,540);
        }
        if (source<first || source>=frame || source<=last || gpuUs<=0 || frame-source>16)
            return height;
        if (source!=last+1) streak=0;
        last=source;
        if (height==720) {
            streak=gpuUs>9500 ? streak+1 : 0;
            if (streak>=2 || gpuUs>10600) select(frame,540);
        } else {
            streak=gpuUs<6100 ? streak+1 : 0;
            if (streak>=24 && frame-first>=50) select(frame,720);
        }
        return height;
    }
};
