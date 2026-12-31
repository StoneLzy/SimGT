#include "../capture.h"
#include <stdio.h>
#include "core.h"

// Called via direct P/Invoke from the single simulation thread.
static PadState pad;
static const char *cases[] = {"1 dry", "8 dry", "8 rain"};

long long nx_ticks(void) { return (long long)armGetSystemTick(); }
long long nx_frequency(void) { return (long long)armGetSystemTickFreq(); }

void nx_begin(void) {
    padConfigureInput(1, HidNpadStyleSet_NpadStandard);
    padInitializeDefault(&pad);
    AppletType type = appletGetAppletType();
    bool full = type == AppletType_Application || type == AppletType_SystemApplication;
    printf("\x1b[2;4H\x1b[36mSimGT NX   /   M1     PHYSICS ONLY                       0.1.1\x1b[0m");
    printf("\x1b[4;4HTsukuba    R34    240 Hz    Mono AOT    %s    %s",
           full ? "APPLICATION" : "APPLET", appletGetOperationMode() == AppletOperationMode_Console ? "TV" : "Handheld");
    extern char *fake_heap_start, *fake_heap_end;
    printf("\x1b[5;4HNative heap span after Mono split    %llu MiB",
           (unsigned long long)(((uintptr_t)fake_heap_end - (uintptr_t)fake_heap_start) >> 20));
    printf("\x1b[7;4H1 s warm-up + 30 s measured per run. 900 groups of 8 physics ticks.");
    printf("\x1b[8;4HTiming excludes drawing, input and scene loading. All times in ms.");
    printf("\x1b[10;4H\x1b[36mCars       Mean      P50      P99      Max     >33.33 ms    GC0\x1b[0m");
    printf("\x1b[16;4H\x1b[36mPlayer after 31 simulated seconds\x1b[0m");
    printf("\x1b[22;4HLoading managed code and embedded track...");
    printf("\x1b[26;4H+  exit     Results are screen-only. Take a photo before exiting.");
    show_capture_status();
    console_update();
}

int nx_poll(int scenario, int percent) {
    while (appletMainLoop()) {
        padUpdate(&pad);
        u64 down = padGetButtonsDown(&pad);
        if (down & HidNpadButton_Plus) return 0;
        if (scenario < 3) {
            if (!scenario && !percent) {
                for (int i = 0; i < 3; ++i) printf("\x1b[%d;4H%-69s\x1b[%d;4H%-65s", 11+i, "", 17+i, "");
            }
            printf("\x1b[22;4HRunning   %-7s   %3d %%                                        ", cases[scenario], percent);
            console_update();
            return 1;
        }
        printf("\x1b[22;4HComplete.  A  repeat     +  exit                               ");
        console_update();
        if (down & HidNpadButton_A) return 1;
    }
    return 0;
}

void nx_result(int scenario, double mean, double median, double p99, double peak,
               int over, int gc, double distance, double kph, double managed) {
    printf("\x1b[%d;4H%-7s %8.3f %8.3f %8.3f %8.3f %9d %9d",
           11+scenario, cases[scenario], mean, median, p99, peak, over, gc);
    printf("\x1b[%d;4H%-7s  %8.2f m    %7.2f km/h    GC heap ~%6.1f MiB",
           17+scenario, cases[scenario], distance, kph, managed);
    console_update();
}

void nx_error(int stage, int code) {
    printf("\x1b[22;4H\x1b[31mStopped at stage %d    HRESULT %08X    +  exit             \x1b[0m", stage, (unsigned)code);
    while (appletMainLoop()) {
        padUpdate(&pad);
        if (padGetButtonsDown(&pad) & HidNpadButton_Plus) break;
        console_update();
    }
}
