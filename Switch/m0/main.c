// SimGT NX. No save data, clock changes or network services.
#include "../capture.h"
#include <fcntl.h>
#include <stdio.h>
#include <unistd.h>
#include <sys/stat.h>

#define MIB (1024u * 1024u)
#define SPAN (8u * MIB)
#define SAMPLE "sdmc:/switch/SimGT-NX-M1/SimGT-NX-M1.nro"
static unsigned char buffer[256 * 1024] __attribute__((aligned(4096)));
static const unsigned blocks[] = {4096, 65536, 262144, 65536};
static const unsigned passes = sizeof blocks / sizeof *blocks;
static const char *names[] = {"  4 KiB sequential", " 64 KiB sequential",
                             "256 KiB sequential", " 64 KiB permuted  "};
static int fd = -1;
static unsigned pass, indexInPass;
static u64 elapsed[4], peak[4];
static const char *status = "X  optional SD read test (requires M1 on card)";

static void stop(const char *reason) {
    if (fd >= 0) close(fd);
    fd = -1;
    status = reason;
}

static void start(void) {
    struct stat st;
    if (stat(SAMPLE, &st) || st.st_size < SPAN) {
        stop("M1 sample missing or too small. Input test still works.");
        return;
    }
    fd = open(SAMPLE, O_RDONLY);
    if (fd < 0) {
        stop("Cannot open M1 for reading. No further reads.");
        return;
    }
    for (unsigned i = 0; i < passes; ++i) elapsed[i] = peak[i] = 0;
    pass = indexInPass = 0;
    status = "Reading M1, 8 MiB per pass. B cancels.";
}

// Time just the seek + read. Yield to appletMainLoop and input between batches.
static void batch(void) {
    const unsigned bytes = blocks[pass], count = SPAN / bytes;
    u64 begin = armGetSystemTick();
    do {
        // 73 and 128 are coprime. Touch each block once in the last pass.
        off_t offset = (off_t)((pass == 3 ? indexInPass * 73 % count : indexInPass) * bytes);
        u64 t = armGetSystemTick();
        if (lseek(fd, offset, SEEK_SET) != offset || read(fd, buffer, bytes) != (ssize_t)bytes) {
            stop("Short read / I/O error. Stop testing and check the SD.");
            return;
        }
        u64 dt = armGetSystemTick() - t;
        elapsed[pass] += dt;
        if (dt > peak[pass]) peak[pass] = dt;
        if (++indexInPass == count) {
            indexInPass = 0;
            if (++pass == passes) stop("Complete. X repeats (cache may affect results).");
            return;
        }
    } while (armGetSystemTick() - begin < armGetSystemTickFreq() / 100);
}

int main(void) {
    consoleInit(NULL);
    padConfigureInput(1, HidNpadStyleSet_NpadStandard);
    PadState pad;
    padInitializeDefault(&pad);
    const AppletType type = appletGetAppletType();
    const bool full = type == AppletType_Application || type == AppletType_SystemApplication;
    const double hz = (double)armGetSystemTickFreq();
    extern char *fake_heap_start, *fake_heap_end;
    u64 total = 0, mask = 0;
    const bool gotTotal = R_SUCCEEDED(svcGetInfo(&total, InfoType_TotalMemorySize, CUR_PROCESS_HANDLE, 0));
    const bool gotMask = R_SUCCEEDED(svcGetInfo(&mask, InfoType_CoreMask, CUR_PROCESS_HANDLE, 0));
    printf("\x1b[2;4H\x1b[36mSimGT NX   /   M0     INPUT + STORAGE                     0.1.1\x1b[0m");
    printf("\x1b[4;4HLaunch     %s", full ? "APPLICATION    Ready for M1" : "APPLET    For M1 hold R while opening a game");
    if (gotTotal) printf("\x1b[6;4HProcess allowance  %llu MiB", (unsigned long long)(total / MIB));
    printf("\x1b[7;4HNative heap span   %llu MiB   (reserved range, not free RAM)",
        (unsigned long long)(((uintptr_t)fake_heap_end - (uintptr_t)fake_heap_start) / MIB));
    if (gotMask) printf("\x1b[8;4HAllowed core mask  0x%llX", (unsigned long long)mask);
    printf("\x1b[10;4H\x1b[36m01  /  Controller\x1b[0m");
    printf("\x1b[15;4H\x1b[36m02  /  SD file reads     Same 8 MiB region, cache state unknown\x1b[0m");
    printf("\x1b[18;4HRequest pattern          Rate           Peak seek + read");
    printf("\x1b[25;4HA  count     B  reset / cancel     X  read test     +  exit");
    printf("\x1b[27;4HNo writes. Results stay on screen until exit.");
    show_capture_status();
    unsigned presses = 0;
    while (appletMainLoop()) {
        padUpdate(&pad);
        u64 down = padGetButtonsDown(&pad), held = padGetButtons(&pad);
        if (down & HidNpadButton_Plus) break;
        if (down & HidNpadButton_A) ++presses;
        if (down & HidNpadButton_B) {
            presses = 0;
            if (fd >= 0) stop("Cancelled. X restarts.");
        } else if (fd < 0 && (down & HidNpadButton_X)) start();
        if (fd >= 0) batch();
        HidAnalogStickState stick = padGetStickPos(&pad, 0);
        printf("\x1b[5;4HDisplay    %-12s", appletGetOperationMode() == AppletOperationMode_Console ? "DOCKED" : "HANDHELD");
        printf("\x1b[11;4HLeft stick   X %+6d    Y %+6d    A count %-8u", stick.x, stick.y, presses);
        printf("\x1b[12;4HZL brake     %-4s          ZR throttle  %-4s",
               held & HidNpadButton_ZL ? "ON" : "off", held & HidNpadButton_ZR ? "ON" : "off");
        printf("\x1b[16;4H%-68s", status);
        for (unsigned i = 0; i < passes; ++i) {
            printf("\x1b[%u;4H%s     ", 19+i, names[i]);
            if (i < pass && elapsed[i])
                printf("%8.2f MiB/s     %8.3f ms   ", (SPAN/MIB)*hz/elapsed[i], 1000.0*peak[i]/hz);
            else printf("%-32s", fd >= 0 && pass == i ? "reading..." : "--");
        }
        consoleUpdate(NULL);
    }
    stop("Exit");
    consoleExit(NULL);
    return 0;
}
