// Explicit, single-boot start. Never add a boot flag or change another module.
#include <switch.h>
#include <stdio.h>
#include "id.h"

static bool running(void) {
    u64 pid=0;
    return R_SUCCEEDED(pmdmntGetProcessId(&pid,PAD_ID)) && pid!=0;
}

int main(void) {
    consoleInit(NULL);
    padConfigureInput(8,HidNpadStyleSet_NpadStandard);
    PadState pad;
    padInitializeAny(&pad);
    const NcmProgramLocation location={.program_id=PAD_ID,.storageID=NcmStorageId_None};
    Result pm=pmshellInitialize(), dm=pmdmntInitialize();
    Result rc=R_FAILED(pm)?pm:dm;
    u64 pid=0;
    if (R_SUCCEEDED(rc) && !running()) rc=pmshellLaunchProgram(0,&location,&pid);
    u32 v=hosversionGet();
    printf("\x1b[3;5HSimGT NX   /   Controller test");
    printf("\x1b[5;5HSystem %u.%u.%u     Launch result 0x%08x",HOSVER_MAJOR(v),HOSVER_MINOR(v),HOSVER_MICRO(v),rc);
    printf("\x1b[8;5HOnly the paired Mac can request a button or screen image.");
    printf("\x1b[9;5HNo boot flag. Disconnect after 30 s. Stop after 30 min idle.");
    printf("\x1b[17;5H+    Return to Sphaira and keep the session");
    printf("\x1b[18;5HB    Stop the test module and return");
    printf("\x1b[20;5HDo not open personal pages during a test.");
    int up=0, right=0, both=0;
    bool active=false;
    u64 start=armGetSystemTick(), next=start;
    Result activity=0;
    for (int frame=0;appletMainLoop();frame++) {
        if (frame%30==0 && R_SUCCEEDED(dm)) active=running();
        // Temporary bench standby. Do not touch global system settings.
        u64 now=armGetSystemTick();
        if (active && now>=next && now-start<armGetSystemTickFreq()*15*60 &&
            appletGetFocusState()==AppletFocusState_InFocus) {
            activity=appletReportUserIsActive();
            next=now+20*armGetSystemTickFreq();
        }
        printf("\x1b[22;5HStandby (15 min max)    Activity result 0x%08x",activity);
        padUpdate(&pad);
        u64 down=padGetButtonsDown(&pad),held=padGetButtons(&pad);
        if (down & HidNpadButton_Plus) break;
        if (down & HidNpadButton_B) {
            if (R_SUCCEEDED(pm) && active) pmshellTerminateProgram(PAD_ID);
            break;
        }
        if (down & HidNpadButton_Up) ++up;
        if (down & HidNpadButton_R) ++right;
        if ((down&HidNpadButton_A) && (held&HidNpadButton_R)) ++both;
        printf("\x1b[6;5HModule  %-10s",active?"RUNNING":"STOPPED");
        printf("\x1b[12;5HD-pad Up %d     R %d     R+A %d     ",up,right,both);
        printf("\x1b[14;5HR is %-10s",(held&HidNpadButton_R)?"held":"released");
        consoleUpdate(NULL);
    }
    if (R_SUCCEEDED(dm)) pmdmntExit();
    if (R_SUCCEEDED(pm)) pmshellExit();
    consoleExit(NULL);
    return 0;
}
