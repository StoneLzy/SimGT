#pragma once
#include <switch.h>
#include <stdio.h>

// Result of a permission request is not proof the Album actually saved an image.
// Do not start the 96 MiB manual recording service during a baseline measurement.
static void show_capture_status(void) {
    Result rc = appletSetScreenShotPermission(AppletScreenShotPermission_Enable);
    bool supported = false;
    Result query = appletIsGamePlayRecordingSupported(&supported);
    printf("\x1b[30;4HCapture request: %s    Host video support: %s",
        R_SUCCEEDED(rc) ? "accepted" : "unavailable",
        R_FAILED(query) ? "unknown" : supported ? "yes" : "no");
    printf("\x1b[31;4HTap Capture after Complete. No manual video buffer allocated.");
}
